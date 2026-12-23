
using Microsoft.AspNetCore.Http;

namespace CinemaWebsite.BLL.Models.Movies;

public class MovieUpdateRequest
{
    public string Title { get; set; } = string.Empty;

    public string? OriginalTitle { get; set; }

    public string? Description { get; set; }

    public int DurationMin { get; set; }

    public int? ReleaseYear { get; set; }

    public string? Country { get; set; }

    public string? Director { get; set; }

    public string AgeRating { get; set; } = string.Empty;

    public string? Actors { get; set; }

    public IFormFile? Poster { get; set; }

    public string? YoutubeUrl { get; set; }

    public bool RemoveYoutubeTrailer { get; set; }

    public IFormFile? Trailer { get; set; }

    public DateOnly RentalStart { get; set; }

    public DateOnly RentalEnd { get; set; }
}
