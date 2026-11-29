
using CinemaWebsite.BLL.Features.Movies;
using CinemaWebsite.BLL.Features.Movies.DTOs;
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
        var movies = await _moviesService.GetAllAsync(
            cancellationToken);

        return Ok(movies);
    }

    [Authorize(Roles = "admin")]
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] MovieUpsertRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var movie = await _moviesService.CreateAsync(
                request,
                cancellationToken);

            return Ok(movie);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
    }

    [Authorize(Roles = "admin")]
    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(
        long id,
        [FromBody] MovieUpsertRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var movie = await _moviesService.UpdateAsync(
                id,
                request,
                cancellationToken);

            if (movie is null)
            {
                return NotFound(new
                {
                    message = "Фильм не найден."
                });
            }

            return Ok(movie);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
    }
}
