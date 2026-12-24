using System.Security.Claims;
using CinemaWebsite.BLL.Models.Bookings;
using CinemaWebsite.BLL.Services.Bookings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaWebsite.Api.Controllers.Tickets;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class TicketsController : ControllerBase
{
    private const string ActiveTicketStatus = "active";

    private readonly IBookingService _bookingService;
    private readonly ITicketDocumentService _documentService;
    private readonly ITicketQrCodeService _qrCodeService;

    public TicketsController(
        IBookingService bookingService,
        ITicketDocumentService documentService,
        ITicketQrCodeService qrCodeService)
    {
        _bookingService = bookingService;
        _documentService = documentService;
        _qrCodeService = qrCodeService;
    }

    // Подробная информация о билете. Пользователь видит только свои билеты,
    // администратор — любые.
    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetTicket(
        long id,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var ticket = await _bookingService.GetTicketAsync(
            id,
            userId,
            User.IsInRole("admin"),
            cancellationToken);

        if (ticket == null)
            return NotFound(new { message = "Билет не найден." });

        return Ok(ticket);
    }

    // Возврат билета
    [HttpPost("{id:long}/refund")]
    public async Task<IActionResult> Refund(
        long id,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var ticket = await _bookingService.RefundAsync(
            userId,
            id,
            cancellationToken);

        return Ok(new
        {
            message = "Билет возвращён, деньги зачислены на баланс.",
            ticket
        });
    }

    // QR-код билета для входа в зал. Доступен только владельцу билета:
    // код проверки — это пропуск, администратор получает его из PDF.
    [HttpGet("{id:long}/qr")]
    public async Task<IActionResult> GetQrCode(
        long id,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var ticket = await _bookingService.GetTicketAsync(id, userId, false, cancellationToken);
        if (ticket == null) return NotFound(new { message = "Билет не найден." });
        if (ticket.Status != ActiveTicketStatus)
            return Conflict(new { message = "Билет возвращён — QR-код недоступен." });
        Response.Headers.CacheControl = "no-store";

        var verificationUrl = await _bookingService.GetVerificationUrlAsync(
            id,
            userId,
            allowAnyUser: false,
            cancellationToken);

        if (verificationUrl == null)
            return NotFound(new { message = "Билет не найден." });

        return File(
            _qrCodeService.CreatePng(verificationUrl),
            "image/png");
    }

    // Билет в формате PDF — по странице на каждый билет. Пользователь
    // скачивает только свои билеты, администратор — любые.
    [HttpGet("{id:long}/pdf")]
    public async Task<IActionResult> DownloadPdf(
        long id,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var document = await _bookingService.GetTicketDocumentAsync(
            id,
            userId,
            User.IsInRole("admin"),
            cancellationToken);

        if (document == null)
            return NotFound(new { message = "Билет не найден." });

        if (document.Ticket.Status != ActiveTicketStatus)
            return Conflict(new { message = "Билет возвращён — PDF недоступен." });
        Response.Headers.CacheControl = "no-store";

        var pdf = _documentService.CreatePdf(new[] { document });

        return File(
            pdf,
            "application/pdf",
            $"ticket-{document.Ticket.Number}.pdf");
    }

    // Повторная отправка письма с билетами заказа. Только владелец билета.
    [HttpPost("{id:long}/email")]
    public async Task<IActionResult> SendEmail(
        long id,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var ticket = await _bookingService.GetTicketAsync(
            id,
            userId,
            allowAnyUser: false,
            cancellationToken);

        if (ticket == null)
            return NotFound(new { message = "Билет не найден." });

        if (ticket.Status != ActiveTicketStatus)
            return Conflict(new { message = "Билет возвращён — отправка недоступна." });

        var status = await _bookingService.RequestTicketEmailAsync(
            userId,
            id,
            cancellationToken);

        return status switch
        {
            TicketEmailStatus.Queued => Accepted(new
            {
                message = "Письмо с билетами заказа поставлено в очередь.",
                emailStatus = BookingResponse.EmailQueued
            }),
            TicketEmailStatus.NotConfigured => Conflict(new
            {
                message = "Отправка почты не настроена. Скачайте билет в формате PDF.",
                emailStatus = BookingResponse.EmailNotConfigured
            }),
            _ => Conflict(new
            {
                message = "Не удалось поставить письмо в очередь. Попробуйте позже.",
                emailStatus = BookingResponse.EmailFailed
            })
        };
    }

    // Публичная проверка билета по номеру и коду из QR-кода. Без авторизации
    // и без личных данных владельца: ответ содержит только сеанс и место.
    [AllowAnonymous]
    [HttpGet("verify")]
    public async Task<IActionResult> Verify(
        [FromQuery] string? number,
        [FromQuery] string? code,
        CancellationToken cancellationToken)
    {
        var result = await _bookingService.VerifyTicketAsync(
            number,
            code,
            cancellationToken);

        return result == null
            ? Ok(new
            {
                valid = false,
                message = "Билет с таким номером и кодом не найден. " +
                          "Проверьте введённые данные."
            })
            : Ok(result);
    }

    private bool TryGetUserId(out long userId)
    {
        return long.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out userId);
    }
}
