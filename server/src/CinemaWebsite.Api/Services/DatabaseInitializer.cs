using CinemaWebsite.DAL;
using CinemaWebsite.DAL.Schema;
using CinemaWebsite.Data.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CinemaWebsite.Api.Services;

public class DatabaseInitializer
{
    private readonly CinemaWebsiteDatabaseContext _context;
    private readonly IConfiguration _configuration;
    private readonly PasswordHasher<User> _passwordHasher = new();

    public DatabaseInitializer(
        CinemaWebsiteDatabaseContext context,
        IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    public async Task InitializeAsync(
        CancellationToken cancellationToken = default)
    {
        // Идемпотентные дополнения схемы: скрипты инициализации PostgreSQL
        // выполняются только на пустом томе, поэтому база, созданная раньше,
        // дополняется здесь. Существующие данные не изменяются.
        await SchemaUpdates.ApplyAsync(_context, cancellationToken);

        var email = _configuration["Admin:Email"]?
            .Trim()
            .ToLowerInvariant();

        var password = _configuration["Admin:Password"];

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Не настроены Admin:Email и Admin:Password.");
        }

        if (password.Length < 12)
        {
            throw new InvalidOperationException(
                "Пароль администратора должен содержать не менее 12 символов.");
        }

        var adminRole = await _context.Roles
            .FirstOrDefaultAsync(
                role => role.Name == "admin",
                cancellationToken);

        if (adminRole is null)
        {
            throw new InvalidOperationException(
                "Роль admin не найдена. Проверьте SQL-файл начального заполнения.");
        }

        var existingUser = await _context.Users
            .FirstOrDefaultAsync(
                user => user.Email == email,
                cancellationToken);

        if (existingUser is not null)
        {
            if (existingUser.RoleId != adminRole.Id)
            {
                throw new InvalidOperationException(
                    "Указанный Admin:Email уже принадлежит обычному пользователю.");
            }

            return;
        }

        var admin = new User
        {
            RoleId = adminRole.Id,
            Role = adminRole,
            FirstName = _configuration["Admin:FirstName"]
                ?? "Администратор",
            LastName = _configuration["Admin:LastName"]
                ?? "SoCinema",
            Email = email,
            Balance = 0,
            IsBlocked = false,
            CreatedAt = DateTime.SpecifyKind(
                DateTime.UtcNow,
                DateTimeKind.Unspecified)
        };

        admin.PasswordHash = _passwordHasher.HashPassword(
            admin,
            password);

        await _context.Users.AddAsync(
            admin,
            cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);
    }
}
