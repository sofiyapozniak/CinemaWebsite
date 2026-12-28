
using System.Security.Claims;
using CinemaWebsite.BLL.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaWebsite.Api.Controllers.AdminUsers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "admin")]
public class AdminUsersController : ControllerBase
{
    private readonly IAdminUsersService _adminUsersService;

    public AdminUsersController(
        IAdminUsersService adminUsersService)
    {
        _adminUsersService = adminUsersService;
    }

    [HttpGet("search")]
    public async Task<IActionResult> Search(CancellationToken token, string? search = null, int page = 1) =>
        Ok(await _adminUsersService.SearchAsync(search, page, token));

    [HttpGet]
    public async Task<IActionResult> GetUsers(
        CancellationToken cancellationToken)
    {
        var users = await _adminUsersService.GetUsersAsync(
            cancellationToken);

        return Ok(users);
    }

    [HttpPut("{id:long}/block")]
    public async Task<IActionResult> BlockUser(
        long id,
        CancellationToken cancellationToken)
    {
        var currentUserId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (!long.TryParse(currentUserId, out var adminId))
        {
            return Unauthorized();
        }

        if (id == adminId)
        {
            return BadRequest(new
            {
                message = "Нельзя заблокировать собственный аккаунт."
            });
        }

        var user = await _adminUsersService.SetBlockedAsync(
            id, true, cancellationToken);

        if (user == null)
        {
            return NotFound(new
            {
                message = "Пользователь не найден."
            });
        }

        return Ok(new
        {
            message = "Пользователь заблокирован.",
            user
        });
    }

    [HttpPut("{id:long}/unblock")]
    public async Task<IActionResult> UnblockUser(
        long id,
        CancellationToken cancellationToken)
    {
        var user = await _adminUsersService.SetBlockedAsync(
            id, false, cancellationToken);

        if (user == null)
        {
            return NotFound(new
            {
                message = "Пользователь не найден."
            });
        }

        return Ok(new
        {
            message = "Блокировка пользователя снята.",
            user
        });
    }
}
