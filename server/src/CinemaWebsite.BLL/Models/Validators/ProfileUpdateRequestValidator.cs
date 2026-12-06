
using CinemaWebsite.BLL.Models.Users;
using FluentValidation;

namespace CinemaWebsite.BLL.Models.Validators;

public class ProfileUpdateRequestValidator
    : AbstractValidator<ProfileUpdateRequest>
{
    public ProfileUpdateRequestValidator()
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

        RuleFor(x => x.Phone)
            .Matches(@"^\+375(25|29|33|44)\d{7}$")
            .When(x => !string.IsNullOrWhiteSpace(x.Phone))
            .WithMessage("Введите белорусский номер в формате +375291234567.");
    }
}
