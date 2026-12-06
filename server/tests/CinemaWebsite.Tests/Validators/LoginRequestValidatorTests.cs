using CinemaWebsite.BLL.Models.Auth;
using CinemaWebsite.BLL.Models.Validators;
using Xunit;

namespace CinemaWebsite.Tests.Validators;

public class LoginRequestValidatorTests
{
    private readonly LoginRequestValidator _validator = new();

    private static LoginRequest CreateValidRequest()
    {
        return new LoginRequest
        {
            Email = "test@gmail.com",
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

    [Fact]
    public void Validate_ShouldFail_WhenEmailIsEmpty()
    {
        var request = CreateValidRequest();
        request.Email = "";

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(LoginRequest.Email));
    }

    [Theory]
    [InlineData("test@mail.ru")]
    [InlineData("test@yandex.ru")]
    [InlineData("invalid-email")]
    [InlineData("test@gmail")]
    public void Validate_ShouldFail_WhenEmailIsNotValidGmail(string email)
    {
        var request = CreateValidRequest();
        request.Email = email;

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(LoginRequest.Email));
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
    public void Validate_ShouldFail_WhenEmailIsTooLong()
    {
        var request = CreateValidRequest();
        request.Email = new string('a', 141) + "@gmail.com";

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(LoginRequest.Email));
    }

    [Fact]
    public void Validate_ShouldFail_WhenPasswordIsEmpty()
    {
        var request = CreateValidRequest();
        request.Password = "";

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(LoginRequest.Password));
    }
}
