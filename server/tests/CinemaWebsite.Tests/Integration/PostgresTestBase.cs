using CinemaWebsite.BLL.Services.Bookings;
using CinemaWebsite.BLL.Services.Movies;
using CinemaWebsite.BLL.Services.Sessions;
using CinemaWebsite.BLL.Services.Users;
using CinemaWebsite.DAL;
using CinemaWebsite.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CinemaWebsite.Tests.Integration;

/// <summary>
/// База для интеграционных тестов: область с сервисами проекта
/// и помощники для подготовки тестовых данных в тестовом зале.
/// </summary>
[Collection(PostgresCollection.Name)]
public abstract class PostgresTestBase : IDisposable
{
    private readonly AsyncServiceScope _scope;

    protected PostgresTestBase(PostgresFixture fixture)
    {
        Fixture = fixture;
        _scope = fixture.CreateScope();
    }

    protected PostgresFixture Fixture { get; }

    protected CinemaWebsiteDatabaseContext Context =>
        _scope.ServiceProvider.GetRequiredService<CinemaWebsiteDatabaseContext>();

    protected IBookingService Bookings =>
        _scope.ServiceProvider.GetRequiredService<IBookingService>();

    protected ISessionsService Sessions =>
        _scope.ServiceProvider.GetRequiredService<ISessionsService>();

    protected IScheduleService Schedule =>
        _scope.ServiceProvider.GetRequiredService<IScheduleService>();

    protected IProfileService Profile =>
        _scope.ServiceProvider.GetRequiredService<IProfileService>();

    protected IAvatarService Avatars =>
        _scope.ServiceProvider.GetRequiredService<IAvatarService>();

    protected IMoviesService Movies =>
        _scope.ServiceProvider.GetRequiredService<IMoviesService>();

    public void Dispose()
    {
        _scope.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    protected CinemaWebsiteDatabaseContext CreateContext()
    {
        return Fixture.CreateContext();
    }

    protected async Task<User> CreateUserAsync(decimal balance = 100m)
    {
        await using var context = CreateContext();

        var role = await context.Roles.SingleAsync(x => x.Name == "user");

        var user = new User
        {
            RoleId = role.Id,
            FirstName = "Тест",
            LastName = "Пользователь",
            Email = $"{Guid.NewGuid():N}@gmail.com",
            PasswordHash = "integration-test",
            Balance = balance,
            // Колонки времени в схеме без зоны: Npgsql требует Kind=Unspecified.
            CreatedAt = DateTime.SpecifyKind(
                DateTime.UnixEpoch,
                DateTimeKind.Unspecified)
        };

        context.Users.Add(user);
        await context.SaveChangesAsync();

        return user;
    }

    protected async Task<Session> CreateSessionAsync(
        DateTime start,
        decimal basePrice = 10m,
        string status = "active")
    {
        await using var context = CreateContext();

        var movie = await context.Movies.OrderBy(x => x.Id).FirstAsync();
        var hall = await context.Halls
            .SingleAsync(x => x.Name == PostgresFixture.TestHallName);

        var session = new Session
        {
            MovieId = movie.Id,
            HallId = hall.Id,
            StartTime = start,
            EndTime = start.AddHours(2),
            BasePrice = basePrice,
            Status = status
        };

        context.Sessions.Add(session);
        await context.SaveChangesAsync();

        return session;
    }

    // Новый зал с одним рядом мест. Используется тестами расписания:
    // у нового зала все слоты свободны. Имя содержит уникальную часть,
    // поэтому залы разных запусков не пересекаются.
    protected async Task<Hall> CreateHallAsync(string name, int seats = 1)
    {
        await using var context = CreateContext();

        var cinema = await context.Cinemas.FirstAsync();
        var seatType = await context.SeatTypes.OrderBy(x => x.Id).FirstAsync();

        var hall = new Hall { CinemaId = cinema.Id, Name = name };

        context.Halls.Add(hall);

        for (var number = 1; number <= seats; number++)
        {
            context.Seats.Add(new Seat
            {
                Hall = hall,
                SeatTypeId = seatType.Id,
                RowNumber = 1,
                SeatNumber = number
            });
        }

        await context.SaveChangesAsync();

        return hall;
    }

    protected async Task<Seat> GetTestSeatAsync(int row, int number)
    {
        await using var context = CreateContext();

        return await context.Seats
            .AsNoTracking()
            .Where(x =>
                x.Hall.Name == PostgresFixture.TestHallName &&
                x.RowNumber == row &&
                x.SeatNumber == number)
            .SingleAsync();
    }

    // Время после всех существующих сеансов: уникально между запусками тестов.
    protected async Task<DateTime> NextFutureStartAsync()
    {
        await using var context = CreateContext();

        var last = await context.Sessions
            .Where(x => x.Hall.Name == PostgresFixture.TestHallName)
            .MaxAsync(x => (DateTime?)x.StartTime)
            ?? new DateTime(2035, 1, 1, 10, 0, 0);

        return last.Date.AddDays(1).AddHours(22);
    }

    // Время раньше всех существующих сеансов: прошедший сеанс.
    protected async Task<DateTime> NextPastStartAsync()
    {
        await using var context = CreateContext();

        var first = await context.Sessions
            .Where(x => x.Hall.Name == PostgresFixture.TestHallName)
            .MinAsync(x => (DateTime?)x.StartTime)
            ?? new DateTime(2000, 1, 1, 10, 0, 0);

        return first.Date.AddDays(-1).AddHours(10);
    }

    // Переносит сеанс на заданное время. Затрагивает только тестовый зал:
    // пересекающиеся сеансы этого зала отменяются, чтобы не нарушить
    // исключающее ограничение расписания.
    protected async Task MoveSessionAsync(long sessionId, DateTime start)
    {
        await using var context = CreateContext();

        var hallId = await context.Sessions
            .Where(x => x.Id == sessionId)
            .Select(x => x.HallId)
            .SingleAsync();

        var end = start.AddHours(2);

        await context.Sessions
            .Where(x =>
                x.Id != sessionId &&
                x.HallId == hallId &&
                x.Status == "active" &&
                x.StartTime < end &&
                x.EndTime > start)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(x => x.Status, "cancelled"));

        await context.Sessions
            .Where(x => x.Id == sessionId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.StartTime, start)
                .SetProperty(x => x.EndTime, end));
    }

    protected async Task<decimal> GetBalanceAsync(long userId)
    {
        await using var context = CreateContext();

        return await context.Users
            .AsNoTracking()
            .Where(x => x.Id == userId)
            .Select(x => x.Balance)
            .SingleAsync();
    }

    protected async Task<List<Transaction>> GetTransactionsAsync(long userId)
    {
        await using var context = CreateContext();

        return await context.Transactions
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .OrderBy(x => x.Id)
            .ToListAsync();
    }

    protected async Task<List<Booking>> GetBookingsAsync(long userId)
    {
        await using var context = CreateContext();

        return await context.Bookings
            .AsNoTracking()
            .Include(x => x.Tickets)
            .Where(x => x.UserId == userId)
            .ToListAsync();
    }
}
