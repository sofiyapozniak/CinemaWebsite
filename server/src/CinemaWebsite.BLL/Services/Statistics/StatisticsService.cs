using CinemaWebsite.DAL;
using Microsoft.EntityFrameworkCore;

namespace CinemaWebsite.BLL.Services.Statistics;

public sealed record StatisticsPoint(DateTime Date, decimal Revenue, int Tickets, int Reviews);
public sealed record FilmRating(long MovieId, string Title, double Rating, int Count);
public sealed record StatisticsResponse(List<StatisticsPoint> Points, List<FilmRating> Ratings);

public static class StatisticsRules
{
    public static void Validate(DateOnly from, DateOnly to, string group)
    {
        if (to == DateOnly.MaxValue || to < from || to.DayNumber - from.DayNumber > 365) throw new ArgumentException("Выберите период не более 366 дней, дата начала должна быть раньше даты окончания.");
        if (group is not ("day" or "month")) throw new ArgumentException("Выберите группировку по дням или месяцам.");
    }

    public static List<StatisticsPoint> Fill(DateOnly from, DateOnly to, string group, IEnumerable<StatisticsPoint> values)
    {
        Validate(from, to, group);
        DateTime Key(DateTime value) => group == "month" ? new DateTime(value.Year, value.Month, 1) : value.Date;
        var totals = values.GroupBy(x => Key(x.Date)).ToDictionary(x => x.Key,
            x => new StatisticsPoint(x.Key, x.Sum(v => v.Revenue), x.Sum(v => v.Tickets), x.Sum(v => v.Reviews)));
        return Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(offset => Key(from.AddDays(offset).ToDateTime(TimeOnly.MinValue)))
            .Distinct().Select(date => totals.GetValueOrDefault(date) ?? new StatisticsPoint(date, 0, 0, 0)).ToList();
    }
}

public sealed class StatisticsService(CinemaWebsiteDatabaseContext db)
{
    public async Task<StatisticsResponse> GetAsync(DateOnly from, DateOnly to, string group, CancellationToken token)
    {
        StatisticsRules.Validate(from, to, group);
        var start = from.ToDateTime(TimeOnly.MinValue);
        var end = to.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var utcStart = DateTime.SpecifyKind(start - AppClock.CinemaUtcOffset, DateTimeKind.Utc);
        var utcEnd = DateTime.SpecifyKind(end - AppClock.CinemaUtcOffset, DateTimeKind.Utc);
        var revenue = await db.Transactions.AsNoTracking().Where(x => x.CreatedAt >= start && x.CreatedAt < end && (x.Type == "purchase" || x.Type == "refund"))
            .GroupBy(x => x.CreatedAt.Date).Select(g => new StatisticsPoint(g.Key, g.Sum(x => x.Type == "purchase" ? x.Amount : -x.Amount), 0, 0)).ToListAsync(token);
        var tickets = await db.Tickets.AsNoTracking().Where(x => x.Booking.Status == "paid" && x.Status == "active" && x.Booking.CreatedAt >= start && x.Booking.CreatedAt < end)
            .GroupBy(x => x.Booking.CreatedAt.Date).Select(g => new StatisticsPoint(g.Key, 0, g.Count(), 0)).ToListAsync(token);
        var reviews = db.Reviews.AsNoTracking().Where(x => x.CreatedAt >= utcStart && x.CreatedAt < utcEnd);
        var counts = await reviews.GroupBy(x => x.CreatedAt.AddHours(3).Date).Select(g => new StatisticsPoint(g.Key, 0, 0, g.Count())).ToListAsync(token);
        var ratings = await RatingsQuery(reviews).ToListAsync(token);
        return new(StatisticsRules.Fill(from, to, group, revenue.Concat(tickets).Concat(counts)), ratings);
    }

    public static IQueryable<FilmRating> RatingsQuery(IQueryable<CinemaWebsite.Data.Entities.Review> reviews) =>
        reviews.GroupBy(x => new { x.MovieId, x.Movie.Title })
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key.MovieId)
            .Select(group => new FilmRating(group.Key.MovieId, group.Key.Title,
                group.Average(review => review.Rating), group.Count()))
            .Take(20);
}
