using System.Linq.Expressions;
using CinemaWebsite.Data.Entities;
using FluentValidation;

namespace CinemaWebsite.BLL.Services.Reviews;

public sealed record ReviewRequest(int Rating, string Text);
public sealed class ReviewRequestValidator : AbstractValidator<ReviewRequest>
{
    public ReviewRequestValidator()
    {
        RuleFor(x => x.Rating).InclusiveBetween(1, 10).WithMessage("Оценка должна быть от 1 до 10.");
        RuleFor(x => x.Text).NotEmpty().WithMessage("Напишите отзыв.")
            .MaximumLength(3000).WithMessage("Отзыв не должен превышать 3000 символов.");
    }
}

public static class ReviewRules
{
    public static Expression<Func<Ticket, bool>> EligibleTicket(long userId, long movieId, DateTime now) => ticket =>
        ticket.Booking.UserId == userId && ticket.Booking.Session.MovieId == movieId &&
        ticket.Booking.Status == "paid" && ticket.Status == "active" &&
        ticket.Booking.Session.Status == "active" && ticket.Booking.Session.EndTime <= now;

    public static void CheckWrite(bool eligible, Review? existing, long userId, bool editing)
    {
        if (!eligible) throw new UnauthorizedAccessException("Отзыв доступен после завершения сеанса по купленному и невозвращённому билету.");
        if (editing && existing == null) throw new KeyNotFoundException("Ваш отзыв не найден.");
        if (existing != null && existing.UserId != userId) throw new UnauthorizedAccessException("Можно редактировать только свой отзыв.");
        if (!editing && existing != null) throw new InvalidOperationException("Вы уже оставили отзыв. Используйте редактирование.");
    }
}
