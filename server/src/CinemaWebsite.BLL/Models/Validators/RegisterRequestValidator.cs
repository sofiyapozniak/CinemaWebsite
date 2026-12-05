
using CinemaWebsite.BLL.Models.Auth;
using FluentValidation;

namespace CinemaWebsite.BLL.Models.Validators;

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.FirstName)
            .NotEmpty().WithMessage("Введите имя.")
            .MaximumLength(100)
            .Matches(@"^[\p{L}\s-]+$")
            .WithMessage("Имя содержит недопустимые символы.");

        RuleFor(x => x.LastName)
            .NotEmpty().WithMessage("Введите фамилию.")
            .MaximumLength(100)
            .Matches(@"^[\p{L}\s-]+$")
            .WithMessage("Фамилия содержит недопустимые символы.");

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Введите email.")
            .EmailAddress().WithMessage("Некорректный email.")
            .MaximumLength(150)
            .WithMessage("Email не должен превышать 150 символов.")
            .Matches(@"^[^@\s]+@gmail\.com$")
            .WithMessage("Разрешены только адреса электронной почты Gmail.");

        RuleFor(x => x.Phone)
            .Matches(@"^\+375(25|29|33|44)\d{7}$")
            .When(x => !string.IsNullOrWhiteSpace(x.Phone))
            .WithMessage("Введите белорусский номер в формате +375291234567.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Введите пароль.")
            .MinimumLength(8)
            .MaximumLength(100);
    }
}
