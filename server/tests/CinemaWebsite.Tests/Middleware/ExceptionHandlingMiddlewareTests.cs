using System.Text.Json;
using CinemaWebsite.Api.Controllers;
using CinemaWebsite.Api.Middleware;
using CinemaWebsite.BLL.Models.Sessions;
using CinemaWebsite.BLL.Models.Validators;
using CinemaWebsite.BLL.Services.Sessions;
using CinemaWebsite.DAL;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CinemaWebsite.Tests.Middleware;

public class ExceptionHandlingMiddlewareTests
{
    private static async Task<JsonElement> ExecuteAsync(RequestDelegate next)
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        var middleware = new ExceptionHandlingMiddleware(
            next,
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        context.Response.Body.Position = 0;

        using var document = await JsonDocument.ParseAsync(
            context.Response.Body);

        return document.RootElement.Clone();
    }

    [Fact]
    public async Task InvokeAsync_ShouldReturn400WithFieldErrors_ForValidationException()
    {
        var exception = new ValidationException(new[]
        {
            new ValidationFailure(
                "BasePrice",
                "Цена должна содержать не более двух знаков после запятой."),
            new ValidationFailure(
                "StartTime",
                "Укажите дату и время начала сеанса.")
        });

        var body = await ExecuteAsync(_ => throw exception);

        Assert.Equal(400, body.GetProperty("status").GetInt32());
        Assert.Equal(
            "Некорректный запрос",
            body.GetProperty("title").GetString());
        Assert.Equal(
            "Цена должна содержать не более двух знаков после запятой. " +
            "Укажите дату и время начала сеанса.",
            body.GetProperty("detail").GetString());

        var errors = body.GetProperty("errors");

        Assert.Equal(JsonValueKind.Array, errors.ValueKind);

        var priceError = errors[0];

        Assert.Equal("BasePrice", priceError.GetProperty("field").GetString());
        Assert.Equal(
            "Цена должна содержать не более двух знаков после запятой.",
            priceError.GetProperty("message").GetString());
        Assert.Equal(
            "StartTime",
            errors[1].GetProperty("field").GetString());
    }

    [Fact]
    public async Task InvokeAsync_ShouldReturn400_WhenSessionRequestIsInvalid()
    {
        // Контроллер сеансов не перехватывает ValidationException сам,
        // поэтому ошибка валидации доходит до middleware.
        // База данных и маппер не используются: валидация срабатывает до обращения к ним.
        var service = new SessionsService(
            new CinemaWebsiteDatabaseContext(
                new DbContextOptionsBuilder<CinemaWebsiteDatabaseContext>().Options),
            mapper: null!,
            new SessionCreateRequestValidator(),
            new SessionUpdateRequestValidator());

        var controller = new SessionsController(service);

        var body = await ExecuteAsync(async context =>
            await controller.Create(
                new SessionCreateRequest(),
                context.RequestAborted));

        Assert.Equal(400, body.GetProperty("status").GetInt32());
        Assert.Equal(
            "Некорректный запрос",
            body.GetProperty("title").GetString());

        var detail = body.GetProperty("detail").GetString();

        Assert.Contains("Необходимо выбрать фильм.", detail);
        Assert.Contains("Необходимо выбрать зал.", detail);
        Assert.Contains("Укажите дату и время начала сеанса.", detail);
    }

    [Fact]
    public async Task InternalEfTranslationError_DoesNotExposeQuery()
    {
        using var db = new CinemaWebsiteDatabaseContext(new DbContextOptionsBuilder<CinemaWebsiteDatabaseContext>()
            .UseNpgsql("Host=localhost;Database=not_connected").Options);
        var body = await ExecuteAsync(context =>
        {
            // Генерация SQL без подключения. Произвольный метод нельзя перевести в SQL.
            _ = db.Movies.Where(movie => IsUnsupported(movie.Title)).ToQueryString();
            return Task.CompletedTask;
        });
        Assert.Equal(500, body.GetProperty("status").GetInt32());
        Assert.DoesNotContain("LINQ", body.GetRawText());
        Assert.DoesNotContain("IsUnsupported", body.GetRawText());
    }

    private static bool IsUnsupported(string value) => value.Length > 0;

    public static TheoryData<Type, int, string, bool> ExceptionCases
        => new()
        {
            { typeof(ArgumentException), 400, "Некорректный запрос", true },
            { typeof(UnauthorizedAccessException), 403, "Доступ запрещён", true },
            { typeof(KeyNotFoundException), 404, "Не найдено", true },
            { typeof(InvalidOperationException), 409, "Конфликт данных", true },
            { typeof(Exception), 500, "Внутренняя ошибка сервера", false }
        };

    [Theory]
    [MemberData(nameof(ExceptionCases))]
    public async Task InvokeAsync_ShouldKeepExistingHandling_ForOtherExceptions(
        Type exceptionType,
        int expectedStatus,
        string expectedTitle,
        bool showsExceptionMessage)
    {
        const string exceptionMessage = "Текст исключения";

        var exception = (Exception)Activator.CreateInstance(
            exceptionType,
            exceptionMessage)!;

        var body = await ExecuteAsync(_ => throw exception);

        Assert.Equal(expectedStatus, body.GetProperty("status").GetInt32());
        Assert.Equal(expectedTitle, body.GetProperty("title").GetString());

        var expectedDetail = showsExceptionMessage
            ? exceptionMessage
            : "Произошла непредвиденная ошибка. Попробуйте позже.";

        Assert.Equal(expectedDetail, body.GetProperty("detail").GetString());
        Assert.False(body.TryGetProperty("errors", out _));
    }
}
