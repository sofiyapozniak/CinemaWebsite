using System.Security.Claims;
using CinemaWebsite.BLL.Services.Bookings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaWebsite.Api.Controllers.Transactions;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class TransactionsController : ControllerBase
{
    private readonly IBookingService _bookingService;

    public TransactionsController(IBookingService bookingService)
    {
        _bookingService = bookingService;
    }

    // История операций с балансом текущего пользователя
    [HttpGet]
    public async Task<IActionResult> GetTransactions(
        CancellationToken cancellationToken)
    {
        if (!long.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out var userId))
        {
            return Unauthorized();
        }

        var transactions = await _bookingService.GetTransactionsAsync(
            userId,
            cancellationToken);

        return Ok(transactions);
    }
}
