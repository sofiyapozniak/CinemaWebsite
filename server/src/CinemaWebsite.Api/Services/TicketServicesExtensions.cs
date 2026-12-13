using CinemaWebsite.Api.Services.Email;
using CinemaWebsite.Api.Services.Tickets;
using CinemaWebsite.BLL.Services.Bookings;
using Microsoft.Extensions.Configuration;

namespace CinemaWebsite.Api.Services;

public static class TicketServicesExtensions
{
    /// <summary>
    /// Электронные билеты: QR-коды, PDF-документы и отправка на почту.
    /// Настройки приходят из переменных окружения: SMTP_HOST, SMTP_PORT,
    /// SMTP_USER, SMTP_PASSWORD, SMTP_FROM (секция Smtp).
    /// </summary>
    public static IServiceCollection AddTicketServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var smtpOptions = configuration.GetSection(SmtpOptions.SectionName)
                              .Get<SmtpOptions>()
                          ?? new SmtpOptions();

        services.AddSingleton(smtpOptions);

        services.AddSingleton<ITicketQrCodeService, QrCodeTicketService>();
        services.AddSingleton<ITicketDocumentService, QuestPdfTicketDocumentService>();

        services.AddSingleton<ITicketMailer, SmtpTicketMailer>();

        // Очередь одновременно является фоновой службой и регистрируется
        // как ITicketEmailQueue — контроллеры только ставят в неё задания.
        services.AddSingleton<TicketEmailQueue>();

        services.AddHostedService(provider =>
            provider.GetRequiredService<TicketEmailQueue>());

        services.AddSingleton<ITicketEmailQueue>(provider =>
            provider.GetRequiredService<TicketEmailQueue>());

        return services;
    }
}
