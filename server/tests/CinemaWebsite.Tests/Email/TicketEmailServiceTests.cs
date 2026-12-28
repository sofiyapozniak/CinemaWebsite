using System.Reflection;
using CinemaWebsite.BLL.Services.Bookings;
using CinemaWebsite.Tests.Helpers;

namespace CinemaWebsite.Tests.Email;

public class TicketEmailServiceTests
{
    public class BookingStub : DispatchProxy
    {
        public Func<MethodInfo, object?[]?, object?> Handle { get; set; } = null!;
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Handle(targetMethod!, args);
    }

    private sealed class Documents : ITicketDocumentService
    {
        public List<TicketDocumentData> Received { get; } = new();
        public byte[] CreatePdf(IReadOnlyList<TicketDocumentData> tickets)
        {
            Received.AddRange(tickets);
            return new byte[] { 1, 2, 3 }; // Тест передачи вложения, генератор PDF здесь не вызывается.
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MarkSent_OnlyAfterSmtpAccepts_AndExcludeRefundedTickets(bool smtpFails)
    {
        var booking = DispatchProxy.Create<IBookingService, BookingStub>();
        var marked = 0;
        var mailer = new RecordingTicketMailer { SendError = smtpFails ? new IOException("SMTP unavailable") : null };
        ((BookingStub)booking).Handle = (method, args) =>
        {
            if (method.Name == nameof(IBookingService.GetBookingDocumentsAsync))
                return Task.FromResult<IReadOnlyList<TicketDocumentData>>(new[] { TicketSamples.CreateDocument(), TicketSamples.CreateDocument("refunded", 127) });
            if (method.Name == nameof(IBookingService.GetBookingRecipientAsync)) return Task.FromResult("test@example.invalid");
            if (method.Name == nameof(IBookingService.MarkBookingTicketsEmailedAsync))
            {
                Assert.Equal(1, mailer.SendCount);
                marked++;
                return Task.CompletedTask;
            }
            throw new InvalidOperationException(method.Name);
        };
        var documents = new Documents();
        var service = new TicketEmailService(booking, documents, mailer);
        if (smtpFails) await Assert.ThrowsAsync<IOException>(() => service.SendBookingTicketsAsync(7));
        else Assert.True(await service.SendBookingTicketsAsync(7));
        Assert.Equal(smtpFails ? 0 : 1, marked);
        Assert.Equal("active", Assert.Single(documents.Received).Ticket.Status);
        if (!smtpFails)
        {
            var attachment = Assert.Single(Assert.Single(mailer.Sent).Attachments);
            Assert.Equal("application/pdf", attachment.ContentType);
            Assert.Equal(new byte[] { 1, 2, 3 }, attachment.Content);
        }
    }
}
