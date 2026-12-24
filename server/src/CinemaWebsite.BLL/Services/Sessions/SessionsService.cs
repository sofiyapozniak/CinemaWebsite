using AutoMapper;
using CinemaWebsite.BLL.Models.Sessions;
using CinemaWebsite.DAL;
using CinemaWebsite.Data.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CinemaWebsite.BLL.Services.Sessions;

public class SessionsService : ISessionsService
{
    private readonly CinemaWebsiteDatabaseContext _context;
    private readonly IMapper _mapper;
    private readonly IValidator<SessionCreateRequest> _createValidator;
    private readonly IValidator<SessionUpdateRequest> _updateValidator;

    public SessionsService(
        CinemaWebsiteDatabaseContext context,
        IMapper mapper,
        IValidator<SessionCreateRequest> createValidator,
        IValidator<SessionUpdateRequest> updateValidator)
    {
        _context = context;
        _mapper = mapper;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<IReadOnlyList<SessionResponse>> GetAllAsync(
        bool includeCancelled = false,
        bool includePast = false,
        long? movieId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Sessions
            .AsNoTracking()
            .Include(x => x.Movie)
            .Include(x => x.Hall)
                .ThenInclude(x => x.Cinema)
            .AsQueryable();

        if (!includeCancelled)
        {
            query = query.Where(x => x.Status == "active");
        }

        // Публичная афиша показывает только сеансы, которые ещё не начались.
        if (!includePast)
        {
            var now = AppClock.Now;
            query = query.Where(x => x.StartTime > now);
        }

        if (movieId.HasValue)
        {
            query = query.Where(x => x.MovieId == movieId.Value);
        }

        var sessions = await query
            .OrderBy(x => x.StartTime)
            .ToListAsync(cancellationToken);

        return _mapper.Map<List<SessionResponse>>(sessions);
    }

    public async Task<SessionResponse?> GetByIdAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        var session = await _context.Sessions
            .AsNoTracking()
            .Include(x => x.Movie)
            .Include(x => x.Hall)
                .ThenInclude(x => x.Cinema)
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);

        return session == null
            ? null
            : _mapper.Map<SessionResponse>(session);
    }

    public async Task<SessionResponse> CreateAsync(
        SessionCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        await _createValidator.ValidateAndThrowAsync(
            request, cancellationToken);

        var movie = await _context.Movies
            .FirstOrDefaultAsync(
                x => x.Id == request.MovieId,
                cancellationToken);

        if (movie == null)
        {
            throw new KeyNotFoundException("Фильм не найден.");
        }

        var hall = await _context.Halls
            .Include(x => x.Cinema)
            .FirstOrDefaultAsync(
                x => x.Id == request.HallId,
                cancellationToken);

        if (hall == null)
        {
            throw new KeyNotFoundException("Зал не найден.");
        }

        ValidateMovieRentalPeriod(movie, request.StartTime);
        ValidateStartTime(request.StartTime);

        var endTime = request.StartTime.AddMinutes(movie.DurationMin);

        await EnsureNoOverlapAsync(
            request.HallId,
            request.StartTime,
            endTime,
            null,
            cancellationToken);

        var session = _mapper.Map<Session>(request);

        session.EndTime = endTime;
        session.Status = "active";
        session.Movie = movie;
        session.Hall = hall;

        await _context.Sessions.AddAsync(
            session, cancellationToken);

        await SaveSessionAsync(cancellationToken);

        return _mapper.Map<SessionResponse>(session);
    }

    public async Task<SessionResponse?> UpdateAsync(
        long id,
        SessionUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        await _updateValidator.ValidateAndThrowAsync(
            request, cancellationToken);

        await using var transaction = _context.Database.CurrentTransaction == null
            ? await _context.Database.BeginTransactionAsync(cancellationToken) : null;
        // Serialize administration with holds, purchases and refunds before checking tickets.
        await _context.Sessions.FromSqlInterpolated($"SELECT * FROM sessions WHERE id = {id} FOR UPDATE")
            .AsNoTracking().ToListAsync(cancellationToken);

        var session = await _context.Sessions
            .Include(x => x.Movie)
            .Include(x => x.Hall)
                .ThenInclude(x => x.Cinema)
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);

        if (session == null)
        {
            return null;
        }

        if (session.Status != "active")
        {
            throw new InvalidOperationException(
                "Нельзя редактировать отменённый сеанс.");
        }

        var hasTickets = await _context.Tickets
            .Where(CinemaWebsite.BLL.Services.Bookings.SeatHoldRules.OccupiesSeat(AppClock.Now))
            .AnyAsync(
                x => x.Status == "active" &&
                     x.Booking.SessionId == id,
                cancellationToken);

        if (hasTickets)
        {
            throw new InvalidOperationException(
                "Нельзя изменить сеанс, на который уже проданы билеты.");
        }

        var movie = await _context.Movies
            .FirstOrDefaultAsync(
                x => x.Id == request.MovieId,
                cancellationToken);

        if (movie == null)
        {
            throw new KeyNotFoundException("Фильм не найден.");
        }

        var hall = await _context.Halls
            .Include(x => x.Cinema)
            .FirstOrDefaultAsync(
                x => x.Id == request.HallId,
                cancellationToken);

        if (hall == null)
        {
            throw new KeyNotFoundException("Зал не найден.");
        }

        ValidateMovieRentalPeriod(movie, request.StartTime);
        ValidateStartTime(request.StartTime);

        var endTime = request.StartTime.AddMinutes(movie.DurationMin);

        await EnsureNoOverlapAsync(
            request.HallId,
            request.StartTime,
            endTime,
            id,
            cancellationToken);

        _mapper.Map(request, session);

        session.EndTime = endTime;
        session.Movie = movie;
        session.Hall = hall;

        await SaveSessionAsync(cancellationToken);
        if (transaction != null) await transaction.CommitAsync(cancellationToken);

        return _mapper.Map<SessionResponse>(session);
    }

    public async Task<bool> CancelAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = _context.Database.CurrentTransaction == null
            ? await _context.Database.BeginTransactionAsync(cancellationToken) : null;
        // Serialize administration with holds, purchases and refunds before checking tickets.
        await _context.Sessions.FromSqlInterpolated($"SELECT * FROM sessions WHERE id = {id} FOR UPDATE")
            .AsNoTracking().ToListAsync(cancellationToken);

        var session = await _context.Sessions
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);

        if (session == null)
        {
            return false;
        }

        if (session.Status == "cancelled")
        {
            throw new InvalidOperationException(
                "Сеанс уже отменён.");
        }

        var hasTickets = await _context.Tickets
            .Where(CinemaWebsite.BLL.Services.Bookings.SeatHoldRules.OccupiesSeat(AppClock.Now))
            .AnyAsync(
                x => x.Status == "active" &&
                     x.Booking.SessionId == id,
                cancellationToken);

        if (hasTickets)
        {
            throw new InvalidOperationException(
                "Нельзя отменить сеанс, на который уже проданы билеты. Сначала необходимо обработать заказы.");
        }

        session.Status = "cancelled";

        await SaveSessionAsync(cancellationToken);
        if (transaction != null) await transaction.CommitAsync(cancellationToken);

        return true;
    }

    private static void ValidateMovieRentalPeriod(
        Movie movie,
        DateTime startTime)
    {
        var sessionDate = DateOnly.FromDateTime(startTime);

        if (sessionDate < movie.RentalStart ||
            sessionDate > movie.RentalEnd)
        {
            throw new InvalidOperationException(
                "Дата сеанса должна входить в период проката фильма.");
        }
    }

    private static void ValidateStartTime(DateTime startTime)
    {
        if (startTime <= AppClock.Now)
        {
            throw new InvalidOperationException(
                "Нельзя создать сеанс на прошедшее время.");
        }
    }

    private async Task EnsureNoOverlapAsync(
        long hallId,
        DateTime startTime,
        DateTime endTime,
        long? excludedSessionId,
        CancellationToken cancellationToken)
    {
        var query = _context.Sessions.Where(x =>
            x.HallId == hallId &&
            x.Status == "active" &&
            x.StartTime < endTime &&
            x.EndTime > startTime);

        if (excludedSessionId.HasValue)
        {
            query = query.Where(
                x => x.Id != excludedSessionId.Value);
        }

        var hasOverlap = await query.AnyAsync(cancellationToken);

        if (hasOverlap)
        {
            throw new InvalidOperationException(
                "В выбранном зале уже есть сеанс на это время.");
        }
    }

    private async Task SaveSessionAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (IsOverlapException(exception))
        {
            throw new InvalidOperationException(
                "В выбранном зале уже есть пересекающийся сеанс.");
        }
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