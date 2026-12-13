using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;

namespace CinemaWebsite.Tests.Helpers;

/// <summary>
/// Окружение приложения для тестов: wwwroot — временная папка, поэтому
/// тестовые файлы (аватары, постеры) не попадают в папку проекта.
/// </summary>
public sealed class TestWebHostEnvironment : IWebHostEnvironment
{
    public string EnvironmentName { get; set; } = "Testing";

    public string ApplicationName { get; set; } = "CinemaWebsite.Tests";

    public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

    public string WebRootPath { get; set; } = AppContext.BaseDirectory;

    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();

    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
