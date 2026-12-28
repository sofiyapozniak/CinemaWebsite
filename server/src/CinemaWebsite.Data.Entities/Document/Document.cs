namespace CinemaWebsite.Data.Entities;

public class Document
{
    public long Id { get; set; }
    public long MovieId { get; set; }
    public Movie Movie { get; set; } = null!;
    public string BucketName { get; set; } = null!;
    public string ObjectKey { get; set; } = null!;
    public string DocumentType { get; set; } = null!;
    public string OriginalFileName { get; set; } = null!;
    public string ContentType { get; set; } = null!;
    public long SizeBytes { get; set; }
    public bool IsPrimary { get; set; }
    public DateTime CreatedAt { get; set; }
}
