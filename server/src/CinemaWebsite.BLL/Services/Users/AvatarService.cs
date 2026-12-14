using CinemaWebsite.DAL.Abstractions;
using CinemaWebsite.Data.Entities;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace CinemaWebsite.BLL.Services.Users;

/// <summary>
/// Фотографии профиля. Пользователь работает только со своей фотографией:
/// идентификатор пользователя всегда приходит из токена.
/// Файлы хранятся в wwwroot/avatars — эта папка подключена в Docker
/// как постоянное хранилище, поэтому фотографии переживают перезапуск.
/// </summary>
public class AvatarService : IAvatarService
{
    public const string FolderName = "avatars";
    public const string UrlPrefix = "/" + FolderName + "/";

    private readonly IBaseRepository<User> _userRepository;
    private readonly IWebHostEnvironment _environment;

    public AvatarService(
        IBaseRepository<User> userRepository,
        IWebHostEnvironment environment)
    {
        _userRepository = userRepository;
        _environment = environment;
    }

    public async Task<string> UploadAsync(
        long userId,
        IFormFile? file,
        CancellationToken cancellationToken = default)
    {
        var error = AvatarFileValidator.GetError(file, out var extension);

        if (error != null)
        {
            throw new ValidationException(
                new[] { new ValidationFailure("file", error) });
        }

        var user = await _userRepository.FirstOrDefaultAsync(
            x => x.Id == userId,
            cancellationToken);

        if (user == null)
        {
            throw new KeyNotFoundException("Пользователь не найден.");
        }

        var directory = GetAvatarsDirectory();

        Directory.CreateDirectory(directory);

        // Имя задаёт сервер: имя файла от пользователя не используется,
        // поэтому в него нельзя вложить путь или исполняемое расширение.
        var fileName = $"{userId}-{Guid.NewGuid():N}{extension}";
        var filePath = Path.Combine(directory, fileName);

        try
        {
            await using var stream = new FileStream(
                filePath, FileMode.CreateNew, FileAccess.Write, FileShare.None);

            await file!.CopyToAsync(stream, cancellationToken);
        }
        catch
        {
            TryDeleteLocalFile(UrlPrefix + fileName);

            throw;
        }

        // Сохраняется только изменённое поле: параллельная покупка билета
        // или пополнение баланса не будут перезаписаны.
        var previousUrl = user.AvatarUrl;

        user.AvatarUrl = UrlPrefix + fileName;

        await _userRepository.SaveChangesAsync(cancellationToken);

        TryDeleteLocalFile(previousUrl);

        return user.AvatarUrl;
    }

    public async Task<bool> DeleteAsync(
        long userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.FirstOrDefaultAsync(
            x => x.Id == userId,
            cancellationToken);

        if (user == null)
        {
            throw new KeyNotFoundException("Пользователь не найден.");
        }

        if (user.AvatarUrl == null)
        {
            return false;
        }

        var previousUrl = user.AvatarUrl;

        user.AvatarUrl = null;

        await _userRepository.SaveChangesAsync(cancellationToken);

        TryDeleteLocalFile(previousUrl);

        return true;
    }

    private string GetAvatarsDirectory()
    {
        var webRoot = _environment.WebRootPath;

        if (string.IsNullOrWhiteSpace(webRoot))
        {
            webRoot = Path.Combine(_environment.ContentRootPath, "wwwroot");
        }

        return Path.Combine(webRoot, FolderName);
    }

    // Удаляет только файл из папки аватаров; чужой путь игнорируется.
    private void TryDeleteLocalFile(string? url)
    {
        try
        {
            if (url == null || !url.StartsWith(UrlPrefix, StringComparison.Ordinal))
            {
                return;
            }

            var fileName = url[UrlPrefix.Length..];

            if (fileName.Contains('/') || fileName.Contains('\\') || fileName.Contains(".."))
            {
                return;
            }

            var filePath = Path.Combine(GetAvatarsDirectory(), fileName);

            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
        catch (IOException)
        {
            // Не удалось убрать старый файл — на работу приложения не влияет.
        }
        catch (UnauthorizedAccessException)
        {
            // То же самое: файл может быть занят другим процессом.
        }
    }
}
