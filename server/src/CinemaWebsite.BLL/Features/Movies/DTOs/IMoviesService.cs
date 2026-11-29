
using CinemaWebsite.BLL.Features.Movies.DTOs;

namespace CinemaWebsite.BLL.Features.Movies;

public interface IMoviesService
{
    Task<IReadOnlyList<MovieResponse>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<MovieResponse> CreateAsync(
        MovieUpsertRequest request,
        CancellationToken cancellationToken = default);

    Task<MovieResponse?> UpdateAsync(
        long id,
        MovieUpsertRequest request,
        CancellationToken cancellationToken = default);
}
