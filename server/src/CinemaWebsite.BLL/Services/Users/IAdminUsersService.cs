using CinemaWebsite.BLL.Models.Users;

namespace CinemaWebsite.BLL.Services.Users;

public interface IAdminUsersService
{
    Task<AdminUsersPage> SearchAsync(string? search, int page, CancellationToken token = default);
    Task<IReadOnlyList<AdminUserResponse>> GetUsersAsync(
        CancellationToken cancellationToken = default);

    Task<AdminUserResponse?> SetBlockedAsync(
        long userId,
        bool isBlocked,
        CancellationToken cancellationToken = default);
}

public sealed record AdminUsersPage(IReadOnlyList<AdminUserResponse> Items, int Total, int Page, int PageSize);
