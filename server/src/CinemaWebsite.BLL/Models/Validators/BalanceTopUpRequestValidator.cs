
using CinemaWebsite.BLL.Models.Users;
using FluentValidation;

namespace CinemaWebsite.BLL.Models.Validators;

public class BalanceTopUpRequestValidator
    : AbstractValidator<BalanceTopUpRequest>
{
    public BalanceTopUpRequestValidator()
    {
        RuleFor(x => x.Amount)
            .InclusiveBetween(1m, 5000m)
            .WithMessage("Сумма пополнения должна быть от 1 до 5000 BYN.");

        RuleFor(x => x.Amount)
            .Must(amount => decimal.Round(amount, 2) == amount)
            .WithMessage("Сумма должна содержать не более двух знаков после запятой.");
    }
}
