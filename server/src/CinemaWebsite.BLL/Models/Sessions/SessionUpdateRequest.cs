namespace CinemaWebsite.BLL.Models.Sessions;

public class SessionUpdateRequest
{
    public long MovieId { get; set; }

    public long HallId { get; set; }

    public DateTime StartTime { get; set; }

    public decimal BasePrice { get; set; }
}