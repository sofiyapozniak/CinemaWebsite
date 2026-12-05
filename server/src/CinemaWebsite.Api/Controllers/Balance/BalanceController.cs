
using System.Security.Claims;
using CinemaWebsite.BLL.Models.Users;
using CinemaWebsite.BLL.Services.Users;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaWebsite.Api.Controllers.Balance;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class BalanceController : ControllerBase
{
    private readonly IProfileService _profileService;

    public BalanceController(IProfileService profileService)
    {
        _profileService = profileService;
    }

    [HttpPost("top-up")]
    public async Task<IActionResult> TopUpBalance(
        [FromBody] BalanceTopUpRequest request)
    {
        if (!long.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out var userId))
        {
            return Unauthorized();
        }

        try
        {
            var profile = await _profileService.TopUpBalanceAsync(
                userId, request);

            if (profile == null)
                return NotFound(new { message = "Пользователь не найден." });

            return Ok(new
            {
                message = "Баланс успешно пополнен.",
                balance = profile
            });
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
