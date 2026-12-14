using CinemaWebsite.BLL.Services.Sessions;
using CinemaWebsite.Data.Entities;

namespace CinemaWebsite.Tests.Sessions;

public class SchedulePlannerTests
{
    private static readonly DateTime Today = new(2026, 12, 15);
    private static readonly DateTime Morning = Today.AddHours(6);

    private static readonly long[] SingleHall = { 1 };

    private static Movie CreateMovie(
        long id,
        DateOnly? rentalStart = null,
        DateOnly? rentalEnd = null)
    {
        return new Movie
        {
            Id = id,
            Title = $"Фильм {id}",
            DurationMin = 120,
            AgeRating = "12+",
            PosterUrl = "/posters/none.jpg",
            RentalStart = rentalStart ?? new DateOnly(2026, 12, 1),
            RentalEnd = rentalEnd ?? new DateOnly(2027, 1, 31)
        };
    }

    private static Session CreateSession(
        DateTime start,
        string status = "active",
        long hallId = 1)
    {
        return new Session
        {
            HallId = hallId,
            StartTime = start,
            EndTime = start.AddHours(2),
            Status = status
        };
    }

    [Fact]
    public void PlanUpcoming_ShouldCreateThreeSessionsPerDayForFourteenDays()
    {
        var drafts = SchedulePlanner.PlanUpcoming(
            SingleHall,
            new[] { CreateMovie(1), CreateMovie(2) },
            Array.Empty<Session>(),
            Today,
            Morning);

        Assert.Equal(14 * 3, drafts.Count);

        for (var day = 0; day < 14; day++)
        {
            var date = Today.AddDays(day);

            Assert.Equal(
                new[] { date.AddHours(10), date.AddHours(14), date.AddHours(18) },
                drafts
                    .Where(draft => draft.StartTime.Date == date)
                    .Select(draft => draft.StartTime)
                    .OrderBy(startTime => startTime)
                    .ToArray());
        }
    }

    [Fact]
    public void PlanUpcoming_ShouldNotCreateOverlappingSessions()
    {
        var drafts = SchedulePlanner.PlanUpcoming(
            SingleHall,
            new[] { CreateMovie(1) },
            Array.Empty<Session>(),
            Today,
            Morning);

        var ordered = drafts.OrderBy(draft => draft.StartTime).ToList();

        for (var i = 1; i < ordered.Count; i++)
        {
            Assert.True(ordered[i].StartTime >= ordered[i - 1].EndTime);
        }
    }

    [Fact]
    public void PlanUpcoming_ShouldBeIdempotent_WhenSessionsAlreadyExist()
    {
        var movies = new[] { CreateMovie(1), CreateMovie(2) };

        var first = SchedulePlanner.PlanUpcoming(
            SingleHall,
            movies,
            Array.Empty<Session>(),
            Today,
            Morning);

        var existing = first
            .Select(draft => CreateSession(draft.StartTime))
            .ToList();

        var second = SchedulePlanner.PlanUpcoming(
            SingleHall,
            movies,
            existing,
            Today,
            Morning);

        Assert.Empty(second);
    }

    [Fact]
    public void PlanUpcoming_ShouldSkipSlotsThatAreTooCloseToNow()
    {
        // 13:45: сеансы в 10:00 и 14:00 сегодня уже недоступны для покупки.
        var now = Today.AddHours(13).AddMinutes(45);

        var drafts = SchedulePlanner.PlanUpcoming(
            SingleHall,
            new[] { CreateMovie(1) },
            Array.Empty<Session>(),
            Today,
            now);

        Assert.Equal(14 * 3 - 2, drafts.Count);
        Assert.DoesNotContain(drafts, draft => draft.StartTime == Today.AddHours(10));
        Assert.DoesNotContain(drafts, draft => draft.StartTime == Today.AddHours(14));
        Assert.Contains(drafts, draft => draft.StartTime == Today.AddHours(18));
    }

    [Fact]
    public void PlanUpcoming_ShouldKeepExistingSessionAndNotDuplicateIt()
    {
        // Администратор создал свой сеанс на вечер сегодняшнего дня.
        var custom = CreateSession(Today.AddHours(18));

        var drafts = SchedulePlanner.PlanUpcoming(
            SingleHall,
            new[] { CreateMovie(1) },
            new[] { custom },
            Today,
            Morning);

        Assert.DoesNotContain(
            drafts,
            draft => draft.StartTime < custom.EndTime && draft.EndTime > custom.StartTime);
        Assert.Equal(14 * 3 - 1, drafts.Count);
    }

    [Fact]
    public void PlanUpcoming_ShouldNotRecreateCancelledSession()
    {
        var cancelled = CreateSession(Today.AddHours(18), "cancelled");

        var drafts = SchedulePlanner.PlanUpcoming(
            SingleHall,
            new[] { CreateMovie(1) },
            new[] { cancelled },
            Today,
            Morning);

        Assert.DoesNotContain(drafts, draft => draft.StartTime == Today.AddHours(18));
    }

    [Fact]
    public void PlanUpcoming_ShouldUseOnlyMoviesInRentalPeriod()
    {
        var expired = CreateMovie(
            1,
            rentalStart: new DateOnly(2026, 1, 1),
            rentalEnd: new DateOnly(2026, 1, 31));
        var actual = CreateMovie(2);

        var drafts = SchedulePlanner.PlanUpcoming(
            SingleHall,
            new[] { expired, actual },
            Array.Empty<Session>(),
            Today,
            Morning);

        Assert.NotEmpty(drafts);
        Assert.All(drafts, draft => Assert.Equal(2, draft.MovieId));
    }

    [Fact]
    public void PlanUpcoming_ShouldReturnNothing_WhenThereAreNoMoviesInRental()
    {
        var expired = CreateMovie(
            1,
            rentalStart: new DateOnly(2026, 1, 1),
            rentalEnd: new DateOnly(2026, 1, 31));

        var drafts = SchedulePlanner.PlanUpcoming(
            SingleHall,
            new[] { expired },
            Array.Empty<Session>(),
            Today,
            Morning);

        Assert.Empty(drafts);
    }

    [Fact]
    public void PlanUpcoming_ShouldAlternateMoviesAcrossSlots()
    {
        var drafts = SchedulePlanner.PlanUpcoming(
            SingleHall,
            new[] { CreateMovie(1), CreateMovie(2), CreateMovie(3) },
            Array.Empty<Session>(),
            Today,
            Morning);

        var firstDay = drafts
            .Where(draft => draft.StartTime.Date == Today)
            .OrderBy(draft => draft.StartTime)
            .Select(draft => draft.MovieId)
            .ToArray();

        Assert.Equal(new long[] { 1, 2, 3 }, firstDay);
    }

    [Fact]
    public void PlanUpcoming_ShouldPriceEveningSessionHigher()
    {
        var drafts = SchedulePlanner.PlanUpcoming(
            SingleHall,
            new[] { CreateMovie(1) },
            Array.Empty<Session>(),
            Today,
            Morning);

        Assert.Equal(12.00m, drafts.Single(draft => draft.StartTime == Today.AddHours(10)).BasePrice);
        Assert.Equal(12.00m, drafts.Single(draft => draft.StartTime == Today.AddHours(14)).BasePrice);
        Assert.Equal(15.00m, drafts.Single(draft => draft.StartTime == Today.AddHours(18)).BasePrice);
    }

    // Новый фильм без сеансов получает первые освободившиеся слоты.
    [Fact]
    public void PlanUpcoming_ShouldScheduleNewMovieInFirstFreeSlots()
    {
        var existing = new List<Session>();

        // Расписание занято старым фильмом, свободен только один день.
        for (var day = 0; day < 14; day++)
        {
            if (day == 5)
            {
                continue;
            }

            foreach (var startTime in SchedulePlanner.StartTimes)
            {
                var session = CreateSession(Today.AddDays(day).Add(startTime));

                // Занятые слоты принадлежат старому фильму.
                session.MovieId = 1;

                existing.Add(session);
            }
        }

        var drafts = SchedulePlanner.PlanUpcoming(
            SingleHall,
            new[] { CreateMovie(1), CreateMovie(2) },
            existing,
            Today,
            Morning);

        Assert.Equal(3, drafts.Count);
        Assert.All(drafts, draft => Assert.Equal(2, draft.MovieId));
        Assert.All(drafts, draft => Assert.Equal(Today.AddDays(5), draft.StartTime.Date));
    }

    // После выравнивания фильмы чередуются: в один день в зале разные фильмы.
    [Fact]
    public void PlanUpcoming_ShouldAlternateMovies_WhenTheyHaveEqualSessions()
    {
        var existingSession = CreateSession(Today.AddHours(10));

        existingSession.MovieId = 1;

        var drafts = SchedulePlanner.PlanUpcoming(
            SingleHall,
            new[] { CreateMovie(1), CreateMovie(2) },
            new[] { existingSession },
            Today,
            Morning);

        Assert.Equal(
            new long[] { 2, 1, 2, 1, 2, 1 },
            drafts.Take(6).Select(draft => draft.MovieId).ToArray());
    }

    // Последний день проката включительно; на следующий день сеансов нет.
    [Fact]
    public void PlanUpcoming_ShouldStopSchedulingMovie_AfterRentalEnds()
    {
        var lastRentalDay = DateOnly.FromDateTime(Today.AddDays(5));

        var shortMovie = CreateMovie(
            1,
            rentalStart: new DateOnly(2026, 12, 1),
            rentalEnd: lastRentalDay);

        var longMovie = CreateMovie(2);

        var drafts = SchedulePlanner.PlanUpcoming(
            SingleHall,
            new[] { shortMovie, longMovie },
            Array.Empty<Session>(),
            Today,
            Morning);

        var shortMovieDrafts = drafts.Where(draft => draft.MovieId == 1).ToList();

        Assert.Equal(42, drafts.Count);

        // Фильмы чередуются поровну, пока короткий прокат идёт (6 дней по 3 слота).
        Assert.Equal(9, shortMovieDrafts.Count);
        Assert.All(
            shortMovieDrafts,
            draft => Assert.True(DateOnly.FromDateTime(draft.StartTime) <= lastRentalDay));
        Assert.Contains(
            shortMovieDrafts,
            draft => draft.StartTime.Date == Today.AddDays(5));
        Assert.DoesNotContain(
            drafts,
            draft => draft.MovieId == 1 && draft.StartTime.Date >= Today.AddDays(6));
        Assert.Equal(33, drafts.Count(draft => draft.MovieId == 2));
    }

    // Фильм, прокат которого ещё не начался, не попадает в расписание раньше срока.
    [Fact]
    public void PlanUpcoming_ShouldNotScheduleMovie_BeforeRentalStarts()
    {
        var movie = CreateMovie(
            1,
            rentalStart: DateOnly.FromDateTime(Today.AddDays(4)),
            rentalEnd: DateOnly.FromDateTime(Today.AddDays(10)));

        var drafts = SchedulePlanner.PlanUpcoming(
            SingleHall,
            new[] { movie },
            Array.Empty<Session>(),
            Today,
            Morning);

        Assert.Equal(7 * 3, drafts.Count);
        Assert.All(drafts, draft => Assert.True(draft.StartTime.Date >= Today.AddDays(4)));
        Assert.All(drafts, draft => Assert.True(draft.StartTime.Date <= Today.AddDays(10)));
    }

    // Планирование не продлевает и не сдвигает даты проката.
    [Fact]
    public void PlanUpcoming_ShouldNotChangeRentalDates()
    {
        var movies = new[]
        {
            CreateMovie(1, rentalEnd: DateOnly.FromDateTime(Today.AddDays(5))),
            CreateMovie(2, rentalStart: DateOnly.FromDateTime(Today.AddDays(4)))
        };

        var rentalDates = movies
            .Select(movie => (movie.RentalStart, movie.RentalEnd))
            .ToArray();

        SchedulePlanner.PlanUpcoming(
            SingleHall,
            movies,
            Array.Empty<Session>(),
            Today,
            Morning);

        Assert.Equal(
            rentalDates,
            movies.Select(movie => (movie.RentalStart, movie.RentalEnd)).ToArray());
    }

    // Если все фильмы вышли из проката, расписание не дополняется.
    [Fact]
    public void PlanUpcoming_ShouldCreateNothing_WhenRentalOfAllMoviesHasEnded()
    {
        var movie = CreateMovie(
            1,
            rentalStart: new DateOnly(2026, 12, 1),
            rentalEnd: DateOnly.FromDateTime(Today.AddDays(2)));

        var drafts = SchedulePlanner.PlanUpcoming(
            SingleHall,
            new[] { movie },
            Array.Empty<Session>(),
            Today,
            Morning);

        Assert.Equal(3 * 3, drafts.Count);

        var later = SchedulePlanner.PlanUpcoming(
            SingleHall,
            new[] { movie },
            Array.Empty<Session>(),
            Today.AddDays(3),
            Today.AddDays(3).AddHours(6));

        Assert.Empty(later);
    }

    [Fact]
    public void PlanUpcoming_ShouldBuildScheduleForEachHall()
    {
        var drafts = SchedulePlanner.PlanUpcoming(
            new long[] { 1, 2 },
            new[] { CreateMovie(1) },
            Array.Empty<Session>(),
            Today,
            Morning);

        Assert.Equal(14 * 3, drafts.Count(draft => draft.HallId == 1));
        Assert.Equal(14 * 3, drafts.Count(draft => draft.HallId == 2));
    }
}
