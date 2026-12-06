
using CinemaWebsite.BLL.Models.Auth;
using FluentValidation;

namespace CinemaWebsite.BLL.Models.Validators;

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.FirstName)
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithMessage("Введите имя.")
            .MaximumLength(100)
            .WithMessage("Имя не должно превышать 100 символов.")
            .Matches(@"^[\p{L}\s-]+$")
            .WithMessage("Имя содержит недопустимые символы.");

        RuleFor(x => x.LastName)
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithMessage("Введите фамилию.")
            .MaximumLength(100)
            .WithMessage("Фамилия не должна превышать 100 символов.")
            .Matches(@"^[\p{L}\s-]+$")
            .WithMessage("Фамилия содержит недопустимые символы.");

        RuleFor(x => x.Email)
            .Must(email => !string.IsNullOrWhiteSpace(email))
            .WithMessage("Введите email.")
            .Must(email => email != null &&
                           email.Trim().Length <= 150)
            .WithMessage("Email не должен превышать 150 символов.")
            .Must(email => email != null &&
                           System.Text.RegularExpressions.Regex.IsMatch(
                               email.Trim(),
                               @"^[^@\s]+@gmail\.com$",
                               System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            .WithMessage("Разрешены только адреса электронной почты Gmail.");

        RuleFor(x => x.Phone)
            .Matches(@"^\+375(25|29|33|44)\d{7}$")
            .When(x => !string.IsNullOrWhiteSpace(x.Phone))
            .WithMessage("Введите белорусский номер в формате +375291234567.");

        RuleFor(x => x.Password)
            .NotEmpty()
            .WithMessage("Введите пароль.")
            .MinimumLength(8)
            .WithMessage("Пароль должен содержать не менее 8 символов.")
            .MaximumLength(100)
            .WithMessage("Пароль не должен превышать 100 символов.");
    }
}
