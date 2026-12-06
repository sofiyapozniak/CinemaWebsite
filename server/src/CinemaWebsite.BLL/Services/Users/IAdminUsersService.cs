using CinemaWebsite.BLL.Models.Users;

namespace CinemaWebsite.BLL.Services.Users;

public interface IAdminUsersService
{
    Task<IReadOnlyList<AdminUserResponse>> GetUsersAsync(
        CancellationToken cancellationToken = default);

    Task<AdminUserResponse?> SetBlockedAsync(
        long userId,
        bool isBlocked,
        CancellationToken cancellationToken = default);
}
