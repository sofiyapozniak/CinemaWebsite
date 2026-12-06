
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
            _logger.LogError(
                exception,
                "Произошла необработанная ошибка при обработке запроса {Method} {Path}",
                context.Request.Method,
                context.Request.Path);

            if (context.Response.HasStarted)
            {
                throw;
            }

            var (statusCode, title, message) = exception switch
            {
                ArgumentException =>
                    (400, "Некорректный запрос",
                        "Проверьте правильность переданных данных."),

                UnauthorizedAccessException =>
                    (403, "Доступ запрещён",
                        "У вас нет прав для выполнения этого действия."),

                KeyNotFoundException =>
                    (404, "Не найдено",
                        "Запрашиваемый объект не найден."),

                _ =>
                    (500, "Внутренняя ошибка сервера",
                        "Произошла непредвиденная ошибка. Попробуйте позже.")
            };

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

            context.Response.ContentType = "application/problem+json";

            await context.Response.WriteAsJsonAsync(problemDetails);
        }
    }
}
