using CinemaWebsite.BLL.Models.Movies;
using CinemaWebsite.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace CinemaWebsite.Tests.Integration;

public sealed class MovieDeletionIntegrationTests(PostgresFixture fixture) : PostgresTestBase(fixture)
{
    [PostgresFact]
    public async Task MovieWithSessionIsProtected()
    {
        var session = await CreateSessionAsync(new DateTime(2045, 1, 1, 12, 0, 0));
        Assert.Equal(MovieDeletionResult.HasDependencies, await Movies.DeleteAsync(session.MovieId));

        await using var verify = CreateContext();
        Assert.True(await verify.Movies.AnyAsync(movie => movie.Id == session.MovieId));
        Assert.True(await verify.Sessions.AnyAsync(item => item.Id == session.Id));
    }

    [PostgresFact]
    public async Task UnlinkedMovieCanBeDeleted()
    {
        var movie = new Movie
        {
            Title = "Проверка удаления",
            AgeRating = "12+",
            DurationMin = 90,
            PosterUrl = "",
            RentalStart = new DateOnly(2045, 1, 1),
            RentalEnd = new DateOnly(2045, 1, 31)
        };
        await using var setup = CreateContext();
        setup.Movies.Add(movie);
        await setup.SaveChangesAsync();

        Assert.Equal(MovieDeletionResult.Deleted, await Movies.DeleteAsync(movie.Id));
        Assert.Equal(MovieDeletionResult.NotFound, await Movies.DeleteAsync(movie.Id));
        Assert.False(await setup.Movies.AnyAsync(item => item.Id == movie.Id));
    }
}
