using Microsoft.AspNetCore.Http;

namespace CinemaWebsite.BLL.Services.Users;

/// <summary>
/// Проверка загружаемой фотографии по содержимому, а не по имени или
/// заявленному типу: исполняемый файл, переименованный в .jpg, не пройдёт.
/// Допускаются только JPEG, PNG и WebP.
/// </summary>
public static class AvatarFileValidator
{
    public const long MaxBytes = 2 * 1024 * 1024;

    // Лимит запроса: файл плюс служебные поля multipart-формы.
    public const int MaxRequestBytes = (int)MaxBytes + 64 * 1024;

    public const string NotSelectedMessage = "Выберите файл с фотографией.";

    public const string TooLargeMessage =
        "Файл слишком большой. Максимальный размер фотографии — 2 МБ.";

    public const string WrongFormatMessage =
        "Недопустимый формат файла. Подходят только фотографии JPEG, PNG и WebP.";

    private static readonly byte[] JpegSignature = { 0xFF, 0xD8, 0xFF };
    private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    public static string? GetError(IFormFile? file, out string extension)
    {
        extension = string.Empty;

        if (file is null || file.Length == 0)
        {
            return NotSelectedMessage;
        }

        if (file.Length > MaxBytes)
        {
            return TooLargeMessage;
        }

        var header = new byte[12];
        int bytesRead;

        using (var stream = file.OpenReadStream())
        {
            bytesRead = stream.ReadAtLeast(
                header, header.Length, throwOnEndOfStream: false);
        }

        if (Matches(header, bytesRead, JpegSignature))
        {
            extension = ".jpg";
            return null;
        }

        if (Matches(header, bytesRead, PngSignature))
        {
            extension = ".png";
            return null;
        }

        // WebP: "RIFF" в начале и "WEBP" с восьмого байта.
        if (bytesRead >= 12 &&
            header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
            header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50)
        {
            extension = ".webp";
            return null;
        }

        return WrongFormatMessage;
    }

    private static bool Matches(byte[] header, int bytesRead, byte[] signature)
    {
        if (bytesRead < signature.Length)
        {
            return false;
        }

        for (var index = 0; index < signature.Length; index++)
        {
            if (header[index] != signature[index])
            {
                return false;
            }
        }

        return true;
    }
}
