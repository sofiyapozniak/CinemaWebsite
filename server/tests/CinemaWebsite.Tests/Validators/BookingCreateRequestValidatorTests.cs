using CinemaWebsite.BLL.Models.Bookings;
using CinemaWebsite.BLL.Models.Validators;
using FluentValidation;

namespace CinemaWebsite.Tests.Validators;

public class BookingCreateRequestValidatorTests
{
    private readonly BookingCreateRequestValidator _validator = new();

    private static BookingCreateRequest CreateValidRequest()
    {
        return new BookingCreateRequest
        {
            SessionId = 1,
            SeatIds = new List<long> { 1, 2, 3 }
        };
    }

    [Fact]
    public void Validate_ShouldPass_WhenRequestIsValid()
    {
        var result = _validator.Validate(CreateValidRequest());

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_ShouldFail_WhenSessionIdIsMissing()
    {
        var request = CreateValidRequest();
        request.SessionId = 0;

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(BookingCreateRequest.SessionId));
    }

    [Fact]
    public void Validate_ShouldFail_WhenNoSeatsSelected()
    {
        var request = CreateValidRequest();
        request.SeatIds = new List<long>();

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(BookingCreateRequest.SeatIds));
    }

    [Fact]
    public void Validate_ShouldFail_WhenSameSeatSelectedTwice()
    {
        var request = CreateValidRequest();
        request.SeatIds = new List<long> { 5, 7, 5 };

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(BookingCreateRequest.SeatIds) &&
            error.ErrorMessage.Contains("повторяющиеся"));
    }

    [Fact]
    public void Validate_ShouldFail_WhenSeatIdIsNotPositive()
    {
        var request = CreateValidRequest();
        request.SeatIds = new List<long> { 1, -2 };

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
    }

    // seatIds: null приходил как ArgumentNullException и ответ 500.
    [Fact]
    public async Task ValidateAndThrowAsync_ShouldReturnValidationError_WhenSeatIdsIsNull()
    {
        var request = CreateValidRequest();
        request.SeatIds = null!;

        var exception = await Assert.ThrowsAsync<ValidationException>(
            () => _validator.ValidateAndThrowAsync(request));

        var error = Assert.Single(exception.Errors);

        Assert.Equal(nameof(BookingCreateRequest.SeatIds), error.PropertyName);
        Assert.Equal("Выберите хотя бы одно место.", error.ErrorMessage);
    }

    // Одновременно null и слишком много мест: пользователь видит одну причину.
    [Fact]
    public async Task ValidateAndThrowAsync_ShouldReportSingleReason_WhenSeatsAreInvalid()
    {
        var request = CreateValidRequest();
        request.SeatIds = new List<long> { 0, -5 };

        var exception = await Assert.ThrowsAsync<ValidationException>(
            () => _validator.ValidateAndThrowAsync(request));

        var seatError = Assert.Single(
            exception.Errors,
            error => error.PropertyName == nameof(BookingCreateRequest.SeatIds));

        Assert.Equal("Выбрано некорректное место.", seatError.ErrorMessage);
    }

    [Fact]
    public void Validate_ShouldPass_WhenExactlyMaximumSeatsSelected()
    {
        var request = CreateValidRequest();
        request.SeatIds = Enumerable
            .Range(1, BookingCreateRequestValidator.MaxTicketsPerPurchase)
            .Select(id => (long)id)
            .ToList();

        Assert.True(_validator.Validate(request).IsValid);
    }

    [Fact]
    public void Validate_ShouldFail_WhenTooManySeatsSelected()
    {
        var request = CreateValidRequest();
        request.SeatIds = Enumerable
            .Range(1, BookingCreateRequestValidator.MaxTicketsPerPurchase + 1)
            .Select(id => (long)id)
            .ToList();

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(BookingCreateRequest.SeatIds));
    }
}
