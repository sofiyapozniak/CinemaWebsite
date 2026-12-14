using AutoMapper;
using CinemaWebsite.BLL;
using CinemaWebsite.BLL.Models.Auth;
using CinemaWebsite.BLL.Models.Bookings;
using CinemaWebsite.BLL.Models.Mapping;
using CinemaWebsite.BLL.Models.Transactions;
using CinemaWebsite.BLL.Models.Users;
using CinemaWebsite.BLL.Services.Bookings;
using CinemaWebsite.Data.Entities;
using CinemaWebsite.Tests.Helpers;

namespace CinemaWebsite.Tests.Mapping;

public class MappingProfileTests
{
    private readonly IMapper _mapper = TestMapper.Create();

    [Fact]
    public void Configuration_ShouldBeValid_ForAllProfiles()
    {
        var configuration = (MapperConfiguration)_mapper.ConfigurationProvider;

        configuration.AssertConfigurationIsValid();
    }

    [Fact]
    public void RegisterRequest_ShouldMapToUser_AndIgnoreServiceFields()
    {
        var request = new RegisterRequest
        {
            FirstName = "  София  ",
            LastName = " Позняк ",
            Email = "  Test@Gmail.com ",
            Phone = " +375291234567 "
        };

        var user = _mapper.Map<User>(request);

        Assert.Equal("София", user.FirstName);
        Assert.Equal("Позняк", user.LastName);
        Assert.Equal("test@gmail.com", user.Email);
        Assert.Equal("+375291234567", user.Phone);

        // Служебные поля не заполняются из запроса.
        Assert.Equal(0, user.Id);
        Assert.Equal(0, user.RoleId);
        Assert.Null(user.Role);
        Assert.Null(user.PasswordHash);
        Assert.Equal(0, user.Balance);
        Assert.Equal(default, user.CreatedAt);
        Assert.False(user.IsBlocked);
    }

    [Fact]
    public void RegisterRequest_ShouldKeepPhoneNull_WhenPhoneIsEmpty()
    {
        var request = new RegisterRequest
        {
            FirstName = "София",
            LastName = "Позняк",
            Email = "test@gmail.com",
            Phone = null
        };

        Assert.Null(_mapper.Map<User>(request).Phone);
    }

    [Fact]
    public void User_ShouldMapToProfileAndAdminResponses()
    {
        var user = new User
        {
            Id = 7,
            FirstName = "София",
            LastName = "Позняк",
            Email = "test@gmail.com",
            Phone = "+375291234567",
            Balance = 150.50m,
            IsBlocked = true
        };

        var profile = _mapper.Map<ProfileResponse>(user);
        var adminUser = _mapper.Map<AdminUserResponse>(user);

        Assert.Equal(7, profile.Id);
        Assert.Equal("София", profile.FirstName);
        Assert.Equal(150.50m, profile.Balance);

        Assert.Equal(7, adminUser.Id);
        Assert.Equal("test@gmail.com", adminUser.Email);
        Assert.Equal(150.50m, adminUser.Balance);
        Assert.True(adminUser.IsBlocked);
    }

    private static Ticket CreateTicket(
        string ticketStatus = "active",
        string sessionStatus = "active",
        DateTime? startTime = null)
    {
        var cinema = new Cinema
        {
            Id = 1,
            Name = "SoCinema",
            Address = "г. Гродно, пр-т Янки Купалы, 87"
        };

        var hall = new Hall { Id = 1, Name = "Зал 1", Cinema = cinema };

        var session = new Session
        {
            Id = 9,
            StartTime = startTime ?? AppClock.Now.AddHours(3),
            EndTime = (startTime ?? AppClock.Now.AddHours(3)).AddHours(2),
            Status = sessionStatus,
            Hall = hall,
            Movie = new Movie
            {
                Title = "Годзилла: Минус ноль",
                PosterUrl = "/posters/godzilla.jpg"
            }
        };

        var booking = new Booking
        {
            Id = 4,
            UserId = 7,
            Status = "paid",
            Session = session
        };

        return new Ticket
        {
            Id = 42,
            BookingId = booking.Id,
            Status = ticketStatus,
            Price = 18.00m,
            Booking = booking,
            Seat = new Seat
            {
                Id = 12,
                RowNumber = 4,
                SeatNumber = 3,
                SeatType = new SeatType
                {
                    Name = "Комфорт",
                    PriceCoefficient = 1.20m
                }
            }
        };
    }

    [Fact]
    public void Ticket_ShouldMapToResponse_WithAllDetails()
    {
        var startTime = AppClock.Now.AddHours(3);

        var response = _mapper.Map<TicketResponse>(
            CreateTicket(startTime: startTime));

        Assert.Equal(42, response.Id);
        Assert.Equal("CW-0000000042", response.Number);
        Assert.Equal(4, response.BookingId);
        Assert.Equal(9, response.SessionId);
        Assert.Equal("Годзилла: Минус ноль", response.MovieTitle);
        Assert.Equal("/posters/godzilla.jpg", response.PosterUrl);
        Assert.Equal(startTime, response.StartTime);
        Assert.Equal("SoCinema", response.CinemaName);
        Assert.Equal("г. Гродно, пр-т Янки Купалы, 87", response.CinemaAddress);
        Assert.Equal("Зал 1", response.HallName);
        Assert.Equal(4, response.RowNumber);
        Assert.Equal(3, response.SeatNumber);
        Assert.Equal("Комфорт", response.SeatTypeName);
        Assert.Equal(18.00m, response.Price);
        Assert.Equal("active", response.Status);
        Assert.True(response.CanRefund);
        Assert.Null(response.RefundBlockReason);
    }

    [Fact]
    public void Ticket_ShouldNotAllowRefund_WhenTicketIsRefundedOrSessionIsSoon()
    {
        var refunded = _mapper.Map<TicketResponse>(
            CreateTicket(ticketStatus: "refunded"));

        Assert.False(refunded.CanRefund);
        Assert.Equal("Билет уже возвращён.", refunded.RefundBlockReason);

        var soon = _mapper.Map<TicketResponse>(
            CreateTicket(startTime: AppClock.Now.AddMinutes(20)));

        Assert.False(soon.CanRefund);
        Assert.Equal(
            "Вернуть билет можно не позднее чем за 1 час до начала сеанса.",
            soon.RefundBlockReason);
    }

    [Fact]
    public void Seat_ShouldMapTypeAndCoefficient()
    {
        var seat = CreateTicket().Seat;

        var response = _mapper.Map<SeatResponse>(seat);

        Assert.Equal(12, response.Id);
        Assert.Equal(4, response.RowNumber);
        Assert.Equal(3, response.SeatNumber);
        Assert.Equal("Комфорт", response.SeatTypeName);
        Assert.Equal(1.20m, response.PriceCoefficient);
    }

    [Fact]
    public void Session_ShouldMapToSeatsResponse_WithBookingAvailability()
    {
        var session = CreateTicket().Booking.Session;

        var response = _mapper.Map<SessionSeatsResponse>(session);

        Assert.Equal(9, response.SessionId);
        Assert.Equal("Годзилла: Минус ноль", response.MovieTitle);
        Assert.Equal("SoCinema", response.CinemaName);
        Assert.Equal("Зал 1", response.HallName);
        Assert.True(response.IsBookable);
        Assert.Null(response.UnavailableReason);
    }

    [Fact]
    public void Session_ShouldNotBeBookable_WhenCancelledOrPast()
    {
        var cancelled = _mapper.Map<SessionSeatsResponse>(
            CreateTicket(sessionStatus: "cancelled").Booking.Session);

        Assert.False(cancelled.IsBookable);
        Assert.Equal("Сеанс отменён. Покупка билетов недоступна.", cancelled.UnavailableReason);

        var past = _mapper.Map<SessionSeatsResponse>(
            CreateTicket(startTime: AppClock.Now.AddHours(-1)).Booking.Session);

        Assert.False(past.IsBookable);
        Assert.Equal("Сеанс уже начался. Покупка билетов недоступна.", past.UnavailableReason);
    }

    [Fact]
    public void Transaction_ShouldMapToHistory_WithReadableDescription()
    {
        var topUp = new Transaction { Type = "top_up", Amount = 19.99m };
        var purchase = new Transaction
        {
            Type = "purchase",
            Amount = 36.00m,
            Booking = CreateTicket().Booking
        };
        var refund = new Transaction
        {
            Type = "refund",
            Amount = 18.00m,
            Booking = CreateTicket().Booking
        };

        var topUpResponse = _mapper.Map<TransactionResponse>(topUp);
        var purchaseResponse = _mapper.Map<TransactionResponse>(purchase);
        var refundResponse = _mapper.Map<TransactionResponse>(refund);

        Assert.Equal(19.99m, topUpResponse.Amount);
        Assert.True(topUpResponse.IsIncome);
        Assert.Equal("Пополнение баланса", topUpResponse.Description);

        // Сумма всегда положительная, направление задаёт признак зачисления.
        Assert.Equal(36.00m, purchaseResponse.Amount);
        Assert.False(purchaseResponse.IsIncome);
        Assert.Equal(
            "Покупка билетов (0) на сеанс «Годзилла: Минус ноль»",
            purchaseResponse.Description);

        Assert.True(refundResponse.IsIncome);
        Assert.Equal(
            "Возврат билета на сеанс «Годзилла: Минус ноль»",
            refundResponse.Description);
    }

    [Fact]
    public void TransactionText_ShouldUseSingularForm_ForSingleTicket()
    {
        var booking = CreateTicket().Booking;
        booking.Tickets.Add(new Ticket { Price = 18.00m });

        var description = TransactionText.Describe(new Transaction
        {
            Type = "purchase",
            Amount = 18.00m,
            Booking = booking
        });

        Assert.Equal("Покупка билета на сеанс «Годзилла: Минус ноль»", description);
    }
}
