namespace CinemaWebsite.Tests.Integration;

/// <summary>
/// Настройки подключения интеграционных тестов.
/// Тесты используют отдельную базу cinema_website_tests и никогда не обращаются
/// к рабочей базе проекта. Если переменная окружения не задана,
/// интеграционные тесты пропускаются, а не падают.
/// </summary>
public static class TestDatabase
{
    public const string ConnectionVariable = "CINEMA_TESTS_CONNECTION_STRING";

    public const string SkipReason =
        "Нужна PostgreSQL: задайте переменную окружения " +
        "CINEMA_TESTS_CONNECTION_STRING (подключение с правом создавать базы).";

    public static bool IsConfigured =>
        !string.IsNullOrWhiteSpace(
            Environment.GetEnvironmentVariable(ConnectionVariable));
}

public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (!TestDatabase.IsConfigured)
        {
            Skip = TestDatabase.SkipReason;
        }
    }
}

public sealed class PostgresTheoryAttribute : TheoryAttribute
{
    public PostgresTheoryAttribute()
    {
        if (!TestDatabase.IsConfigured)
        {
            Skip = TestDatabase.SkipReason;
        }
    }
}
