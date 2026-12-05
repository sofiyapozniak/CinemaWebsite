
using CinemaWebsite.BLL.Models.Movies;
using FluentValidation;

namespace CinemaWebsite.BLL.Models.Validators;

public class MovieCreateRequestValidator
    : AbstractValidator<MovieCreateRequest>
{
    public MovieCreateRequestValidator()
    {
        RuleFor(movie => movie.Title)
            .NotEmpty()
            .WithMessage("Введите название фильма.");

        RuleFor(movie => movie.DurationMin)
            .GreaterThan(0)
            .WithMessage("Продолжительность должна быть больше нуля.");

        RuleFor(movie => movie.ReleaseYear)
            .Must(year => !year.HasValue ||
                          year.Value >= 1888 && year.Value <= 2100)
            .WithMessage("Укажите корректный год выпуска.");

        RuleFor(movie => movie.AgeRating)
            .NotEmpty()
            .WithMessage("Укажите возрастной рейтинг.");

        RuleFor(movie => movie.RentalEnd)
            .GreaterThanOrEqualTo(movie => movie.RentalStart)
            .WithMessage("Дата окончания проката не может быть раньше даты начала.");

        RuleFor(movie => movie.Poster)
            .NotNull()
            .WithMessage("Загрузите постер фильма.")
            .Must(file => file == null ||
                          new[] { ".jpg", ".jpeg", ".png", ".webp" }
                              .Contains(Path.GetExtension(file.FileName).ToLowerInvariant()))
            .WithMessage("Постер должен быть в формате JPG, PNG или WEBP.")
            .Must(file => file == null || file.Length <= 10 * 1024 * 1024)
            .WithMessage("Размер постера не должен превышать 10 МБ.");

        RuleFor(movie => movie.Trailer)
            .Must(file => file == null ||
                          new[] { ".mp4", ".webm" }
                              .Contains(Path.GetExtension(file.FileName).ToLowerInvariant()))
            .WithMessage("Трейлер должен быть в формате MP4 или WEBM.")
            .Must(file => file == null || file.Length <= 500 * 1024 * 1024)
            .WithMessage("Размер трейлера не должен превышать 500 МБ.");
    }
}
