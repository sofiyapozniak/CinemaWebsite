using System.Security.Claims;
using CinemaWebsite.BLL.Models.Bookings;
using CinemaWebsite.BLL.Services.Bookings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaWebsite.Api.Controllers.Bookings;

[ApiController]
[Route("api/[controller]")]
public class BookingsController : ControllerBase
{
    private readonly IBookingService _bookingService;

    public BookingsController(IBookingService bookingService)
    {
        _bookingService = bookingService;
    }

    // Схема зала со свободными и занятыми местами — доступна всем
    [AllowAnonymous]
    [HttpGet("sessions/{sessionId:long}/seats")]
    public async Task<IActionResult> GetSessionSeats(
        long sessionId,
        CancellationToken cancellationToken)
    {
        var seats = await _bookingService.GetSessionSeatsAsync(
            sessionId,
            cancellationToken);

        return Ok(seats);
    }

    // Билеты текущего пользователя
    [Authorize]
    [HttpGet("my")]
    public async Task<IActionResult> GetMyTickets(
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var tickets = await _bookingService.GetMyTicketsAsync(
            userId,
            cancellationToken);

        return Ok(tickets);
    }

    // Покупка билетов — только для авторизованных пользователей
    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Purchase(
        [FromBody] BookingCreateRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var booking = await _bookingService.PurchaseAsync(
            userId,
            request,
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, booking);
    }

    private bool TryGetUserId(out long userId)
    {
        return long.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out userId);
    }
}
