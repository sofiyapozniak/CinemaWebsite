using CinemaWebsite.BLL.Models.Users;

namespace CinemaWebsite.BLL.Services.Users;

public interface IProfileService
{
    Task<ProfileResponse?> GetProfileAsync(
        long userId,
        CancellationToken cancellationToken = default);

    Task<ProfileResponse?> UpdateProfileAsync(
        long userId,
        ProfileUpdateRequest request,
        CancellationToken cancellationToken = default);

    Task<decimal?> TopUpBalanceAsync(
        long userId,
        BalanceTopUpRequest request,
        CancellationToken cancellationToken = default);
}