using CinemaWebsite.Data.Entities;

namespace CinemaWebsite.BLL.Services.Bookings;

/// <summary>
/// Понятные описания финансовых операций для истории баланса.
/// </summary>
public static class TransactionText
{
    public static string Describe(Transaction transaction)
    {
        var movieTitle = transaction.Booking?.Session?.Movie?.Title;
        var sessionPart = string.IsNullOrEmpty(movieTitle)
            ? string.Empty
            : $" на сеанс «{movieTitle}»";

        return transaction.Type switch
        {
            "top_up" => "Пополнение баланса",

            "purchase" => transaction.Booking?.Tickets?.Count == 1
                ? $"Покупка билета{sessionPart}"
                : $"Покупка билетов ({transaction.Booking?.Tickets?.Count ?? 0}){sessionPart}",

            "refund" => $"Возврат билета{sessionPart}",

            _ => transaction.Type
        };
    }
}
