using CinemaWebsite.BLL.Models.Sessions;

namespace CinemaWebsite.BLL.Services.Sessions;

public interface ISessionsService
{
    Task<IReadOnlyList<SessionResponse>> GetAllAsync(
        bool includeCancelled = false,
        bool includePast = false,
        long? movieId = null,
        CancellationToken cancellationToken = default);

    Task<SessionResponse?> GetByIdAsync(
        long id,
        CancellationToken cancellationToken = default);

    Task<SessionResponse> CreateAsync(
        SessionCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<SessionResponse?> UpdateAsync(
        long id,
        SessionUpdateRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> CancelAsync(
        long id,
        CancellationToken cancellationToken = default);
}
