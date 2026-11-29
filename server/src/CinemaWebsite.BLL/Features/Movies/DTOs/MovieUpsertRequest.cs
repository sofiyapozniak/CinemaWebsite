
using System.ComponentModel.DataAnnotations;

namespace CinemaWebsite.BLL.Features.Movies.DTOs;

public class MovieUpsertRequest
{
    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string Title { get; set; } = null!;

    [StringLength(255)]
    public string? OriginalTitle { get; set; }

    public string? Description { get; set; }

    [Range(1, int.MaxValue)]
    public int DurationMin { get; set; }

    public int? ReleaseYear { get; set; }

    [StringLength(100)]
    public string? Country { get; set; }

    [StringLength(150)]
    public string? Director { get; set; }

    [Required]
    [StringLength(10, MinimumLength = 1)]
    public string AgeRating { get; set; } = null!;

    public string? Actors { get; set; }

    [StringLength(500)]
    public string? PosterUrl { get; set; }

    [StringLength(500)]
    public string? TrailerUrl { get; set; }

    public DateOnly? RentalStart { get; set; }

    public DateOnly? RentalEnd { get; set; }
}
