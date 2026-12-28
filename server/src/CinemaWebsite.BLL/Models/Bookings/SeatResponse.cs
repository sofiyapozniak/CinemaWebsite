namespace CinemaWebsite.BLL.Models.Bookings;

public class SeatResponse
{
    public long Id { get; set; }

    public int RowNumber { get; set; }

    public int SeatNumber { get; set; }

    public string SeatTypeName { get; set; } = null!;

    public decimal PriceCoefficient { get; set; }

    public decimal Price { get; set; }

    public string State { get; set; } = "free";

    public bool IsTaken { get; set; }
}
