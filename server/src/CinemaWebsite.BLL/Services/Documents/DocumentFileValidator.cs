using Microsoft.AspNetCore.Http;

namespace CinemaWebsite.BLL.Services.Documents;

public static class DocumentFileValidator
{
    public const long ImageLimit = 10 * 1024 * 1024;
    public const long VideoLimit = 500 * 1024 * 1024;

    public static string Bucket(string type) => type switch
    {
        "poster" => "movie-posters", "still" => "movie-stills", "trailer" => "movie-trailers",
        _ => throw new ArgumentException("Неизвестный тип документа.")
    };

    public static async Task ValidateAsync(IFormFile file, string type, CancellationToken token)
    {
        _ = Bucket(type);
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var mime = extension switch
        {
            ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", ".webp" => "image/webp",
            ".mp4" => "video/mp4", ".webm" => "video/webm", _ => ""
        };
        if (mime == "" || file.ContentType != mime || (type == "trailer") != mime.StartsWith("video/"))
            throw new ArgumentException("Тип содержимого и расширение файла не соответствуют назначению.");
        if (file.Length <= 0 || file.Length > (type == "trailer" ? VideoLimit : ImageLimit))
            throw new ArgumentException("Недопустимый размер файла.");
        var header = new byte[12];
        await using var stream = file.OpenReadStream();
        var count = await stream.ReadAtLeastAsync(header, 12, false, token);
        var valid = count == 12 && (extension switch
        {
            ".jpg" or ".jpeg" => header[0] == 255 && header[1] == 216 && header[2] == 255,
            ".png" => header.AsSpan(0, 8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}),
            ".webp" => header.AsSpan(0,4).SequenceEqual("RIFF"u8) && header.AsSpan(8,4).SequenceEqual("WEBP"u8),
            ".mp4" => header.AsSpan(4,4).SequenceEqual("ftyp"u8),
            ".webm" => header.AsSpan(0,4).SequenceEqual(new byte[] {26,69,223,163}),
            _ => false
        });
        if (!valid) throw new ArgumentException("Сигнатура файла не соответствует формату.");
    }
}
