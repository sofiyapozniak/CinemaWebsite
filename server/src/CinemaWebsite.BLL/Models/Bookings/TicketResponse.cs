namespace CinemaWebsite.BLL.Models.Bookings;

public class TicketResponse
{
    public long Id { get; set; }

    public string Number { get; set; } = null!;

    public long BookingId { get; set; }

    public long SessionId { get; set; }

    public string MovieTitle { get; set; } = null!;

    public string PosterUrl { get; set; } = null!;

    public DateTime StartTime { get; set; }

    public string CinemaName { get; set; } = null!;

    public string CinemaAddress { get; set; } = null!;

    public string HallName { get; set; } = null!;

    public int RowNumber { get; set; }

    public int SeatNumber { get; set; }

    public string SeatTypeName { get; set; } = null!;

    public decimal Price { get; set; }

    public string Status { get; set; } = null!;

    public bool CanRefund { get; set; }

    public string? RefundBlockReason { get; set; }

    // Когда билеты этого бронирования последний раз отправлены на почту.
    public DateTime? EmailSentAt { get; set; }
}
