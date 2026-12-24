using System.Threading.Channels;
using CinemaWebsite.BLL.Services.Bookings;

namespace CinemaWebsite.Api.Services.Email;

/// <summary>
/// Фоновая отправка билетов на почту. Покупка только ставит номер бронирования
/// в очередь и сразу отвечает пользователю, поэтому сбой почтового сервера
/// не отменяет покупку. Письма отправляются по очереди с повторами;
/// при неудаче ошибка попадает в журнал, а пользователь может отправить
/// билеты повторно из личного кабинета.
/// </summary>
public sealed class TicketEmailQueue : BackgroundService, ITicketEmailQueue
{
    private const int Capacity = 200;
    private const int MaxAttempts = 3;

    private static readonly TimeSpan FirstRetryDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan SecondRetryDelay = TimeSpan.FromSeconds(15);

    private readonly Channel<long> _channel;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ITicketMailer _mailer;
    private readonly ILogger<TicketEmailQueue> _logger;
    private readonly TimeSpan _firstRetryDelay;
    private readonly TimeSpan _secondRetryDelay;

    public TicketEmailQueue(
        IServiceScopeFactory scopeFactory,
        ITicketMailer mailer,
        ILogger<TicketEmailQueue> logger)
        : this(
            scopeFactory,
            mailer,
            logger,
            FirstRetryDelay,
            SecondRetryDelay)
    {
    }

    // Паузы перед повторами передаются отдельно, чтобы тесты не ждали
    // настоящие 2 и 15 секунд.
    internal TicketEmailQueue(
        IServiceScopeFactory scopeFactory,
        ITicketMailer mailer,
        ILogger<TicketEmailQueue> logger,
        TimeSpan firstRetryDelay,
        TimeSpan secondRetryDelay)
    {
        _channel = Channel.CreateBounded<long>(Capacity);
        _scopeFactory = scopeFactory;
        _mailer = mailer;
        _logger = logger;
        _firstRetryDelay = firstRetryDelay;
        _secondRetryDelay = secondRetryDelay;
    }

    public bool IsConfigured => _mailer.IsConfigured;

    public TicketEmailStatus Enqueue(long bookingId)
    {
        if (!IsConfigured)
        {
            return TicketEmailStatus.NotConfigured;
        }

        return _channel.Writer.TryWrite(bookingId)
            ? TicketEmailStatus.Queued
            : TicketEmailStatus.Failed;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (await _channel.Reader.WaitToReadAsync(stoppingToken))
            {
                while (_channel.Reader.TryRead(out var bookingId))
                {
                    await SendWithRetriesAsync(bookingId, stoppingToken);
                }
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Приложение останавливается.
        }
    }

    private async Task SendWithRetriesAsync(long bookingId, CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                // Своя область действий на каждое письмо: сервисы работы
                // с базой создаются заново и не живут дольше одного задания.
                await using var scope = _scopeFactory.CreateAsyncScope();

                var emailService = scope.ServiceProvider
                    .GetRequiredService<ITicketEmailService>();

                var isSent = await emailService.SendBookingTicketsAsync(
                    bookingId,
                    cancellationToken);

                if (!isSent)
                {
                    _logger.LogInformation(
                        "Письмо с билетами бронирования {BookingId} не отправлено: " +
                        "отправлять нечего.",
                        bookingId);
                }

                return;
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (MailKit.Security.AuthenticationException)
            {
                _logger.LogError("SMTP отклонил аутентификацию для бронирования {BookingId}. Проверьте SMTP_USERNAME и пароль приложения SMTP_PASSWORD. Письмо не отправлено, повторите отправку после настройки.", bookingId);
                return;
            }
            catch (Exception exception)
            {
                if (attempt == MaxAttempts)
                {
                    _logger.LogError(
                        "Не удалось отправить билеты бронирования {BookingId} " +
                        "на почту. Тип ошибки {ErrorType}. Доступна ручная повторная отправка.",
                        bookingId, exception.GetType().Name);

                    return;
                }

                _logger.LogWarning(
                    "Не удалось отправить билеты бронирования {BookingId} на почту. " +
                    "Попытка {Attempt} из {MaxAttempts}. Тип ошибки {ErrorType}.",
                    bookingId,
                    attempt,
                    MaxAttempts, exception.GetType().Name);

                try
                {
                    await Task.Delay(
                        attempt == 1 ? _firstRetryDelay : _secondRetryDelay,
                        cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }
}
