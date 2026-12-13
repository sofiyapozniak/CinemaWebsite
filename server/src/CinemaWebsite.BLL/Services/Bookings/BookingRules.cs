using CinemaWebsite.Data.Entities;

namespace CinemaWebsite.BLL.Services.Bookings;

/// <summary>
/// Правила продажи и возврата билетов. Используются и в API, и при
/// формировании ответов для интерфейса, поэтому применяются одинаково.
/// </summary>
public static class BookingRules
{
    // Вернуть билет можно не позднее чем за час до начала сеанса.
    // Если сеанс отменён, возврат доступен в любое время.
    public static readonly TimeSpan RefundDeadline = TimeSpan.FromHours(1);

    public static string? GetPurchaseBlockReason(Session session, DateTime now)
    {
        if (session.Status != "active")
        {
            return "Сеанс отменён. Покупка билетов недоступна.";
        }

        if (session.StartTime <= now)
        {
            return "Сеанс уже начался. Покупка билетов недоступна.";
        }

        return null;
    }

    public static string? GetRefundBlockReason(
        bool isTicketActive,
        Session session,
        DateTime now)
    {
        if (!isTicketActive)
        {
            return "Билет уже возвращён.";
        }

        if (session.Status == "cancelled")
        {
            return null;
        }

        if (session.StartTime - RefundDeadline <= now)
        {
            return "Вернуть билет можно не позднее чем за 1 час до начала сеанса.";
        }

        return null;
    }

    // Уникальный номер билета — основа для будущего QR-кода и PDF.
    public static string GetTicketNumber(long ticketId)
    {
        return $"CW-{ticketId:D10}";
    }
}
