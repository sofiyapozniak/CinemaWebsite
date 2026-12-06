
using System.Security.Claims;
using CinemaWebsite.BLL.Models.Users;
using CinemaWebsite.BLL.Services.Users;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaWebsite.Api.Controllers.Profile;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ProfileController : ControllerBase
{
    private readonly IProfileService _profileService;

    public ProfileController(IProfileService profileService)
    {
        _profileService = profileService;
    }

    [HttpGet]
    public async Task<IActionResult> GetProfile()
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var profile = await _profileService.GetProfileAsync(userId);

        if (profile == null)
            return NotFound(new { message = "Пользователь не найден." });

        return Ok(profile);
    }

    [HttpPut]
    public async Task<IActionResult> UpdateProfile(
        [FromBody] ProfileUpdateRequest request)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        try
        {
            var profile = await _profileService.UpdateProfileAsync(
                userId, request);

            if (profile == null)
                return NotFound(new { message = "Пользователь не найден." });

            return Ok(profile);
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

    private bool TryGetUserId(out long userId)
    {
        return long.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out userId);
    }
}
