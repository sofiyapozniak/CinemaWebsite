using CinemaWebsite.BLL.Services.Bookings;

namespace CinemaWebsite.Tests.Bookings;

public class TicketVerificationTests
{
    // 80 бит случайности: 16 символов по 5 бит.
    [Fact]
    public void NewCode_ShouldReturn16Characters_WithoutAmbiguousLetters()
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            var code = TicketVerification.NewCode();

            Assert.Equal(TicketVerification.CodeLength, code.Length);
            Assert.Matches("^[0123456789ABCDEFGHJKMNPQRSTVWXYZ]{16}$", code);

            // Буквы, которые легко перепутать с цифрами, не используются.
            Assert.DoesNotContain("O", code);
            Assert.DoesNotContain("I", code);
            Assert.DoesNotContain("L", code);
            Assert.DoesNotContain("U", code);
        }
    }

    [Fact]
    public void NewCode_ShouldBeUnique_ForManyTickets()
    {
        var codes = Enumerable.Range(0, 2000)
            .Select(_ => TicketVerification.NewCode())
            .ToList();

        Assert.Equal(codes.Count, codes.Distinct().Count());
    }

    // Код нельзя предсказать по номеру билета: у соседних билетов коды разные.
    [Fact]
    public void NewCode_ShouldNotDependOnTicketNumber()
    {
        Assert.NotEqual(TicketVerification.NewCode(), TicketVerification.NewCode());
    }

    [Fact]
    public void BuildUrl_ShouldContainTicketNumberAndCode()
    {
        var url = TicketVerification.BuildUrl(
            "http://localhost:5173/",
            "CW-0000000126",
            "7Q4KCM9D2XHJP6ZR");

        Assert.Equal(
            "http://localhost:5173/?ticket=CW-0000000126&code=7Q4KCM9D2XHJP6ZR",
            url);
    }

    [Theory]
    [InlineData("7Q4KCM9D2XHJP6ZR", "7Q4KCM9D2XHJP6ZR")]
    // Код вводят вручную: регистр, пробелы и дефисы не важны.
    [InlineData("7Q4KCM9D2XHJP6ZR", "7q4k cm9d 2xhj p6zr")]
    [InlineData("7Q4KCM9D2XHJP6ZR", "7Q4K-CM9D-2XHJ-P6ZR")]
    [InlineData("7Q4KCM9D2XHJP6ZR", "  7Q4KCM9D2XHJP6ZR  ")]
    // Похожие буквы заменяются цифрами: O → 0, I и L → 1.
    [InlineData("704KCM9D21HJP6ZR", "7O4KCM9D2IHJP6ZR")]
    [InlineData("704KCM9D21HJP6ZR", "7O4KCM9D2LHJP6ZR")]
    public void CodeMatches_ShouldAcceptEquivalentNotation(
        string expectedCode,
        string providedCode)
    {
        Assert.True(TicketVerification.CodeMatches(expectedCode, providedCode));
    }

    [Theory]
    [InlineData("7Q4KCM9D2XHJP6ZR", "7Q4KCM9D2XHJP6ZQ")]
    [InlineData("7Q4KCM9D2XHJP6ZR", "")]
    [InlineData("7Q4KCM9D2XHJP6ZR", null)]
    [InlineData("7Q4KCM9D2XHJP6ZR", "7Q4KCM9D2XHJP6Z")]
    [InlineData("7Q4KCM9D2XHJP6ZR", "77Q4KCM9D2XHJP6ZR")]
    [InlineData(null, "7Q4KCM9D2XHJP6ZR")]
    [InlineData("", "")]
    public void CodeMatches_ShouldRejectWrongCode(
        string? expectedCode,
        string? providedCode)
    {
        Assert.False(TicketVerification.CodeMatches(expectedCode, providedCode));
    }

    [Theory]
    [InlineData("CW-0000000126", 126)]
    [InlineData("cw-0000000126", 126)]
    [InlineData("CW-126", 126)]
    [InlineData("126", 126)]
    [InlineData("  126  ", 126)]
    public void TryParseNumber_ShouldAcceptTicketNumberFormats(
        string value,
        long expectedId)
    {
        Assert.True(TicketVerification.TryParseNumber(value, out var ticketId));
        Assert.Equal(expectedId, ticketId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("CW-")]
    [InlineData("CW-abc")]
    [InlineData("CW-12a6")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("CW-0")]
    [InlineData("99999999999999999999")]
    [InlineData("../etc/passwd")]
    [InlineData("1' OR '1'='1")]
    public void TryParseNumber_ShouldRejectInvalidNumber(string? value)
    {
        Assert.False(TicketVerification.TryParseNumber(value, out _));
    }
}
