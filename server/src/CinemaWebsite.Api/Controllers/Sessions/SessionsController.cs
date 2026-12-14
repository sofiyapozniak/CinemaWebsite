using CinemaWebsite.BLL.Models.Sessions;
using CinemaWebsite.BLL.Services.Sessions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaWebsite.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SessionsController : ControllerBase
{
    private readonly ISessionsService _sessionsService;

    public SessionsController(ISessionsService sessionsService)
    {
        _sessionsService = sessionsService;
    }

    // Будущие активные сеансы — доступны всем посетителям.
    // Необязательный параметр movieId ограничивает выдачу одним фильмом.
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetAll(
        [FromQuery] long? movieId,
        CancellationToken cancellationToken)
    {
        var sessions = await _sessionsService.GetAllAsync(
            includeCancelled: false,
            includePast: false,
            movieId: movieId,
            cancellationToken);

        return Ok(sessions);
    }

    // Все сеансы, включая прошедшие и отменённые — только администратор
    [HttpGet("admin")]
    [Authorize(Roles = "admin")]
    public async Task<IActionResult> GetAllForAdmin(
        CancellationToken cancellationToken)
    {
        var sessions = await _sessionsService.GetAllAsync(
            includeCancelled: true,
            includePast: true,
            cancellationToken: cancellationToken);

        return Ok(sessions);
    }

    // Информация об одном активном сеансе
    [HttpGet("{id:long}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetById(
        long id,
        CancellationToken cancellationToken)
    {
        var session = await _sessionsService.GetByIdAsync(
            id, cancellationToken);

        if (session == null || session.Status != "active")
            return NotFound();

        return Ok(session);
    }

    // Создание сеанса — только администратор
    [HttpPost]
    [Authorize(Roles = "admin")]
    public async Task<IActionResult> Create(
        [FromBody] SessionCreateRequest request,
        CancellationToken cancellationToken)
    {
        var session = await _sessionsService.CreateAsync(
            request, cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = session.Id },
            session);
    }

    // Изменение сеанса — только администратор
    [HttpPut("{id:long}")]
    [Authorize(Roles = "admin")]
    public async Task<IActionResult> Update(
        long id,
        [FromBody] SessionUpdateRequest request,
        CancellationToken cancellationToken)
    {
        var session = await _sessionsService.UpdateAsync(
            id, request, cancellationToken);

        if (session == null)
            return NotFound();

        return Ok(session);
    }

    // Отмена сеанса — только администратор
    [HttpPut("{id:long}/cancel")]
    [Authorize(Roles = "admin")]
    public async Task<IActionResult> Cancel(
        long id,
        CancellationToken cancellationToken)
    {
        var cancelled = await _sessionsService.CancelAsync(
            id, cancellationToken);

        if (!cancelled)
            return NotFound();

        return NoContent();
    }
}