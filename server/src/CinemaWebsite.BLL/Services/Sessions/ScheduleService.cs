using CinemaWebsite.DAL;
using CinemaWebsite.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CinemaWebsite.BLL.Services.Sessions;

public class ScheduleService : IScheduleService
{
    private readonly CinemaWebsiteDatabaseContext _context;
    private readonly TimeProvider _timeProvider;

    public ScheduleService(
        CinemaWebsiteDatabaseContext context,
        TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<int> EnsureUpcomingSessionsAsync(
        CancellationToken cancellationToken = default)
    {
        // Часы внедряются, чтобы расписание можно было проверять на любое «сегодня».
        var now = AppClock.FromUtc(_timeProvider.GetUtcNow().UtcDateTime);
        var today = now.Date;

        // Сеансы создаются только в залах, где есть места.
        var hallIds = await _context.Seats
            .AsNoTracking()
            .Select(x => x.HallId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (hallIds.Count == 0)
        {
            return 0;
        }

        var movies = await _context.Movies
            .AsNoTracking()
            .Where(x => x.RentalEnd >= DateOnly.FromDateTime(today))
            .ToListAsync(cancellationToken);

        var windowStart = today;
        var windowEnd = today.AddDays(SchedulePlanner.DaysAhead + 1);

        var existingSessions = await _context.Sessions
            .AsNoTracking()
            .Where(x => x.StartTime < windowEnd && x.EndTime > windowStart)
            .ToListAsync(cancellationToken);

        var drafts = SchedulePlanner.PlanUpcoming(
            hallIds,
            movies,
            existingSessions,
            today,
            now);

        if (drafts.Count == 0)
        {
            return 0;
        }

        _context.Sessions.AddRange(drafts.Select(CreateSession));

        try
        {
            await _context.SaveChangesAsync(cancellationToken);

            return drafts.Count;
        }
        catch (DbUpdateException exception) when (IsOverlapException(exception))
        {
            // Другой экземпляр API успел создать сеанс в том же слоте.
            // Добавляем по одному, пропуская пересекающиеся: исключающее
            // ограничение sessions_no_time_overlap не даст создать дубль.
            _context.ChangeTracker.Clear();

            var created = 0;

            foreach (var draft in drafts)
            {
                _context.Sessions.Add(CreateSession(draft));

                try
                {
                    await _context.SaveChangesAsync(cancellationToken);
                    created++;
                }
                catch (DbUpdateException overlapException)
                    when (IsOverlapException(overlapException))
                {
                    _context.ChangeTracker.Clear();
                }
            }

            return created;
        }
    }

    private static Session CreateSession(SessionDraft draft)
    {
        return new Session
        {
            HallId = draft.HallId,
            MovieId = draft.MovieId,
            StartTime = draft.StartTime,
            EndTime = draft.EndTime,
            BasePrice = draft.BasePrice,
            Status = "active"
        };
    }

    private static bool IsOverlapException(Exception exception)
    {
        while (exception != null)
        {
            if (exception is PostgresException postgresException &&
                postgresException.SqlState == "23P01")
            {
                return true;
            }

            exception = exception.InnerException!;
        }

        return false;
    }
}
