using CinemaWebsite.BLL.Services.Bookings;
using CinemaWebsite.Data.Entities;

namespace CinemaWebsite.Tests.Bookings;

public class BookingRulesTests
{
    private static readonly DateTime Now =
        new(2026, 12, 15, 12, 0, 0);

    private static Session CreateSession(
        DateTime startTime,
        string status = "active")
    {
        return new Session
        {
            StartTime = startTime,
            EndTime = startTime.AddHours(2),
            Status = status
        };
    }

    [Fact]
    public void GetPurchaseBlockReason_ShouldReturnNull_WhenSessionIsUpcomingAndActive()
    {
        var reason = BookingRules.GetPurchaseBlockReason(
            CreateSession(Now.AddHours(5)),
            Now);

        Assert.Null(reason);
    }

    [Fact]
    public void GetPurchaseBlockReason_ShouldBlock_WhenSessionIsCancelled()
    {
        var reason = BookingRules.GetPurchaseBlockReason(
            CreateSession(Now.AddHours(5), "cancelled"),
            Now);

        Assert.Equal("Сеанс отменён. Покупка билетов недоступна.", reason);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void GetPurchaseBlockReason_ShouldBlock_WhenSessionAlreadyStarted(
        int startOffsetMinutes)
    {
        var reason = BookingRules.GetPurchaseBlockReason(
            CreateSession(Now.AddMinutes(startOffsetMinutes)),
            Now);

        Assert.Equal("Сеанс уже начался. Покупка билетов недоступна.", reason);
    }

    [Theory]
    [InlineData(120)]
    [InlineData(61)]
    public void GetRefundBlockReason_ShouldAllow_WhenMoreThanHourBeforeStart(
        int minutesBeforeStart)
    {
        var reason = BookingRules.GetRefundBlockReason(
            isTicketActive: true,
            CreateSession(Now.AddMinutes(minutesBeforeStart)),
            Now);

        Assert.Null(reason);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(30)]
    [InlineData(0)]
    [InlineData(-30)]
    public void GetRefundBlockReason_ShouldBlock_WhenHourOrLessBeforeStart(
        int minutesBeforeStart)
    {
        var reason = BookingRules.GetRefundBlockReason(
            isTicketActive: true,
            CreateSession(Now.AddMinutes(minutesBeforeStart)),
            Now);

        Assert.Equal(
            "Вернуть билет можно не позднее чем за 1 час до начала сеанса.",
            reason);
    }

    [Fact]
    public void GetRefundBlockReason_ShouldAllow_WhenSessionIsCancelled()
    {
        var reason = BookingRules.GetRefundBlockReason(
            isTicketActive: true,
            CreateSession(Now.AddMinutes(-30), "cancelled"),
            Now);

        Assert.Null(reason);
    }

    [Fact]
    public void GetRefundBlockReason_ShouldBlock_WhenTicketIsAlreadyRefunded()
    {
        var reason = BookingRules.GetRefundBlockReason(
            isTicketActive: false,
            CreateSession(Now.AddHours(5)),
            Now);

        Assert.Equal("Билет уже возвращён.", reason);
    }

    [Theory]
    [InlineData(15.00, 1.00, 15.00)]
    [InlineData(15.00, 1.20, 18.00)]
    [InlineData(15.00, 1.50, 22.50)]
    [InlineData(12.00, 1.20, 14.40)]
    [InlineData(10.01, 1.20, 12.01)]
    // 10.03 × 1.50 = 15.045: округление к большему, а не к чётному.
    [InlineData(10.03, 1.50, 15.05)]
    public void TicketPrice_ShouldApplySeatTypeCoefficientAndRoundToKopecks(
        decimal basePrice,
        decimal coefficient,
        decimal expected)
    {
        Assert.Equal(expected, TicketPrice.Calculate(basePrice, coefficient));
    }

    [Fact]
    public void GetTicketNumber_ShouldBeUniqueAndReadable()
    {
        Assert.Equal("CW-0000000042", BookingRules.GetTicketNumber(42));
        Assert.NotEqual(
            BookingRules.GetTicketNumber(1),
            BookingRules.GetTicketNumber(2));
    }
}
