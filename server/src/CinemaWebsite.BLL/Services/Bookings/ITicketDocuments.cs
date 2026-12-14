using CinemaWebsite.BLL.Models.Bookings;

namespace CinemaWebsite.BLL.Services.Bookings;

// Данные одного билета для PDF: билет, ссылка проверки для QR-кода
// и код проверки (печатается на билете для ввода вручную).
public sealed record TicketDocumentData(
    TicketResponse Ticket,
    string VerificationUrl,
    string VerificationCode);

/// <summary>
/// Формирует PDF-документ: по одной странице на каждый билет.
/// Реализация находится в слое API (библиотека QuestPDF).
/// </summary>
public interface ITicketDocumentService
{
    byte[] CreatePdf(IReadOnlyList<TicketDocumentData> tickets);
}

/// <summary>
/// QR-код в формате PNG по переданному содержимому.
/// </summary>
public interface ITicketQrCodeService
{
    byte[] CreatePng(string payload);
}

public sealed record EmailAttachment(string FileName, string ContentType, byte[] Content);

/// <summary>
/// Отправка письма с вложениями. Реализация находится в слое API
/// (библиотека MailKit, SMTP Gmail); настройки приходят из окружения.
/// </summary>
public interface ITicketMailer
{
    bool IsConfigured { get; }

    Task SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        IReadOnlyList<EmailAttachment> attachments,
        CancellationToken cancellationToken = default);
}
