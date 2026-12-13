namespace CinemaWebsite.BLL.Services.Bookings;

/// <summary>
/// Формирует и отправляет письмо с действующими билетами одного бронирования
/// владельцу. Ошибки отправки не подавляются: их обрабатывает очередь.
/// </summary>
public interface ITicketEmailService
{
    // Возвращает true, если письмо отправлено; false — если отправлять
    // нечего (почта не настроена или все билеты возвращены).
    Task<bool> SendBookingTicketsAsync(
        long bookingId,
        CancellationToken cancellationToken = default);
}
