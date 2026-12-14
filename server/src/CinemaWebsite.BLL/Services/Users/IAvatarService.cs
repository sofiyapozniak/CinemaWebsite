using Microsoft.AspNetCore.Http;

namespace CinemaWebsite.BLL.Services.Users;

public interface IAvatarService
{
    // Сохраняет фотографию и возвращает её адрес, например /avatars/12-ab12....jpg
    Task<string> UploadAsync(
        long userId,
        IFormFile? file,
        CancellationToken cancellationToken = default);

    // Удаляет фотографию. Возвращает false, если фотографии не было.
    Task<bool> DeleteAsync(
        long userId,
        CancellationToken cancellationToken = default);
}
