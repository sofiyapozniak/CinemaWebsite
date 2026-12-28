using CinemaWebsite.DAL;
using CinemaWebsite.DAL.Abstractions;
using CinemaWebsite.Data.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CinemaWebsite.BLL.Services.Documents;

public sealed record DocumentResponse(long Id, string DocumentType, string Url, string OriginalFileName, long SizeBytes, bool IsPrimary);

public sealed class DocumentsService(CinemaWebsiteDatabaseContext db, IObjectStorage storage, ILogger<DocumentsService> logger)
{
    public static DocumentResponse Response(Document doc) => new(doc.Id, doc.DocumentType,
        $"/api/documents/{doc.Id}/content", doc.OriginalFileName, doc.SizeBytes, doc.IsPrimary);

    public async Task<List<DocumentResponse>> ListAsync(long movieId, CancellationToken token) =>
        (await db.Documents.AsNoTracking().Where(x => x.MovieId == movieId).OrderBy(x => x.Id).ToListAsync(token)).Select(Response).ToList();

    public Task<Document?> FindAsync(long id, CancellationToken token) => db.Documents.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, token);

    // Caller owns the database transaction. Newly uploaded objects are compensated on failure.
    public async Task<Document> StageAsync(Movie movie, IFormFile file, string type, List<Document> uploaded, CancellationToken token)
    {
        await DocumentFileValidator.ValidateAsync(file, type, token);
        var document = new Document { Movie = movie, DocumentType = type, BucketName = DocumentFileValidator.Bucket(type),
            ObjectKey = Guid.NewGuid().ToString("N") + Path.GetExtension(file.FileName).ToLowerInvariant(),
            OriginalFileName = Path.GetFileName(file.FileName.Replace('\\', '/')),
            ContentType = file.ContentType, SizeBytes = file.Length, CreatedAt = DateTime.UtcNow, IsPrimary = type != "still" };
        if (document.OriginalFileName.Length > 255) throw new ArgumentException("Слишком длинное имя файла.");
        // Record before PUT because a timeout may occur after the server accepted the object.
        uploaded.Add(document);
        await using var stream = file.OpenReadStream();
        await storage.PutAsync(document.BucketName, document.ObjectKey, stream, document.ContentType, token);
        movie.Documents.Add(document);
        db.Documents.Add(document);
        return document;
    }

    public async Task ClearPrimaryAsync(long movieId, string type, CancellationToken token)
    {
        var documents = await db.Documents.Where(x => x.MovieId == movieId && x.DocumentType == type && x.IsPrimary).ToListAsync(token);
        foreach (var document in documents) document.IsPrimary = false;
        await db.SaveChangesAsync(token);
    }

    public async Task<DocumentResponse> UploadAsync(long movieId, IFormFile file, string type, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        // Serialize uploads for the same movie, including primary replacements.
        var movie = await db.Movies.FromSqlInterpolated($"SELECT * FROM movies WHERE id = {movieId} FOR UPDATE").FirstOrDefaultAsync(token)
            ?? throw new KeyNotFoundException("Фильм не найден.");
        var uploaded = new List<Document>();
        var committing = false;
        try
        {
            if (type != "still") await ClearPrimaryAsync(movieId, type, token);
            var document = await StageAsync(movie, file, type, uploaded, token);
            await db.SaveChangesAsync(token);
            committing = true;
            await transaction.CommitAsync(token);
            return Response(document);
        }
        catch { if (!committing) await CleanupAsync(uploaded); throw; }
    }

    public async Task CleanupAsync(IEnumerable<Document> documents)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        foreach (var document in documents)
        {
            try { await storage.DeleteAsync(document.BucketName, document.ObjectKey, timeout.Token); }
            catch { logger.LogWarning("Не удалось удалить незавершённую загрузку {Bucket}/{Key}", document.BucketName, document.ObjectKey); }
        }
    }

    public async Task<bool> DeleteAsync(long id, CancellationToken token)
    {
        var movieId = await db.Documents.AsNoTracking().Where(x => x.Id == id).Select(x => (long?)x.MovieId).FirstOrDefaultAsync(token);
        if (movieId == null) return false;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        await db.Movies.FromSqlInterpolated($"SELECT * FROM movies WHERE id = {movieId.Value} FOR UPDATE").FirstOrDefaultAsync(token);
        var document = await db.Documents.FirstOrDefaultAsync(x => x.Id == id, token);
        if (document == null) return false;
        // S3 DELETE is repeatable. Keep metadata if the storage operation fails.
        await storage.DeleteAsync(document.BucketName, document.ObjectKey, token);
        db.Documents.Remove(document);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return true;
    }
}
