using CinemaWebsite.BLL.Models.Auth;

namespace CinemaWebsite.Tests.Auth;

public class JwtSecretPolicyTests
{
    private const string StrongSecret =
        "k7Vq2mR9xT4wL8pZ6nB3cD5fG0hJ1sYaErUuIoPqweM4XyvNbtK8Ag==";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void GetRejectionReason_ShouldReject_WhenSecretIsNotSet(string? secret)
    {
        var reason = JwtSecretPolicy.GetRejectionReason(secret);

        Assert.NotNull(reason);
        Assert.Contains("не настроен", reason);
    }

    [Theory]
    [InlineData("short-secret")]
    // Лимит считается в байтах: кириллица занимает по два байта на букву.
    [InlineData("секрет-ключ")]
    public void GetRejectionReason_ShouldReject_WhenSecretIsTooShort(string secret)
    {
        var reason = JwtSecretPolicy.GetRejectionReason(secret);

        Assert.NotNull(reason);
        Assert.Contains("не короче", reason);
    }

    // Заглушка из .env.example публична — секретом быть не может.
    [Fact]
    public void GetRejectionReason_ShouldReject_ExamplePlaceholder()
    {
        var reason = JwtSecretPolicy.GetRejectionReason(
            "CHANGE_ME_TO_A_RANDOM_STRING_OF_AT_LEAST_32_CHARACTERS");

        Assert.NotNull(reason);
        Assert.Contains("шаблонное значение", reason);
    }

    [Theory]
    [InlineData("CHANGE_ME_please_generate_a_real_secret_value_now")]
    [InlineData("REPLACE_this-with-a-random-string-before-launch")]
    [InlineData("YOUR_jwt_secret_key_goes_right_here_in_this_file")]
    [InlineData("TODO_put-a-random-secret-here-before-starting")]
    [InlineData("PLACEHOLDER-value-please-change-it-before-deploying")]
    public void GetRejectionReason_ShouldReject_PlaceholderValues(string secret)
    {
        var reason = JwtSecretPolicy.GetRejectionReason(secret);

        Assert.NotNull(reason);
        Assert.Contains("шаблонное значение", reason);
    }

    [Theory]
    // Секреты из туториалов: длинные, но построенные по известному образцу.
    [InlineData("SuperSecretKeyForJwtTokenGeneration_MustBeAtLeast_32_Characters!")]
    [InlineData("my-super-secret-key-for-signing-jwt-tokens-12345")]
    [InlineData("JwtSecretKeyForSigningTokens-CinemaWebsite-Dev-Only-12345")]
    [InlineData("test-secret-for-local-development-only-do-not-use-in-production")]
    public void GetRejectionReason_ShouldReject_TutorialSecrets(string secret)
    {
        var reason = JwtSecretPolicy.GetRejectionReason(secret);

        Assert.NotNull(reason);
        Assert.Contains("слишком простой", reason);
    }

    [Theory]
    // Повторяющиеся символы и алфавит с цифрами: мало разных символов или
    // предсказуемая последовательность.
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("abababababababababababababababababababababababababababababab")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZ1234567890abcdefghijklmnopqrstuv")]
    [InlineData("my-secret-0123456789-0123456789-0123456789-secret-key!")]
    public void GetRejectionReason_ShouldReject_PredictableValues(string secret)
    {
        var reason = JwtSecretPolicy.GetRejectionReason(secret);

        Assert.NotNull(reason);
        Assert.Contains("слишком простой", reason);
    }

    [Theory]
    [InlineData(StrongSecret)]
    [InlineData("Интеграция-тесты-секрет-ключ-минимум-символов-тридцать-два")]
    [InlineData("  " + StrongSecret + "  ")]
    public void GetRejectionReason_ShouldAccept_StrongRandomSecret(string secret)
    {
        Assert.Null(JwtSecretPolicy.GetRejectionReason(secret));
    }

    // Случайные секреты рекомендуемого вида проходят проверку.
    [Fact]
    public void GetRejectionReason_ShouldAccept_RandomBase64Secrets()
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            var bytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(48);

            var secret = Convert.ToBase64String(bytes);

            Assert.True(
                JwtSecretPolicy.GetRejectionReason(secret) == null,
                $"Случайный секрет отклонён: {secret}");
        }
    }
}
