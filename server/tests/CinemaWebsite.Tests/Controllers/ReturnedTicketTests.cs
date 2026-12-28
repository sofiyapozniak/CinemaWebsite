using System.Reflection;
using System.Security.Claims;
using CinemaWebsite.Api.Controllers.Tickets;
using CinemaWebsite.BLL.Services.Bookings;
using CinemaWebsite.Tests.Helpers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CinemaWebsite.Tests.Controllers;

public class ReturnedTicketTests
{
    // Любой неожиданный вызов (генерация пропуска, запрос чужого пользователя) роняет тест.
    public class BookingStub : DispatchProxy
    {
        public Func<MethodInfo, object?[]?, object?> Handle { get; set; } = null!;
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Handle(targetMethod!, args);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RefundedTicket_CannotProducePdfOrQr(bool pdf)
    {
        var service = DispatchProxy.Create<IBookingService, BookingStub>();
        var document = TicketSamples.CreateDocument(status: "refunded");
        ((BookingStub)service).Handle = (method, args) =>
        {
            Assert.Equal(17L, args![1]);
            Assert.False((bool)args[2]!);
            return method.Name switch
            {
                nameof(IBookingService.GetTicketAsync) => Task.FromResult(document.Ticket),
                nameof(IBookingService.GetTicketDocumentAsync) => Task.FromResult(document),
                _ => throw new InvalidOperationException("Неожиданный вызов " + method.Name)
            };
        };
        var controller = new TicketsController(service, null!, null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, "17") }, "test"))
                }
            }
        };
        var result = pdf
            ? await controller.DownloadPdf(document.Ticket.Id, default)
            : await controller.GetQrCode(document.Ticket.Id, default);
        Assert.IsType<ConflictObjectResult>(result);
    }
}
