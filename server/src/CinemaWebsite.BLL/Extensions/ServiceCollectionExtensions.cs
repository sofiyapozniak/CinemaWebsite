
using CinemaWebsite.BLL.Models.Auth;
using CinemaWebsite.BLL.Models.Mapping;
using CinemaWebsite.BLL.Models.Movies;
using CinemaWebsite.BLL.Models.Bookings;
using CinemaWebsite.BLL.Models.Validators;
using CinemaWebsite.BLL.Services.Auth;
using CinemaWebsite.BLL.Services.Movies;
using AutoMapper;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using CinemaWebsite.BLL.Models.Users;
using CinemaWebsite.BLL.Services.Users;
using CinemaWebsite.BLL.Models.Sessions;
using CinemaWebsite.BLL.Services.Bookings;
using CinemaWebsite.BLL.Services.Sessions;

namespace CinemaWebsite.BLL.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddBll(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var jwtSection = configuration.GetSection("Jwt");

        var jwtOptions = new JwtOptions
        {
            Issuer = jwtSection["Issuer"] ?? string.Empty,
            Audience = jwtSection["Audience"] ?? string.Empty,
            Secret = jwtSection["Secret"] ?? string.Empty,
            ExpirationMinutes = int.TryParse(
                jwtSection["ExpirationMinutes"],
                out var minutes) ? minutes : 60
        };

        if (string.IsNullOrWhiteSpace(jwtOptions.Secret) ||
            System.Text.Encoding.UTF8.GetByteCount(jwtOptions.Secret) < 32)
        {
            throw new InvalidOperationException(
                "JWT Secret должен содержать не менее 32 байт.");
        }

        services.AddSingleton(jwtOptions);

        // Часы внедряются, чтобы зависимости от времени можно было проверять
        // в тестах; в приложении всегда системное время.
        services.TryAddSingleton(TimeProvider.System);

        services.AddAutoMapper(
            _ => { },
            typeof(MovieMappingProfile).Assembly);

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IMoviesService, MoviesService>();
        services.AddScoped<CinemaWebsite.BLL.Services.Reviews.ReviewsService>();
        services.AddScoped<CinemaWebsite.BLL.Services.Statistics.StatisticsService>();
        services.AddScoped<CinemaWebsite.BLL.Services.Documents.DocumentsService>();
        services.AddScoped<IAvatarService, AvatarService>();

        services.AddScoped<
            IValidator<RegisterRequest>,
            RegisterRequestValidator>();

        services.AddScoped<
            IValidator<LoginRequest>,
            LoginRequestValidator>();

        services.AddScoped<
            IValidator<MovieCreateRequest>,
            MovieCreateRequestValidator>();

        services.AddScoped<
            IValidator<MovieUpdateRequest>,
            MovieUpdateRequestValidator>();

        services.AddScoped<IProfileService, ProfileService>();

        services.AddScoped<IAdminUsersService, AdminUsersService>();

        services.AddScoped<
            IValidator<ProfileUpdateRequest>,
            ProfileUpdateRequestValidator>();

        services.AddScoped<
            IValidator<BalanceTopUpRequest>,
            BalanceTopUpRequestValidator>();

        services.AddScoped<ISessionsService, SessionsService>();

        services.AddScoped<
            IValidator<SessionCreateRequest>,
            SessionCreateRequestValidator>();

        services.AddScoped<
            IValidator<SessionUpdateRequest>,
            SessionUpdateRequestValidator>();

        services.AddScoped<IScheduleService, ScheduleService>();

        services.AddScoped<IBookingService, BookingService>();

        services.AddScoped<
            IValidator<BookingCreateRequest>,
            BookingCreateRequestValidator>();

        // Электронные билеты: адрес страницы проверки попадает в QR-код.
        var ticketOptions = configuration.GetSection(TicketOptions.SectionName)
                               .Get<TicketOptions>()
                           ?? new TicketOptions();

        services.AddSingleton(ticketOptions);

        services.AddScoped<ITicketEmailService, TicketEmailService>();

        return services;
    }
}
