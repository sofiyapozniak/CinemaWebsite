namespace CinemaWebsite.BLL.Services.Bookings;

public enum TicketEmailStatus
{
    // Почта не настроена — билеты можно скачать в личном кабинете.
    NotConfigured,

    // Билеты поставлены в очередь на отправку.
    Queued,

    // Очередь недоступна (например, переполнена) — письмо не отправится.
    Failed
}

/// <summary>
/// Очередь отправки билетов на почту. Покупка только ставит задание
/// и не зависит от того, дойдёт письмо или нет.
/// </summary>
public interface ITicketEmailQueue
{
    bool IsConfigured { get; }

    TicketEmailStatus Enqueue(long bookingId);
}
