
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace CinemaWebsite.Api.Middleware;

public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception)
        {
            if (context.Response.HasStarted)
            {
                throw;
            }

            var (statusCode, title, message) = exception switch
            {
                CinemaWebsite.DAL.Abstractions.StorageUnavailableException =>
                    (503, "Хранилище недоступно", "Попробуйте повторить запрос позже."),

                // Сообщения библиотек могут содержать LINQ, SQL и внутреннюю конфигурацию.
                _ when exception is not ValidationException && exception.Source is { } source &&
                    !source.StartsWith("CinemaWebsite.", StringComparison.Ordinal) =>
                    (500, "Внутренняя ошибка сервера", "Произошла непредвиденная ошибка. Попробуйте позже."),

                ArgumentException =>
                    (400, "Некорректный запрос",
                        exception.Message),

                ValidationException validationException =>
                    (400, "Некорректный запрос",
                        string.Join(" ", validationException.Errors
                            .Select(error => error.ErrorMessage))),

                UnauthorizedAccessException =>
                    (403, "Доступ запрещён",
                        exception.Message),

                KeyNotFoundException =>
                    (404, "Не найдено",
                        exception.Message),

                InvalidOperationException =>
                    (409, "Конфликт данных",
                        exception.Message),

                _ =>
                    (500, "Внутренняя ошибка сервера",
                        "Произошла непредвиденная ошибка. Попробуйте позже.")
            };

            if (statusCode == 500)
            {
                _logger.LogError(
                    exception,
                    "Произошла необработанная ошибка при обработке запроса {Method} {Path}",
                    context.Request.Method,
                    context.Request.Path);
            }
            else
            {
                _logger.LogWarning(
                    exception,
                    "Ошибка запроса {Method} {Path}: {Message}",
                    context.Request.Method,
                    context.Request.Path,
                    exception.Message);
            }

            context.Response.Clear();
            context.Response.StatusCode = statusCode;

            var problemDetails = new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = message,
                Instance = context.Request.Path
            };

            problemDetails.Extensions["traceId"] =
                context.TraceIdentifier;

            if (exception is ValidationException failedValidation)
            {
                // Тот же формат, что возвращают контроллеры,
                // обрабатывающие ValidationException самостоятельно.
                problemDetails.Extensions["errors"] = failedValidation.Errors
                    .Select(error => new
                    {
                        field = error.PropertyName,
                        message = error.ErrorMessage
                    })
                    .ToList();
            }

            context.Response.ContentType = "application/problem+json";

            await context.Response.WriteAsJsonAsync(problemDetails);
        }
    }
}
