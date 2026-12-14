using System.Reflection;
using CinemaWebsite.Api.Controllers.Profile;
using CinemaWebsite.Api.Controllers.Tickets;
using CinemaWebsite.BLL.Models.Bookings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace CinemaWebsite.Tests.Controllers;

/// <summary>
/// Права доступа к новым эндпоинтам: закрываются атрибутами авторизации,
/// а не проверками внутри методов, поэтому проверяются по атрибутам.
/// </summary>
public class EndpointAuthorizationTests
{
    private static IEnumerable<MethodInfo> PublicActions<TController>()
    {
        return typeof(TController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => method.GetCustomAttribute<HttpMethodAttribute>() != null);
    }

    private static bool IsAnonymous(MemberInfo member)
    {
        return member.GetCustomAttribute<AllowAnonymousAttribute>() != null;
    }

    private static bool IsAuthorized(MemberInfo member)
    {
        return member.GetCustomAttribute<AuthorizeAttribute>() != null;
    }

    [Fact]
    public void TicketsController_ShouldRequireAuthentication_ByDefault()
    {
        Assert.True(IsAuthorized(typeof(TicketsController)));
        Assert.False(IsAnonymous(typeof(TicketsController)));

        var expectedProtectedActions = new[]
        {
            nameof(TicketsController.GetTicket),
            nameof(TicketsController.Refund),
            nameof(TicketsController.GetQrCode),
            nameof(TicketsController.DownloadPdf),
            nameof(TicketsController.SendEmail)
        };

        var actions = PublicActions<TicketsController>().ToList();

        Assert.Equal(
            expectedProtectedActions.Append(nameof(TicketsController.Verify)).OrderBy(name => name),
            actions.Select(action => action.Name).OrderBy(name => name));

        foreach (var action in actions.Where(action => action.Name != nameof(TicketsController.Verify)))
        {
            Assert.False(IsAnonymous(action), $"{action.Name} не должен быть доступен без входа.");
        }
    }

    // Проверка билета публичная: контролёр сканирует QR-код без аккаунта.
    [Fact]
    public void TicketsController_Verify_ShouldBeAnonymous()
    {
        var verify = PublicActions<TicketsController>()
            .Single(action => action.Name == nameof(TicketsController.Verify));

        Assert.True(IsAnonymous(verify));

        var attribute = Assert.IsType<HttpGetAttribute>(
            verify.GetCustomAttribute<HttpMethodAttribute>());

        Assert.Equal("verify", attribute.Template);
    }

    [Fact]
    public void TicketsController_Routes_ShouldMatchDesign()
    {
        var routes = PublicActions<TicketsController>()
            .Select(action =>
            {
                var method = action.GetCustomAttribute<HttpMethodAttribute>()!;

                return (action.Name, method.HttpMethods.Single(), method.Template);
            })
            .ToList();

        Assert.Contains(
            ("GetTicket", "GET", "{id:long}"),
            routes);
        Assert.Contains(
            ("GetQrCode", "GET", "{id:long}/qr"),
            routes);
        Assert.Contains(
            ("DownloadPdf", "GET", "{id:long}/pdf"),
            routes);
        Assert.Contains(
            ("SendEmail", "POST", "{id:long}/email"),
            routes);
        Assert.Contains(
            ("Refund", "POST", "{id:long}/refund"),
            routes);
    }

    [Fact]
    public void ProfileController_AvatarEndpoints_ShouldRequireAuthentication()
    {
        Assert.True(IsAuthorized(typeof(ProfileController)));
        Assert.False(IsAnonymous(typeof(ProfileController)));

        var actions = PublicActions<ProfileController>()
            .Where(action => action.Name.Contains("Avatar"))
            .ToList();

        Assert.Equal(2, actions.Count);
        Assert.All(actions, action => Assert.False(IsAnonymous(action)));

        var upload = actions.Single(action => action.Name == "UploadAvatar");
        var delete = actions.Single(action => action.Name == "DeleteAvatar");

        Assert.Equal("POST", upload.GetCustomAttribute<HttpMethodAttribute>()!.HttpMethods.Single());
        Assert.Equal("avatar", upload.GetCustomAttribute<HttpMethodAttribute>()!.Template);
        Assert.Equal("DELETE", delete.GetCustomAttribute<HttpMethodAttribute>()!.HttpMethods.Single());
        Assert.Equal("avatar", delete.GetCustomAttribute<HttpMethodAttribute>()!.Template);

        // Лимит размера запроса задаётся атрибутом, а не проверкой в методе.
        Assert.NotNull(upload.GetCustomAttribute<RequestSizeLimitAttribute>());
    }

    // Параметр пользователя в эндпоинтах аватара отсутствует: идентификатор
    // всегда берётся из токена, поэтому изменить чужую фотографию нельзя.
    [Fact]
    public void ProfileController_AvatarEndpoints_ShouldNotAcceptUserIdFromClient()
    {
        var actions = PublicActions<ProfileController>()
            .Where(action => action.Name.Contains("Avatar"));

        foreach (var action in actions)
        {
            var hasUserIdParameter = action.GetParameters()
                .Any(parameter => parameter.Name != null &&
                                  (parameter.Name.Contains("userId", StringComparison.OrdinalIgnoreCase) ||
                                   parameter.Name.Contains("id", StringComparison.OrdinalIgnoreCase)));

            Assert.False(hasUserIdParameter, $"{action.Name} принимает идентификатор пользователя.");
        }
    }

    // Ответ проверки билета содержит только сведения о сеансе и месте.
    [Fact]
    public void TicketVerificationResponse_ShouldNotHavePersonalDataProperties()
    {
        var names = typeof(TicketVerificationResponse)
            .GetProperties()
            .Select(property => property.Name)
            .ToList();

        // Состав свойств фиксирован: любое новое поле (почта, телефон, имя
        // владельца) сделает тест падающим, пока его не оценят намеренно.
        Assert.Equal(
            new[]
            {
                "Valid", "Message", "Number", "MovieTitle", "StartTime",
                "CinemaName", "CinemaAddress", "HallName", "RowNumber",
                "SeatNumber", "SeatTypeName"
            }.OrderBy(name => name, StringComparer.Ordinal),
            names.OrderBy(name => name, StringComparer.Ordinal));
    }
}
