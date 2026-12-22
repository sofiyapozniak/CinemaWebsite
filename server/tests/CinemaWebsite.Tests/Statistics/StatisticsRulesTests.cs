using Microsoft.EntityFrameworkCore;
using CinemaWebsite.DAL;
using CinemaWebsite.BLL.Services.Statistics;

namespace CinemaWebsite.Tests.Statistics;

public class StatisticsRulesTests
{
    [Fact]
    public void RatingsUseIndividualVotesAndStableOrder()
    {
        var film = new CinemaWebsite.Data.Entities.Movie { Title = "A" };
        var reviews = new[] { (2L, 3), (2L, 8), (1L, 10), (1L, 4), (3L, 9) }
            .Select(x => new CinemaWebsite.Data.Entities.Review { MovieId = x.Item1, Movie = film, Rating = x.Item2 }).AsQueryable();
        var ratings = StatisticsService.RatingsQuery(reviews).ToArray();
        Assert.Equal(new long[] { 1, 2, 3 }, ratings.Select(x => x.MovieId));
        Assert.Equal(5.5, ratings[1].Rating);
        Assert.Equal(2, ratings[1].Count);
        Assert.Empty(StatisticsService.RatingsQuery(reviews.Where(x => false)));
    }

    [Fact]
    public void RatingsTranslateToOrderedLimitedSql()
    {
        using var db = new CinemaWebsiteDatabaseContext(new DbContextOptionsBuilder<CinemaWebsiteDatabaseContext>()
            .UseNpgsql("Host=unused;Database=unused").Options);
        var sql = StatisticsService.RatingsQuery(db.Reviews.Where(x => x.CreatedAt >= DateTime.UnixEpoch)).ToQueryString();
        foreach (var clause in new[] { "WHERE", "GROUP BY", "avg(", "count(", "ORDER BY", "DESC", "LIMIT" })
            Assert.Contains(clause, sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EmptyPeriodContainsZeroDays()
    {
        var data = StatisticsRules.Fill(new(2026, 1, 1), new(2026, 1, 3), "day", Array.Empty<StatisticsPoint>());
        Assert.Equal(3, data.Count);
        Assert.All(data, x => { Assert.Equal(0, x.Revenue); Assert.Equal(0, x.Tickets); Assert.Equal(0, x.Reviews); });
    }

    [Fact]
    public void MonthlyTotalsCombineSalesRefundsAndCounts()
    {
        var points = new[] { new StatisticsPoint(new(2026,1,1), 30, 2, 1), new StatisticsPoint(new(2026,1,2), -10, 0, 2), new StatisticsPoint(new(2026,2,1), 15, 1, 1) };
        var data = StatisticsRules.Fill(new(2026,1,1), new(2026,2,2), "month", points);
        Assert.Equal(2, data.Count);
        Assert.Equal(new StatisticsPoint(new(2026,1,1), 20, 2, 3), data[0]);
        Assert.Equal(15, data[1].Revenue);
    }

    [Fact]
    public void InvalidRangesRejected()
    {
        Assert.Throws<ArgumentException>(() => StatisticsRules.Validate(new(2026,2,1), new(2026,1,1), "day"));
        Assert.Throws<ArgumentException>(() => StatisticsRules.Validate(new(2024,1,1), new(2026,1,1), "day"));
        Assert.Throws<ArgumentException>(() => StatisticsRules.Validate(new(2026,1,1), new(2026,1,1), "year"));
    }
}
