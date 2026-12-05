
using AutoMapper;
using CinemaWebsite.BLL.Models.Movies;
using CinemaWebsite.BLL.Models.Validators;
using CinemaWebsite.Data.Entities;
using CinemaWebsite.DAL.Abstractions;
using FluentValidation;
using Microsoft.AspNetCore.Hosting;

namespace CinemaWebsite.BLL.Services.Movies;

public class MoviesService : IMoviesService
{
    private readonly IBaseRepository<Movie> _movieRepository;
    private readonly IMapper _mapper;
    private readonly IWebHostEnvironment _environment;
    private readonly IValidator<MovieCreateRequest> _createValidator;
    private readonly IValidator<MovieUpdateRequest> _updateValidator;

    public MoviesService(
        IBaseRepository<Movie> movieRepository,
        IMapper mapper,
        IWebHostEnvironment environment,
        IValidator<MovieCreateRequest> createValidator,
        IValidator<MovieUpdateRequest> updateValidator)
    {
        _movieRepository = movieRepository;
        _mapper = mapper;
        _environment = environment;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<IReadOnlyList<MovieResponse>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var movies = await _movieRepository.GetAllAsync(cancellationToken);

        return movies
            .OrderByDescending(movie => movie.ReleaseYear)
            .ThenBy(movie => movie.Title)
            .Select(movie => _mapper.Map<MovieResponse>(movie))
            .ToList();
    }

    public async Task<MovieResponse> CreateAsync(
        MovieCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        await _createValidator.ValidateAndThrowAsync(
            request, cancellationToken);

        var movie = _mapper.Map<Movie>(request);

        movie.PosterUrl = await SaveFileAsync(
            request.Poster!, "posters", cancellationToken);

        if (request.Trailer != null)
        {
            movie.TrailerUrl = await SaveFileAsync(
                request.Trailer, "trailers", cancellationToken);
        }

        await _movieRepository.AddAsync(movie, cancellationToken);
        await _movieRepository.SaveChangesAsync(cancellationToken);

        return _mapper.Map<MovieResponse>(movie);
    }

    public async Task<MovieResponse?> UpdateAsync(
        long id,
        MovieUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        await _updateValidator.ValidateAndThrowAsync(
            request, cancellationToken);

        var movie = await _movieRepository.FirstOrDefaultAsync(
            movie => movie.Id == id,
            cancellationToken);

        if (movie == null)
        {
            return null;
        }

        _mapper.Map(request, movie);

        if (request.Poster != null)
        {
            movie.PosterUrl = await SaveFileAsync(
                request.Poster, "posters", cancellationToken);
        }

        if (request.Trailer != null)
        {
            movie.TrailerUrl = await SaveFileAsync(
                request.Trailer, "trailers", cancellationToken);
        }

        await _movieRepository.SaveChangesAsync(cancellationToken);

        return _mapper.Map<MovieResponse>(movie);
    }

    private async Task<string> SaveFileAsync(
        Microsoft.AspNetCore.Http.IFormFile file,
        string folder,
        CancellationToken cancellationToken)
    {
        var webRoot = _environment.WebRootPath;

        if (string.IsNullOrWhiteSpace(webRoot))
        {
            webRoot = Path.Combine(
                _environment.ContentRootPath, "wwwroot");
        }

        var directory = Path.Combine(webRoot, folder);
        Directory.CreateDirectory(directory);

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var fileName = $"{Guid.NewGuid()}{extension}";
        var filePath = Path.Combine(directory, fileName);

        await using var stream = new FileStream(
            filePath, FileMode.CreateNew, FileAccess.Write);

        await file.CopyToAsync(stream, cancellationToken);

        return $"/{folder}/{fileName}";
    }
}
