using System.Security.Cryptography;
using System.Text;

namespace CinemaWebsite.BLL.Services.Bookings;

/// <summary>
/// Код проверки билета и ссылка для QR-кода. Код случайный и хранится только
/// в базе: номер билета последовательный, поэтому по одному номеру билет
/// проверить или подобрать нельзя.
/// </summary>
public static class TicketVerification
{
    // 10 случайных байт дают 80 бит — 16 символов алфавита без похожих букв.
    private const int CodeByteLength = 10;

    public const int CodeLength = 16;

    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    public static string NewCode()
    {
        var bytes = RandomNumberGenerator.GetBytes(CodeByteLength);
        var builder = new StringBuilder(CodeLength);
        var pendingBits = 0;
        var accumulator = 0;

        foreach (var value in bytes)
        {
            accumulator = (accumulator << 8) | value;
            pendingBits += 8;

            while (pendingBits >= 5)
            {
                pendingBits -= 5;
                builder.Append(Alphabet[(accumulator >> pendingBits) & 31]);
            }
        }

        return builder.ToString();
    }

    // Адрес публичной страницы проверки, который попадает в QR-код.
    public static string BuildUrl(string baseUrl, string ticketNumber, string code)
    {
        return $"{baseUrl.TrimEnd('/')}/?ticket={Uri.EscapeDataString(ticketNumber)}&code={code}";
    }

    // Код вводят и вручную: пробелы и дефисы не важны, похожие буквы
    // заменяются цифрами (O → 0, I и L → 1).
    public static string NormalizeCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(code.Length);

        foreach (var character in code.Trim().ToUpperInvariant())
        {
            if (char.IsWhiteSpace(character) || character == '-' || character == '_')
            {
                continue;
            }

            builder.Append(character switch
            {
                'O' => '0',
                'I' or 'L' => '1',
                _ => character
            });
        }

        return builder.ToString();
    }

    // Сравнение не зависит от совпадения первых символов.
    public static bool CodeMatches(string? expectedCode, string? providedCode)
    {
        var expected = NormalizeCode(expectedCode);
        var provided = NormalizeCode(providedCode);

        if (expected.Length != CodeLength || provided.Length != expected.Length)
        {
            return false;
        }

        var difference = 0;

        for (var index = 0; index < expected.Length; index++)
        {
            difference |= expected[index] ^ provided[index];
        }

        return difference == 0;
    }

    // Номер билета CW-0000000126; принимаются и просто цифры.
    public static bool TryParseNumber(string? ticketNumber, out long ticketId)
    {
        ticketId = 0;

        if (string.IsNullOrWhiteSpace(ticketNumber))
        {
            return false;
        }

        var value = ticketNumber.Trim();

        if (value.StartsWith("CW-", StringComparison.OrdinalIgnoreCase))
        {
            value = value[3..];
        }

        return value.Length is > 0 and <= 18 && value.All(char.IsDigit) &&
               long.TryParse(value, out ticketId) &&
               ticketId > 0;
    }
}
