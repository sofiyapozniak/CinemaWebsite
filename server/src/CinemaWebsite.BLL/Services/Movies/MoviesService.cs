using CinemaWebsite.DAL;
using CinemaWebsite.Data.Entities;
using CinemaWebsite.BLL.Services.Documents;
using Microsoft.EntityFrameworkCore;
﻿
using AutoMapper;
using CinemaWebsite.BLL.Models.Movies;
using CinemaWebsite.BLL.Models.Validators;

using CinemaWebsite.DAL.Abstractions;
using FluentValidation;
using Microsoft.AspNetCore.Hosting;

namespace CinemaWebsite.BLL.Services.Movies;

public class MoviesService : IMoviesService
{
    private readonly IBaseRepository<Movie> _movieRepository;
    private readonly IMapper _mapper;
    private readonly CinemaWebsiteDatabaseContext _db;
    private readonly DocumentsService _documents;
    private readonly IValidator<MovieCreateRequest> _createValidator;
    private readonly IValidator<MovieUpdateRequest> _updateValidator;

    public MoviesService(
        IBaseRepository<Movie> movieRepository,
        IMapper mapper,
        CinemaWebsiteDatabaseContext db,
        DocumentsService documents,
        IValidator<MovieCreateRequest> createValidator,
        IValidator<MovieUpdateRequest> updateValidator)
    {
        _movieRepository = movieRepository;
        _mapper = mapper;
        _db = db;
        _documents = documents;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<MovieResponse?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        var movie = await _db.Movies.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (movie == null) return null;
        var response = _mapper.Map<MovieResponse>(movie);
        response.Genres = await _db.MovieGenres.AsNoTracking().Where(x => x.MovieId == id)
            .OrderBy(x => x.Genre.Name).Select(x => x.Genre.Name).ToListAsync(cancellationToken);
        return response;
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

        movie.PosterUrl = string.Empty;
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var uploaded = new List<Document>();
        var committing = false;
        try
        {
            await _documents.StageAsync(movie, request.Poster!, "poster", uploaded, cancellationToken);
            if (request.Trailer != null) await _documents.StageAsync(movie, request.Trailer, "trailer", uploaded, cancellationToken);
            await _movieRepository.AddAsync(movie, cancellationToken);
            await _movieRepository.SaveChangesAsync(cancellationToken);
            committing = true;
            await transaction.CommitAsync(cancellationToken);
        }
        catch { if (!committing) await _documents.CleanupAsync(uploaded); throw; }

        return _mapper.Map<MovieResponse>(movie);
    }

    public async Task<MovieResponse?> UpdateAsync(
        long id,
        MovieUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        await _updateValidator.ValidateAndThrowAsync(
            request, cancellationToken);

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var movie = await _db.Movies.FromSqlInterpolated($"SELECT * FROM movies WHERE id = {id} FOR UPDATE")
            .FirstOrDefaultAsync(cancellationToken);

        if (movie == null)
        {
            return null;
        }

        _mapper.Map(request, movie);

        var uploaded = new List<Document>();
        var committing = false;
        try
        {
            if (request.Poster != null)
            {
                await _documents.ClearPrimaryAsync(id, "poster", cancellationToken);
                await _documents.StageAsync(movie, request.Poster, "poster", uploaded, cancellationToken);
            }
            if (request.Trailer != null)
            {
                await _documents.ClearPrimaryAsync(id, "trailer", cancellationToken);
                await _documents.StageAsync(movie, request.Trailer, "trailer", uploaded, cancellationToken);
            }
            await _movieRepository.SaveChangesAsync(cancellationToken);
            committing = true;
            await transaction.CommitAsync(cancellationToken);
        }
        catch { if (!committing) await _documents.CleanupAsync(uploaded); throw; }

        return _mapper.Map<MovieResponse>(movie);
    }

}
