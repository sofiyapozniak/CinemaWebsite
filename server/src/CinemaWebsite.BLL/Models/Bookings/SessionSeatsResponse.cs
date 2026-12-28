namespace CinemaWebsite.BLL.Models.Bookings;

public class SessionSeatsResponse
{
    public DateTimeOffset ServerNow { get; set; }
    public DateTimeOffset? HoldExpiresAt { get; set; }
    public long? HoldBookingId { get; set; }

    public long SessionId { get; set; }

    public long MovieId { get; set; }

    public string MovieTitle { get; set; } = null!;

    public DateTime StartTime { get; set; }

    public string CinemaName { get; set; } = null!;

    public string HallName { get; set; } = null!;

    public bool IsBookable { get; set; }

    public string? UnavailableReason { get; set; }

    public IReadOnlyList<SeatResponse> Seats { get; set; } = new List<SeatResponse>();
}
