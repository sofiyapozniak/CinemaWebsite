namespace CinemaWebsite.BLL.Services.Bookings;

public static class TicketPrice
{
    // Цена билета = базовая цена сеанса × коэффициент типа места.
    // Все расчёты в decimal, результат округляется до копеек.
    public static decimal Calculate(decimal basePrice, decimal priceCoefficient)
    {
        return decimal.Round(
            basePrice * priceCoefficient,
            2,
            MidpointRounding.AwayFromZero);
    }
}
