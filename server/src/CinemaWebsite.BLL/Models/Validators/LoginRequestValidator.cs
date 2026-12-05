
using CinemaWebsite.BLL.Models.Auth;
using FluentValidation;

namespace CinemaWebsite.BLL.Models.Validators;

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Введите email.")
            .EmailAddress().WithMessage("Некорректный email.")
            .MaximumLength(150)
            .WithMessage("Email не должен превышать 150 символов.")
            .Matches(@"^[^@\s]+@gmail\.com$")
            .WithMessage("Разрешены только адреса электронной почты Gmail.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Введите пароль.");
    }
}
