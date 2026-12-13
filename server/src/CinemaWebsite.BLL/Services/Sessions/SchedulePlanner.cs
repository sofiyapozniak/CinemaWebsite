using CinemaWebsite.Data.Entities;

namespace CinemaWebsite.BLL.Services.Sessions;

public sealed record SessionDraft(
    long HallId,
    long MovieId,
    DateTime StartTime,
    DateTime EndTime,
    decimal BasePrice);

/// <summary>
/// Строит расписание на ближайшие дни по шаблону:
/// 3 сеанса в день в каждом зале. Фильмы распределяются поровну: в свободный
/// слот попадает фильм в прокате, у которого в расписании меньше всего
/// сеансов, поэтому новый фильм автоматически получает первые освободившиеся
/// слоты. При равном числе сеансов выбирается тот, что дольше не показывался,
/// поэтому фильмы чередуются. Функция чистая: по тем же входным данным
/// и уже созданным сеансам она не предлагает ничего добавлять, поэтому
/// расписание дополняется идемпотентно, существующие сеансы не затрагиваются,
/// а даты проката фильмов не меняются.
/// </summary>
public static class SchedulePlanner
{
    public const int DaysAhead = 14;

    public static readonly TimeSpan[] StartTimes =
    {
        new(10, 0, 0),
        new(14, 0, 0),
        new(18, 0, 0)
    };

    // До сеанса должно оставаться время на покупку билета.
    public static readonly TimeSpan MinimumLeadTime = TimeSpan.FromMinutes(30);

    private const decimal StandardPrice = 12.00m;

    // Вечерний сеанс дороже остальных — как и в 03_seed_sessions.sql.
    private const decimal EveningPrice = 15.00m;

    public static IReadOnlyList<SessionDraft> PlanUpcoming(
        IReadOnlyCollection<long> hallIds,
        IReadOnlyCollection<Movie> movies,
        IReadOnlyCollection<Session> existingSessions,
        DateTime today,
        DateTime now)
    {
        var orderedMovies = movies.OrderBy(x => x.Id).ToList();
        var drafts = new List<SessionDraft>();
        var startDate = today.Date;

        // Сколько сеансов уже запланировано каждому фильму в ближайшие дни
        // и в каком по счёту слоте фильм показывался в последний раз.
        var scheduledCount = new Dictionary<long, int>();
        var lastSlot = new Dictionary<long, int>();

        var slotSequence = 0;

        foreach (var session in existingSessions
                     .Where(x => x.Status == "active")
                     .OrderBy(x => x.StartTime)
                     .ThenBy(x => x.Id))
        {
            scheduledCount[session.MovieId] =
                scheduledCount.GetValueOrDefault(session.MovieId) + 1;

            lastSlot[session.MovieId] = slotSequence++;
        }

        foreach (var hallId in hallIds)
        {
            for (var day = 0; day < DaysAhead; day++)
            {
                var sessionDate = DateOnly.FromDateTime(startDate.AddDays(day));

                for (var slot = 0; slot < StartTimes.Length; slot++)
                {
                    var start = startDate.AddDays(day).Add(StartTimes[slot]);

                    if (start <= now + MinimumLeadTime)
                    {
                        continue;
                    }

                    // Фильм выбирается до проверки занятости слота: от его
                    // продолжительности зависит конец сеанса.
                    var movie = PickMovie(
                        orderedMovies,
                        sessionDate,
                        scheduledCount,
                        lastSlot);

                    if (movie == null)
                    {
                        continue;
                    }

                    var end = start.AddMinutes(movie.DurationMin);

                    // Слот считается занятым любым сеансом, включая отменённый:
                    // отменённый администратором сеанс не создаётся заново.
                    var isOccupied = existingSessions.Any(session =>
                        session.HallId == hallId &&
                        session.StartTime < end &&
                        session.EndTime > start);

                    if (isOccupied)
                    {
                        continue;
                    }

                    drafts.Add(new SessionDraft(
                        hallId,
                        movie.Id,
                        start,
                        end,
                        slot == StartTimes.Length - 1
                            ? EveningPrice
                            : StandardPrice));

                    scheduledCount[movie.Id] =
                        scheduledCount.GetValueOrDefault(movie.Id) + 1;

                    lastSlot[movie.Id] = slotSequence++;
                }
            }
        }

        return drafts;
    }

    // Фильм в прокате на дату сеанса с наименьшим числом сеансов. При равенстве
    // берётся тот, что дольше не показывался; ещё не показывавшиеся фильмы
    // идут первыми (в порядке добавления).
    private static Movie? PickMovie(
        List<Movie> movies,
        DateOnly sessionDate,
        IReadOnlyDictionary<long, int> scheduledCount,
        IReadOnlyDictionary<long, int> lastSlot)
    {
        var leastSessions = int.MaxValue;

        foreach (var movie in movies)
        {
            if (IsInRental(movie, sessionDate))
            {
                leastSessions = Math.Min(
                    leastSessions,
                    scheduledCount.GetValueOrDefault(movie.Id));
            }
        }

        if (leastSessions == int.MaxValue)
        {
            // На эту дату нет ни одного фильма в прокате.
            return null;
        }

        return movies
            .Where(movie =>
                IsInRental(movie, sessionDate) &&
                scheduledCount.GetValueOrDefault(movie.Id) == leastSessions)
            .OrderBy(movie => lastSlot.GetValueOrDefault(movie.Id, -1))
            .ThenBy(movie => movie.Id)
            .First();
    }

    private static bool IsInRental(Movie movie, DateOnly sessionDate)
    {
        return sessionDate >= movie.RentalStart &&
               sessionDate <= movie.RentalEnd;
    }
}
