
using CinemaWebsite.BLL.Features.Movies.DTOs;
using CinemaWebsite.DAL.Abstractions;
using CinemaWebsite.Data.Entities;

namespace CinemaWebsite.BLL.Features.Movies;

public class MoviesService : IMoviesService
{
    private readonly IBaseRepository<Movie> _movieRepository;

    public MoviesService(IBaseRepository<Movie> movieRepository)
    {
        _movieRepository = movieRepository;
    }

    public async Task<IReadOnlyList<MovieResponse>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var movies = await _movieRepository.GetAllAsync(
            cancellationToken);

        return movies
            .OrderByDescending(movie => movie.ReleaseYear)
            .ThenBy(movie => movie.Title)
            .Select(movie => new MovieResponse
            {
                Id = movie.Id,
                Title = movie.Title,
                OriginalTitle = movie.OriginalTitle,
                Description = movie.Description,
                DurationMin = movie.DurationMin,
                ReleaseYear = movie.ReleaseYear,
                Country = movie.Country,
                Director = movie.Director,
                AgeRating = movie.AgeRating,
                Actors = movie.Actors,
                PosterUrl = movie.PosterUrl,
                TrailerUrl = movie.TrailerUrl
            })
            .ToList();
    }
}
