namespace CinemaWebsite.BLL.Models.Bookings;

public class BookingCreateRequest
{
    public long SessionId { get; set; }

    public List<long> SeatIds { get; set; } = new();
}
