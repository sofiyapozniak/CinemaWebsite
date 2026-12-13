namespace CinemaWebsite.Tests.Helpers;

/// <summary>
/// Часы, которые тест переводит на нужное время. Приложение работает
/// с системными часами, но получает их через TimeProvider.
/// </summary>
public sealed class TestClock : TimeProvider
{
    private DateTimeOffset _utcNow = DateTimeOffset.UtcNow;

    public void SetUtcNow(DateTimeOffset value)
    {
        _utcNow = value.ToUniversalTime();
    }

    public override DateTimeOffset GetUtcNow() => _utcNow;
}
