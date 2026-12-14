using System.Security.Cryptography;
using System.Text;

namespace CinemaWebsite.BLL.Models.Auth;

/// <summary>
/// Проверка секрета для подписи токенов при запуске приложения.
/// Возвращает текст ошибки на русском языке или null, если секрет надёжный.
/// </summary>
public static class JwtSecretPolicy
{
    public const int MinByteLength = 32;

    // Минимальное число разных символов: секрет из повторяющихся символов
    // или короткой фразы легко подбирается.
    private const int MinDistinctCharacters = 10;

    // Заглушка из .env.example: она публична, поэтому секретом быть не может.
    private const string ExamplePlaceholder =
        "CHANGE_ME_TO_A_RANDOM_STRING_OF_AT_LEAST_32_CHARACTERS";

    // Отпечаток (SHA-256) старого секрета разработки, который хранился
    // в репозитории. Само значение в код не включено.
    private const string LeakedSecretFingerprint =
        "4d5e2f2d42547c19602fc3df113659c30be54e29884ac8931bbd89b1b6dbdd2f";

    private static readonly string[] PlaceholderPrefixes =
    {
        "CHANGE_ME", "CHANGEME", "CHANGE-ME", "REPLACE_", "REPLACE-",
        "YOUR_", "YOUR-", "SECRET_HERE", "PUT_", "TODO", "PLACEHOLDER"
    };

    // Фразы из «секретов» учебных проектов и документации: длинные, но
    // всем известные значения, которые встречаются в примерах и туториалах.
    private static readonly string[] WeakPhrases =
    {
        "SUPERSECRET", "TOPSECRET", "SECRETKEYFOR", "SECRETKEY123",
        "JWTSECRET", "MYSECRETKEY", "DEFAULTSECRET", "TESTSECRET"
    };

    private const string NotConfiguredMessage =
        "Jwt:Secret не настроен. Задайте переменную окружения JWT_SECRET " +
        "(для docker compose) или Jwt__Secret.";

    private const string PlaceholderMessage =
        "JWT_SECRET содержит шаблонное значение. Задайте собственный секрет " +
        "(например, openssl rand -base64 48).";

    private const string WeakMessage =
        "JWT_SECRET слишком простой. Задайте случайный секрет " +
        "(например, openssl rand -base64 48).";

    private const string LeakedMessage =
        "Этот JWT_SECRET ранее был в репозитории и считается раскрытым. " +
        "Задайте новый секрет (например, openssl rand -base64 48).";

    public static string? GetRejectionReason(string? secret)
    {
        if (string.IsNullOrWhiteSpace(secret))
        {
            return NotConfiguredMessage;
        }

        if (Encoding.UTF8.GetByteCount(secret) < MinByteLength)
        {
            return $"JWT_SECRET должен быть не короче {MinByteLength} символов.";
        }

        var value = secret.Trim();

        if (string.Equals(value, ExamplePlaceholder, StringComparison.OrdinalIgnoreCase) ||
            PlaceholderPrefixes.Any(prefix =>
                value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
        {
            return PlaceholderMessage;
        }

        if (GetFingerprint(value) == LeakedSecretFingerprint)
        {
            return LeakedMessage;
        }

        var compact = new string(value.Where(char.IsLetterOrDigit).ToArray())
            .ToUpperInvariant();

        var isWeak =
            compact.Length == 0 ||
            WeakPhrases.Any(phrase =>
                compact.Contains(phrase, StringComparison.Ordinal)) ||
            value.Distinct().Count() < MinDistinctCharacters ||
            compact.Contains("ABCDEFGHIJKLMNOPQRSTUVWXYZ", StringComparison.Ordinal) ||
            compact.Contains("0123456789", StringComparison.Ordinal);

        return isWeak ? WeakMessage : null;
    }

    private static string GetFingerprint(string value)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));

        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
