using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CinemaWebsite.Api.Middleware;

/// <summary>
/// Единый ответ 400 для запросов, которые не прошли привязку модели:
/// некорректный JSON, значение неверного типа, отсутствующее тело запроса.
/// Сообщения на русском языке в том же формате, что и ошибки валидации
/// контроллеров: errors — список { field, message }.
/// </summary>
public static class InvalidModelStateResponse
{
    public const string Title = "Некорректный запрос";

    public const string FormatMessage =
        "Запрос содержит данные в неверном формате.";

    public const string UnknownFieldMessage =
        "Одно из полей заполнено некорректно.";

    // Русские названия полей для сообщений об ошибках.
    private static readonly IReadOnlyDictionary<string, string> FieldLabels =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["SessionId"] = "сеанс",
            ["SeatIds"] = "места",
            ["Amount"] = "сумма",
            ["Email"] = "email",
            ["Password"] = "пароль",
            ["FirstName"] = "имя",
            ["LastName"] = "фамилия",
            ["Phone"] = "телефон",
            ["Title"] = "название",
            ["OriginalTitle"] = "оригинальное название",
            ["Description"] = "описание",
            ["DurationMin"] = "продолжительность",
            ["ReleaseYear"] = "год выпуска",
            ["AgeRating"] = "возрастной рейтинг",
            ["RentalStart"] = "дата начала проката",
            ["RentalEnd"] = "дата окончания проката",
            ["Poster"] = "постер",
            ["Trailer"] = "трейлер",
            ["StartTime"] = "время начала",
            ["BasePrice"] = "цена",
            ["HallId"] = "зал",
            ["MovieId"] = "фильм",
            ["file"] = "файл"
        };

    public static IActionResult Create(ActionContext context)
    {
        return new BadRequestObjectResult(CreateProblemDetails(context));
    }

    public static ProblemDetails CreateProblemDetails(ActionContext context)
    {
        // Ошибки сортируются по имени поля: ответ не зависит от порядка
        // обхода словаря состояния модели.
        var errors = context.ModelState
            .Where(pair => pair.Value is { Errors.Count: > 0 })
            .SelectMany(pair => pair.Value!.Errors.Select(error => new
            {
                field = GetFieldName(pair.Key),
                message = GetMessage(pair.Key, error)
            }))
            .Distinct()
            .OrderBy(error => error.field, StringComparer.Ordinal)
            .ToList();

        if (errors.Count == 0)
        {
            errors.Add(new { field = string.Empty, message = FormatMessage });
        }

        var problemDetails = new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = Title,
            Detail = string.Join(" ", errors.Select(error => error.message)),
            Instance = context.HttpContext.Request.Path
        };

        problemDetails.Extensions["errors"] = errors;
        problemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;

        return problemDetails;
    }

    // Для вложенных полей берётся имя корневого свойства: SeatIds[0] → SeatIds.
    private static string GetFieldName(string key)
    {
        var root = key;

        var nestedIndex = root.IndexOfAny(new[] { '[', '.' });

        if (nestedIndex >= 0)
        {
            root = root[..nestedIndex];
        }

        return root;
    }

    private static string GetMessage(string key, ModelError error)
    {
        // Сообщения на русском языке заданы в проекте — их сохраняем.
        if (!string.IsNullOrEmpty(error.ErrorMessage) &&
            error.ErrorMessage.Any(character => character >= '\u0400' && character <= '\u04FF'))
        {
            return error.ErrorMessage;
        }

        // Ошибка чтения JSON целиком или отсутствующее тело запроса.
        var fieldName = GetFieldName(key);

        if (fieldName.Length == 0 || fieldName == "$" ||
            error.Exception is System.Text.Json.JsonException)
        {
            return FormatMessage;
        }

        // Название поля показывается, только если для него есть русский текст:
        // имя параметра вроде «request» ничего не говорит пользователю.
        return FieldLabels.TryGetValue(fieldName, out var label)
            ? $"Поле «{label}» заполнено некорректно."
            : UnknownFieldMessage;
    }
}
