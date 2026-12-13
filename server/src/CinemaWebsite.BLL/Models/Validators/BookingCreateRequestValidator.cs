using CinemaWebsite.BLL.Models.Bookings;
using FluentValidation;

namespace CinemaWebsite.BLL.Models.Validators;

public class BookingCreateRequestValidator
    : AbstractValidator<BookingCreateRequest>
{
    public const int MaxTicketsPerPurchase = 50;

    public BookingCreateRequestValidator()
    {
        RuleFor(x => x.SessionId)
            .GreaterThan(0)
            .WithMessage("Необходимо выбрать сеанс.");

        RuleFor(x => x.SeatIds)
            // После первой ошибки остальные проверки списка не выполняются:
            // так проверка не падает на null, а пользователь видит одну причину.
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Выберите хотя бы одно место.")
            .Must(seatIds => seatIds.All(seatId => seatId > 0))
            .WithMessage("Выбрано некорректное место.")
            .Must(seatIds => seatIds.Distinct().Count() == seatIds.Count)
            .WithMessage("Выбраны повторяющиеся места.")
            .Must(seatIds => seatIds.Count <= MaxTicketsPerPurchase)
            .WithMessage($"За один раз можно купить не более {MaxTicketsPerPurchase} билетов.");
    }
}
