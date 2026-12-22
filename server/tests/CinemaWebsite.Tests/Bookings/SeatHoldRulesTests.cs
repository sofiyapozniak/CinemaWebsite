using CinemaWebsite.BLL.Services.Bookings;
using CinemaWebsite.Data.Entities;

namespace CinemaWebsite.Tests.Bookings;

public class SeatHoldRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 12, 0, 0);
    private static Seat Seat(long id, decimal coefficient = 1m) => new()
    {
        Id = id, SeatType = new SeatType { PriceCoefficient = coefficient }
    };

    private static Booking Hold(long id = 1, long user = 7)
    {
        var hold = SeatHoldRules.Create(user, 12, Now);
        hold.Id = id;
        SeatHoldRules.Select(hold, new[] { Seat(10), Seat(11, 1.5m) }, 10m, Now);
        return hold;
    }

    [Fact]
    public void CreateHold_UsesFiveMinuteServerWindow_AndExistingPriceCoefficients()
    {
        var hold = Hold();
        Assert.Equal("pending", hold.Status);
        Assert.Equal(Now.AddMinutes(5), hold.ExpiresAt);
        Assert.Equal(new[] {10m, 15m}, hold.Tickets.Select(x => x.Price));
        Assert.All(hold.Tickets, x => Assert.Null(x.VerificationCode));
    }

    [Fact]
    public void ChangeOrClearSelection_DoesNotExtendOriginalWindow()
    {
        var hold = Hold();
        SeatHoldRules.Select(hold, Array.Empty<Seat>(), 10m, Now.AddMinutes(1));
        Assert.DoesNotContain(hold.Tickets, x => x.Status == "active");
        SeatHoldRules.Select(hold, new[] { Seat(10) }, 10m, Now.AddMinutes(4));
        Assert.Equal(Now.AddMinutes(5), hold.ExpiresAt);
        Assert.Single(hold.Tickets, x => x.Status == "active");
        Assert.Equal(2, hold.Tickets.Count);
    }

    [Fact]
    public void RepeatedAvailabilityRead_DoesNotRenew_AndExpiresAtBoundary()
    {
        var hold = Hold();
        var storedTickets = hold.Tickets.AsQueryable();
        Assert.Equal(2, storedTickets.Where(SeatHoldRules.OccupiesSeat(Now)).Count());
        Assert.Equal(2, storedTickets.Where(SeatHoldRules.OccupiesSeat(Now.AddMinutes(4))).Count());
        Assert.Empty(storedTickets.Where(SeatHoldRules.OccupiesSeat(Now.AddMinutes(5))));
        Assert.Equal(Now.AddMinutes(5), hold.ExpiresAt);
        Assert.Equal("pending", hold.Status); // Availability does not require a cleanup job.
    }

    [Fact]
    public void AnotherUserCannotHoldOrPurchaseOccupiedSeat()
    {
        var hold = Hold();
        Assert.Throws<InvalidOperationException>(() => SeatHoldRules.CheckAvailable(hold.Tickets, new long[] {10}, 99, Now));
        SeatHoldRules.CheckAvailable(hold.Tickets, new long[] {10}, hold.Id, Now);
        Assert.Throws<InvalidOperationException>(() => SeatHoldRules.CheckPurchase(hold, 99, 12, new long[] {10,11}, Now));
    }

    [Fact]
    public void ExpiredHoldDoesNotBlockAnotherUser_ButCannotBePurchasedOrRenewed()
    {
        var hold = Hold();
        var expired = Now.AddMinutes(5);
        SeatHoldRules.CheckAvailable(hold.Tickets, new long[] {10}, 99, expired);
        Assert.Throws<InvalidOperationException>(() => SeatHoldRules.CheckPurchase(hold, 7, 12, new long[] {10,11}, expired));
        Assert.Throws<InvalidOperationException>(() => SeatHoldRules.Select(hold, new[] { Seat(10) }, 10m, expired));
    }

    [Fact]
    public void PurchaseRequiresExactSelectionAndSession()
    {
        var hold = Hold();
        SeatHoldRules.CheckPurchase(hold, 7, 12, new long[] {11,10}, Now.AddMinutes(4));
        Assert.Throws<InvalidOperationException>(() => SeatHoldRules.CheckPurchase(hold, 7, 12, new long[] {10}, Now));
        Assert.Throws<InvalidOperationException>(() => SeatHoldRules.CheckPurchase(hold, 7, 13, new long[] {10,11}, Now));
    }

    [Fact]
    public void PaidHoldCannotBePurchasedAgain()
    {
        var hold = Hold();
        hold.Status = "paid";
        hold.ExpiresAt = null;
        Assert.Throws<InvalidOperationException>(() => SeatHoldRules.CheckPurchase(hold, 7, 12, new long[] {10,11}, Now));
        Assert.Equal("paid", hold.Status);
    }

    [Fact]
    public void SoldSeatsRemainUnavailableBeyondHoldDeadline()
    {
        var hold = Hold();
        hold.Status = "paid";
        hold.ExpiresAt = null;
        Assert.Equal(2, hold.Tickets.AsQueryable().Where(SeatHoldRules.OccupiesSeat(Now.AddHours(1))).Count());
        Assert.Throws<InvalidOperationException>(() => SeatHoldRules.CheckAvailable(hold.Tickets, new long[] {10}, null, Now.AddHours(1)));
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("cancelled")]
    public void ClosedBookingDoesNotOccupySeats(string status)
    {
        var hold = Hold();
        hold.Status = status;
        Assert.Empty(hold.Tickets.AsQueryable().Where(SeatHoldRules.OccupiesSeat(Now)));
    }

    [Fact]
    public void ReleasedOrRefundedSeatBecomesAvailable()
    {
        var hold = Hold();
        SeatHoldRules.Select(hold, new[] { Seat(11) }, 10m, Now.AddSeconds(1));
        SeatHoldRules.CheckAvailable(hold.Tickets, new long[] {10}, 99, Now.AddSeconds(2));
        Assert.Throws<InvalidOperationException>(() => SeatHoldRules.CheckAvailable(hold.Tickets, new long[] {11}, 99, Now.AddSeconds(2)));
    }

    [Fact]
    public void HoldEndpointRequiresAuthentication()
    {
        var method = typeof(CinemaWebsite.Api.Controllers.Bookings.BookingsController).GetMethod("Hold")!;
        Assert.Single(method.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true));
    }
}
