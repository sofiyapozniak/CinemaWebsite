using System.Security.Claims;
using CinemaWebsite.BLL.Services.Reviews;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaWebsite.Api.Controllers.Reviews;

[ApiController]
[Route("api/movies/{movieId:long}/reviews")]
public class ReviewsController(ReviewsService reviews) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Get(long movieId, CancellationToken token, int page = 1) =>
        Ok(await reviews.GetAsync(movieId, long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null, page, token));

    [Authorize]
    [HttpPost]
    public Task<IActionResult> Create(long movieId, ReviewRequest request, CancellationToken token) => Write(movieId, request, false, token);

    [Authorize]
    [HttpPut("mine")]
    public Task<IActionResult> Edit(long movieId, ReviewRequest request, CancellationToken token) => Write(movieId, request, true, token);

    private async Task<IActionResult> Write(long movieId, ReviewRequest request, bool editing, CancellationToken token)
    {
        if (!long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) return Unauthorized();
        await reviews.WriteAsync(movieId, id, request, editing, token);
        return NoContent();
    }
}
