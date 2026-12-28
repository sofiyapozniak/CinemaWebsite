using CinemaWebsite.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CinemaWebsite.DAL.Configurations;

public class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> builder)
    {
        builder.ToTable("reviews", t => {
            t.HasCheckConstraint("reviews_rating_check", "rating BETWEEN 1 AND 10");
            t.HasCheckConstraint("reviews_text_check", "length(btrim(text)) BETWEEN 1 AND 3000");
            t.HasCheckConstraint("reviews_dates_check", "updated_at >= created_at");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.MovieId).HasColumnName("movie_id");
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.Rating).HasColumnName("rating");
        builder.Property(x => x.Text).HasColumnName("text").HasMaxLength(3000).IsRequired();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone");
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Movie).WithMany().HasForeignKey(x => x.MovieId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.UserId, x.MovieId }).IsUnique().HasDatabaseName("reviews_user_movie_idx");
        builder.HasIndex(x => new { x.MovieId, x.CreatedAt, x.Id }).IsDescending(false, true, true).HasDatabaseName("reviews_movie_date_idx");
        builder.HasIndex(x => x.CreatedAt).HasDatabaseName("reviews_created_at_idx");
    }
}
