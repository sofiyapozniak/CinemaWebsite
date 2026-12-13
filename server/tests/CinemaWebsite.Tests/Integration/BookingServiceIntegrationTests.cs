using CinemaWebsite.BLL;
using CinemaWebsite.BLL.Models.Bookings;
using CinemaWebsite.BLL.Models.Users;
using CinemaWebsite.BLL.Services.Bookings;
using CinemaWebsite.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CinemaWebsite.Tests.Integration;

public sealed class BookingServiceIntegrationTests : PostgresTestBase
{
    public BookingServiceIntegrationTests(PostgresFixture fixture)
        : base(fixture)
    {
    }

    // 1. Успешная покупка одного билета
    [PostgresFact]
    public async Task Purchase_ShouldCreatePaidBookingTicketAndTransaction()
    {
        var user = await CreateUserAsync(100m);
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var seat = await GetTestSeatAsync(1, 1);

        var booking = await Bookings.PurchaseAsync(
            user.Id,
            new BookingCreateRequest
            {
                SessionId = session.Id,
                SeatIds = { seat.Id }
            });

        Assert.Equal(10.00m, booking.TotalAmount);
        Assert.Equal(90.00m, booking.Balance);

        var ticket = Assert.Single(booking.Tickets);

        Assert.Equal("active", ticket.Status);
        Assert.Equal(1, ticket.RowNumber);
        Assert.Equal(1, ticket.SeatNumber);
        Assert.Equal(10.00m, ticket.Price);
        Assert.StartsWith("CW-", ticket.Number);

        var dbBooking = Assert.Single(await GetBookingsAsync(user.Id));

        Assert.Equal("paid", dbBooking.Status);
        Assert.Equal(user.Id, dbBooking.UserId);
        Assert.Equal(session.Id, dbBooking.SessionId);
        Assert.Equal("active", Assert.Single(dbBooking.Tickets).Status);

        var transaction = Assert.Single(await GetTransactionsAsync(user.Id));

        Assert.Equal("purchase", transaction.Type);
        Assert.Equal(10.00m, transaction.Amount);
        Assert.Equal(dbBooking.Id, transaction.BookingId);

        Assert.Equal(90.00m, await GetBalanceAsync(user.Id));
    }

    // 2. Покупка нескольких билетов с учётом коэффициентов типов мест
    [PostgresFact]
    public async Task Purchase_ShouldChargeAccordingToSeatTypes_ForSeveralSeats()
    {
        var user = await CreateUserAsync(100m);
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);

        var standard = await GetTestSeatAsync(1, 1);
        var comfort = await GetTestSeatAsync(2, 1);
        var vip = await GetTestSeatAsync(3, 1);

        var booking = await Bookings.PurchaseAsync(
            user.Id,
            new BookingCreateRequest
            {
                SessionId = session.Id,
                SeatIds = { standard.Id, comfort.Id, vip.Id }
            });

        Assert.Equal(3, booking.Tickets.Count);
        Assert.Equal(37.00m, booking.TotalAmount);
        Assert.Equal(63.00m, booking.Balance);

        Assert.Equal(10.00m, booking.Tickets.Single(x => x.RowNumber == 1).Price);
        Assert.Equal(12.00m, booking.Tickets.Single(x => x.RowNumber == 2).Price);
        Assert.Equal(15.00m, booking.Tickets.Single(x => x.RowNumber == 3).Price);
        Assert.Equal(63.00m, await GetBalanceAsync(user.Id));
    }

    // 3. Недостаточный баланс: операция целиком отклоняется
    [PostgresFact]
    public async Task Purchase_ShouldReject_WhenBalanceIsInsufficient_AndLeaveDataUnchanged()
    {
        var user = await CreateUserAsync(20m);
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 15m);
        var first = await GetTestSeatAsync(1, 1);
        var second = await GetTestSeatAsync(1, 2);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Bookings.PurchaseAsync(
                user.Id,
                new BookingCreateRequest
                {
                    SessionId = session.Id,
                    SeatIds = { first.Id, second.Id }
                }));

        Assert.Contains("Недостаточно средств", exception.Message);
        Assert.Equal(20.00m, await GetBalanceAsync(user.Id));
        Assert.Empty(await GetBookingsAsync(user.Id));
        Assert.Empty(await GetTransactionsAsync(user.Id));

        // Место не забронировано и доступно другому покупателю.
        var richUser = await CreateUserAsync(100m);

        var booking = await Bookings.PurchaseAsync(
            richUser.Id,
            new BookingCreateRequest
            {
                SessionId = session.Id,
                SeatIds = { first.Id }
            });

        Assert.Equal(85.00m, booking.Balance);
    }

    // 4. Нельзя купить занятое место
    [PostgresFact]
    public async Task Purchase_ShouldReject_WhenSeatIsAlreadyTaken()
    {
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var seat = await GetTestSeatAsync(1, 1);
        var firstUser = await CreateUserAsync();
        var secondUser = await CreateUserAsync();

        await Bookings.PurchaseAsync(
            firstUser.Id,
            new BookingCreateRequest { SessionId = session.Id, SeatIds = { seat.Id } });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Bookings.PurchaseAsync(
                secondUser.Id,
                new BookingCreateRequest { SessionId = session.Id, SeatIds = { seat.Id } }));

        Assert.Contains("заняты", exception.Message);
        Assert.Equal(100.00m, await GetBalanceAsync(secondUser.Id));
        Assert.Empty(await GetBookingsAsync(secondUser.Id));
    }

    // 5. Нельзя купить одно и то же место дважды
    [PostgresFact]
    public async Task Purchase_ShouldReject_WhenSameSeatIsBoughtTwice()
    {
        var user = await CreateUserAsync();
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var seat = await GetTestSeatAsync(1, 1);

        var request = new BookingCreateRequest
        {
            SessionId = session.Id,
            SeatIds = { seat.Id }
        };

        await Bookings.PurchaseAsync(user.Id, request);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Bookings.PurchaseAsync(user.Id, request));

        Assert.Single(await GetBookingsAsync(user.Id));
        Assert.Equal(90.00m, await GetBalanceAsync(user.Id));
    }

    // 6. Нельзя купить билет на прошедший или отменённый сеанс
    [PostgresTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Purchase_ShouldReject_WhenSessionIsPastOrCancelled(bool isPast)
    {
        var user = await CreateUserAsync();
        var start = isPast
            ? await NextPastStartAsync()
            : await NextFutureStartAsync();

        var session = await CreateSessionAsync(
            start,
            10m,
            isPast ? "active" : "cancelled");

        var seat = await GetTestSeatAsync(1, 1);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Bookings.PurchaseAsync(
                user.Id,
                new BookingCreateRequest { SessionId = session.Id, SeatIds = { seat.Id } }));

        Assert.Contains(isPast ? "уже начался" : "отменён", exception.Message);
        Assert.Empty(await GetBookingsAsync(user.Id));
        Assert.Equal(100.00m, await GetBalanceAsync(user.Id));
    }

    // 7. Успешный возврат: деньги возвращаются, место освобождается
    [PostgresFact]
    public async Task Refund_ShouldReturnMoney_AndFreeSeat_AndCreateRefundTransaction()
    {
        var user = await CreateUserAsync(50m);
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 15m);
        var seat = await GetTestSeatAsync(3, 1);

        var booking = await Bookings.PurchaseAsync(
            user.Id,
            new BookingCreateRequest { SessionId = session.Id, SeatIds = { seat.Id } });

        // VIP: 15.00 × 1.50 = 22.50
        Assert.Equal(27.50m, await GetBalanceAsync(user.Id));

        var refunded = await Bookings.RefundAsync(user.Id, booking.Tickets[0].Id);

        Assert.Equal("refunded", refunded.Status);
        Assert.False(refunded.CanRefund);
        Assert.Equal(50.00m, await GetBalanceAsync(user.Id));

        var transactions = await GetTransactionsAsync(user.Id);

        Assert.Equal(
            new[] { "purchase", "refund" },
            transactions.Select(x => x.Type).ToArray());

        Assert.All(transactions, transaction =>
            Assert.Equal(22.50m, transaction.Amount));

        Assert.All(transactions, transaction =>
            Assert.Equal(booking.BookingId, transaction.BookingId));

        Assert.Equal("cancelled", Assert.Single(await GetBookingsAsync(user.Id)).Status);

        // Место снова свободно: его может купить другой пользователь.
        var anotherUser = await CreateUserAsync();

        await Bookings.PurchaseAsync(
            anotherUser.Id,
            new BookingCreateRequest { SessionId = session.Id, SeatIds = { seat.Id } });
    }

    // 8. Нельзя вернуть билет повторно
    [PostgresFact]
    public async Task Refund_ShouldReject_SecondRefund()
    {
        var user = await CreateUserAsync();
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var seat = await GetTestSeatAsync(1, 1);

        var booking = await Bookings.PurchaseAsync(
            user.Id,
            new BookingCreateRequest { SessionId = session.Id, SeatIds = { seat.Id } });

        await Bookings.RefundAsync(user.Id, booking.Tickets[0].Id);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Bookings.RefundAsync(user.Id, booking.Tickets[0].Id));

        Assert.Contains("уже возвращён", exception.Message);
        Assert.Equal(100.00m, await GetBalanceAsync(user.Id));
        Assert.Equal(2, (await GetTransactionsAsync(user.Id)).Count);
    }

    // 9. Возврат недоступен, когда до сеанса остался час или сеанс прошёл
    [PostgresTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Refund_ShouldReject_WhenRefundWindowIsClosed(bool isPast)
    {
        var user = await CreateUserAsync();
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var seat = await GetTestSeatAsync(1, 1);

        var booking = await Bookings.PurchaseAsync(
            user.Id,
            new BookingCreateRequest { SessionId = session.Id, SeatIds = { seat.Id } });

        await MoveSessionAsync(
            session.Id,
            isPast
                ? await NextPastStartAsync()
                : AppClock.Now.AddMinutes(30));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Bookings.RefundAsync(user.Id, booking.Tickets[0].Id));

        Assert.Contains("за 1 час до начала", exception.Message);
        Assert.Equal(90.00m, await GetBalanceAsync(user.Id));
        Assert.Equal(
            "active",
            Assert.Single(await GetBookingsAsync(user.Id)).Tickets.Single().Status);
    }

    // 9. Если сеанс отменён, билет можно вернуть в любое время
    [PostgresFact]
    public async Task Refund_ShouldAllow_WhenSessionIsCancelled()
    {
        var user = await CreateUserAsync();
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var seat = await GetTestSeatAsync(1, 1);

        var booking = await Bookings.PurchaseAsync(
            user.Id,
            new BookingCreateRequest { SessionId = session.Id, SeatIds = { seat.Id } });

        await MoveSessionAsync(session.Id, AppClock.Now.AddMinutes(-30));

        await using (var context = CreateContext())
        {
            await context.Sessions
                .Where(x => x.Id == session.Id)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(x => x.Status, "cancelled"));
        }

        var refunded = await Bookings.RefundAsync(user.Id, booking.Tickets[0].Id);

        Assert.Equal("refunded", refunded.Status);
        Assert.Equal(100.00m, await GetBalanceAsync(user.Id));
    }

    // 10. Нельзя вернуть чужой билет
    [PostgresFact]
    public async Task Refund_ShouldReject_AnotherUsersTicket()
    {
        var owner = await CreateUserAsync();
        var stranger = await CreateUserAsync();
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var seat = await GetTestSeatAsync(1, 1);

        var booking = await Bookings.PurchaseAsync(
            owner.Id,
            new BookingCreateRequest { SessionId = session.Id, SeatIds = { seat.Id } });

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => Bookings.RefundAsync(stranger.Id, booking.Tickets[0].Id));

        Assert.Equal(100.00m, await GetBalanceAsync(stranger.Id));
        Assert.Equal(90.00m, await GetBalanceAsync(owner.Id));
        Assert.Equal(
            "active",
            Assert.Single(await GetBookingsAsync(owner.Id)).Tickets.Single().Status);
    }

    // 11. Частичный возврат: бронирование закрывается, когда возвращены все билеты
    [PostgresFact]
    public async Task Refund_ShouldCancelBooking_OnlyWhenAllTicketsAreRefunded()
    {
        var user = await CreateUserAsync();
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var first = await GetTestSeatAsync(1, 1);
        var second = await GetTestSeatAsync(1, 2);

        var booking = await Bookings.PurchaseAsync(
            user.Id,
            new BookingCreateRequest { SessionId = session.Id, SeatIds = { first.Id, second.Id } });

        await Bookings.RefundAsync(user.Id, booking.Tickets[0].Id);

        Assert.Equal("paid", Assert.Single(await GetBookingsAsync(user.Id)).Status);
        Assert.Equal(90.00m, await GetBalanceAsync(user.Id));

        await Bookings.RefundAsync(user.Id, booking.Tickets[1].Id);

        Assert.Equal("cancelled", Assert.Single(await GetBookingsAsync(user.Id)).Status);
        Assert.Equal(100.00m, await GetBalanceAsync(user.Id));
    }

    // 12. История и подробности доступны только владельцу
    [PostgresFact]
    public async Task TicketHistory_ShouldBeVisibleOnlyToOwner()
    {
        var owner = await CreateUserAsync();
        var stranger = await CreateUserAsync();
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var seat = await GetTestSeatAsync(1, 1);

        var booking = await Bookings.PurchaseAsync(
            owner.Id,
            new BookingCreateRequest { SessionId = session.Id, SeatIds = { seat.Id } });

        var ticketId = booking.Tickets[0].Id;

        Assert.NotNull(await Bookings.GetTicketAsync(ticketId, owner.Id));
        Assert.Null(await Bookings.GetTicketAsync(ticketId, stranger.Id));
        Assert.NotNull(await Bookings.GetTicketAsync(ticketId, stranger.Id, allowAnyUser: true));

        Assert.Empty(await Bookings.GetMyTicketsAsync(stranger.Id));
        Assert.Equal(ticketId, Assert.Single(await Bookings.GetMyTicketsAsync(owner.Id)).Id);

        Assert.Empty(await Bookings.GetTransactionsAsync(stranger.Id));
        Assert.Single(await Bookings.GetTransactionsAsync(owner.Id));
    }

    // 13. Финансовые операции: суммы положительные, типы и связь с бронированием корректны
    [PostgresFact]
    public async Task Transactions_ShouldDescribePurchasesTopUpsAndRefunds()
    {
        var user = await CreateUserAsync();
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 12m);
        var standard = await GetTestSeatAsync(1, 1);
        var vip = await GetTestSeatAsync(3, 1);

        var balance = await Profile.TopUpBalanceAsync(
            user.Id,
            new BalanceTopUpRequest { Amount = 19.99m });

        Assert.Equal(119.99m, balance);

        var booking = await Bookings.PurchaseAsync(
            user.Id,
            new BookingCreateRequest { SessionId = session.Id, SeatIds = { standard.Id, vip.Id } });

        await Bookings.RefundAsync(user.Id, booking.Tickets[0].Id);

        // По времени создания, от старых к новым.
        var transactions = (await Bookings.GetTransactionsAsync(user.Id))
            .OrderBy(x => x.Id)
            .ToList();

        Assert.Equal(
            new[] { "top_up", "purchase", "refund" },
            transactions.Select(x => x.Type).ToArray());

        Assert.Equal(
            new[] { 19.99m, 30.00m, 12.00m },
            transactions.Select(x => x.Amount).ToArray());

        Assert.All(transactions, x => Assert.True(x.Amount > 0));
        Assert.Equal(
            new[] { true, false, true },
            transactions.Select(x => x.IsIncome).ToArray());

        Assert.Equal("Пополнение баланса", transactions[0].Description);
        Assert.StartsWith("Покупка билетов (2) на сеанс «", transactions[1].Description);
        Assert.StartsWith("Возврат билета на сеанс «", transactions[2].Description);

        // 100 + 19.99 − 30 + 12 = 101.99
        Assert.Equal(101.99m, await GetBalanceAsync(user.Id));
    }

    // 14. Атомарность: параллельные покупки не уводят баланс в минус
    //     и не оставляют частичных данных.
    [PostgresFact]
    public async Task Purchase_ShouldStayConsistent_WhenParallelPurchasesExceedBalance()
    {
        var user = await CreateUserAsync(20m);
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 15m);
        var first = await GetTestSeatAsync(1, 1);
        var second = await GetTestSeatAsync(1, 2);

        var results = await PurchaseInParallelAsync(
            user.Id, session.Id, first.Id,
            user.Id, session.Id, second.Id);

        Assert.Single(results, x => x == null);
        Assert.Single(results, x => x != null);

        Assert.Equal(5.00m, await GetBalanceAsync(user.Id));
        Assert.Single(await GetBookingsAsync(user.Id));
        Assert.Single(await GetTransactionsAsync(user.Id));
    }

    // 15. Параллельные запросы на одно место: место продаётся только один раз
    [PostgresFact]
    public async Task Purchase_ShouldSellSameSeatOnlyOnce_WhenRequestsRunInParallel()
    {
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var seat = await GetTestSeatAsync(1, 1);
        var firstUser = await CreateUserAsync();
        var secondUser = await CreateUserAsync();

        var results = await PurchaseInParallelAsync(
            firstUser.Id, session.Id, seat.Id,
            secondUser.Id, session.Id, seat.Id);

        Assert.Single(results, x => x == null);
        Assert.Single(results, x => x != null);

        var balances = new[]
        {
            await GetBalanceAsync(firstUser.Id),
            await GetBalanceAsync(secondUser.Id)
        };

        Assert.Contains(90.00m, balances);
        Assert.Contains(100.00m, balances);
    }

    // 16. Схема зала: занятые места и цены по типам
    [PostgresFact]
    public async Task GetSessionSeats_ShouldMarkTakenSeatsAndPrices()
    {
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var user = await CreateUserAsync();
        var seat = await GetTestSeatAsync(2, 3);

        var beforePurchase = await Bookings.GetSessionSeatsAsync(session.Id);

        Assert.True(beforePurchase.IsBookable);
        Assert.Equal(15, beforePurchase.Seats.Count);
        Assert.All(beforePurchase.Seats, x => Assert.False(x.IsTaken));
        Assert.Equal(10.00m, beforePurchase.Seats.First(x => x.RowNumber == 1).Price);
        Assert.Equal(12.00m, beforePurchase.Seats.First(x => x.RowNumber == 2).Price);
        Assert.Equal(15.00m, beforePurchase.Seats.First(x => x.RowNumber == 3).Price);

        await Bookings.PurchaseAsync(
            user.Id,
            new BookingCreateRequest { SessionId = session.Id, SeatIds = { seat.Id } });

        var afterPurchase = await Bookings.GetSessionSeatsAsync(session.Id);

        var taken = Assert.Single(afterPurchase.Seats, x => x.IsTaken);

        Assert.Equal(2, taken.RowNumber);
        Assert.Equal(3, taken.SeatNumber);

        // Возврат освобождает место на схеме.
        var ticketId = (await Bookings.GetMyTicketsAsync(user.Id)).Single().Id;

        await Bookings.RefundAsync(user.Id, ticketId);

        var afterRefund = await Bookings.GetSessionSeatsAsync(session.Id);

        Assert.All(afterRefund.Seats, x => Assert.False(x.IsTaken));
    }

    // 17. Нельзя купить место из другого зала
    [PostgresFact]
    public async Task Purchase_ShouldReject_SeatsFromAnotherHall()
    {
        var user = await CreateUserAsync();
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);

        Seat otherHallSeat;

        await using (var context = CreateContext())
        {
            otherHallSeat = await context.Seats
                .AsNoTracking()
                .Where(x => x.Hall.Name != PostgresFixture.TestHallName)
                .OrderBy(x => x.Id)
                .FirstAsync();
        }

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Bookings.PurchaseAsync(
                user.Id,
                new BookingCreateRequest { SessionId = session.Id, SeatIds = { otherHallSeat.Id } }));

        Assert.Contains("не найдены в зале", exception.Message);
        Assert.Empty(await GetBookingsAsync(user.Id));
    }

    // 18. Отменённый сеанс с проданными билетами нельзя изменить,
    //     пока билеты действуют; после возврата — можно.
    [PostgresFact]
    public async Task Sessions_ShouldBlockChangesOnlyWhileActiveTicketsExist()
    {
        var user = await CreateUserAsync();
        var session = await CreateSessionAsync(await NextFutureStartAsync(), 10m);
        var seat = await GetTestSeatAsync(1, 1);

        var booking = await Bookings.PurchaseAsync(
            user.Id,
            new BookingCreateRequest { SessionId = session.Id, SeatIds = { seat.Id } });

        var blockException = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Sessions.CancelAsync(session.Id));

        Assert.Contains("проданы билеты", blockException.Message);

        await Bookings.RefundAsync(user.Id, booking.Tickets[0].Id);

        Assert.True(await Sessions.CancelAsync(session.Id));
    }

    private async Task<Exception?[]> PurchaseInParallelAsync(
        long firstUserId,
        long firstSessionId,
        long firstSeatId,
        long secondUserId,
        long secondSessionId,
        long secondSeatId)
    {
        using var firstScope = Fixture.CreateScope();
        using var secondScope = Fixture.CreateScope();

        var firstService = firstScope.ServiceProvider.GetRequiredService<IBookingService>();
        var secondService = secondScope.ServiceProvider.GetRequiredService<IBookingService>();

        static async Task<Exception?> TryPurchaseAsync(
            IBookingService service,
            long userId,
            long sessionId,
            long seatId)
        {
            try
            {
                await service.PurchaseAsync(
                    userId,
                    new BookingCreateRequest { SessionId = sessionId, SeatIds = { seatId } });

                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }

        return await Task.WhenAll(
            TryPurchaseAsync(firstService, firstUserId, firstSessionId, firstSeatId),
            TryPurchaseAsync(secondService, secondUserId, secondSessionId, secondSeatId));
    }
}
