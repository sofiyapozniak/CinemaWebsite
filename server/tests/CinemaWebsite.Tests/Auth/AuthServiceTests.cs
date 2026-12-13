
using System.IdentityModel.Tokens.Jwt;
using System.Linq.Expressions;
using System.Security.Claims;
using CinemaWebsite.BLL.Models.Auth;
using CinemaWebsite.BLL.Models.Validators;
using CinemaWebsite.BLL.Services.Auth;
using CinemaWebsite.DAL.Abstractions;
using CinemaWebsite.Data.Entities;
using CinemaWebsite.Tests.Helpers;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CinemaWebsite.Tests.Auth;

public class AuthServiceTests
{
    [Fact]
    public async Task RegisterAsync_ShouldCreateUserAndReturnToken()
    {
        var userRepository = new FakeBaseRepository<User>();
        var roleRepository = new FakeBaseRepository<Role>(
            new Role { Id = 1, Name = "user" });

        var service = CreateService(userRepository, roleRepository);

        var request = CreateRegisterRequest();

        var response = await service.RegisterAsync(request);

        var user = Assert.Single(userRepository.Items);

        Assert.Equal("Sofia", user.FirstName);
        Assert.Equal("Pozniak", user.LastName);
        Assert.Equal("test@gmail.com", user.Email);
        Assert.Equal("+375291234567", user.Phone);
        Assert.Equal(1, user.RoleId);
        Assert.Equal(0, user.Balance);
        Assert.NotEmpty(user.PasswordHash);
        Assert.NotEmpty(response.AccessToken);
        Assert.True(response.ExpiresAt > DateTime.UtcNow);

        var token = new JwtSecurityTokenHandler()
            .ReadJwtToken(response.AccessToken);

        Assert.Equal("0", token.Claims
            .First(c => c.Type == ClaimTypes.NameIdentifier).Value);
        Assert.Equal("test@gmail.com", token.Claims
            .First(c => c.Type == ClaimTypes.Email).Value);
        Assert.Equal("user", token.Claims
            .First(c => c.Type == ClaimTypes.Role).Value);
    }

    [Fact]
    public async Task RegisterAsync_ShouldThrowExceptionWhenEmailAlreadyExists()
    {
        var existingUser = new User
        {
            Id = 1,
            Email = "test@gmail.com"
        };

        var userRepository = new FakeBaseRepository<User>(existingUser);
        var roleRepository = new FakeBaseRepository<Role>(
            new Role { Id = 1, Name = "user" });

        var service = CreateService(userRepository, roleRepository);

        var request = CreateRegisterRequest();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.RegisterAsync(request));

        Assert.Contains("уже зарегистрирован", exception.Message);
        Assert.Single(userRepository.Items);
    }

    [Fact]
    public async Task RegisterAsync_ShouldThrowValidationExceptionForNonGmail()
    {
        var userRepository = new FakeBaseRepository<User>();
        var roleRepository = new FakeBaseRepository<Role>(
            new Role { Id = 1, Name = "user" });

        var service = CreateService(userRepository, roleRepository);

        var request = CreateRegisterRequest();
        request.Email = "test@example.com";

        await Assert.ThrowsAsync<ValidationException>(
            () => service.RegisterAsync(request));

        Assert.Empty(userRepository.Items);
    }

    [Fact]
    public async Task RegisterAsync_ShouldThrowExceptionWhenUserRoleDoesNotExist()
    {
        var userRepository = new FakeBaseRepository<User>();
        var roleRepository = new FakeBaseRepository<Role>();

        var service = CreateService(userRepository, roleRepository);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.RegisterAsync(CreateRegisterRequest()));

        Assert.Contains("Роль user не найдена", exception.Message);
        Assert.Empty(userRepository.Items);
    }

    [Fact]
    public async Task LoginAsync_ShouldReturnTokenForCorrectCredentials()
    {
        var user = CreateUser();

        var hasher = new PasswordHasher<User>();
        user.PasswordHash = hasher.HashPassword(user, "Password123!");

        var userRepository = new FakeBaseRepository<User>(user);
        var roleRepository = new FakeBaseRepository<Role>(
            new Role { Id = 1, Name = "user" });

        var service = CreateService(userRepository, roleRepository);

        var request = new LoginRequest
        {
            Email = " TEST@gmail.com ",
            Password = "Password123!"
        };

        var response = await service.LoginAsync(request);

        Assert.NotEmpty(response.AccessToken);
        Assert.True(response.ExpiresAt > DateTime.UtcNow);

        var token = new JwtSecurityTokenHandler()
            .ReadJwtToken(response.AccessToken);

        Assert.Equal("1", token.Claims
            .First(c => c.Type == ClaimTypes.NameIdentifier).Value);
        Assert.Equal("test@gmail.com", token.Claims
            .First(c => c.Type == ClaimTypes.Email).Value);
        Assert.Equal("user", token.Claims
            .First(c => c.Type == ClaimTypes.Role).Value);
    }

    [Fact]
    public async Task LoginAsync_ShouldThrowExceptionForWrongPassword()
    {
        var user = CreateUser();

        var hasher = new PasswordHasher<User>();
        user.PasswordHash = hasher.HashPassword(
            user, "CorrectPassword123!");

        var userRepository = new FakeBaseRepository<User>(user);
        var roleRepository = new FakeBaseRepository<Role>(
            new Role { Id = 1, Name = "user" });

        var service = CreateService(userRepository, roleRepository);

        var request = new LoginRequest
        {
            Email = "test@gmail.com",
            Password = "WrongPassword123!"
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.LoginAsync(request));

        Assert.Contains("Неверный email или пароль", exception.Message);
    }

    [Fact]
    public async Task LoginAsync_ShouldThrowExceptionWhenUserDoesNotExist()
    {
        var userRepository = new FakeBaseRepository<User>();
        var roleRepository = new FakeBaseRepository<Role>();

        var service = CreateService(userRepository, roleRepository);

        var request = new LoginRequest
        {
            Email = "unknown@gmail.com",
            Password = "Password123!"
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.LoginAsync(request));

        Assert.Contains("Неверный email или пароль", exception.Message);
    }

    [Fact]
    public async Task LoginAsync_ShouldThrowExceptionWhenUserIsBlocked()
    {
        var user = CreateUser();
        user.IsBlocked = true;

        var hasher = new PasswordHasher<User>();
        user.PasswordHash = hasher.HashPassword(user, "Password123!");

        var userRepository = new FakeBaseRepository<User>(user);
        var roleRepository = new FakeBaseRepository<Role>(
            new Role { Id = 1, Name = "user" });

        var service = CreateService(userRepository, roleRepository);

        var request = new LoginRequest
        {
            Email = "test@gmail.com",
            Password = "Password123!"
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.LoginAsync(request));

        Assert.Contains("заблокирован", exception.Message);
    }

    [Fact]
    public async Task LoginAsync_ShouldThrowValidationExceptionForNonGmail()
    {
        var userRepository = new FakeBaseRepository<User>();
        var roleRepository = new FakeBaseRepository<Role>();

        var service = CreateService(userRepository, roleRepository);

        var request = new LoginRequest
        {
            Email = "test@example.com",
            Password = "Password123!"
        };

        await Assert.ThrowsAsync<ValidationException>(
            () => service.LoginAsync(request));
    }

    [Fact]
    public async Task LoginAsync_ShouldThrowExceptionWhenUserRoleDoesNotExist()
    {
        var user = CreateUser();

        var hasher = new PasswordHasher<User>();
        user.PasswordHash = hasher.HashPassword(user, "Password123!");

        var userRepository = new FakeBaseRepository<User>(user);
        var roleRepository = new FakeBaseRepository<Role>();

        var service = CreateService(userRepository, roleRepository);

        var request = new LoginRequest
        {
            Email = "test@gmail.com",
            Password = "Password123!"
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.LoginAsync(request));

        Assert.Contains("Роль пользователя не найдена", exception.Message);
    }

    private static RegisterRequest CreateRegisterRequest()
    {
        return new RegisterRequest
        {
            FirstName = "  Sofia  ",
            LastName = "  Pozniak  ",
            Email = "  TEST@gmail.com  ",
            Phone = "+375291234567",
            Password = "Password123!"
        };
    }

    private static User CreateUser()
    {
        return new User
        {
            Id = 1,
            RoleId = 1,
            FirstName = "Sofia",
            LastName = "Pozniak",
            Email = "test@gmail.com",
            Balance = 0
        };
    }

    private static AuthService CreateService(
        FakeBaseRepository<User> userRepository,
        FakeBaseRepository<Role> roleRepository)
    {
        var jwtOptions = new JwtOptions
        {
            Issuer = "CinemaWebsite",
            Audience = "CinemaWebsite.Client",
            Secret = "This-is-a-test-secret-key-at-least-32-characters!",
            ExpirationMinutes = 1440
        };

        return new AuthService(
            userRepository,
            roleRepository,
            TestMapper.Create(),
            jwtOptions,
            new RegisterRequestValidator(),
            new LoginRequestValidator());
    }

    private sealed class FakeBaseRepository<TEntity>
        : IBaseRepository<TEntity> where TEntity : class
    {
        public List<TEntity> Items { get; } = new();

        public FakeBaseRepository(params TEntity[] items)
        {
            Items.AddRange(items);
        }

        public Task<List<TEntity>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Items.ToList());
        }

        public Task<TEntity?> FirstOrDefaultAsync(
            Expression<Func<TEntity, bool>> predicate,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                Items.AsQueryable().FirstOrDefault(predicate));
        }

        public Task AddAsync(
            TEntity entity,
            CancellationToken cancellationToken = default)
        {
            Items.Add(entity);
            return Task.CompletedTask;
        }

        public void Update(TEntity entity)
        {
        }

        public void Delete(TEntity entity)
        {
            Items.Remove(entity);
        }

        public Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(0);
        }
    }
}
