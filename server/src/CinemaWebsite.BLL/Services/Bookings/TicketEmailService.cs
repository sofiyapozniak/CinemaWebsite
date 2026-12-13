using CinemaWebsite.BLL.Models.Bookings;

namespace CinemaWebsite.BLL.Services.Bookings;

/// <summary>
/// Письмо с билетами одного бронирования: собирает действующие билеты,
/// формирует PDF (по странице на билет) и отправляет владельцу бронирования.
/// </summary>
public class TicketEmailService : ITicketEmailService
{
    private const string ActiveTicketStatus = "active";

    private readonly IBookingService _bookingService;
    private readonly ITicketDocumentService _documentService;
    private readonly ITicketMailer _mailer;

    public TicketEmailService(
        IBookingService bookingService,
        ITicketDocumentService documentService,
        ITicketMailer mailer)
    {
        _bookingService = bookingService;
        _documentService = documentService;
        _mailer = mailer;
    }

    public async Task<bool> SendBookingTicketsAsync(
        long bookingId,
        CancellationToken cancellationToken = default)
    {
        // В письмо попадают только действующие билеты: возвращённый билет
        // недействителен и не должен попасть на почту как пропуск.
        var tickets = (await _bookingService.GetBookingDocumentsAsync(
                bookingId,
                cancellationToken))
            .Where(x => x.Ticket.Status == ActiveTicketStatus)
            .ToList();

        if (tickets.Count == 0)
        {
            return false;
        }

        var recipient = await _bookingService.GetBookingRecipientAsync(
            bookingId,
            cancellationToken);

        if (string.IsNullOrWhiteSpace(recipient))
        {
            return false;
        }

        var pdf = _documentService.CreatePdf(tickets);

        await _mailer.SendAsync(
            recipient,
            TicketEmailText.GetSubject(tickets[0].Ticket.MovieTitle),
            TicketEmailText.BuildHtml(tickets),
            new[]
            {
                new EmailAttachment(
                    TicketEmailText.GetAttachmentFileName(bookingId),
                    "application/pdf",
                    pdf)
            },
            cancellationToken);

        // Отметка ставится только после успешной отправки.
        await _bookingService.MarkBookingTicketsEmailedAsync(
            bookingId,
            AppClock.Now,
            cancellationToken);

        return true;
    }
}
