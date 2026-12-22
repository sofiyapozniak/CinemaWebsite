using CinemaWebsite.DAL;
using CinemaWebsite.DAL.Schema;
using CinemaWebsite.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace CinemaWebsite.Tests.Reviews;

public class ReviewSchemaTests
{
    [Fact]
    public void SchemaAndModelPreserveOneReviewPerUserAndFilm()
    {
        using var db = new CinemaWebsiteDatabaseContext(new DbContextOptionsBuilder<CinemaWebsiteDatabaseContext>()
            .UseNpgsql("Host=unused;Database=unused").Options);
        var entity = db.Model.FindEntityType(typeof(Review))!;
        Assert.Contains(entity.GetIndexes(), index => index.IsUnique && index.Properties.Select(p => p.Name).SequenceEqual(new[] { "UserId", "MovieId" }));
        Assert.All(entity.GetForeignKeys(), key => Assert.Equal(DeleteBehavior.Restrict, key.DeleteBehavior));
        var initial = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Seed", "01_schema.sql"));
        static string Normalize(string value) => string.Join(" ", value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains(Normalize(ReviewSchema.Create), Normalize(initial));
        Assert.Contains("reviews", db.Database.GenerateCreateScript());
    }
}
