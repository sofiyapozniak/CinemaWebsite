using System.Text;
using System.Security.Claims;
using CinemaWebsite.Api.Services;
using CinemaWebsite.Api.Middleware;
using CinemaWebsite.BLL.Extensions;
using CinemaWebsite.BLL.Models.Auth;
using CinemaWebsite.DAL.Abstractions;
using CinemaWebsite.DAL.Extensions;
using CinemaWebsite.Data.Entities;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Serilog;
using Serilog.Events;

// Начальное логирование ошибок запуска
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Serilog
    builder.Host.UseSerilog((context, services, configuration) =>
    {
        configuration
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .WriteTo.Console()
            .WriteTo.File(
                "logs/log-.txt",
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                outputTemplate:
                    "{Timestamp:yyyy-MM-dd HH:mm:ss} [{Level:u3}] {Message:lj}{NewLine}{Exception}");
    });

    // Controllers
    // Ошибки привязки модели (неверный тип значения, некорректный JSON)
    // возвращаются на русском языке в едином формате.
    builder.Services.AddControllers()
        .ConfigureApiBehaviorOptions(options =>
        {
            options.InvalidModelStateResponseFactory =
                InvalidModelStateResponse.Create;
        });

    // CORS
    var allowedOrigins = builder.Configuration
        .GetSection("Cors:AllowedOrigins")
        .Get<string[]>()
        ?? new[] { "http://localhost:5173" };

    builder.Services.AddCors(options =>
    {
        options.AddPolicy("ReactClient", policy =>
        {
            policy
                .WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod();
        });
    });

    // Swagger
    builder.Services.AddEndpointsApiExplorer();

    builder.Services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new OpenApiInfo
        {
            Title = "CinemaWebsite API",
            Version = "v1"
        });

        options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Enter your JWT token."
        });

        options.AddSecurityRequirement(new OpenApiSecurityRequirement
        {
            {
                new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference
                    {
                        Type = ReferenceType.SecurityScheme,
                        Id = "Bearer"
                    }
                },
                Array.Empty<string>()
            }
        });
    });

    // Секрет подписи токенов обязателен и должен быть надёжным: с шаблонным,
    // слабым или ранее раскрытым секретом API не запускается.
    // Задаётся переменной окружения JWT_SECRET (docker compose) или Jwt__Secret.
    var jwtSecretRejection = JwtSecretPolicy.GetRejectionReason(
        builder.Configuration["Jwt:Secret"]);

    if (jwtSecretRejection != null)
    {
        throw new InvalidOperationException(jwtSecretRejection);
    }

    // Database
    var connectionString = builder.Configuration
        .GetConnectionString("Database")
        ?? throw new InvalidOperationException(
            "Connection string 'Database' is not configured.");

    builder.Services.AddDal(connectionString);
    builder.Services.Configure<CinemaWebsite.DAL.Storage.MinioOptions>(builder.Configuration.GetSection("Minio"));
    builder.Services.AddScoped<CinemaWebsite.DAL.Abstractions.IObjectStorage, CinemaWebsite.DAL.Storage.MinioObjectStorage>();
    builder.Services.AddScoped<DatabaseInitializer>();

    // Поддержание расписания сеансов на ближайшие 14 дней
    builder.Services.AddHostedService<ScheduleMaintenanceService>();

    // BLL services
    builder.Services.AddBll(builder.Configuration);

    // Электронные билеты: QR-коды, PDF и отправка на почту
    builder.Services.AddTicketServices(builder.Configuration);

    // JWT settings
    var jwtSection = builder.Configuration.GetSection("Jwt");

    var jwtOptions = new JwtOptions
    {
        Issuer = jwtSection["Issuer"] ?? string.Empty,
        Audience = jwtSection["Audience"] ?? string.Empty,
        Secret = jwtSection["Secret"] ?? string.Empty,
        ExpirationMinutes = int.TryParse(
            jwtSection["ExpirationMinutes"],
            out var minutes) ? minutes : 60
    };

    // Надёжность секрета уже проверена JwtSecretPolicy при запуске.

    var signingKey = new SymmetricSecurityKey(
        Encoding.UTF8.GetBytes(jwtOptions.Secret));

    // JWT authentication
    builder.Services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = jwtOptions.Issuer,

                ValidateAudience = true,
                ValidAudience = jwtOptions.Audience,

                ValidateIssuerSigningKey = true,
                IssuerSigningKey = signingKey,

                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            };

            // Проверка существования пользователя и его блокировки
            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = async context =>
                {
                    var userIdValue = context.Principal?
                        .FindFirst(ClaimTypes.NameIdentifier)?.Value;

                    if (!long.TryParse(userIdValue, out var userId))
                    {
                        context.Fail("Недействительный токен пользователя.");
                        return;
                    }

                    var userRepository = context.HttpContext
                        .RequestServices
                        .GetRequiredService<IBaseRepository<User>>();

                    var user = await userRepository.FirstOrDefaultAsync(
                        user => user.Id == userId,
                        context.HttpContext.RequestAborted);

                    if (user is null || user.IsBlocked)
                    {
                        context.Fail("Пользователь не найден или заблокирован.");
                    }
                }
            };
        });

    builder.Services.AddAuthorization();

    var app = builder.Build();
    // Database initialization
    await using (var scope = app.Services.CreateAsyncScope())
    {
        var initializer = scope.ServiceProvider
            .GetRequiredService<DatabaseInitializer>();

        await initializer.InitializeAsync();
    }

    // HTTP request logging
    app.UseSerilogRequestLogging();

    // Обработка непредвиденных ошибок
    app.UseMiddleware<ExceptionHandlingMiddleware>();

    // Swagger UI
    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.UseHttpsRedirection();
    app.UseStaticFiles();

    app.UseCors("ReactClient");

    app.UseAuthentication();
    app.UseAuthorization();

    app.MapControllers();

    app.Run();
}
catch (Exception exception)
{
    Log.Fatal(exception, "Приложение CinemaWebsite завершило работу с ошибкой");

    // Ненулевой код завершения: Docker перезапустит контейнер,
    // а в логах останется причина сбоя.
    Environment.ExitCode = 1;
}
finally
{
    Log.CloseAndFlush();
}
