using CinemaWebsite.Api.Services.Tickets;
using CinemaWebsite.BLL.Services.Bookings;
using CinemaWebsite.Tests.Helpers;

namespace CinemaWebsite.Tests.Tickets;

public class QrCodeTicketServiceTests
{
    private readonly QrCodeTicketService _service = new();

    private static string CreatePayload(long ticketId, string code)
    {
        return TicketVerification.BuildUrl(
            TicketSamples.VerificationBaseUrl,
            BookingRules.GetTicketNumber(ticketId),
            code);
    }

    [Fact]
    public void CreatePng_ShouldEncodeVerificationUrl_WithTicketNumberAndCode()
    {
        var payload = CreatePayload(126, "7Q4KCM9D2XHJP6ZR");

        var png = _service.CreatePng(payload);

        // Текст читается из самого изображения независимым декодером.
        Assert.Contains(payload, QrCodeDecoder.DecodeAll(png));
    }

    // У каждого билета свой QR-код: код проверки уникален даже при одинаковых ссылках.
    [Fact]
    public void CreatePng_ShouldEncodeDifferentCodes_ForDifferentTickets()
    {
        var first = CreatePayload(126, "7Q4KCM9D2XHJP6ZR");
        var second = CreatePayload(127, "GW2YTX0B8NFA4KVH");

        var firstDecoded = QrCodeDecoder.DecodeAll(_service.CreatePng(first));
        var secondDecoded = QrCodeDecoder.DecodeAll(_service.CreatePng(second));

        Assert.Contains(first, firstDecoded);
        Assert.Contains(second, secondDecoded);
        Assert.DoesNotContain(second, firstDecoded);
        Assert.DoesNotContain(first, secondDecoded);
    }

    [Fact]
    public void CreatePng_ShouldReturnSquareImage_WithWhiteQuietZone()
    {
        var payload = CreatePayload(126, "7Q4KCM9D2XHJP6ZR");

        var png = _service.CreatePng(payload);

        // Сигнатура PNG.
        Assert.Equal(
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A },
            png.Take(8));

        var image = PngImage.Parse(png);

        Assert.Equal(image.Width, image.Height);
        Assert.True(image.Width >= 210, $"QR-код слишком мал: {image.Width}px");

        // Рамка вокруг кода белая — иначе камера может не распознать код
        // рядом с тёмным оформлением билета. Проверяются крайние ряды
        // и столбцы изображения.
        for (var offset = 0; offset < image.Width; offset++)
        {
            Assert.False(image.IsDark(offset, 0));
            Assert.False(image.IsDark(offset, image.Height - 1));
            Assert.False(image.IsDark(0, offset));
            Assert.False(image.IsDark(image.Width - 1, offset));
        }
    }

    [Fact]
    public void CreatePng_ShouldBeDeterministic_ForSamePayload()
    {
        var payload = CreatePayload(126, "7Q4KCM9D2XHJP6ZR");

        Assert.Equal(_service.CreatePng(payload), _service.CreatePng(payload));
    }

    [Fact]
    public void CreatePng_ShouldHandleCyrillicHost()
    {
        // Адрес страницы проверки кодируется как UTF-8.
        var payload = "http://локальный-сайт/билет?ticket=CW-0000000126&code=7Q4KCM9D2XHJP6ZR";

        var png = _service.CreatePng(payload);

        Assert.NotEmpty(png);
        Assert.Equal(png.Take(8), new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
    }
}
