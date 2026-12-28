using CinemaWebsite.BLL.Services.Bookings;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace CinemaWebsite.Api.Services.Email;

/// <summary>
/// Отправка письма с вложениями через SMTP (MailKit). Для Gmail используется
/// smtp.gmail.com и пароль приложения. На каждое письмо отводится ограниченное
/// время, чтобы недоступный почтовый сервер не заблокировал очередь.
/// </summary>
public class SmtpTicketMailer : ITicketMailer
{
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(30);

    private readonly SmtpOptions _options;
    private readonly TimeSpan _sendTimeout;

    public SmtpTicketMailer(SmtpOptions options)
        : this(options, SendTimeout)
    {
    }

    // Время ожидания передаётся отдельно, чтобы тестам не ждать настоящих 30 секунд.
    internal SmtpTicketMailer(SmtpOptions options, TimeSpan sendTimeout)
    {
        _options = options;
        _sendTimeout = sendTimeout;
    }

    public bool IsConfigured => _options.IsConfigured;

    public async Task SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        IReadOnlyList<EmailAttachment> attachments,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException("Отправка почты не настроена.");
        }

        if (!MailboxAddress.TryParse(toEmail, out var recipient))
        {
            throw new InvalidOperationException(
                "Некорректный адрес почты получателя.");
        }

        var message = new MimeMessage();

        message.From.Add(new MailboxAddress(_options.FromName, _options.GetFromAddress()));
        message.To.Add(recipient);
        message.Subject = subject;
        message.Date = DateTimeOffset.Now;

        var body = new BodyBuilder { HtmlBody = htmlBody };

        foreach (var attachment in attachments)
        {
            body.Attachments.Add(
                attachment.FileName,
                attachment.Content,
                ContentType.Parse(attachment.ContentType));
        }

        message.Body = body.ToMessageBody();

        using var timeoutSource = CancellationTokenSource
            .CreateLinkedTokenSource(cancellationToken);

        timeoutSource.CancelAfter(_sendTimeout);

        var token = timeoutSource.Token;

        using var client = new SmtpClient();

        try
        {
            await client.ConnectAsync(
                _options.Host,
                _options.Port,
                _options.GetSecurity(),
                token);

            await client.AuthenticateAsync(
                _options.UserName,
                _options.Password,
                token);

            await client.SendAsync(message, token);
            // После успешного DATA сервер уже принял письмо. Ошибка QUIT не должна
            // запускать повторную доставку того же письма.
            try { await client.DisconnectAsync(true, token); }
            catch (Exception exception) when (exception is IOException or SmtpProtocolException or SmtpCommandException or OperationCanceledException) { }
        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"Почтовый сервер не ответил за {_sendTimeout.TotalSeconds:0} секунд.");
        }
    }
}
