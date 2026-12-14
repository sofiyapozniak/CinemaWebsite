using System.Text.RegularExpressions;
using CinemaWebsite.Api.Services.Email;
using CinemaWebsite.Api.Services.Tickets;
using CinemaWebsite.BLL.Extensions;
using CinemaWebsite.BLL.Services.Bookings;
using CinemaWebsite.DAL;
using CinemaWebsite.DAL.Extensions;
using CinemaWebsite.DAL.Schema;
using CinemaWebsite.Data.Entities;
using CinemaWebsite.Tests.Helpers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace CinemaWebsite.Tests.Integration;

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Postgres";
}

/// <summary>
/// Интеграционные тесты выполняются на настоящей PostgreSQL,
/// но в отдельной базе cinema_website_tests. Рабочая база проекта
/// не используется. База создаётся из SQL-скриптов проекта при первом
/// запуске и переиспользуется; тесты добавляют только свои данные.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public const string TestDatabaseName = "cinema_website_tests";
    public const string TestHallName = "Тестовый зал";

    private static readonly string SeedDirectory = Path.Combine(
        AppContext.BaseDirectory,
        "Seed");

    private readonly List<ServiceProvider> _providers = new();
    private readonly string _webRoot;

    // Очередь писем общая для всех областей тестов: тесты читают,
    // какие бронирования в неё попали.
    public RecordingTicketEmailQueue EmailQueue { get; } = new();

    public TestWebHostEnvironment TestEnvironment { get; }

    public string ConnectionString { get; private set; } = string.Empty;

    public PostgresFixture()
    {
        // Файлы тестов (аватары, постеры) пишутся во временную папку,
        // а не в wwwroot проекта.
        _webRoot = Path.Combine(
            Path.GetTempPath(),
            "cinema-website-tests-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(_webRoot);

        TestEnvironment = new TestWebHostEnvironment { WebRootPath = _webRoot };
    }

    public async Task InitializeAsync()
    {
        if (!TestDatabase.IsConfigured)
        {
            return;
        }

        var builder = new NpgsqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable(
                TestDatabase.ConnectionVariable)!);

        builder.Timeout = 15;

        await CreateDatabaseAsync(builder);

        builder.Database = TestDatabaseName;
        ConnectionString = builder.ConnectionString;

        await InitializeSchemaAsync(builder.ConnectionString);
        await EnsureTestHallAsync();
        CopySeedPoster();
    }

    // Настоящий постер из wwwroot приложения — для PDF-билета в тестах.
    private void CopySeedPoster()
    {
        var source = Path.Combine(
            AppContext.BaseDirectory,
            "wwwroot",
            "posters",
            "godzilla.jpg");

        if (!File.Exists(source))
        {
            return;
        }

        Directory.CreateDirectory(Path.Combine(_webRoot, "posters"));

        File.Copy(source, Path.Combine(_webRoot, "posters", "godzilla.jpg"));
    }

    public async Task DisposeAsync()
    {
        foreach (var provider in _providers)
        {
            await provider.DisposeAsync();
        }

        try
        {
            if (Directory.Exists(_webRoot))
            {
                Directory.Delete(_webRoot, recursive: true);
            }
        }
        catch (IOException)
        {
            // Временную папку не удалось удалить — на тесты не влияет.
        }
        catch (UnauthorizedAccessException)
        {
            // То же самое.
        }
    }

    public CinemaWebsiteDatabaseContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<CinemaWebsiteDatabaseContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        return new CinemaWebsiteDatabaseContext(options);
    }

    // Область с сервисами, зарегистрированными так же, как в приложении.
    // Через configure тест заменяет отдельные зависимости (часы, почту).
    public AsyncServiceScope CreateScope(
        Action<IServiceCollection, ConfigurationManager>? configure = null)
    {
        var configuration = new ConfigurationManager();

        configuration["Jwt:Secret"] =
            "Integration-tests-secret-key-at-least-32-characters!";
        configuration["Jwt:Issuer"] = "CinemaWebsite.Tests";
        configuration["Jwt:Audience"] = "CinemaWebsite.Tests";

        var services = new ServiceCollection();

        services.AddDal(ConnectionString);
        services.AddBll(configuration);
        services.AddLogging();

        // Зависимости, которые в приложении регистрирует Program:
        // системные часы, окружение, документы билетов и очередь писем.
        // Настоящий SMTP в тестах не используется — почта подменяется.
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        services.TryAddSingleton<IWebHostEnvironment>(TestEnvironment);
        services.TryAddSingleton<ITicketQrCodeService, QrCodeTicketService>();
        services.TryAddSingleton<ITicketDocumentService, QuestPdfTicketDocumentService>();
        services.TryAddSingleton<ITicketEmailQueue>(EmailQueue);
        services.TryAddSingleton<ITicketMailer>(new RecordingTicketMailer());

        configure?.Invoke(services, configuration);

        var provider = services.BuildServiceProvider();

        _providers.Add(provider);

        return provider.CreateAsyncScope();
    }

    public static async Task ExecuteScriptAsync(
        NpgsqlConnection connection,
        string fileName)
    {
        var sql = await File.ReadAllTextAsync(
            Path.Combine(SeedDirectory, fileName));

        // Владельца таблиц не меняем: тестовая база может создаваться
        // другой учётной записью, а не cinema_user.
        sql = Regex.Replace(
            sql,
            @"ALTER TABLE (ONLY )?public\.\w+ OWNER TO cinema_user;",
            string.Empty);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        await command.ExecuteNonQueryAsync();
    }

    private static async Task CreateDatabaseAsync(
        NpgsqlConnectionStringBuilder builder)
    {
        var adminBuilder = new NpgsqlConnectionStringBuilder(
            builder.ConnectionString)
        {
            Database = "postgres"
        };

        await using var connection = new NpgsqlConnection(
            adminBuilder.ConnectionString);

        await connection.OpenAsync();

        await using var checkCommand = new NpgsqlCommand(
            "SELECT 1 FROM pg_database WHERE datname = @name",
            connection);

        checkCommand.Parameters.AddWithValue("name", TestDatabaseName);

        var exists = await checkCommand.ExecuteScalarAsync() is not null;

        if (exists)
        {
            return;
        }

        await using var createCommand = new NpgsqlCommand(
            $"CREATE DATABASE {TestDatabaseName}",
            connection);

        await createCommand.ExecuteNonQueryAsync();
    }

    private async Task InitializeSchemaAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        await connection.OpenAsync();

        await using var checkCommand = new NpgsqlCommand(
            "SELECT to_regclass('public.roles') IS NOT NULL",
            connection);

        var schemaExists = await checkCommand.ExecuteScalarAsync() is true;

        if (!schemaExists)
        {
            // Схема применяется одной транзакцией: при ошибке база
            // не останется наполовину заполненной.
            await using var beginCommand = new NpgsqlCommand("BEGIN;", connection);
            await beginCommand.ExecuteNonQueryAsync();

            try
            {
                await ExecuteScriptAsync(connection, "01_schema.sql");
                await ExecuteScriptAsync(connection, "02_seed_data.sql");
                await ExecuteScriptAsync(connection, "03_seed_sessions.sql");

                await using var commitCommand = new NpgsqlCommand("COMMIT;", connection);
                await commitCommand.ExecuteNonQueryAsync();
            }
            catch
            {
                await using var rollbackCommand = new NpgsqlCommand("ROLLBACK;", connection);
                await rollbackCommand.ExecuteNonQueryAsync();

                throw;
            }
        }

        // То же дополнение схемы, которое приложение применяет при старте.
        await using (var context = CreateContext())
        {
            await SchemaUpdates.ApplyAsync(context);
        }
    }

    // Отдельный зал для тестов: его сеансы не пересекаются с расписанием
    // основного зала. 3 ряда по 5 мест: Стандарт, Комфорт, VIP.
    private async Task EnsureTestHallAsync()
    {
        await using var context = CreateContext();

        if (await context.Halls.AnyAsync(x => x.Name == TestHallName))
        {
            return;
        }

        var cinema = await context.Cinemas.FirstAsync();

        var seatTypes = new[]
        {
            await context.SeatTypes.SingleAsync(x => x.Name == "Стандарт"),
            await context.SeatTypes.SingleAsync(x => x.Name == "Комфорт"),
            await context.SeatTypes.SingleAsync(x => x.Name == "VIP")
        };

        var hall = new Hall
        {
            CinemaId = cinema.Id,
            Name = TestHallName
        };

        context.Halls.Add(hall);

        for (var row = 1; row <= seatTypes.Length; row++)
        {
            for (var number = 1; number <= 5; number++)
            {
                context.Seats.Add(new Seat
                {
                    Hall = hall,
                    SeatTypeId = seatTypes[row - 1].Id,
                    RowNumber = row,
                    SeatNumber = number
                });
            }
        }

        await context.SaveChangesAsync();
    }
}
