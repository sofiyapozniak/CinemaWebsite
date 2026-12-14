using CinemaWebsite.BLL.Services.Bookings;
using CinemaWebsite.Tests.Helpers;

namespace CinemaWebsite.Tests.Email;

public class TicketEmailTextTests
{
    [Fact]
    public void GetSubject_ShouldContainMovieTitle()
    {
        Assert.Equal(
            "Билеты на фильм «Годзилла: Планета чудовищ» — CinemaWebsite",
            TicketEmailText.GetSubject("Годзилла: Планета чудовищ"));
    }

    [Fact]
    public void GetAttachmentFileName_ShouldBeLatinAndUnique()
    {
        Assert.Equal("tickets-12.pdf", TicketEmailText.GetAttachmentFileName(12));
    }

    [Fact]
    public void BuildText_ShouldDescribeEveryTicket()
    {
        var tickets = new[]
        {
            TicketSamples.CreateDocument(id: 126),
            TicketSamples.CreateDocument(id: 127)
        };

        var text = TicketEmailText.BuildText(tickets);

        Assert.Contains("CW-0000000126", text);
        Assert.Contains("CW-0000000127", text);
        Assert.Contains("14 декабря 2026, 19:40", text);
        Assert.Contains("SoCinema", text);
        Assert.Contains("зал Красный", text);
        Assert.Contains("ряд 5", text);
        Assert.Contains("место 12", text);
        Assert.Contains("15.00 BYN", text);
        Assert.Contains("QR-код", text);
    }

    [Fact]
    public void BuildHtml_ShouldContainEveryTicket()
    {
        var tickets = new[]
        {
            TicketSamples.CreateDocument(id: 126),
            TicketSamples.CreateDocument(id: 127)
        };

        var html = TicketEmailText.BuildHtml(tickets);

        Assert.Contains("<b>Годзилла: Планета чудовищ</b>", html);
        Assert.Contains("CW-0000000126", html);
        Assert.Contains("CW-0000000127", html);
        Assert.Contains("14 декабря 2026, 19:40", html);
        Assert.Contains("15.00 BYN", html);
    }

    // Название фильма вводит администратор: HTML-разметка в нём не выполняется.
    [Fact]
    public void BuildHtml_ShouldEscapeMarkup_InDatabaseValues()
    {
        const string hostileTitle = "<script>alert('xss')</script> <img src=x onerror=alert(1)>";

        var html = TicketEmailText.BuildHtml(
            new[] { TicketSamples.CreateDocument(movieTitle: hostileTitle) });

        Assert.DoesNotContain("<script>", html);
        Assert.DoesNotContain("<img", html);
        Assert.DoesNotContain("<b><", html);
        Assert.Contains("&lt;script&gt;", html);
    }

    [Fact]
    public void BuildText_ShouldKeepMarkupAsPlainText()
    {
        const string title = "<b>Не жирный</b> & «кавычки»";

        var text = TicketEmailText.BuildText(
            new[] { TicketSamples.CreateDocument(movieTitle: title) });

        Assert.Contains(title, text);
    }

    // Код проверки — это пропуск в зал: в тексте письма его нет,
    // он есть только в QR-коде внутри PDF-вложения.
    [Fact]
    public void BuildHtmlAndText_ShouldNotContainVerificationCode()
    {
        var tickets = new[] { TicketSamples.CreateDocument() };

        var html = TicketEmailText.BuildHtml(tickets);
        var text = TicketEmailText.BuildText(tickets);

        Assert.DoesNotContain(TicketSamples.VerificationCode, html);
        Assert.DoesNotContain(TicketSamples.VerificationCode, text);
        Assert.DoesNotContain("code=", html);
        Assert.DoesNotContain("code=", text);
    }
}
