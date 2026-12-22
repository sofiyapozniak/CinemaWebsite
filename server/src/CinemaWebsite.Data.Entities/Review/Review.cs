namespace CinemaWebsite.Data.Entities;

public class Review
{
    public long Id { get; set; }
    public long MovieId { get; set; }
    public long UserId { get; set; }
    public int Rating { get; set; }
    public string Text { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Movie Movie { get; set; } = null!;
    public User User { get; set; } = null!;
}
