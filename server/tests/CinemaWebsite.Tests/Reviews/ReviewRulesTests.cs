using CinemaWebsite.BLL.Services.Reviews;
using CinemaWebsite.Data.Entities;

namespace CinemaWebsite.Tests.Reviews;

public class ReviewRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 18, 0, 0);
    private static Ticket PurchasedTicket() => new()
    {
        Status = "active",
        Booking = new Booking { UserId = 7, Status = "paid", Session = new Session { MovieId = 5, Status = "active", EndTime = Now } }
    };

    [Fact]
    public void PaidTicketForCompletedSessionAllowsReview() => Assert.True(ReviewRules.EligibleTicket(7, 5, Now).Compile()(PurchasedTicket()));

    [Theory]
    [InlineData("pending")]
    [InlineData("expired")]
    [InlineData("cancelled")]
    public void UnpaidBookingDoesNotQualify(string status)
    {
        var ticket = PurchasedTicket(); ticket.Booking.Status = status;
        Assert.False(ReviewRules.EligibleTicket(7, 5, Now).Compile()(ticket));
    }

    [Fact]
    public void RefundedTicketDoesNotQualify()
    {
        var ticket = PurchasedTicket(); ticket.Status = "refunded";
        Assert.False(ReviewRules.EligibleTicket(7, 5, Now).Compile()(ticket));
    }

    [Fact]
    public void FutureOrRunningSessionDoesNotQualify()
    {
        var ticket = PurchasedTicket(); ticket.Booking.Session.EndTime = Now.AddSeconds(1);
        Assert.False(ReviewRules.EligibleTicket(7, 5, Now).Compile()(ticket));
    }

    [Theory]
    [InlineData(8, 5)]
    [InlineData(7, 6)]
    public void OtherUsersOrMoviesDoNotQualify(long userId, long movieId) => Assert.False(ReviewRules.EligibleTicket(userId, movieId, Now).Compile()(PurchasedTicket()));

    [Fact]
    public void CancelledSessionDoesNotQualify()
    {
        var ticket = PurchasedTicket(); ticket.Booking.Session.Status = "cancelled";
        Assert.False(ReviewRules.EligibleTicket(7, 5, Now).Compile()(ticket));
    }

    [Fact]
    public void DuplicateCreateRejectedButOwnerMayEdit()
    {
        var review = new Review { UserId = 7 };
        Assert.Throws<InvalidOperationException>(() => ReviewRules.CheckWrite(true, review, 7, false));
        ReviewRules.CheckWrite(true, review, 7, true);
    }

    [Fact]
    public void CannotEditAnotherUsersReviewOrMissingReview()
    {
        Assert.Throws<UnauthorizedAccessException>(() => ReviewRules.CheckWrite(true, new Review { UserId = 8 }, 7, true));
        Assert.Throws<KeyNotFoundException>(() => ReviewRules.CheckWrite(true, null, 7, true));
        Assert.Throws<UnauthorizedAccessException>(() => ReviewRules.CheckWrite(false, null, 7, false));
    }

    [Theory]
    [InlineData(0, "Отзыв")]
    [InlineData(11, "Отзыв")]
    [InlineData(5, "")]
    [InlineData(5, "   ")]
    public void InvalidInputRejected(int rating, string text) => Assert.False(new ReviewRequestValidator().Validate(new ReviewRequest(rating, text)).IsValid);

    [Fact]
    public void TextLengthAndRatingBoundaries()
    {
        var validator = new ReviewRequestValidator();
        Assert.True(validator.Validate(new ReviewRequest(1, "Отзыв")).IsValid);
        Assert.True(validator.Validate(new ReviewRequest(10, new string('я', 3000))).IsValid);
        Assert.False(validator.Validate(new ReviewRequest(10, new string('я', 3001))).IsValid);
    }
}
