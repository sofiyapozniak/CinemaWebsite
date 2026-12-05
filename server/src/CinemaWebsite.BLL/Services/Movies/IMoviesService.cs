
using CinemaWebsite.BLL.Models.Movies;

namespace CinemaWebsite.BLL.Services.Movies;

public interface IMoviesService
{
    Task<IReadOnlyList<MovieResponse>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<MovieResponse> CreateAsync(
        MovieCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<MovieResponse?> UpdateAsync(
        long id,
        MovieUpdateRequest request,
        CancellationToken cancellationToken = default);
}
