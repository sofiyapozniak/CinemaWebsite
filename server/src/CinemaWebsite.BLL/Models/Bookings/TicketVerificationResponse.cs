namespace CinemaWebsite.BLL.Models.Bookings;

/// <summary>
/// Результат публичной проверки билета. Содержит только сведения о сеансе
/// и месте: имя, почта и телефон владельца не раскрываются.
/// </summary>
public class TicketVerificationResponse
{
    public bool Valid { get; set; }

    public string Message { get; set; } = null!;

    public string Number { get; set; } = null!;

    public string MovieTitle { get; set; } = null!;

    public DateTime StartTime { get; set; }

    public string CinemaName { get; set; } = null!;

    public string CinemaAddress { get; set; } = null!;

    public string HallName { get; set; } = null!;

    public int RowNumber { get; set; }

    public int SeatNumber { get; set; }

    public string SeatTypeName { get; set; } = null!;
}
