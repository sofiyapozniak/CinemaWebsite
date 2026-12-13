using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace CinemaWebsite.Tests.Helpers;

/// <summary>
/// Загруженный файл для тестов сервисов (фотография профиля, постер фильма).
/// </summary>
public static class TestFormFile
{
    public static IFormFile Create(
        string fileName,
        string contentType,
        byte[] content)
    {
        return new FormFile(
            new MemoryStream(content),
            0,
            content.Length,
            "file",
            fileName)
        {
            Headers = new HeaderDictionary
            {
                ["Content-Type"] = new StringValues(contentType)
            }
        };
    }
}
