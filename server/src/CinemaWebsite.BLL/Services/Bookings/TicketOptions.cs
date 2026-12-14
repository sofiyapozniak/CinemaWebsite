namespace CinemaWebsite.BLL.Services.Bookings;

public class TicketOptions
{
    public const string SectionName = "Tickets";

    // Адрес сайта: по нему открывается публичная страница проверки билета.
    public string VerificationBaseUrl { get; set; } = "http://localhost:5173";
}
