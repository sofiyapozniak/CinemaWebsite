using System.Globalization;
using System.Text;
using CinemaWebsite.BLL.Models.Bookings;

namespace CinemaWebsite.BLL.Services.Bookings;

/// <summary>
/// Текст письма с билетами: тема, краткая версия и HTML. Значения из базы
/// экранируются, чтобы они не могли изменить разметку письма. Личные данные
/// владельца в письмо не добавляются — оно приходит на его же адрес.
/// </summary>
public static class TicketEmailText
{
    private const string SiteName = "CinemaWebsite";

    private static readonly CultureInfo RussianCulture = new("ru-RU");

    public static string GetSubject(string movieTitle)
    {
        return $"Билеты на фильм «{movieTitle}» — {SiteName}";
    }

    // Имя вложения латиницей: так оно одинаково читается в почтовых клиентах.
    public static string GetAttachmentFileName(long bookingId)
    {
        return $"tickets-{bookingId}.pdf";
    }

    public static string BuildText(IReadOnlyList<TicketDocumentData> tickets)
    {
        var builder = new StringBuilder();

        builder.AppendLine("Здравствуйте!");
        builder.AppendLine();
        builder.AppendLine($"Ваши билеты на фильм «{tickets[0].Ticket.MovieTitle}»:");
        builder.AppendLine();

        foreach (var ticket in tickets)
        {
            builder.AppendLine(Describe(ticket.Ticket));
        }

        builder.AppendLine();
        builder.AppendLine("Билеты прикреплены к письму в формате PDF. ");
        builder.AppendLine("Предъявите QR-код из PDF при входе в зал.");
        builder.AppendLine();
        builder.AppendLine("Письмо отправлено автоматически, отвечать на него не нужно.");
        builder.AppendLine();
        builder.Append(SiteName);

        return builder.ToString();
    }

    public static string BuildHtml(IReadOnlyList<TicketDocumentData> tickets)
    {
        var builder = new StringBuilder(tickets.Count * 640 + 1024);

        builder.Append("<div style=\"font-family:Arial,Helvetica,sans-serif;color:#1f2430;max-width:640px;\">");
        builder.Append("<h2 style=\"margin:0 0 8px;font-size:20px;\">Ваши билеты</h2>");
        builder.Append("<p style=\"margin:0 0 12px;font-size:15px;\">Здравствуйте! ");
        builder.Append("Билеты на фильм <b>");
        builder.Append(Escape(tickets[0].Ticket.MovieTitle));
        builder.Append("</b> прикреплены к этому письму в формате PDF.</p>");
        builder.Append("<table cellspacing=\"0\" cellpadding=\"0\" ");
        builder.Append("style=\"width:100%;border-collapse:collapse;font-size:14px;\">");

        foreach (var ticket in tickets)
        {
            builder.Append("<tr><td style=\"padding:10px 0;border-top:1px solid #e5e7eb;\">");
            builder.Append("<div style=\"font-weight:bold;\">");
            builder.Append(Escape(ticket.Ticket.Number));
            builder.Append("</div><div>");
            builder.Append(Escape(Describe(ticket.Ticket)));
            builder.Append("</div></td></tr>");
        }

        builder.Append("</table>");
        builder.Append("<p style=\"margin:16px 0 0;font-size:14px;\">");
        builder.Append("Предъявите QR-код из PDF при входе в зал.</p>");
        builder.Append("<p style=\"margin:16px 0 0;font-size:12px;color:#6b7280;\">");
        builder.Append("Письмо отправлено автоматически, отвечать на него не нужно.<br>");
        builder.Append(SiteName);
        builder.Append("</p></div>");

        return builder.ToString();
    }

    private static string Describe(TicketResponse ticket)
    {
        var startTime = ticket.StartTime.ToString(
            "d MMMM yyyy, HH:mm",
            RussianCulture);

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{ticket.Number} — {startTime}, {ticket.CinemaName}, " +
            $"зал {ticket.HallName}, ряд {ticket.RowNumber}, " +
            $"место {ticket.SeatNumber}, " +
            $"{ticket.Price.ToString("0.00", CultureInfo.InvariantCulture)} BYN");
    }

    private static string Escape(string? value)
    {
        return System.Net.WebUtility.HtmlEncode(value) ?? string.Empty;
    }
}
