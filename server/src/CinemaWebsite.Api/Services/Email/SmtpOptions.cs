using System.Net;
using MailKit.Security;

namespace CinemaWebsite.Api.Services.Email;

/// <summary>
/// Настройки SMTP из переменных окружения (секция Smtp). Для Gmail:
/// smtp.gmail.com, порт 465 или 587, имя пользователя — адрес Gmail,
/// пароль — пароль приложения. Пароль хранится только в окружении.
/// </summary>
public class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 587;

    public string UserName { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    // Если не задан, письма отправляются от имени пользователя SMTP.
    public string FromAddress { get; set; } = string.Empty;

    public string FromName { get; set; } = "CinemaWebsite";

    // Auto | StartTls | Ssl | None (только для локального сервера).
    public string Security { get; set; } = "Auto";

    // Почта считается настроенной, только если заполнены все обязательные
    // поля; иначе билеты доступны для скачивания, но не отправляются.
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Host) &&
        !string.IsNullOrWhiteSpace(UserName) &&
        !string.IsNullOrWhiteSpace(Password);

    public string GetFromAddress()
    {
        return string.IsNullOrWhiteSpace(FromAddress)
            ? UserName.Trim()
            : FromAddress.Trim();
    }

    public SecureSocketOptions GetSecurity()
    {
        var security = Security.Trim();

        if (string.Equals(security, "Ssl", StringComparison.OrdinalIgnoreCase))
        {
            return SecureSocketOptions.SslOnConnect;
        }

        if (string.Equals(security, "StartTls", StringComparison.OrdinalIgnoreCase))
        {
            return SecureSocketOptions.StartTls;
        }

        if (string.Equals(security, "None", StringComparison.OrdinalIgnoreCase))
        {
            // Пароль нельзя отправлять открытым текстом через интернет.
            return IsLoopback(Host)
                ? SecureSocketOptions.None
                : throw new InvalidOperationException(
                    "Незащищённое SMTP-соединение (Smtp__Security=None) допустимо " +
                    "только для локального почтового сервера.");
        }

        // Gmail использует SSL на порту 465 и STARTTLS на порту 587.
        return Port == 465
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTlsWhenAvailable;
    }

    private static bool IsLoopback(string host)
    {
        var value = host.Trim().TrimStart('[').TrimEnd(']');

        return string.Equals(value, "localhost", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(value, "127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(value, "::1", StringComparison.OrdinalIgnoreCase) ||
               IPAddress.TryParse(value, out var address) &&
               IPAddress.IsLoopback(address);
    }
}
