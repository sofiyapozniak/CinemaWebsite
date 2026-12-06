using CinemaWebsite.BLL.Models.Auth;
using CinemaWebsite.BLL.Models.Validators;
using Xunit;

namespace CinemaWebsite.Tests.Validators;

public class RegisterRequestValidatorTests
{
    private readonly RegisterRequestValidator _validator = new();

    private static RegisterRequest CreateValidRequest()
    {
        return new RegisterRequest
        {
            FirstName = "София",
            LastName = "Позняк",
            Email = "test@gmail.com",
            Phone = "+375291234567",
            Password = "Password123"
        };
    }

    [Fact]
    public void Validate_ShouldPass_WhenRequestIsValid()
    {
        var request = CreateValidRequest();

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_ShouldFail_WhenFirstNameIsEmpty(string firstName)
    {
        var request = CreateValidRequest();
        request.FirstName = firstName;

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(RegisterRequest.FirstName));
    }

    [Fact]
    public void Validate_ShouldFail_WhenFirstNameIsTooLong()
    {
        var request = CreateValidRequest();
        request.FirstName = new string('А', 101);

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(RegisterRequest.FirstName));
    }

    [Fact]
    public void Validate_ShouldFail_WhenFirstNameContainsInvalidCharacters()
    {
        var request = CreateValidRequest();
        request.FirstName = "София123";

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(RegisterRequest.FirstName));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_ShouldFail_WhenLastNameIsEmpty(string lastName)
    {
        var request = CreateValidRequest();
        request.LastName = lastName;

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(RegisterRequest.LastName));
    }

    [Fact]
    public void Validate_ShouldFail_WhenLastNameContainsInvalidCharacters()
    {
        var request = CreateValidRequest();
        request.LastName = "Позняк123";

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(RegisterRequest.LastName));
    }

    [Fact]
    public void Validate_ShouldFail_WhenEmailIsNotGmail()
    {
        var request = CreateValidRequest();
        request.Email = "test@mail.ru";

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(RegisterRequest.Email));
    }

    [Fact]
    public void Validate_ShouldPass_WhenEmailContainsOuterSpaces()
    {
        var request = CreateValidRequest();
        request.Email = "  TEST@gmail.com  ";

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_ShouldFail_WhenEmailIsInvalid()
    {
        var request = CreateValidRequest();
        request.Email = "not-an-email";

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(RegisterRequest.Email));
    }

    [Theory]
    [InlineData("+375291234567")]
    [InlineData("+375251234567")]
    [InlineData("+375331234567")]
    [InlineData("+375441234567")]
    public void Validate_ShouldPass_WhenPhoneIsValid(string phone)
    {
        var request = CreateValidRequest();
        request.Phone = phone;

        var result = _validator.Validate(request);

        Assert.DoesNotContain(result.Errors, error =>
            error.PropertyName == nameof(RegisterRequest.Phone));
    }

    [Theory]
    [InlineData("+375201234567")]
    [InlineData("+37529123456")]
    [InlineData("+3752912345678")]
    [InlineData("291234567")]
    [InlineData("+123456789")]
    public void Validate_ShouldFail_WhenPhoneIsInvalid(string phone)
    {
        var request = CreateValidRequest();
        request.Phone = phone;

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(RegisterRequest.Phone));
    }

    [Fact]
    public void Validate_ShouldPass_WhenPhoneIsEmpty()
    {
        var request = CreateValidRequest();
        request.Phone = null;

        var result = _validator.Validate(request);

        Assert.DoesNotContain(result.Errors, error =>
            error.PropertyName == nameof(RegisterRequest.Phone));
    }

    [Theory]
    [InlineData("1234567")]
    [InlineData("")]
    public void Validate_ShouldFail_WhenPasswordIsTooShort(string password)
    {
        var request = CreateValidRequest();
        request.Password = password;

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(RegisterRequest.Password));
    }

    [Fact]
    public void Validate_ShouldFail_WhenPasswordIsTooLong()
    {
        var request = CreateValidRequest();
        request.Password = new string('a', 101);

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(RegisterRequest.Password));
    }
}
