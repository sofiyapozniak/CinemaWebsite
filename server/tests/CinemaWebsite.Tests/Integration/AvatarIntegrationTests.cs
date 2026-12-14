using CinemaWebsite.BLL.Services.Users;
using CinemaWebsite.Tests.Helpers;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CinemaWebsite.Tests.Integration;

/// <summary>
/// Фотографии профиля на настоящей базе: файлы сохраняются в wwwroot тестового
/// окружения (временная папка), а адрес — в таблицу users.
/// </summary>
public sealed class AvatarIntegrationTests : PostgresTestBase
{
    // Заголовок JPEG и немного данных.
    private static readonly byte[] JpegContent =
        { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x37, 0x37, 0x37 };

    // Заголовок исполняемого файла Windows.
    private static readonly byte[] ExecutableContent =
        { 0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00, 0x37, 0x37, 0x37 };

    public AvatarIntegrationTests(PostgresFixture fixture)
        : base(fixture)
    {
    }

    private string AvatarsDirectory =>
        Path.Combine(Fixture.TestEnvironment.WebRootPath, AvatarService.FolderName);

    private string GetStoredPath(string url)
    {
        return Path.Combine(
            Fixture.TestEnvironment.WebRootPath,
            url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
    }

    private string[] GetUserFiles(long userId)
    {
        return Directory.Exists(AvatarsDirectory)
            ? Directory.GetFiles(AvatarsDirectory, $"{userId}-*")
            : Array.Empty<string>();
    }

    private async Task<string?> GetStoredAvatarUrlAsync(long userId)
    {
        await using var context = CreateContext();

        return await context.Users
            .AsNoTracking()
            .Where(x => x.Id == userId)
            .Select(x => x.AvatarUrl)
            .SingleAsync();
    }

    // 1. Загрузка: файл сохранён, адрес в базе и в профиле.
    [PostgresFact]
    public async Task UploadAsync_ShouldSavePhoto_AndReturnUrl()
    {
        var user = await CreateUserAsync();

        Assert.Null((await Profile.GetProfileAsync(user.Id))!.AvatarUrl);

        var url = await Avatars.UploadAsync(
            user.Id,
            TestFormFile.Create("photo.png", "image/png", TicketSamples.TinyPng()));

        Assert.StartsWith("/avatars/", url);
        Assert.EndsWith(".png", url);

        // Имя файла задаёт сервер: начинается с идентификатора пользователя.
        Assert.StartsWith($"/avatars/{user.Id}-", url);

        var path = GetStoredPath(url);

        Assert.True(File.Exists(path), "Файл фотографии не сохранён на диске.");
        Assert.Equal(TicketSamples.TinyPng(), await File.ReadAllBytesAsync(path));
        Assert.Equal(url, await GetStoredAvatarUrlAsync(user.Id));
        Assert.Equal(url, (await Profile.GetProfileAsync(user.Id))!.AvatarUrl);
    }

    // 2. Формат определяется по содержимому, а не по имени файла.
    [PostgresFact]
    public async Task UploadAsync_ShouldDetectFormat_ByFileContent()
    {
        var user = await CreateUserAsync();

        // Файл назван PNG, а внутри — JPEG.
        var url = await Avatars.UploadAsync(
            user.Id,
            TestFormFile.Create("photo.png", "image/png", JpegContent));

        Assert.EndsWith(".jpg", url);
    }

    // 3. Повторная загрузка заменяет фотографию.
    [PostgresFact]
    public async Task UploadAsync_ShouldReplacePreviousPhoto()
    {
        var user = await CreateUserAsync();

        var firstUrl = await Avatars.UploadAsync(
            user.Id,
            TestFormFile.Create("first.png", "image/png", TicketSamples.TinyPng()));

        var secondUrl = await Avatars.UploadAsync(
            user.Id,
            TestFormFile.Create("second.jpg", "image/jpeg", JpegContent));

        Assert.NotEqual(firstUrl, secondUrl);
        Assert.False(File.Exists(GetStoredPath(firstUrl)), "Старая фотография не удалена.");
        Assert.True(File.Exists(GetStoredPath(secondUrl)));
        Assert.Equal(secondUrl, await GetStoredAvatarUrlAsync(user.Id));
        Assert.Single(GetUserFiles(user.Id));
    }

    // 4. Удаление фотографии.
    [PostgresFact]
    public async Task DeleteAsync_ShouldRemovePhoto()
    {
        var user = await CreateUserAsync();

        Assert.False(await Avatars.DeleteAsync(user.Id));

        var url = await Avatars.UploadAsync(
            user.Id,
            TestFormFile.Create("photo.png", "image/png", TicketSamples.TinyPng()));

        Assert.True(await Avatars.DeleteAsync(user.Id));

        Assert.False(File.Exists(GetStoredPath(url)));
        Assert.Null(await GetStoredAvatarUrlAsync(user.Id));
        Assert.Null((await Profile.GetProfileAsync(user.Id))!.AvatarUrl);
        Assert.Empty(GetUserFiles(user.Id));

        // Повторное удаление: фотографии уже нет.
        Assert.False(await Avatars.DeleteAsync(user.Id));
    }

    // 5. Исполняемый файл с именем фотографии не проходит проверку.
    [PostgresFact]
    public async Task UploadAsync_ShouldRejectExecutable_AndKeepCurrentPhoto()
    {
        var user = await CreateUserAsync();

        var currentUrl = await Avatars.UploadAsync(
            user.Id,
            TestFormFile.Create("photo.png", "image/png", TicketSamples.TinyPng()));

        var exception = await Assert.ThrowsAsync<ValidationException>(
            () => Avatars.UploadAsync(
                user.Id,
                TestFormFile.Create("photo.jpg", "image/jpeg", ExecutableContent)));

        var error = Assert.Single(exception.Errors);

        Assert.Equal("file", error.PropertyName);
        Assert.Equal(AvatarFileValidator.WrongFormatMessage, error.ErrorMessage);

        // Текущая фотография не изменилась, новый файл не появился.
        Assert.Equal(currentUrl, await GetStoredAvatarUrlAsync(user.Id));
        Assert.Single(GetUserFiles(user.Id));
    }

    // 6. Пустой файл и файл больше лимита отклоняются.
    [PostgresFact]
    public async Task UploadAsync_ShouldRejectEmptyAndOversizedFiles()
    {
        var user = await CreateUserAsync();

        var emptyException = await Assert.ThrowsAsync<ValidationException>(
            () => Avatars.UploadAsync(
                user.Id,
                TestFormFile.Create("photo.png", "image/png", Array.Empty<byte>())));

        Assert.Equal(
            AvatarFileValidator.NotSelectedMessage,
            Assert.Single(emptyException.Errors).ErrorMessage);

        var oversized = new byte[AvatarFileValidator.MaxBytes + 1];

        JpegContent.CopyTo(oversized, 0);

        var oversizedException = await Assert.ThrowsAsync<ValidationException>(
            () => Avatars.UploadAsync(
                user.Id,
                TestFormFile.Create("photo.jpg", "image/jpeg", oversized)));

        Assert.Equal(
            AvatarFileValidator.TooLargeMessage,
            Assert.Single(oversizedException.Errors).ErrorMessage);

        Assert.Null(await GetStoredAvatarUrlAsync(user.Id));
        Assert.Empty(GetUserFiles(user.Id));
    }

    // 7. Загрузка меняет только профиль самого пользователя.
    [PostgresFact]
    public async Task UploadAsync_ShouldAffectOnlyOwnProfile()
    {
        var first = await CreateUserAsync();
        var second = await CreateUserAsync();

        var firstUrl = await Avatars.UploadAsync(
            first.Id,
            TestFormFile.Create("photo.png", "image/png", TicketSamples.TinyPng()));

        Assert.Equal(firstUrl, await GetStoredAvatarUrlAsync(first.Id));

        // Файл второго пользователя в имени содержит его идентификатор.
        var secondUrl = await Avatars.UploadAsync(
            second.Id,
            TestFormFile.Create("photo.png", "image/png", TicketSamples.TinyPng()));

        Assert.StartsWith($"/avatars/{second.Id}-", secondUrl);
        Assert.Equal(firstUrl, await GetStoredAvatarUrlAsync(first.Id));
        Assert.Equal(secondUrl, await GetStoredAvatarUrlAsync(second.Id));

        // Удаление своей фотографии не трогает чужую.
        Assert.True(await Avatars.DeleteAsync(second.Id));

        Assert.True(File.Exists(GetStoredPath(firstUrl)));
        Assert.Equal(firstUrl, await GetStoredAvatarUrlAsync(first.Id));
    }

    // 8. Фотография переживает перезапуск: адрес хранится в базе,
    //    файл — на диске, новый экземпляр сервиса находит его.
    [PostgresFact]
    public async Task UploadAsync_ShouldKeepPhoto_ForNewServiceInstance()
    {
        var user = await CreateUserAsync();

        var url = await Avatars.UploadAsync(
            user.Id,
            TestFormFile.Create("photo.png", "image/png", TicketSamples.TinyPng()));

        using var restartedScope = Fixture.CreateScope();

        var profile = await restartedScope.ServiceProvider
            .GetRequiredService<IProfileService>()
            .GetProfileAsync(user.Id);

        Assert.Equal(url, profile!.AvatarUrl);
        Assert.True(File.Exists(GetStoredPath(url)));

        var avatars = restartedScope.ServiceProvider.GetRequiredService<IAvatarService>();

        Assert.True(await avatars.DeleteAsync(user.Id));
        Assert.False(File.Exists(GetStoredPath(url)));
    }

    // 9. Несуществующий пользователь.
    [PostgresFact]
    public async Task UploadAsync_ShouldThrow_WhenUserDoesNotExist()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => Avatars.UploadAsync(
                999999999,
                TestFormFile.Create("photo.png", "image/png", TicketSamples.TinyPng())));

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => Avatars.DeleteAsync(999999999));
    }

    // 10. Если файл на диске потерян, профиль всё равно открывается:
    //     интерфейс показывает заглушку вместо фотографии.
    [PostgresFact]
    public async Task GetProfileAsync_ShouldReturnProfile_WhenPhotoFileIsMissing()
    {
        var user = await CreateUserAsync();

        var url = await Avatars.UploadAsync(
            user.Id,
            TestFormFile.Create("photo.png", "image/png", TicketSamples.TinyPng()));

        File.Delete(GetStoredPath(url));

        var profile = await Profile.GetProfileAsync(user.Id);

        Assert.NotNull(profile);
        Assert.Equal(user.Id, profile.Id);
        Assert.NotNull(profile.AvatarUrl);

        // Повторная загрузка восстанавливает фотографию.
        var newUrl = await Avatars.UploadAsync(
            user.Id,
            TestFormFile.Create("photo.png", "image/png", TicketSamples.TinyPng()));

        Assert.NotEqual(url, newUrl);
        Assert.True(File.Exists(GetStoredPath(newUrl)));
    }
}
