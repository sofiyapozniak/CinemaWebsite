
namespace CinemaWebsite.Data.Entities;

public class Movie
{
    public ICollection<Document> Documents { get; set; } = new List<Document>();
    public string MediaPosterUrl => Documents.FirstOrDefault(x => x.DocumentType == "poster" && x.IsPrimary) is { } poster ? $"/api/documents/{poster.Id}/content" : PosterUrl;
    public string? MediaTrailerUrl => Documents.FirstOrDefault(x => x.DocumentType == "trailer" && x.IsPrimary) is { } trailer ? $"/api/documents/{trailer.Id}/content" : TrailerUrl;

    public long Id { get; set; }

    public string Title { get; set; } = null!;

    public string? OriginalTitle { get; set; }

    public string? Description { get; set; }

    public int DurationMin { get; set; }

    public int? ReleaseYear { get; set; }

    public string? Country { get; set; }

    public string? Director { get; set; }

    public string AgeRating { get; set; } = null!;

    public string? Actors { get; set; }

    public string PosterUrl { get; set; } = null!;

    public string? TrailerUrl { get; set; }

    public DateOnly RentalStart { get; set; }

    public DateOnly RentalEnd { get; set; }
}
