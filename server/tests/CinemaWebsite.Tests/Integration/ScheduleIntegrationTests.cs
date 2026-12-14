using CinemaWebsite.BLL;
using CinemaWebsite.BLL.Models.Movies;
using CinemaWebsite.BLL.Services.Bookings;
using CinemaWebsite.BLL.Services.Sessions;
using CinemaWebsite.DAL;
using CinemaWebsite.DAL.Schema;
using CinemaWebsite.Data.Entities;
using CinemaWebsite.Tests.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CinemaWebsite.Tests.Integration;

public sealed class ScheduleIntegrationTests : PostgresTestBase
{
    public ScheduleIntegrationTests(PostgresFixture fixture)
        : base(fixture)
    {
    }

    // 12. Публичный фильтр: только будущие активные сеансы
    [PostgresFact]
    public async Task GetAllAsync_ShouldReturnOnlyFutureActiveSessions_ByDefault()
    {
        var past = await CreateSessionAsync(
            await NextPastStartAsync(),
            status: "active");

        var cancelled = await CreateSessionAsync(
            await NextFutureStartAsync(),
            status: "cancelled");

        var upcoming = await CreateSessionAsync(await NextFutureStartAsync());

        var publicSessions = await Sessions.GetAllAsync();

        Assert.Contains(publicSessions, x => x.Id == upcoming.Id);
        Assert.DoesNotContain(publicSessions, x => x.Id == past.Id);
        Assert.DoesNotContain(publicSessions, x => x.Id == cancelled.Id);
        Assert.All(publicSessions, x => Assert.Equal("active", x.Status));
        Assert.All(publicSessions, x => Assert.True(x.StartTime > AppClock.Now));

        // Администратор видит и прошедшие, и отменённые сеансы.
        var adminSessions = await Sessions.GetAllAsync(
            includeCancelled: true,
            includePast: true);

        Assert.Contains(adminSessions, x => x.Id == upcoming.Id);
        Assert.Contains(adminSessions, x => x.Id == past.Id);
        Assert.Contains(adminSessions, x => x.Id == cancelled.Id);

        // Фильтр по фильму.
        var movieSessions = await Sessions.GetAllAsync(movieId: upcoming.MovieId);

        Assert.Contains(movieSessions, x => x.Id == upcoming.Id);
        Assert.All(movieSessions, x => Assert.Equal(upcoming.MovieId, x.MovieId));
    }

    // Расписание заполняется на 14 дней и не дублируется при повторном запуске
    [PostgresFact]
    public async Task EnsureUpcomingSessions_ShouldCoverFourteenDays_AndBeIdempotent()
    {
        await EnsureMovieInRentalAsync();

        await Schedule.EnsureUpcomingSessionsAsync();

        var secondRun = await Schedule.EnsureUpcomingSessionsAsync();

        Assert.Equal(0, secondRun);

        await using var context = CreateContext();

        var hallIds = await context.Seats
            .AsNoTracking()
            .Select(x => x.HallId)
            .Distinct()
            .ToListAsync();

        var today = AppClock.Now.Date;

        // Со следующего дня каждый слот каждого зала занят сеансом.
        for (var day = 1; day < SchedulePlanner.DaysAhead; day++)
        {
            var date = today.AddDays(day);

            foreach (var hallId in hallIds)
            {
                foreach (var startTime in SchedulePlanner.StartTimes)
                {
                    var start = date.Add(startTime);

                    var isCovered = await context.Sessions.AnyAsync(x =>
                        x.HallId == hallId &&
                        x.StartTime <= start &&
                        x.EndTime > start);

                    Assert.True(
                        isCovered,
                        $"Нет сеанса в зале {hallId} на {start:dd.MM.yyyy HH:mm}");
                }
            }
        }
    }

    // Существующие сеансы не изменяются и не пересоздаются
    [PostgresFact]
    public async Task EnsureUpcomingSessions_ShouldNotChangeExistingSessions()
    {
        await EnsureMovieInRentalAsync();

        await Schedule.EnsureUpcomingSessionsAsync();

        long cancelledId;

        await using (var context = CreateContext())
        {
            // Отменяем один будущий сеанс тестового зала: расписание
            // не должно создавать его заново.
            var target = await context.Sessions
                .Where(x =>
                    x.Hall.Name == PostgresFixture.TestHallName &&
                    x.Status == "active" &&
                    x.StartTime > AppClock.Now.AddDays(1))
                .OrderBy(x => x.StartTime)
                .FirstAsync();

            cancelledId = target.Id;

            await context.Sessions
                .Where(x => x.Id == target.Id)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(x => x.Status, "cancelled"));
        }

        List<(long Id, DateTime Start, DateTime End, string Status, decimal Price, long MovieId)> before;

        await using (var context = CreateContext())
        {
            before = (await context.Sessions
                    .AsNoTracking()
                    .OrderBy(x => x.Id)
                    .Select(x => new ValueTuple<long, DateTime, DateTime, string, decimal, long>(
                        x.Id, x.StartTime, x.EndTime, x.Status, x.BasePrice, x.MovieId))
                    .ToListAsync())
                .Select(item => (item.Item1, item.Item2, item.Item3, item.Item4, item.Item5, item.Item6))
                .ToList();
        }

        await Schedule.EnsureUpcomingSessionsAsync();

        await using (var context = CreateContext())
        {
            var after = (await context.Sessions
                    .AsNoTracking()
                    .OrderBy(x => x.Id)
                    .Select(x => new ValueTuple<long, DateTime, DateTime, string, decimal, long>(
                        x.Id, x.StartTime, x.EndTime, x.Status, x.BasePrice, x.MovieId))
                    .ToListAsync())
                .Select(item => (item.Item1, item.Item2, item.Item3, item.Item4, item.Item5, item.Item6))
                .ToList();

            Assert.True(after.Count >= before.Count);
            Assert.All(before, session => Assert.Contains(session, after));

            var cancelledSession = after.Single(session => session.Item1 == cancelledId);

            var cancelledHallId = await context.Sessions
                .Where(x => x.Id == cancelledId)
                .Select(x => x.HallId)
                .SingleAsync();

            // В слоте отменённого сеанса не появился новый сеанс.
            var isRecreated = await context.Sessions.AnyAsync(x =>
                x.HallId == cancelledHallId &&
                x.Id != cancelledId &&
                x.StartTime < cancelledSession.Item3 &&
                x.EndTime > cancelledSession.Item2);

            Assert.False(isRecreated);

            // Отменённый сеанс возвращается в расписание: его слот остался
            // свободным, поэтому повторные запуски теста не расходуют сеансы.
            await context.Sessions
                .Where(x => x.Id == cancelledId)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(x => x.Status, "active"));
        }
    }

    // SQL-скрипт расписания не дублирует сеансы, если расписание уже есть
    [PostgresFact]
    public async Task SeedSessionsScript_ShouldNotDuplicateSessions_WhenScheduleExists()
    {
        await EnsureMovieInRentalAsync();

        await Schedule.EnsureUpcomingSessionsAsync();

        var before = await CountSessionsAsync();

        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);

        await connection.OpenAsync();
        await PostgresFixture.ExecuteScriptAsync(connection, "03_seed_sessions.sql");

        Assert.Equal(before, await CountSessionsAsync());
    }

    // Обновление схемы можно применять многократно; статус билета ограничен
    [PostgresFact]
    public async Task SchemaUpdates_ShouldBeIdempotent_AndKeepTicketStatusConstrained()
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            await using var context = CreateContext();

            await SchemaUpdates.ApplyAsync(context);
        }

        await using (var connection = new NpgsqlConnection(Fixture.ConnectionString))
        {
            await connection.OpenAsync();

            await using var columnCommand = new NpgsqlCommand(
                "SELECT count(*) FROM information_schema.columns " +
                "WHERE table_schema = 'public' AND table_name = 'tickets' " +
                "AND column_name = 'status'",
                connection);

            Assert.Equal(1L, (long)(await columnCommand.ExecuteScalarAsync())!);

            await using var constraintCommand = new NpgsqlCommand(
                "SELECT count(*) FROM pg_constraint " +
                "WHERE conname = 'tickets_status_check' " +
                "AND conrelid = 'public.tickets'::regclass",
                connection);

            Assert.Equal(1L, (long)(await constraintCommand.ExecuteScalarAsync())!);
        }

        var user = await CreateUserAsync();
        var session = await CreateSessionAsync(await NextFutureStartAsync());
        var seat = await GetTestSeatAsync(1, 1);

        var booking = await Bookings.PurchaseAsync(
            user.Id,
            new BLL.Models.Bookings.BookingCreateRequest
            {
                SessionId = session.Id,
                SeatIds = { seat.Id }
            });

        await using var updateContext = CreateContext();

        // База не принимает статус вне списка active / refunded.
        await Assert.ThrowsAsync<PostgresException>(
            () => updateContext.Tickets
                .Where(x => x.Id == booking.Tickets[0].Id)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(x => x.Status, "unknown")));
    }

    // Администратор добавил фильм с ограниченным прокатом: расписание
    // дополняется сеансами только на дни проката, новый фильм попадает
    // в расписание автоматически, а даты проката никто не продлевает.
    // Сценарий выполняется в транзакции и откатывается: после теста
    // в базе не остаётся ни зала, ни фильма, ни сеансов.
    [PostgresFact]
    public async Task EnsureUpcomingSessions_ShouldScheduleNewMovie_OnlyDuringRental()
    {
        await EnsureMovieInRentalAsync();

        var today = DateOnly.FromDateTime(AppClock.Now);
        var rentalEnd = today.AddDays(5);

        await using var transaction = await Context.Database.BeginTransactionAsync();

        var hall = new Hall
        {
            CinemaId = await Context.Cinemas.Select(x => x.Id).FirstAsync(),
            Name = "Зал проката " + Guid.NewGuid().ToString("N")
        };

        var seatType = await Context.SeatTypes.OrderBy(x => x.Id).FirstAsync();

        Context.Halls.Add(hall);

        Context.Seats.Add(new Seat
        {
            Hall = hall,
            SeatTypeId = seatType.Id,
            RowNumber = 1,
            SeatNumber = 1
        });

        await Context.SaveChangesAsync();

        // Фильм добавляется так же, как из админ-панели.
        var movie = await Movies.CreateAsync(new MovieCreateRequest
        {
            Title = "Тестовый прокат " + Guid.NewGuid().ToString("N"),
            DurationMin = 100,
            AgeRating = "12+",
            Poster = TestFormFile.Create(
                "poster.png",
                "image/png",
                TicketSamples.TinyPng()),
            RentalStart = today.AddDays(-1),
            RentalEnd = rentalEnd
        });

        var moviesBefore = await GetRentalDatesAsync();
        var otherHallSessionsBefore = await GetTestHallSessionsAsync();

        var created = await Schedule.EnsureUpcomingSessionsAsync();

        Assert.True(created > 0);

        // Повторный запуск ничего не добавляет.
        Assert.Equal(0, await Schedule.EnsureUpcomingSessionsAsync());

        var hallSessions = await Context.Sessions
            .AsNoTracking()
            .Where(x => x.HallId == hall.Id)
            .ToListAsync();

        var movies = await Context.Movies
            .AsNoTracking()
            .ToDictionaryAsync(x => x.Id);

        Assert.NotEmpty(hallSessions);

        // Каждый сеанс — фильм, который находится в прокате на дату сеанса.
        Assert.All(hallSessions, session =>
        {
            var sessionMovie = movies[session.MovieId];
            var date = DateOnly.FromDateTime(session.StartTime);

            Assert.True(
                date >= sessionMovie.RentalStart && date <= sessionMovie.RentalEnd,
                $"Сеанс фильма «{sessionMovie.Title}» на {date:dd.MM.yyyy} " +
                $"вне проката {sessionMovie.RentalStart:dd.MM.yyyy}–" +
                $"{sessionMovie.RentalEnd:dd.MM.yyyy}.");
        });

        // Новый фильм попал в расписание без ручных действий.
        var newMovieSessions = hallSessions
            .Where(x => x.MovieId == movie.Id)
            .ToList();

        Assert.NotEmpty(newMovieSessions);
        Assert.All(
            newMovieSessions,
            session => Assert.True(
                DateOnly.FromDateTime(session.StartTime) <= rentalEnd,
                "После окончания проката создан сеанс фильма."));

        // После окончания проката слоты заняты другими фильмами.
        var daysAfterRental = Enumerable
            .Range(rentalEnd.DayNumber - today.DayNumber + 1, SchedulePlanner.DaysAhead)
            .Select(offset => today.AddDays(offset))
            .Where(date => date < today.AddDays(SchedulePlanner.DaysAhead))
            .ToList();

        Assert.NotEmpty(daysAfterRental);

        foreach (var date in daysAfterRental)
        {
            foreach (var startTime in SchedulePlanner.StartTimes)
            {
                var start = date.ToDateTime(TimeOnly.MinValue).Add(startTime);

                Assert.Contains(
                    hallSessions,
                    session => session.StartTime <= start && session.EndTime > start);
            }
        }

        Assert.DoesNotContain(
            hallSessions,
            session => session.MovieId == movie.Id &&
                        DateOnly.FromDateTime(session.StartTime) > rentalEnd);

        // Даты проката фильмов не изменились.
        Assert.Equal(moviesBefore, await GetRentalDatesAsync());

        // Сеансы других залов не изменились.
        Assert.Equal(otherHallSessionsBefore, await GetTestHallSessionsAsync());

        await transaction.RollbackAsync();

        // После отката в базе ничего не осталось.
        await using var checkContext = CreateContext();

        Assert.False(await checkContext.Halls.AnyAsync(x => x.Name == hall.Name));
        Assert.False(await checkContext.Movies.AnyAsync(x => x.Id == movie.Id));
        Assert.False(await checkContext.Sessions.AnyAsync(x => x.HallId == hall.Id));
    }

    // Если ни один фильм не в прокате, расписание не дополняется.
    // Часы переводятся на дату за пределами проката всех фильмов базы.
    [PostgresFact]
    public async Task EnsureUpcomingSessions_ShouldCreateNothing_WhenNoMovieIsInRental()
    {
        var clock = new TestClock();

        clock.SetUtcNow(new DateTimeOffset(2040, 1, 1, 0, 30, 0, TimeSpan.Zero));

        using var scope = Fixture.CreateScope(
            (services, _) => services.AddSingleton<TimeProvider>(clock));

        var schedule = scope.ServiceProvider.GetRequiredService<IScheduleService>();

        var before = await CountSessionsAsync();

        Assert.Equal(0, await schedule.EnsureUpcomingSessionsAsync());
        Assert.Equal(before, await CountSessionsAsync());
    }

    // На эту дату в прокате только один фильм: сеансы создаются только для
    // него и только в дни проката (в транзакции с откатом).
    [PostgresFact]
    public async Task EnsureUpcomingSessions_ShouldUseOnlyMovieInRental_OnGivenDate()
    {
        var clock = new TestClock();

        // 00:30 UTC = 03:30 по времени кинотеатра: доступны все три слота дня.
        clock.SetUtcNow(new DateTimeOffset(2040, 1, 1, 0, 30, 0, TimeSpan.Zero));

        using var scope = Fixture.CreateScope(
            (services, _) => services.AddSingleton<TimeProvider>(clock));

        var context = scope.ServiceProvider
            .GetRequiredService<CinemaWebsiteDatabaseContext>();

        var schedule = scope.ServiceProvider.GetRequiredService<IScheduleService>();

        await using var transaction = await context.Database.BeginTransactionAsync();

        var rentalStart = new DateOnly(2040, 1, 1);
        var rentalEnd = new DateOnly(2040, 1, 10);

        context.Movies.Add(new Movie
        {
            Title = "Будущий прокат " + Guid.NewGuid().ToString("N"),
            DurationMin = 120,
            AgeRating = "12+",
            PosterUrl = "/posters/none.jpg",
            RentalStart = rentalStart,
            RentalEnd = rentalEnd
        });

        await context.SaveChangesAsync();

        var movieId = await context.Movies
            .Where(x => x.RentalStart == rentalStart)
            .Select(x => x.Id)
            .SingleAsync();

        var created = await schedule.EnsureUpcomingSessionsAsync();

        Assert.True(created > 0);

        var sessions = await context.Sessions
            .AsNoTracking()
            .Where(x => x.StartTime >= new DateTime(2040, 1, 1))
            .ToListAsync();

        Assert.Equal(created, sessions.Count);
        Assert.All(sessions, session => Assert.Equal(movieId, session.MovieId));
        Assert.All(
            sessions,
            session => Assert.True(
                DateOnly.FromDateTime(session.StartTime) <= rentalEnd,
                "Сеанс создан на день после окончания проката."));
        Assert.Contains(
            sessions,
            session => DateOnly.FromDateTime(session.StartTime) == rentalEnd);

        // В каждом зале с местами заняты все слоты всех десяти дней проката.
        var hallsWithSeats = await context.Seats
            .Select(x => x.HallId)
            .Distinct()
            .CountAsync();

        Assert.Equal(hallsWithSeats * 10 * SchedulePlanner.StartTimes.Length, created);

        await transaction.RollbackAsync();

        // После отката в базе ничего не осталось.
        await using var checkContext = CreateContext();

        Assert.False(await checkContext.Movies.AnyAsync(x => x.RentalStart == rentalStart));
        Assert.False(await checkContext.Sessions.AnyAsync(x => x.StartTime.Year >= 2040));
    }

    // Два экземпляра API запускают планировщик одновременно (например, при
    // перезапуске контейнера): сеансы не дублируются. Конфликт создаётся
    // намеренно — первая транзакция держит незафиксированные сеансы, пока
    // второй экземпляр пытается вставить те же.
    [PostgresFact]
    public async Task EnsureUpcomingSessions_ShouldNotCreateDuplicates_WhenTwoInstancesRunInParallel()
    {
        var hall = await CreateHallAsync(
            "Зал параллельного запуска " + Guid.NewGuid().ToString("N"));

        using var firstScope = Fixture.CreateScope();
        using var secondScope = Fixture.CreateScope();

        var firstContext = firstScope.ServiceProvider
            .GetRequiredService<CinemaWebsiteDatabaseContext>();

        var firstSchedule = firstScope.ServiceProvider.GetRequiredService<IScheduleService>();
        var secondSchedule = secondScope.ServiceProvider.GetRequiredService<IScheduleService>();

        await using var firstTransaction = await firstContext.Database
            .BeginTransactionAsync();

        var created = await firstSchedule.EnsureUpcomingSessionsAsync();

        Assert.True(created > 0);

        var firstBackend = await GetBackendPidAsync(firstContext);

        var secondRun = Task.Run(() => secondSchedule.EnsureUpcomingSessionsAsync());

        try
        {
            // Второй экземпляр ждёт первую транзакцию на исключающем ограничении.
            await WaitForDatabaseLockWaitAsync(firstBackend);

            Assert.False(secondRun.IsCompleted);
        }
        finally
        {
            await firstTransaction.CommitAsync();
        }

        // После фиксации первой транзакции второй экземпляр получил отказ
        // базы и не добавил ни одного дубликата.
        Assert.Equal(0, await secondRun.WaitAsync(TimeSpan.FromSeconds(60)));

        await using var context = CreateContext();

        var hallSessions = await context.Sessions
            .AsNoTracking()
            .Where(x => x.HallId == hall.Id)
            .ToListAsync();

        var now = AppClock.Now;
        var expectedCount = SchedulePlanner.StartTimes.Length * SchedulePlanner.DaysAhead;

        for (var day = 0; day < SchedulePlanner.DaysAhead; day++)
        {
            for (var slot = 0; slot < SchedulePlanner.StartTimes.Length; slot++)
            {
                var start = now.Date.AddDays(day).Add(SchedulePlanner.StartTimes[slot]);

                if (start <= now + SchedulePlanner.MinimumLeadTime)
                {
                    expectedCount--;
                }
            }
        }

        Assert.Equal(expectedCount, hallSessions.Count);
        Assert.Equal(
            expectedCount,
            hallSessions.Select(session => session.StartTime).Distinct().Count());
        Assert.All(hallSessions, session => Assert.Equal("active", session.Status));

        // Повторный запуск уже ничего не добавляет.
        Assert.Equal(0, await Schedule.EnsureUpcomingSessionsAsync());
    }

    // Новые колонки на месте, и база не даёт двум билетам один код проверки.
    [PostgresFact]
    public async Task Schema_ShouldHaveTicketAndAvatarColumns_AndUniqueVerificationCodes()
    {
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);

        await connection.OpenAsync();

        var expectedColumns = new[]
        {
            ("users", "avatar_url"),
            ("tickets", "verification_code"),
            ("bookings", "ticket_email_sent_at")
        };

        foreach (var (table, column) in expectedColumns)
        {
            await using var command = new NpgsqlCommand(
                "SELECT count(*) FROM information_schema.columns " +
                "WHERE table_schema = 'public' AND table_name = @table " +
                "AND column_name = @column",
                connection);

            command.Parameters.AddWithValue("table", table);
            command.Parameters.AddWithValue("column", column);

            var columnExists = (long)(await command.ExecuteScalarAsync())!;

            Assert.True(columnExists == 1L, $"Нет колонки {table}.{column}.");
        }

        var firstBooking = await PurchaseInNewSessionAsync();
        var secondBooking = await PurchaseInNewSessionAsync();

        await using var updateContext = CreateContext();

        var firstCode = await updateContext.Tickets
            .Where(x => x.Id == firstBooking.Tickets[0].Id)
            .Select(x => x.VerificationCode!)
            .SingleAsync();

        var exception = await Assert.ThrowsAsync<PostgresException>(
            () => updateContext.Tickets
                .Where(x => x.Id == secondBooking.Tickets[0].Id)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(x => x.VerificationCode, firstCode)));

        Assert.Equal("23505", exception.SqlState);
    }

    private async Task<BLL.Models.Bookings.BookingResponse> PurchaseInNewSessionAsync()
    {
        var user = await CreateUserAsync();
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var seat = await GetTestSeatAsync(1, 1);

        return await Bookings.PurchaseAsync(
            user.Id,
            new BLL.Models.Bookings.BookingCreateRequest
            {
                SessionId = session.Id,
                SeatIds = { seat.Id }
            });
    }

    private async Task<List<(long Id, DateOnly Start, DateOnly End)>> GetRentalDatesAsync()
    {
        var items = await Context.Movies
            .AsNoTracking()
            .OrderBy(x => x.Id)
            .Select(x => new ValueTuple<long, DateOnly, DateOnly>(
                x.Id, x.RentalStart, x.RentalEnd))
            .ToListAsync();

        return items.Select(item => (item.Item1, item.Item2, item.Item3)).ToList();
    }

    private async Task<List<(long Id, DateTime Start, DateTime End, string Status, decimal Price, long MovieId)>>
        GetTestHallSessionsAsync()
    {
        var items = await Context.Sessions
            .AsNoTracking()
            .Where(x => x.Hall.Name == PostgresFixture.TestHallName)
            .OrderBy(x => x.Id)
            .Select(x => new ValueTuple<long, DateTime, DateTime, string, decimal, long>(
                x.Id, x.StartTime, x.EndTime, x.Status, x.BasePrice, x.MovieId))
            .ToListAsync();

        return items
            .Select(item => (item.Item1, item.Item2, item.Item3, item.Item4, item.Item5, item.Item6))
            .ToList();
    }

    private static async Task<int> GetBackendPidAsync(CinemaWebsiteDatabaseContext context)
    {
        var connection = context.Database.GetDbConnection();

        await using var command = connection.CreateCommand();

        command.CommandText = "SELECT pg_backend_pid()";

        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    // Ждёт, пока другое подключение к базе не начнёт ждать блокировку.
    private async Task WaitForDatabaseLockWaitAsync(int exceptBackendId)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);

        while (DateTime.UtcNow < deadline)
        {
            await using var connection = new NpgsqlConnection(Fixture.ConnectionString);

            await connection.OpenAsync();

            await using var command = new NpgsqlCommand(
                "SELECT count(*) FROM pg_stat_activity " +
                "WHERE datname = current_database() " +
                "AND wait_event_type = 'Lock' " +
                "AND pid <> @backend",
                connection);

            command.Parameters.AddWithValue("backend", exceptBackendId);

            if ((long)(await command.ExecuteScalarAsync())! > 0)
            {
                return;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException(
            "Второй экземпляр планировщика не дошёл до конфликта с первым.");
    }

    private async Task EnsureMovieInRentalAsync()
    {
        await using var context = CreateContext();

        var today = DateOnly.FromDateTime(AppClock.Now);
        var horizon = DateOnly.FromDateTime(
            AppClock.Now.AddDays(SchedulePlanner.DaysAhead));

        var hasMovie = await context.Movies.AnyAsync(x =>
            x.RentalStart <= today &&
            x.RentalEnd >= horizon);

        if (hasMovie)
        {
            return;
        }

        context.Movies.Add(new Movie
        {
            Title = $"Тестовый фильм {Guid.NewGuid():N}",
            DurationMin = 120,
            AgeRating = "12+",
            PosterUrl = "/posters/ebenezer.jpg",
            RentalStart = today.AddDays(-1),
            RentalEnd = today.AddYears(5)
        });

        await context.SaveChangesAsync();
    }

    private async Task<long> CountSessionsAsync()
    {
        await using var context = CreateContext();

        return await context.Sessions.LongCountAsync();
    }
}
