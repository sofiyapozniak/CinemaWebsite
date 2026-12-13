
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
    private readonly IAvatarService _avatarService;

    public ProfileController(
        IProfileService profileService,
        IAvatarService avatarService)
    {
        _profileService = profileService;
        _avatarService = avatarService;
    }

    // Фотография профиля: пользователь меняет только свою,
    // идентификатор пользователя берётся из токена.
    [HttpPost("avatar")]
    [RequestSizeLimit(AvatarFileValidator.MaxRequestBytes)]
    public async Task<IActionResult> UploadAvatar(
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var avatarUrl = await _avatarService.UploadAsync(
            userId, file, cancellationToken);

        return Ok(new { message = "Фотография профиля обновлена.", avatarUrl });
    }

    [HttpDelete("avatar")]
    public async Task<IActionResult> DeleteAvatar(
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var removed = await _avatarService.DeleteAsync(userId, cancellationToken);

        return Ok(new
        {
            message = removed
                ? "Фотография профиля удалена."
                : "Фотографии профиля не было.",
            avatarUrl = (string?)null
        });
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
