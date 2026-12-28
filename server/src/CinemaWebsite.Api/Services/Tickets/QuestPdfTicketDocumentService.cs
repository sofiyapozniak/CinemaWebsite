using System.Globalization;
using System.Text;
using CinemaWebsite.BLL.Models.Bookings;
using CinemaWebsite.BLL.Services.Bookings;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CinemaWebsite.Api.Services.Tickets;

/// <summary>
/// Электронный билет в PDF: страница A5 (альбомная) на каждый билет —
/// постер, название фильма, дата и время, кинотеатр и зал, ряд и место,
/// цена, номер билета, код проверки и QR-код со ссылкой на страницу проверки.
/// Возвращённый билет помечается печатью «НЕДЕЙСТВИТЕЛЕН».
/// </summary>
public class QuestPdfTicketDocumentService : ITicketDocumentService
{
    private const string ActiveTicketStatus = "active";
    private const string PostersFolder = "posters";
    private const string PostersUrlPrefix = "/posters/";

    private const string RefundedStatusText = "ВОЗВРАЩЁН · НЕДЕЙСТВИТЕЛЕН";
    private const string ActiveStatusText = "ДЕЙСТВИТЕЛЕН";
    private const string RefundedStampText = "НЕДЕЙСТВИТЕЛЕН";
    private const float RefundedStampAngle = -18f;

    private static readonly Color Ink = Color.FromHex("#1F2430");
    private static readonly Color Muted = Color.FromHex("#6B7280");
    private static readonly Color Accent = Color.FromHex("#7C3AED");
    private static readonly Color AccentSurface = Color.FromHex("#EDE9FE");
    private static readonly Color Danger = Color.FromHex("#C81E1E");
    private static readonly Color Success = Color.FromHex("#15803D");
    private static readonly Color Paper = Color.FromHex("#FFFFFF");
    private static readonly Color Line = Color.FromHex("#D9DCE3");

    // Подложка печати: белый с прозрачностью, чтобы текст билета
    // просвечивал под штампом «НЕДЕЙСТВИТЕЛЕН».
    private static readonly Color StampSurface = Color.FromARGB(200, 255, 255, 255);

    private static readonly CultureInfo RussianCulture = new("ru-RU");

    private readonly ITicketQrCodeService _qrCodeService;
    private readonly IWebHostEnvironment _environment;
    private readonly IServiceScopeFactory? _scopeFactory;

    static QuestPdfTicketDocumentService()
    {
        // Бесплатная лицензия Community: учебные и личные проекты
        // и компании с выручкой до 1 млн долларов в год.
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public QuestPdfTicketDocumentService(
        ITicketQrCodeService qrCodeService,
        IWebHostEnvironment environment,
        IServiceScopeFactory? scopeFactory = null)
    {
        _qrCodeService = qrCodeService;
        _environment = environment;
        _scopeFactory = scopeFactory;
    }

    public byte[] CreatePdf(IReadOnlyList<TicketDocumentData> tickets)
    {
        return CreateDocument(tickets).GeneratePdf();
    }

    // Документ отдельно от генерации файла: страницы можно отрендерить
    // в изображения для проверки вёрстки и предварительного просмотра.
    public IDocument CreateDocument(IReadOnlyList<TicketDocumentData> tickets)
    {
        if (tickets.Count == 0)
        {
            throw new ArgumentException(
                "Для документа нужен хотя бы один билет.",
                nameof(tickets));
        }

        // Постеры и QR-коды готовятся заранее: чтение файлов не должно
        // выполняться во время компоновки страниц.
        var pages = tickets
            .Select(ticket => new TicketPage(
                ticket,
                LoadPoster(ticket.Ticket.PosterUrl),
                _qrCodeService.CreatePng(ticket.VerificationUrl)))
            .ToList();

        return Document.Create(container =>
        {
            foreach (var page in pages)
            {
                ComposePage(container, page);
            }
        });
    }

    private static void ComposePage(IDocumentContainer container, TicketPage page)
    {
        var ticket = page.Ticket.Ticket;
        var isRefunded = ticket.Status != ActiveTicketStatus;

        container.Page(descriptor =>
        {
            descriptor.Size(PageSizes.A5.Landscape());
            descriptor.Margin(8, Unit.Millimetre);
            descriptor.PageColor(Paper);
            descriptor.DefaultTextStyle(style => style.FontSize(10).FontColor(Ink));

            descriptor.Content()
                .AlignMiddle()
                .Border(1, Unit.Point)
                .BorderColor(isRefunded ? Danger : Line)
                .CornerRadius(3, Unit.Millimetre)
                .Padding(5, Unit.Millimetre)
                .Column(column =>
                {
                    column.Spacing(4, Unit.Millimetre);

                    column.Item().Row(row =>
                    {
                        row.Spacing(6, Unit.Millimetre);

                        row.ConstantItem(46, Unit.Millimetre)
                            .Height(68, Unit.Millimetre)
                            .Element(poster => ComposePoster(poster, page));

                        row.RelativeItem()
                            .Element(details => ComposeDetails(details, ticket));

                        row.ConstantItem(38, Unit.Millimetre)
                            .AlignTop()
                            .Image(page.QrCode)
                            .FitArea();
                    });

                    column.Item().LineHorizontal(1, Unit.Point).LineColor(Line);

                    column.Item().Element(footer =>
                        ComposeFooter(footer, page, isRefunded));
                });

            if (isRefunded)
            {
                // Печать поверх билета: возвращённый билет нельзя принять.
                // Полупрозрачная белая подложка сохраняет читаемость текста
                // билета под печатью.
                descriptor.Foreground()
                    .AlignMiddle()
                    .AlignCenter()
                    .Rotate(RefundedStampAngle)
                    .Text(RefundedStampText)
                    .FontSize(34)
                    .Bold()
                    .FontColor(Danger)
                    .BackgroundColor(StampSurface);
            }
        });
    }

    private static void ComposePoster(IContainer container, TicketPage page)
    {
        if (page.Poster != null)
        {
            container.Image(page.Poster).FitArea();

            return;
        }

        // Постера нет (фильм добавлен без файла) — заглушка с названием сайта.
        container
            .Background(AccentSurface)
            .AlignCenter()
            .AlignMiddle()
            .Text("CinemaWebsite")
            .FontSize(11)
            .SemiBold()
            .FontColor(Accent);
    }

    private static void ComposeDetails(IContainer container, TicketResponse ticket)
    {
        container.Column(column =>
        {
            column.Spacing(1.5f, Unit.Millimetre);

            column.Item()
                .Text("ЭЛЕКТРОННЫЙ БИЛЕТ")
                .FontSize(8)
                .FontColor(Muted)
                .LetterSpacing(0.12f);

            column.Item()
                .Text(ticket.MovieTitle)
                .FontSize(16)
                .Bold();

            column.Item()
                .Text(ticket.StartTime.ToString("d MMMM yyyy, HH:mm", RussianCulture))
                .FontSize(12)
                .SemiBold()
                .FontColor(Accent);

            column.Item().Text(text =>
            {
                text.Span("Кинотеатр: ").FontColor(Muted);
                text.Span(ticket.CinemaName).SemiBold();

                if (!string.IsNullOrWhiteSpace(ticket.CinemaAddress))
                {
                    text.Span($" · {ticket.CinemaAddress}").FontColor(Muted);
                }
            });

            column.Item().Text(text =>
            {
                text.Span("Зал: ").FontColor(Muted);
                text.Span(ticket.HallName).SemiBold();
            });

            column.Item()
                .PaddingTop(1.5f, Unit.Millimetre)
                .Text(text =>
                {
                    text.Span("Ряд ").FontColor(Muted);
                    text.Span(ticket.RowNumber.ToString(CultureInfo.InvariantCulture))
                        .FontSize(14)
                        .Bold();
                    text.Span("    Место ").FontColor(Muted);
                    text.Span(ticket.SeatNumber.ToString(CultureInfo.InvariantCulture))
                        .FontSize(14)
                        .Bold();
                    text.Span($" · {ticket.SeatTypeName}").FontColor(Muted);
                });
        });
    }

    private static void ComposeFooter(IContainer container, TicketPage page, bool isRefunded)
    {
        var ticket = page.Ticket.Ticket;

        container.Row(row =>
        {
            row.Spacing(6, Unit.Millimetre);

            row.RelativeItem(1.1f)
                .Element(cell => ComposeFooterCell(cell, "Билет", ticket.Number, Ink));

            row.RelativeItem(1.7f)
                .Element(cell => ComposeFooterCell(
                    cell,
                    "Код проверки",
                    FormatCode(page.Ticket.VerificationCode),
                    Ink));

            row.RelativeItem(0.8f)
                .Element(cell => ComposeFooterCell(cell, "Цена", FormatPrice(ticket.Price), Ink));

            row.RelativeItem(1.5f)
                .Element(cell => ComposeFooterCell(
                    cell,
                    "Статус",
                    isRefunded ? RefundedStatusText : ActiveStatusText,
                    isRefunded ? Danger : Success));
        });
    }

    private static void ComposeFooterCell(
        IContainer container,
        string caption,
        string value,
        Color valueColor)
    {
        container.Column(column =>
        {
            column.Item().Text(caption).FontSize(7.5f).FontColor(Muted);
            column.Item().Text(value).FontSize(9.5f).SemiBold().FontColor(valueColor);
        });
    }

    // Код печатается группами по 4 символа, чтобы его удобно было сверять.
    private static string FormatCode(string code)
    {
        return string.Join('-', Chunk(code, 4));
    }

    private static IEnumerable<string> Chunk(string value, int size)
    {
        for (var index = 0; index < value.Length; index += size)
        {
            yield return value.Substring(index, Math.Min(size, value.Length - index));
        }
    }

    private static string FormatPrice(decimal price)
    {
        return price.ToString("0.00", CultureInfo.InvariantCulture) + " BYN";
    }

    // Постер берётся только из папки wwwroot/posters по имени файла:
    // путь из базы не может вывести за пределы этой папки.
    private byte[]? LoadPoster(string? posterUrl)
    {
        if (posterUrl?.StartsWith("/api/documents/", StringComparison.Ordinal) == true && _scopeFactory != null)
        {
            var parts = posterUrl.Split('/');
            if (parts.Length != 5 || parts[4] != "content" || !long.TryParse(parts[3], out var id)) return null;
            return LoadStoredPosterAsync(id).GetAwaiter().GetResult();
        }
        if (string.IsNullOrWhiteSpace(posterUrl) ||
            !posterUrl.StartsWith(PostersUrlPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var fileName = posterUrl[PostersUrlPrefix.Length..];

        if (fileName.Length == 0 ||
            fileName.Contains('/') ||
            fileName.Contains('\\') ||
            fileName.Contains(".."))
        {
            return null;
        }

        var webRoot = _environment.WebRootPath;

        if (string.IsNullOrWhiteSpace(webRoot))
        {
            webRoot = Path.Combine(_environment.ContentRootPath, "wwwroot");
        }

        try
        {
            var filePath = Path.Combine(webRoot, PostersFolder, fileName);

            if (!File.Exists(filePath))
            {
                return null;
            }

            var bytes = File.ReadAllBytes(filePath);

            return IsSupportedImage(bytes) ? bytes : null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private async Task<byte[]?> LoadStoredPosterAsync(long id)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var scope = _scopeFactory!.CreateAsyncScope();
        var documents = scope.ServiceProvider.GetRequiredService<CinemaWebsite.BLL.Services.Documents.DocumentsService>();
        var storage = scope.ServiceProvider.GetRequiredService<CinemaWebsite.DAL.Abstractions.IObjectStorage>();
        try
        {
            var document = await documents.FindAsync(id, timeout.Token).ConfigureAwait(false);
            if (document == null || document.DocumentType != "poster" || document.SizeBytes > 10 * 1024 * 1024) return null;
            using var stored = await storage.GetAsync(document.BucketName, document.ObjectKey, null, null, timeout.Token).ConfigureAwait(false);
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int count;
            while ((count = await stored.Content.ReadAsync(chunk, timeout.Token).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + count > 10 * 1024 * 1024) return null;
                buffer.Write(chunk, 0, count);
            }
            var bytes = buffer.ToArray();
            return IsSupportedImage(bytes) ? bytes : null;
        }
        catch (CinemaWebsite.DAL.Abstractions.StorageUnavailableException) { return null; }
        catch (KeyNotFoundException) { return null; }
        catch (OperationCanceledException) { return null; }
    }

    // Проверка сигнатуры файла: содержимое должно совпадать с расширением,
    // иначе вместо изображения в PDF может попасть произвольный файл.
    private static bool IsSupportedImage(byte[] bytes)
    {
        if (bytes.Length < 12)
        {
            return false;
        }

        var isJpeg = bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF;
        var isPng = bytes[0] == 0x89 && bytes[1] == 0x50 &&
                    bytes[2] == 0x4E && bytes[3] == 0x47;
        var isWebP = Encoding.ASCII.GetString(bytes, 0, 4) == "RIFF" &&
                     Encoding.ASCII.GetString(bytes, 8, 4) == "WEBP";

        return isJpeg || isPng || isWebP;
    }

    private sealed record TicketPage(
        TicketDocumentData Ticket,
        byte[]? Poster,
        byte[] QrCode);
}
