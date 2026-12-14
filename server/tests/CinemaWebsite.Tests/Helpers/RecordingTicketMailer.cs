using CinemaWebsite.BLL.Services.Bookings;

namespace CinemaWebsite.Tests.Helpers;

/// <summary>
/// Отправка писем для тестов: запоминает письма и позволяет сымитировать
/// незаданную почту или сбой сервера.
/// </summary>
public sealed class RecordingTicketMailer : ITicketMailer
{
    private readonly object _sync = new();
    private readonly List<SentMessage> _sent = new();

    public bool IsConfigured { get; set; } = true;

    // Если задано, каждая отправка завершается этой ошибкой.
    public Exception? SendError { get; set; }

    public int SendCount
    {
        get
        {
            lock (_sync)
            {
                return _sent.Count;
            }
        }
    }

    public IReadOnlyList<SentMessage> Sent
    {
        get
        {
            lock (_sync)
            {
                return _sent.ToList();
            }
        }
    }

    public Task SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        IReadOnlyList<EmailAttachment> attachments,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (SendError != null)
        {
            throw SendError;
        }

        lock (_sync)
        {
            _sent.Add(new SentMessage(
                toEmail,
                subject,
                htmlBody,
                attachments.ToList()));
        }

        return Task.CompletedTask;
    }

    public sealed record SentMessage(
        string ToEmail,
        string Subject,
        string HtmlBody,
        IReadOnlyList<EmailAttachment> Attachments);
}
