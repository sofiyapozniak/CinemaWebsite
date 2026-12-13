using CinemaWebsite.BLL.Models.Bookings;
using CinemaWebsite.BLL.Services.Bookings;

namespace CinemaWebsite.Tests.Helpers;

/// <summary>
/// Образцы билета для тестов документов (PDF, QR-код, письмо).
/// </summary>
public static class TicketSamples
{
    public const string VerificationCode = "7Q4KCM9D2XHJP6ZR";

    public const string VerificationBaseUrl = "http://localhost:5173";

    public static TicketDocumentData CreateDocument(
        string status = "active",
        long id = 126,
        string movieTitle = "Годзилла: Планета чудовищ",
        string posterUrl = "/posters/godzilla.jpg")
    {
        var number = BookingRules.GetTicketNumber(id);

        return new TicketDocumentData(
            new TicketResponse
            {
                Id = id,
                Number = number,
                BookingId = 7,
                SessionId = 3,
                MovieTitle = movieTitle,
                PosterUrl = posterUrl,
                StartTime = new DateTime(2026, 12, 14, 19, 40, 0),
                CinemaName = "SoCinema",
                CinemaAddress = "ул. Советская, 13",
                HallName = "Красный",
                RowNumber = 5,
                SeatNumber = 12,
                SeatTypeName = "Стандарт",
                Price = 15.00m,
                Status = status,
                CanRefund = status == "active"
            },
            TicketVerification.BuildUrl(VerificationBaseUrl, number, VerificationCode),
            VerificationCode);
    }

    // Миниатюрное изображение PNG 1×1.
    public static byte[] TinyPng()
    {
        return Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJ" +
            "AAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
    }
}
