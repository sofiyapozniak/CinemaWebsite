namespace CinemaWebsite.BLL.Services.Sessions;

public interface IScheduleService
{
    /// <summary>
    /// Дополняет расписание сеансами на ближайшие дни.
    /// Существующие сеансы не изменяются и не удаляются.
    /// Возвращает количество созданных сеансов.
    /// </summary>
    Task<int> EnsureUpcomingSessionsAsync(
        CancellationToken cancellationToken = default);
}
