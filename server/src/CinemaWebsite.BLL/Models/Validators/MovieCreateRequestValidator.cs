
using CinemaWebsite.BLL.Models.Movies;
using FluentValidation;
using System.IO;

namespace CinemaWebsite.BLL.Models.Validators;

public class MovieCreateRequestValidator
    : AbstractValidator<MovieCreateRequest>
{
    private static readonly string[] PosterExtensions =
        { ".jpg", ".jpeg", ".png", ".webp" };

    private static readonly string[] TrailerExtensions =
        { ".mp4", ".webm" };

    public MovieCreateRequestValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty()
            .WithMessage("Введите название фильма.")
            .MaximumLength(200)
            .WithMessage("Название фильма не должно превышать 200 символов.");

        RuleFor(x => x.OriginalTitle)
            .MaximumLength(255)
            .WithMessage("Оригинальное название не должно превышать 255 символов.");

        RuleFor(x => x.DurationMin)
            .GreaterThan(0)
            .WithMessage("Продолжительность фильма должна быть больше нуля.");

        RuleFor(x => x.ReleaseYear)
            .Must(year => !year.HasValue ||
                          year.Value >= 1888 && year.Value <= 2100)
            .WithMessage("Год выпуска должен быть от 1888 до 2100.");

        RuleFor(x => x.Country)
            .MaximumLength(100)
            .WithMessage("Название страны не должно превышать 100 символов.");

        RuleFor(x => x.Director)
            .MaximumLength(150)
            .WithMessage("Имя режиссёра не должно превышать 150 символов.");

        RuleFor(x => x.AgeRating)
            .NotEmpty()
            .WithMessage("Укажите возрастной рейтинг фильма.")
            .MaximumLength(10)
            .WithMessage("Возрастной рейтинг не должен превышать 10 символов.");

        RuleFor(x => x.RentalStart)
            .NotEqual(default(DateOnly))
            .WithMessage("Укажите дату начала проката.");

        RuleFor(x => x.RentalEnd)
            .NotEqual(default(DateOnly))
            .WithMessage("Укажите дату окончания проката.")
            .GreaterThanOrEqualTo(x => x.RentalStart)
            .WithMessage("Дата окончания проката не может быть раньше даты начала проката.");

        RuleFor(x => x.Poster)
            .NotNull()
            .WithMessage("Загрузите постер фильма.")
            .Must(file => file is { Length: > 0 })
            .WithMessage("Файл постера не должен быть пустым.")
            .Must(file => file == null ||
                PosterExtensions.Contains(
                    Path.GetExtension(file.FileName).ToLowerInvariant()))
            .WithMessage("Постер должен быть в формате JPG, JPEG, PNG или WEBP.")
            .Must(file => file == null || file.Length <= 10 * 1024 * 1024)
            .WithMessage("Размер постера не должен превышать 10 МБ.");

        RuleFor(x => x.YoutubeUrl)
            .Must(url => string.IsNullOrWhiteSpace(url) || YoutubeTrailer.Id(url) != null)
            .WithMessage("Укажите ссылку https://youtu.be/… или https://www.youtube.com/watch?v=… с корректным идентификатором видео.");

        RuleFor(x => x.Trailer)
            .Must(file => file == null || file.Length > 0)
            .WithMessage("Файл трейлера не должен быть пустым.")
            .Must(file => file == null ||
                TrailerExtensions.Contains(
                    Path.GetExtension(file.FileName).ToLowerInvariant()))
            .WithMessage("Трейлер должен быть в формате MP4 или WEBM.")
            .Must(file => file == null || file.Length <= 500 * 1024 * 1024)
            .WithMessage("Размер трейлера не должен превышать 500 МБ.");
    }
}
