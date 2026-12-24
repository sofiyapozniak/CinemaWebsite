using CinemaWebsite.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CinemaWebsite.DAL.Configurations;

public class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.ToTable("documents", table =>
        {
            table.HasCheckConstraint("documents_size_check", "size_bytes > 0");
            table.HasCheckConstraint("documents_type_bucket_check", "(document_type = 'poster' AND bucket_name = 'movie-posters') OR (document_type = 'still' AND bucket_name = 'movie-stills') OR (document_type = 'trailer' AND bucket_name = 'movie-trailers')");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.MovieId).HasColumnName("movie_id");
        builder.Property(x => x.BucketName).HasColumnName("bucket_name").HasMaxLength(63).IsRequired();
        builder.Property(x => x.ObjectKey).HasColumnName("object_key").HasMaxLength(200).IsRequired();
        builder.Property(x => x.DocumentType).HasColumnName("document_type").HasMaxLength(20).IsRequired();
        builder.Property(x => x.OriginalFileName).HasColumnName("original_file_name").HasMaxLength(255).IsRequired();
        builder.Property(x => x.ContentType).HasColumnName("content_type").HasMaxLength(100).IsRequired();
        builder.Property(x => x.SizeBytes).HasColumnName("size_bytes");
        builder.Property(x => x.IsPrimary).HasColumnName("is_primary").HasDefaultValue(false);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").HasDefaultValueSql("CURRENT_TIMESTAMP");
        builder.HasOne(x => x.Movie).WithMany(x => x.Documents).HasForeignKey(x => x.MovieId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.BucketName, x.ObjectKey }).IsUnique().HasDatabaseName("documents_object_idx");
        builder.HasIndex(x => new { x.MovieId, x.DocumentType }).HasDatabaseName("documents_movie_type_idx");
        builder.HasIndex(x => new { x.MovieId, x.DocumentType }, "PrimaryDocument").IsUnique().HasFilter("is_primary").HasDatabaseName("documents_primary_idx");
    }
}
