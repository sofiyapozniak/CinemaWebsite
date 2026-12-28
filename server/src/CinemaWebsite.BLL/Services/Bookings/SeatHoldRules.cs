using System.Linq.Expressions;
using CinemaWebsite.Data.Entities;

namespace CinemaWebsite.BLL.Services.Bookings;

public static class SeatHoldRules
{
    public static bool IsLive(Booking booking, DateTime now) =>
        booking.Status == "pending" && booking.ExpiresAt > now;

    public static Expression<Func<Ticket, bool>> OccupiesSeat(DateTime now) => ticket =>
        ticket.Status == "active" && (ticket.Booking.Status == "paid" ||
            (ticket.Booking.Status == "pending" && ticket.Booking.ExpiresAt > now));

    public static Booking Create(long userId, long sessionId, DateTime now) => new()
    {
        UserId = userId, SessionId = sessionId, Status = "pending",
        CreatedAt = now, ExpiresAt = now.AddMinutes(5)
    };

    public static void CheckAvailable(IEnumerable<Ticket> tickets, IEnumerable<long> selected, long? ownBookingId, DateTime now)
    {
        var ids = selected.ToHashSet();
        var occupies = OccupiesSeat(now).Compile();
        if (tickets.Any(ticket => ids.Contains(ticket.SeatId) && ticket.BookingId != ownBookingId && occupies(ticket)))
            throw new InvalidOperationException("Одно или несколько мест уже удерживаются или проданы. Обновите схему зала.");
    }

    public static void CheckPurchase(Booking booking, long userId, long sessionId, IEnumerable<long> seatIds, DateTime now)
    {
        if (booking.UserId != userId || booking.SessionId != sessionId || !IsLive(booking, now) ||
            !booking.Tickets.Where(x => x.Status == "active").Select(x => x.SeatId).ToHashSet().SetEquals(seatIds))
            throw new InvalidOperationException("Удержание истекло или выбор мест изменился. Выберите места заново.");
    }

    public static void Select(Booking booking, IReadOnlyList<Seat> seats, decimal basePrice, DateTime now)
    {
        if (!IsLive(booking, now)) throw new InvalidOperationException("Удержание истекло.");
        foreach (var ticket in booking.Tickets) ticket.Status = "refunded";
        foreach (var seat in seats)
        {
            var ticket = booking.Tickets.FirstOrDefault(x => x.SeatId == seat.Id);
            if (ticket == null)
            {
                ticket = new Ticket { SeatId = seat.Id, Booking = booking, BookingId = booking.Id };
                booking.Tickets.Add(ticket);
            }
            ticket.Status = "active";
            ticket.Price = TicketPrice.Calculate(basePrice, seat.SeatType.PriceCoefficient);
        }
        // ExpiresAt deliberately remains unchanged, even after deselecting every seat.
    }
}
