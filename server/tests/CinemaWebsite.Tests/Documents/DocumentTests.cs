using CinemaWebsite.Api.Controllers.Documents;
using CinemaWebsite.BLL.Services.Documents;
using CinemaWebsite.DAL;
using CinemaWebsite.Data.Entities;
using CinemaWebsite.Tests.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace CinemaWebsite.Tests.Documents;

public class DocumentTests
{
    [Theory]
    [InlineData("poster", "movie-posters")]
    [InlineData("still", "movie-stills")]
    [InlineData("trailer", "movie-trailers")]
    public void BucketIsChosenByServer(string type, string expected) => Assert.Equal(expected, DocumentFileValidator.Bucket(type));

    [Fact]
    public void UnknownTypeIsRejected() => Assert.Throws<ArgumentException>(() => DocumentFileValidator.Bucket("../other"));

    [Fact]
    public async Task ValidPngAccepted()
    {
        var file = TestFormFile.Create("frame.png", "image/png", new byte[] {137,80,78,71,13,10,26,10,0,0,0,0});
        await DocumentFileValidator.ValidateAsync(file, "still", default);
    }

    [Theory]
    [InlineData("image/jpeg", "still")]
    [InlineData("image/png", "trailer")]
    [InlineData("text/html", "poster")]
    public async Task MismatchedTypesRejected(string mime, string type)
    {
        var file = TestFormFile.Create("frame.png", mime, new byte[12]);
        await Assert.ThrowsAsync<ArgumentException>(() => DocumentFileValidator.ValidateAsync(file, type, default));
    }

    [Fact]
    public async Task ForgedSignatureRejected()
    {
        var file = TestFormFile.Create("frame.png", "image/png", new byte[12]);
        await Assert.ThrowsAsync<ArgumentException>(() => DocumentFileValidator.ValidateAsync(file, "poster", default));
    }

    [Fact]
    public void LegacyUrlsRemainUntilPrimaryDocumentExists()
    {
        var movie = new Movie { PosterUrl = "/posters/old.jpg", TrailerUrl = "https://example.test/old.mp4" };
        Assert.Equal(movie.PosterUrl, movie.MediaPosterUrl);
        Assert.Equal(movie.TrailerUrl, movie.MediaTrailerUrl);
        movie.Documents.Add(new Document { Id = 42, DocumentType = "poster", IsPrimary = true });
        Assert.Equal("/api/documents/42/content", movie.MediaPosterUrl);
        Assert.Equal("/posters/old.jpg", movie.PosterUrl);
    }

    [Theory]
    [InlineData(nameof(DocumentsController.Upload))]
    [InlineData(nameof(DocumentsController.Delete))]
    public void MutationsRequireAdmin(string method)
    {
        var attribute = Assert.Single(typeof(DocumentsController).GetMethod(method)!.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
        Assert.Equal("admin", attribute.Roles);
    }

    [Fact]
    public void ModelHasRestrictedForeignKeyAndUniquePrimaryIndex()
    {
        // Build metadata only. No connection is opened.
        using var db = new CinemaWebsiteDatabaseContext(new DbContextOptionsBuilder<CinemaWebsiteDatabaseContext>()
            .UseNpgsql("Host=unused;Database=unused").Options);
        var entity = db.Model.FindEntityType(typeof(Document))!;
        Assert.Equal(DeleteBehavior.Restrict, Assert.Single(entity.GetForeignKeys()).DeleteBehavior);
        Assert.Contains(entity.GetIndexes(), index => index.IsUnique && index.GetFilter() == "is_primary");
        Assert.Contains("documents", db.Database.GenerateCreateScript());
        Assert.Contains("documents", db.Movies.ToQueryString());
    }

    [Fact]
    public void InitialSqlContainsTheSameDocumentSchemaAsStartupUpdate()
    {
        var initial = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Seed", "01_schema.sql"));
        static string Normalize(string value) => string.Join(" ", value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains(Normalize(CinemaWebsite.DAL.Schema.DocumentSchema.Create), Normalize(initial));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10485761)]
    public async Task ImageSizeLimitIsEnforced(long length)
    {
        var file = new Microsoft.AspNetCore.Http.FormFile(new MemoryStream(), 0, length, "file", "image.png")
        { Headers = new Microsoft.AspNetCore.Http.HeaderDictionary(), ContentType = "image/png" };
        await Assert.ThrowsAsync<ArgumentException>(() => DocumentFileValidator.ValidateAsync(file, "still", default));
    }

    [Fact]
    public async Task DisabledStorageRejectsWritesWithoutNetwork()
    {
        using var storage = new CinemaWebsite.DAL.Storage.MinioObjectStorage(
            Microsoft.Extensions.Options.Options.Create(new CinemaWebsite.DAL.Storage.MinioOptions()));
        using var data = new MemoryStream();
        await Assert.ThrowsAsync<CinemaWebsite.DAL.Abstractions.StorageUnavailableException>(() =>
            storage.PutAsync("movie-posters", "test", data, "image/png", default));
    }
}
