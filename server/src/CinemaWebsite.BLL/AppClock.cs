namespace CinemaWebsite.BLL;

/// <summary>
/// Часы кинотеатра. Время сеансов хранится в базе без зоны и означает
/// местное время кинотеатра, поэтому «сейчас» тоже считается в этом поясе
/// независимо от часового пояса сервера (в контейнере Docker это UTC).
/// </summary>
public static class AppClock
{
    // Беларусь: UTC+3, без перехода на летнее время.
    public static readonly TimeSpan CinemaUtcOffset = TimeSpan.FromHours(3);

    public static DateTime Now => FromUtc(DateTime.UtcNow);

    // Переводит время UTC (например, из TimeProvider) в часы кинотеатра.
    public static DateTime FromUtc(DateTime utc)
    {
        return DateTime.SpecifyKind(
            utc + CinemaUtcOffset,
            DateTimeKind.Unspecified);
    }
}
