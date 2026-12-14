using CinemaWebsite.BLL.Services.Sessions;

namespace CinemaWebsite.Api.Services;

/// <summary>
/// Поддерживает расписание актуальным: при запуске API и далее периодически
/// дополняет его сеансами на ближайшие 14 дней. Ничего не удаляет
/// и не изменяет уже созданные сеансы.
/// </summary>
public class ScheduleMaintenanceService : BackgroundService
{
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromHours(6);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ScheduleMaintenanceService> _logger;

    public ScheduleMaintenanceService(
        IServiceScopeFactory scopeFactory,
        ILogger<ScheduleMaintenanceService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await EnsureSessionsAsync(stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // Ошибка расписания не должна останавливать API.
                _logger.LogError(
                    exception,
                    "Не удалось дополнить расписание сеансов.");
            }

            try
            {
                await Task.Delay(UpdateInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task EnsureSessionsAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();

        var scheduleService = scope.ServiceProvider
            .GetRequiredService<IScheduleService>();

        var created = await scheduleService
            .EnsureUpcomingSessionsAsync(cancellationToken);

        if (created > 0)
        {
            _logger.LogInformation(
                "Расписание сеансов дополнено: добавлено сеансов: {Count}",
                created);
        }
    }
}
