using CinemaWebsite.BLL.Models.Bookings;
using CinemaWebsite.BLL.Models.Transactions;

namespace CinemaWebsite.BLL.Services.Bookings;

public interface IBookingService
{
    Task<SessionSeatsResponse> GetSessionSeatsAsync(
        long sessionId,
        CancellationToken cancellationToken = default,
        long? userId = null);

    Task<SessionSeatsResponse> HoldAsync(long userId, BookingCreateRequest request, CancellationToken cancellationToken = default);

    Task<BookingResponse> PurchaseAsync(
        long userId,
        BookingCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TicketResponse>> GetMyTicketsAsync(
        long userId,
        CancellationToken cancellationToken = default);

    Task<TicketResponse?> GetTicketAsync(
        long ticketId,
        long userId,
        bool allowAnyUser = false,
        CancellationToken cancellationToken = default);

    Task<TicketResponse> RefundAsync(
        long userId,
        long ticketId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TransactionResponse>> GetTransactionsAsync(
        long userId,
        CancellationToken cancellationToken = default);

    // Ссылка проверки для QR-кода: null, если билет недоступен пользователю.
    Task<string?> GetVerificationUrlAsync(
        long ticketId,
        long userId,
        bool allowAnyUser = false,
        CancellationToken cancellationToken = default);

    // Данные одного билета для PDF: null, если билет недоступен пользователю.
    Task<TicketDocumentData?> GetTicketDocumentAsync(
        long ticketId,
        long userId,
        bool allowAnyUser = false,
        CancellationToken cancellationToken = default);

    // Данные всех билетов бронирования для PDF (используется отправкой почты).
    Task<IReadOnlyList<TicketDocumentData>> GetBookingDocumentsAsync(
        long bookingId,
        CancellationToken cancellationToken = default);

    // Адрес владельца бронирования для отправки писем.
    Task<string?> GetBookingRecipientAsync(
        long bookingId,
        CancellationToken cancellationToken = default);

    // Публичная проверка билета: null, если номер или код не совпадают.
    Task<TicketVerificationResponse?> VerifyTicketAsync(
        string? ticketNumber,
        string? code,
        CancellationToken cancellationToken = default);

    // Повторная отправка билета на почту его владельцу.
    Task<TicketEmailStatus> RequestTicketEmailAsync(
        long userId,
        long ticketId,
        CancellationToken cancellationToken = default);

    // Запоминает успешную отправку билетов бронирования.
    Task MarkBookingTicketsEmailedAsync(
        long bookingId,
        DateTime sentAt,
        CancellationToken cancellationToken = default);
}
