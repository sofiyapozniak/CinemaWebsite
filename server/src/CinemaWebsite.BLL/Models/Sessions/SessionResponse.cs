namespace CinemaWebsite.BLL.Models.Sessions;

public class SessionResponse
{
    public long Id { get; set; }

    public long MovieId { get; set; }

    public string MovieTitle { get; set; } = null!;

    public string PosterUrl { get; set; } = null!;

    public int DurationMin { get; set; }

    public long HallId { get; set; }

    public string HallName { get; set; } = null!;

    public long CinemaId { get; set; }

    public string CinemaName { get; set; } = null!;

    public string CinemaAddress { get; set; } = null!;

    public DateTime StartTime { get; set; }

    public DateTime EndTime { get; set; }

    public decimal BasePrice { get; set; }

    public string Status { get; set; } = null!;
}