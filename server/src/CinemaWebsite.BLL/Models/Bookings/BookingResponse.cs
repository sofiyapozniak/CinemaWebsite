namespace CinemaWebsite.BLL.Models.Bookings;

public class BookingResponse
{
    public long BookingId { get; set; }

    public long SessionId { get; set; }

    public string MovieTitle { get; set; } = null!;

    public DateTime StartTime { get; set; }

    public string CinemaName { get; set; } = null!;

    public string HallName { get; set; } = null!;

    public decimal TotalAmount { get; set; }

    public decimal Balance { get; set; }

    // Отправка билетов на почту: "queued", "not_configured" или "failed".
    public string EmailStatus { get; set; } = EmailNotConfigured;

    public const string EmailQueued = "queued";

    public const string EmailNotConfigured = "not_configured";

    public const string EmailFailed = "failed";

    public IReadOnlyList<TicketResponse> Tickets { get; set; } = new List<TicketResponse>();
}
