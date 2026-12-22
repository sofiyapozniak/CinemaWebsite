using System.Data;
using CinemaWebsite.BLL.Models.Bookings;
using CinemaWebsite.Data.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CinemaWebsite.BLL.Services.Bookings;

public partial class BookingService
{
    private DateTime ServerNow => AppClock.FromUtc(_timeProvider.GetUtcNow().UtcDateTime);

    public async Task<SessionSeatsResponse> HoldAsync(long userId, BookingCreateRequest request, CancellationToken cancellationToken = default)
    {
        if (request.SeatIds == null || request.SessionId <= 0) throw new ArgumentException("Некорректный выбор мест.");
        if (request.SeatIds.Count > 0) await _validator.ValidateAndThrowAsync(request, cancellationToken);
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var session = await LockSessionAsync(request.SessionId, cancellationToken) ?? throw new KeyNotFoundException("Сеанс не найден.");
        var now = ServerNow;
        var reason = BookingRules.GetPurchaseBlockReason(session, now);
        if (reason != null) throw new InvalidOperationException(reason);
        await _context.Bookings.Where(x => x.SessionId == session.Id && x.Status == "pending" && x.ExpiresAt <= now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Status, "expired"), cancellationToken);
        var hold = await _context.Bookings.Include(x => x.Tickets)
            .FirstOrDefaultAsync(x => x.SessionId == session.Id && x.UserId == userId && x.Status == "pending" && x.ExpiresAt > now, cancellationToken);
        // A stale tab must not silently renew an expired hold.
        if (request.HoldBookingId.HasValue && hold?.Id != request.HoldBookingId)
            throw new InvalidOperationException("Удержание истекло. Обновите схему и выберите места заново.");
        var seats = await _context.Seats.Include(x => x.SeatType).Where(x => request.SeatIds.Contains(x.Id)).ToListAsync(cancellationToken);
        if (seats.Count != request.SeatIds.Count || seats.Any(x => x.HallId != session.HallId))
            throw new InvalidOperationException("Выбранные места не найдены в зале.");
        var occupied = await _context.Tickets.AsNoTracking().Include(x => x.Booking)
            .Where(x => x.Booking.SessionId == session.Id).Where(SeatHoldRules.OccupiesSeat(now)).ToListAsync(cancellationToken);
        SeatHoldRules.CheckAvailable(occupied, request.SeatIds, hold?.Id, now);
        if (hold == null && seats.Count > 0)
        {
            hold = SeatHoldRules.Create(userId, session.Id, now);
            _context.Bookings.Add(hold);
        }
        if (hold != null) SeatHoldRules.Select(hold, seats, session.BasePrice, now);
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetSessionSeatsAsync(session.Id, cancellationToken, userId);
    }
}
