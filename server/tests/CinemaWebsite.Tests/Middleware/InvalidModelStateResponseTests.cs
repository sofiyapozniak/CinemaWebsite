using System.Text.Json;
using CinemaWebsite.Api.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;

namespace CinemaWebsite.Tests.Middleware;

public class InvalidModelStateResponseTests
{
    private static ActionContext CreateContext(Action<ModelStateDictionary>? setup = null)
    {
        var modelState = new ModelStateDictionary();

        setup?.Invoke(modelState);

        return new ActionContext(
            new DefaultHttpContext(),
            new RouteData(),
            new ActionDescriptor(),
            modelState);
    }

    // Ошибка привязки в том виде, в каком её добавляет MVC: значение не удалось
    // преобразовать, сообщение стандартное (английское), у ошибки может быть
    // исключение парсера — как при seatIds: "abc" в теле запроса.
    private static void AddBindingError(
        ModelStateDictionary modelState,
        string key,
        string attemptedValue = "abc",
        Exception? exception = null)
    {
        modelState.SetModelValue(key, attemptedValue, attemptedValue);

        var message = $"The value '{attemptedValue}' is not valid.";

        modelState[key]!.Errors.Add(
            exception == null
                ? new ModelError(message)
                : new ModelError(exception, message));
    }

    // Ответ в том виде, в каком его получает клиент.
    private static JsonElement BuildResponse(Action<ModelStateDictionary>? setup = null)
    {
        var problemDetails = InvalidModelStateResponse.CreateProblemDetails(
            CreateContext(setup));

        using var document = JsonDocument.Parse(
            JsonSerializer.Serialize(problemDetails));

        return document.RootElement.Clone();
    }

    private static string GetMessage(JsonElement response)
    {
        return response.GetProperty("errors")[0].GetProperty("message").GetString()!;
    }

    private static string GetField(JsonElement response)
    {
        return response.GetProperty("errors")[0].GetProperty("field").GetString()!;
    }

    [Fact]
    public void CreateProblemDetails_ShouldReturn400_WithRussianTitle()
    {
        var result = InvalidModelStateResponse.CreateProblemDetails(CreateContext());

        Assert.Equal(400, result.Status);
        Assert.Equal("Некорректный запрос", result.Title);
    }

    [Fact]
    public void BuildResponse_ShouldUseRussianFieldLabel_ForBindingErrors()
    {
        var response = BuildResponse(modelState => AddBindingError(modelState, "SeatIds"));

        Assert.Equal(400, response.GetProperty("status").GetInt32());
        Assert.Equal("SeatIds", GetField(response));
        Assert.Equal("Поле «места» заполнено некорректно.", GetMessage(response));
        Assert.Equal(
            "Поле «места» заполнено некорректно.",
            response.GetProperty("detail").GetString());
    }

    // В ответе не должно быть английского текста исключения парсера.
    [Theory]
    [InlineData("Amount", "сумма")]
    [InlineData("SessionId", "сеанс")]
    [InlineData("Email", "email")]
    public void BuildResponse_ShouldNotExposeEnglishExceptionText(
        string key,
        string label)
    {
        var response = BuildResponse(modelState => AddBindingError(modelState, key));

        Assert.Equal(key, GetField(response));
        Assert.Equal($"Поле «{label}» заполнено некорректно.", GetMessage(response));
        Assert.DoesNotContain("converted", response.ToString());
    }

    [Fact]
    public void BuildResponse_ShouldReturnFormatMessage_ForBrokenJson()
    {
        var response = BuildResponse(modelState => AddBindingError(
            modelState,
            "$",
            attemptedValue: "{",
            exception: new JsonException("Invalid start of a property.")));

        Assert.Equal("$", GetField(response));
        Assert.Equal("Запрос содержит данные в неверном формате.", GetMessage(response));
        Assert.Equal(
            "Запрос содержит данные в неверном формате.",
            response.GetProperty("detail").GetString());
    }

    // Тело запроса отсутствует: ошибка привязки приходит с пустым ключом
    // и стандартным английским сообщением.
    [Fact]
    public void BuildResponse_ShouldReturnFormatMessage_WhenBodyIsMissing()
    {
        var response = BuildResponse(
            modelState => AddBindingError(modelState, string.Empty, attemptedValue: ""));

        Assert.Equal(string.Empty, GetField(response));
        Assert.Equal("Запрос содержит данные в неверном формате.", GetMessage(response));
        Assert.DoesNotContain("is not valid", response.ToString());
    }

    [Fact]
    public void BuildResponse_ShouldNotExposeParameterNames()
    {
        var response = BuildResponse(
            modelState => AddBindingError(modelState, "request"));

        Assert.Equal("request", GetField(response));
        Assert.Equal("Одно из полей заполнено некорректно.", GetMessage(response));
    }

    // Сообщения валидаторов проекта уже на русском — их сохраняем.
    [Fact]
    public void BuildResponse_ShouldKeepCustomRussianMessages()
    {
        var response = BuildResponse(modelState => modelState.AddModelError(
            "SeatIds",
            "Выберите хотя бы одно место."));

        Assert.Equal("SeatIds", GetField(response));
        Assert.Equal("Выберите хотя бы одно место.", GetMessage(response));
    }

    [Fact]
    public void BuildResponse_ShouldUseRootField_ForNestedKeys()
    {
        var response = BuildResponse(
            modelState => AddBindingError(modelState, "SeatIds[0]"));

        Assert.Equal("SeatIds", GetField(response));
    }

    [Fact]
    public void BuildResponse_ShouldReturnFormatMessage_ForEmptyModelState()
    {
        var response = BuildResponse();

        Assert.Equal("Запрос содержит данные в неверном формате.", GetMessage(response));
    }

    [Fact]
    public void BuildResponse_ShouldListErrorsOfSeveralFields()
    {
        var response = BuildResponse(modelState =>
        {
            modelState.AddModelError("SessionId", "Необходимо выбрать сеанс.");
            modelState.AddModelError("SeatIds", "Выберите хотя бы одно место.");
        });

        // Порядок детерминированный: по имени поля, а не по порядку обхода словаря.
        var errors = response.GetProperty("errors");

        Assert.Equal(2, errors.GetArrayLength());
        Assert.Equal("SeatIds", errors[0].GetProperty("field").GetString());
        Assert.Equal("SessionId", errors[1].GetProperty("field").GetString());
        Assert.Equal(
            "Выберите хотя бы одно место. Необходимо выбрать сеанс.",
            response.GetProperty("detail").GetString());
    }

    // Ошибки нескольких полей перечисляются по имени поля: проверка порядка
    // для другой пары полей.
    [Fact]
    public void BuildResponse_ShouldKeepMessageWithItsField()
    {
        var response = BuildResponse(modelState =>
        {
            modelState.AddModelError("SessionId", "Необходимо выбрать сеанс.");
            modelState.AddModelError("SeatIds", "Выберите хотя бы одно место.");
        });

        var errors = response.GetProperty("errors");

        Assert.Equal(
            "Необходимо выбрать сеанс.",
            errors.EnumerateArray().Single(element =>
                    element.GetProperty("field").GetString() == "SessionId")
                .GetProperty("message").GetString());
        Assert.Equal(
            "Выберите хотя бы одно место.",
            errors.EnumerateArray().Single(element =>
                    element.GetProperty("field").GetString() == "SeatIds")
                .GetProperty("message").GetString());
    }

    // Одинаковые ошибки поля не дублируются.
    [Fact]
    public void BuildResponse_ShouldRemoveDuplicateErrors()
    {
        var response = BuildResponse(modelState =>
        {
            AddBindingError(modelState, "SeatIds[0]");
            AddBindingError(modelState, "SeatIds[1]");
        });

        Assert.Single(response.GetProperty("errors").EnumerateArray());
    }

    [Fact]
    public void Create_ShouldReturnBadRequestObjectResult_WithProblemDetails()
    {
        var result = InvalidModelStateResponse.Create(
            CreateContext(modelState => modelState.AddModelError(
                "Amount",
                "Сумма пополнения должна быть положительной.")));

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);

        Assert.Equal(400, badRequest.StatusCode);
        Assert.IsType<ProblemDetails>(badRequest.Value);
    }
}
