using CinemaWebsite.BLL.Models.Sessions;
using FluentValidation;

namespace CinemaWebsite.BLL.Models.Validators;

public class SessionUpdateRequestValidator
    : AbstractValidator<SessionUpdateRequest>
{
    public SessionUpdateRequestValidator()
    {
        RuleFor(x => x.MovieId)
            .GreaterThan(0)
            .WithMessage("Необходимо выбрать фильм.");

        RuleFor(x => x.HallId)
            .GreaterThan(0)
            .WithMessage("Необходимо выбрать зал.");

        RuleFor(x => x.StartTime)
            .NotEmpty()
            .WithMessage("Укажите дату и время начала сеанса.");

        RuleFor(x => x.BasePrice)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Цена не может быть отрицательной.")
            .LessThanOrEqualTo(99999999.99m)
            .WithMessage("Указана слишком большая цена.")
            .Must(price => decimal.Round(price, 2) == price)
            .WithMessage("Цена должна содержать не более двух знаков после запятой.");
    }
}