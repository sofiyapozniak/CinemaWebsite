using CinemaWebsite.BLL.Models.Auth;
using FluentValidation;

namespace CinemaWebsite.BLL.Models.Validators;

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email)
            .Must(email => !string.IsNullOrWhiteSpace(email))
            .WithMessage("Введите email.")
            .Must(email => email == null || email.Trim().Length <= 150)
            .WithMessage("Email не должен превышать 150 символов.")
            .Must(email => email != null &&
                           System.Text.RegularExpressions.Regex.IsMatch(
                               email.Trim(),
                               @"^[^@\s]+@gmail\.com$",
                               System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            .WithMessage("Разрешены только адреса электронной почты Gmail.");

        RuleFor(x => x.Password)
            .NotEmpty()
            .WithMessage("Введите пароль.");
    }
}
