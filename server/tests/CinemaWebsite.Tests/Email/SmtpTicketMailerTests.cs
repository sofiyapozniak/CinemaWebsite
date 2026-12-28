using System.Net;
using System.Net.Sockets;
using System.Text;
using CinemaWebsite.Api.Services.Email;
using CinemaWebsite.BLL.Services.Bookings;
using CinemaWebsite.Tests.Helpers;
using MimeKit;

namespace CinemaWebsite.Tests.Email;

/// <summary>
/// Настоящая отправка через MailKit на локальный SMTP-сервер: проверяется
/// весь диалог с сервером, но без Gmail и без выхода в интернет.
/// </summary>
public class SmtpTicketMailerTests : IAsyncLifetime
{
    private readonly FakeSmtpServer _server = FakeSmtpServer.Start();

    private SmtpTicketMailer _mailer = null!;

    public Task InitializeAsync()
    {
        _mailer = new SmtpTicketMailer(_server.CreateOptions());

        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _server.DisposeAsync();
    }

    private static async Task<byte[]> ReadAttachmentAsync(MimePart attachment)
    {
        using var stream = new MemoryStream();

        var content = Assert.IsType<MimeContent>(attachment.Content);

        await content.DecodeToAsync(stream);

        return stream.ToArray();
    }

    [Fact]
    public async Task SendAsync_DoesNotRetryAcceptedMessage_WhenQuitFails()
    {
        _server.RejectQuit = true;
        await _mailer.SendAsync("viewer@example.invalid", "Ticket", "<p>Ticket</p>", Array.Empty<EmailAttachment>());
        Assert.Single(_server.Messages);
    }

    [Fact]
    public async Task AutoSecurity_RejectsServerWithoutTls_BeforeSendingCredentials()
    {
        var options = _server.CreateOptions();
        options.Security = "Auto";
        var mailer = new SmtpTicketMailer(options);
        await Assert.ThrowsAnyAsync<Exception>(() => mailer.SendAsync("viewer@example.invalid", "Ticket", "Ticket", Array.Empty<EmailAttachment>()));
        Assert.Empty(_server.Authentications);
        Assert.Empty(_server.Messages);
    }

    [Fact]
    public async Task SendAsync_ShouldDeliverLetterWithPdfAttachment()
    {
        var pdf = Encoding.Latin1.GetBytes("%PDF-1.7 demo ticket content");

        await _mailer.SendAsync(
            "viewer@gmail.com",
            "Билеты на фильм «Годзилла» — CinemaWebsite",
            "<p>Ваши билеты</p>",
            new[] { new EmailAttachment("tickets-7.pdf", "application/pdf", pdf) });

        var message = Assert.Single(_server.Messages);

        Assert.Equal("viewer@gmail.com", message.To.Mailboxes.Single().Address);
        Assert.Equal("cinema.tests@gmail.com", message.From.Mailboxes.Single().Address);
        Assert.Equal("CinemaWebsite", message.From.Mailboxes.Single().Name);
        Assert.Equal("Билеты на фильм «Годзилла» — CinemaWebsite", message.Subject);
        Assert.Contains("Ваши билеты", message.HtmlBody);

        var attachment = Assert.Single(message.Attachments.OfType<MimePart>());

        Assert.Equal("tickets-7.pdf", attachment.FileName);
        Assert.Equal("application", attachment.ContentType.MediaType);
        Assert.Equal("pdf", attachment.ContentType.MediaSubtype);
        Assert.Equal(pdf, await ReadAttachmentAsync(attachment));
    }

    [Fact]
    public async Task SendAsync_ShouldAuthenticateWithConfiguredAccount()
    {
        await _mailer.SendAsync(
            "viewer@gmail.com",
            "Тема",
            "<p>Текст</p>",
            Array.Empty<EmailAttachment>());

        var authentication = Assert.Single(_server.Authentications);

        Assert.Equal("cinema.tests@gmail.com", authentication.UserName);
        Assert.Equal("demo-app-password", authentication.Password);
        Assert.Empty(Assert.Single(_server.Messages).Attachments);
    }

    [Fact]
    public async Task SendAsync_ShouldSendSeveralLettersOverSeparateConnections()
    {
        foreach (var recipient in new[] { "first@gmail.com", "second@gmail.com" })
        {
            await _mailer.SendAsync(
                recipient,
                "Тема",
                "<p>Текст</p>",
                Array.Empty<EmailAttachment>());
        }

        Assert.Equal(2, _server.Messages.Count);
        Assert.Equal(
            new[] { "first@gmail.com", "second@gmail.com" },
            _server.Messages.Select(message => message.To.Mailboxes.Single().Address));
    }

    // Неверный пароль приложения: отправка завершается ошибкой, письмо не доставлено.
    [Fact]
    public async Task SendAsync_ShouldThrow_WhenServerRejectsAuthentication()
    {
        _server.RejectAuthentication = true;

        await Assert.ThrowsAnyAsync<Exception>(() => _mailer.SendAsync(
            "viewer@gmail.com",
            "Тема",
            "<p>Текст</p>",
            Array.Empty<EmailAttachment>()));

        Assert.Empty(_server.Messages);
    }

    // Сервер принимает соединение, но не отвечает по SMTP: отправка не
    // зависает, а завершается ошибкой по тайм-ауту.
    [Fact]
    public async Task SendAsync_ShouldThrow_WhenServerDoesNotRespond()
    {
        var options = _server.CreateOptions();

        using var silent = new TcpListener(IPAddress.Loopback, 0);

        silent.Start();

        options.Port = ((IPEndPoint)silent.LocalEndpoint).Port;

        var impatientMailer = new SmtpTicketMailer(options, TimeSpan.FromSeconds(2));

        var exception = await Assert.ThrowsAsync<TimeoutException>(
            () => impatientMailer.SendAsync(
                "viewer@gmail.com",
                "Тема",
                "<p>Текст</p>",
                Array.Empty<EmailAttachment>()));

        Assert.Contains("не ответил", exception.Message);
        Assert.DoesNotContain("demo-app-password", exception.ToString());
        Assert.Empty(_server.Messages);
    }

    // Порт закрыт: соединение отклонено.
    [Fact]
    public async Task SendAsync_ShouldThrow_WhenConnectionIsRefused()
    {
        var options = _server.CreateOptions();

        using var probe = new TcpListener(IPAddress.Loopback, 0);

        probe.Start();

        options.Port = ((IPEndPoint)probe.LocalEndpoint).Port;

        probe.Stop();

        var refusedMailer = new SmtpTicketMailer(options);

        var exception = await Assert.ThrowsAnyAsync<Exception>(
            () => refusedMailer.SendAsync(
                "viewer@gmail.com",
                "Тема",
                "<p>Текст</p>",
                Array.Empty<EmailAttachment>()));

        Assert.DoesNotContain("demo-app-password", exception.ToString());
        Assert.Empty(_server.Messages);
    }

    [Fact]
    public async Task SendAsync_ShouldThrow_WhenMailIsNotConfigured()
    {
        var mailer = new SmtpTicketMailer(new SmtpOptions());

        Assert.False(mailer.IsConfigured);

        await Assert.ThrowsAsync<InvalidOperationException>(() => mailer.SendAsync(
            "viewer@gmail.com",
            "Тема",
            "<p>Текст</p>",
            Array.Empty<EmailAttachment>()));

        Assert.Empty(_server.Authentications);
    }

    [Fact]
    public async Task SendAsync_ShouldThrow_WhenRecipientAddressIsInvalid()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _mailer.SendAsync(
            "это не адрес",
            "Тема",
            "<p>Текст</p>",
            Array.Empty<EmailAttachment>()));

        Assert.Empty(_server.Messages);
    }
}
