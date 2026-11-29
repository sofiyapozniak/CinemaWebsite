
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
            .Select(MapToResponse)
            .ToList();
    }

    public async Task<MovieResponse> CreateAsync(
        MovieUpsertRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateRentalDates(request);

        var movie = new Movie();

        UpdateMovie(movie, request);

        await _movieRepository.AddAsync(movie, cancellationToken);
        await _movieRepository.SaveChangesAsync(cancellationToken);

        return MapToResponse(movie);
    }

    public async Task<MovieResponse?> UpdateAsync(
        long id,
        MovieUpsertRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateRentalDates(request);

        var movie = await _movieRepository.FirstOrDefaultAsync(
            movie => movie.Id == id,
            cancellationToken);

        if (movie is null)
        {
            return null;
        }

        UpdateMovie(movie, request);

        await _movieRepository.SaveChangesAsync(cancellationToken);

        return MapToResponse(movie);
    }

    private static void UpdateMovie(
        Movie movie,
        MovieUpsertRequest request)
    {
        movie.Title = request.Title.Trim();
        movie.OriginalTitle = request.OriginalTitle?.Trim();
        movie.Description = request.Description;
        movie.DurationMin = request.DurationMin;
        movie.ReleaseYear = request.ReleaseYear;
        movie.Country = request.Country?.Trim();
        movie.Director = request.Director?.Trim();
        movie.AgeRating = request.AgeRating.Trim();
        movie.Actors = request.Actors;
        movie.PosterUrl = request.PosterUrl?.Trim();
        movie.TrailerUrl = request.TrailerUrl?.Trim();
        movie.RentalStart = request.RentalStart;
        movie.RentalEnd = request.RentalEnd;
    }

    private static MovieResponse MapToResponse(Movie movie)
    {
        return new MovieResponse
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
            TrailerUrl = movie.TrailerUrl,
            RentalStart = movie.RentalStart,
            RentalEnd = movie.RentalEnd
        };
    }

    private static void ValidateRentalDates(
        MovieUpsertRequest request)
    {
        if (request.RentalStart.HasValue &&
            request.RentalEnd.HasValue &&
            request.RentalEnd < request.RentalStart)
        {
            throw new ArgumentException(
                "Дата окончания проката не может быть раньше даты начала.");
        }
    }
}
