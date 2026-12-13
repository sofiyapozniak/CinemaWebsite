using System.Text;
using CinemaWebsite.Api.Services.Tickets;
using CinemaWebsite.BLL.Services.Bookings;
using CinemaWebsite.Tests.Helpers;

namespace CinemaWebsite.Tests.Tickets;

public class QuestPdfTicketDocumentServiceTests
{
    private readonly QuestPdfTicketDocumentService _service = new(
        new QrCodeTicketService(),
        new TestWebHostEnvironment());

    private static int CountPages(byte[] pdf)
    {
        // Объект страницы в PDF записывается как «/Type /Page» и отличается
        // от каталога страниц «/Type /Pages».
        var text = Encoding.Latin1.GetString(pdf);

        return CountOccurrences(text, "/Type /Page")
            - CountOccurrences(text, "/Type /Pages");
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var index = 0;

        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }

    [Fact]
    public void CreatePdf_ShouldReturnValidPdf_ForActiveTicket()
    {
        var pdf = _service.CreatePdf(new[] { TicketSamples.CreateDocument() });

        Assert.StartsWith("%PDF-", Encoding.Latin1.GetString(pdf));
        Assert.EndsWith("%%EOF", Encoding.Latin1.GetString(pdf).TrimEnd());
        Assert.Equal(1, CountPages(pdf));
        Assert.True(pdf.Length > 1000, "PDF подозрительно маленький.");
    }

    [Fact]
    public void CreatePdf_ShouldCreatePagePerTicket()
    {
        var tickets = new[]
        {
            TicketSamples.CreateDocument(id: 126),
            TicketSamples.CreateDocument(id: 127),
            TicketSamples.CreateDocument(id: 128)
        };

        var pdf = _service.CreatePdf(tickets);

        Assert.Equal(3, CountPages(pdf));
    }

    // Возвращённый билет отличается от действующего (печать «НЕДЕЙСТВИТЕЛЕН»).
    [Fact]
    public void CreatePdf_ShouldMarkRefundedTicket()
    {
        var active = _service.CreatePdf(new[] { TicketSamples.CreateDocument() });
        var refunded = _service.CreatePdf(
            new[] { TicketSamples.CreateDocument(status: "refunded") });

        Assert.NotEqual(active, refunded);
        Assert.Equal(1, CountPages(refunded));
    }

    // Постер находится только в папке wwwroot/posters: путь из базы
    // не может открыть файл за её пределами.
    [Theory]
    [InlineData("/posters/../../appsettings.json")]
    [InlineData("/posters/../secrets.txt")]
    [InlineData("/posters/..%2F..%2Fweb.config")]
    [InlineData("/posters//etc/passwd")]
    [InlineData("posters/godzilla.jpg")]
    [InlineData("/uploads/avatar.png")]
    [InlineData("https://example.com/poster.jpg")]
    [InlineData("")]
    [InlineData(null)]
    public void CreatePdf_ShouldIgnorePosterPathOutsidePostersFolder(string? posterUrl)
    {
        var document = TicketSamples.CreateDocument(posterUrl: posterUrl!);

        var pdf = _service.CreatePdf(new[] { document });

        Assert.StartsWith("%PDF-", Encoding.Latin1.GetString(pdf));
        Assert.Equal(1, CountPages(pdf));
    }

    // Файл постера отсутствует или повреждён — билет всё равно создаётся.
    [Theory]
    [InlineData("/posters/missing-poster.jpg")]
    [InlineData("/posters/not-an-image.png")]
    public void CreatePdf_ShouldCreateTicket_WhenPosterIsUnavailable(string posterUrl)
    {
        var pdf = _service.CreatePdf(
            new[] { TicketSamples.CreateDocument(posterUrl: posterUrl) });

        Assert.Equal(1, CountPages(pdf));
    }

    [Fact]
    public void CreatePdf_ShouldNotFail_OnLongTitle()
    {
        var document = TicketSamples.CreateDocument(
            movieTitle: "Очень длинное название фильма, которое не помещается " +
                        "в одну строку и должно переноситься на билете");

        var pdf = _service.CreatePdf(new[] { document });

        // Длинный текст не создаёт лишних страниц.
        Assert.Equal(1, CountPages(pdf));
    }

    [Fact]
    public async Task CreatePdf_ShouldNotFail_OnConcurrentRequests()
    {
        var tasks = Enumerable.Range(0, 8)
            .Select(index => Task.Run(() => _service.CreatePdf(
                new[] { TicketSamples.CreateDocument(id: 200 + index) })))
            .ToArray();

        var documents = await Task.WhenAll(tasks);

        Assert.All(documents, pdf => Assert.Equal(1, CountPages(pdf)));
        Assert.Equal(8, documents.Select(pdf => Convert.ToHexString(
                System.Security.Cryptography.SHA256.HashData(pdf)))
            .Distinct()
            .Count());
    }

    [Fact]
    public void CreatePdf_ShouldThrow_WhenThereAreNoTickets()
    {
        Assert.Throws<ArgumentException>(
            () => _service.CreatePdf(Array.Empty<TicketDocumentData>()));
    }
}
