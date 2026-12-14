using CinemaWebsite.Api.Services.Email;
using MailKit.Security;
using Microsoft.Extensions.Configuration;

namespace CinemaWebsite.Tests.Email;

public class SmtpOptionsTests
{
    private const string ConfiguredHost = "smtp.gmail.com";

    private static SmtpOptions CreateConfiguredOptions() => new()
    {
        Host = ConfiguredHost,
        UserName = "cinema@gmail.com",
        Password = "demo-app-password"
    };

    [Fact]
    public void IsConfigured_ShouldBeTrue_WhenHostUserAndPasswordAreSet()
    {
        Assert.True(CreateConfiguredOptions().IsConfigured);
    }

    // Почта выключена, пока не заполнены все обязательные поля: тогда билеты
    // доступны для скачивания, а приложение работает как прежде.
    [Theory]
    [InlineData("", "user", "password")]
    [InlineData("  ", "user", "password")]
    [InlineData("smtp.gmail.com", "", "password")]
    [InlineData("smtp.gmail.com", "user", "")]
    [InlineData("smtp.gmail.com", "user", "   ")]
    public void IsConfigured_ShouldBeFalse_WhenRequiredFieldIsMissing(
        string host,
        string userName,
        string password)
    {
        var options = new SmtpOptions { Host = host, UserName = userName, Password = password };

        Assert.False(options.IsConfigured);
    }

    [Fact]
    public void IsConfigured_ShouldBeFalse_ForDefaultOptions()
    {
        Assert.False(new SmtpOptions().IsConfigured);
    }

    [Theory]
    [InlineData(465, SecureSocketOptions.SslOnConnect)]
    [InlineData(587, SecureSocketOptions.StartTlsWhenAvailable)]
    [InlineData(2525, SecureSocketOptions.StartTlsWhenAvailable)]
    public void GetSecurity_ShouldChooseEncryptionByPort_ForGmail(
        int port,
        SecureSocketOptions expected)
    {
        var options = CreateConfiguredOptions();

        options.Port = port;

        Assert.Equal(expected, options.GetSecurity());
    }

    [Theory]
    [InlineData("Ssl", SecureSocketOptions.SslOnConnect)]
    [InlineData("starttls", SecureSocketOptions.StartTls)]
    [InlineData("AUTO", SecureSocketOptions.StartTlsWhenAvailable)]
    public void GetSecurity_ShouldRespectExplicitSetting(
        string security,
        SecureSocketOptions expected)
    {
        var options = CreateConfiguredOptions();

        options.Security = security;
        options.Port = 587;

        Assert.Equal(expected, options.GetSecurity());
    }

    // Пароль приложения нельзя отправлять открытым текстом через интернет.
    [Theory]
    [InlineData("smtp.gmail.com")]
    [InlineData("mail.example.com")]
    [InlineData("192.168.1.10")]
    public void GetSecurity_ShouldRejectUnencryptedConnection_ToRemoteServer(string host)
    {
        var options = CreateConfiguredOptions();

        options.Host = host;
        options.Security = "None";

        Assert.Throws<InvalidOperationException>(() => options.GetSecurity());
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("localhost")]
    [InlineData("LOCALHOST")]
    [InlineData("[::1]")]
    [InlineData("::1")]
    public void GetSecurity_ShouldAllowUnencryptedConnection_ToLoopbackServer(string host)
    {
        var options = CreateConfiguredOptions();

        options.Host = host;
        options.Security = "None";

        Assert.Equal(SecureSocketOptions.None, options.GetSecurity());
    }

    [Fact]
    public void GetFromAddress_ShouldUseAccountAddress_WhenSenderIsNotSet()
    {
        var options = CreateConfiguredOptions();

        Assert.Equal("cinema@gmail.com", options.GetFromAddress());

        options.FromAddress = " tickets@cinema.example ";

        Assert.Equal("tickets@cinema.example", options.GetFromAddress());
    }

    // Настройки читаются из секции Smtp так, как их передаёт docker compose
    // через переменные окружения Smtp__Host и т. д.
    [Fact]
    public void Binding_ShouldReadOptionsFromConfiguration()
    {
        var values = new Dictionary<string, string?>
        {
            ["Smtp:Host"] = "smtp.gmail.com",
            ["Smtp:Port"] = "465",
            ["Smtp:UserName"] = "cinema@gmail.com",
            ["Smtp:Password"] = "demo-app-password",
            ["Smtp:FromName"] = "Кинотеатр"
        };

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();

        var options = configuration.GetSection(SmtpOptions.SectionName).Get<SmtpOptions>();

        Assert.NotNull(options);
        Assert.Equal("smtp.gmail.com", options.Host);
        Assert.Equal(465, options.Port);
        Assert.Equal("cinema@gmail.com", options.UserName);
        Assert.Equal("Кинотеатр", options.FromName);
        Assert.True(options.IsConfigured);
    }
}
