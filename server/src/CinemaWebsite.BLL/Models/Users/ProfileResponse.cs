namespace CinemaWebsite.BLL.Models.Users;

public class ProfileResponse
{
    public long Id { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public decimal Balance { get; set; }
    public DateTime CreatedAt { get; set; }
}