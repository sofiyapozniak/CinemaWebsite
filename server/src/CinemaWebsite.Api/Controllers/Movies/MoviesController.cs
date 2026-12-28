
using CinemaWebsite.BLL.Models.Movies;
using CinemaWebsite.BLL.Services.Movies;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaWebsite.Api.Controllers.Movies;

[ApiController]
[Route("api/[controller]")]
public class MoviesController : ControllerBase
{
    private readonly IMoviesService _moviesService;

    public MoviesController(IMoviesService moviesService)
    {
        _moviesService = moviesService;
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> GetAll(
        CancellationToken cancellationToken)
    {
        var movies = await _moviesService.GetAllAsync(cancellationToken);
        return Ok(movies);
    }

    [AllowAnonymous]
    [HttpGet("{id:long}")]
    public async Task<IActionResult> Get(long id, CancellationToken cancellationToken)
    {
        var movie = await _moviesService.GetByIdAsync(id, cancellationToken);
        return movie == null ? NotFound(new { message = "Фильм не найден." }) : Ok(movie);
    }

    [Authorize(Roles = "admin")]
    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken) =>
        (await _moviesService.DeleteAsync(id, cancellationToken)) switch
        {
            MovieDeletionResult.Deleted => NoContent(),
            MovieDeletionResult.NotFound => NotFound(new { message = "Фильм не найден." }),
            _ => Conflict(new { message = "У фильма есть связанные сеансы, отзывы, файлы или жанры. Фильм сохранён." })
        };

    [Authorize(Roles = "admin")]
    [HttpPost]
    [RequestSizeLimit(550_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 550_000_000)]
    public async Task<IActionResult> Create(
        [FromForm] MovieCreateRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var movie = await _moviesService.CreateAsync(
                request, cancellationToken);

            return Ok(movie);
        }
        catch (ValidationException exception)
        {
            return BadRequest(new
            {
                errors = exception.Errors.Select(error => new
                {
                    field = error.PropertyName,
                    message = error.ErrorMessage
                })
            });
        }
    }

    [Authorize(Roles = "admin")]
    [HttpPut("{id:long}")]
    [RequestSizeLimit(550_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 550_000_000)]
    public async Task<IActionResult> Update(
        long id,
        [FromForm] MovieUpdateRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var movie = await _moviesService.UpdateAsync(
                id, request, cancellationToken);

            if (movie == null)
            {
                return NotFound(new { message = "Фильм не найден." });
            }

            return Ok(movie);
        }
        catch (ValidationException exception)
        {
            return BadRequest(new
            {
                errors = exception.Errors.Select(error => new
                {
                    field = error.PropertyName,
                    message = error.ErrorMessage
                })
            });
        }
    }
}
