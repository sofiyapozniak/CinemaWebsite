using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using AutoMapper;
using CinemaWebsite.BLL.Models.Auth;
using CinemaWebsite.BLL.Models.Validators;
using CinemaWebsite.DAL.Abstractions;
using CinemaWebsite.Data.Entities;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

namespace CinemaWebsite.BLL.Services.Auth;

public class AuthService : IAuthService
{
    private readonly IBaseRepository<User> _userRepository;
    private readonly IBaseRepository<Role> _roleRepository;
    private readonly IMapper _mapper;
    private readonly PasswordHasher<User> _passwordHasher;
    private readonly JwtOptions _jwtOptions;
    private readonly IValidator<RegisterRequest> _registerValidator;
    private readonly IValidator<LoginRequest> _loginValidator;

    public AuthService(
        IBaseRepository<User> userRepository,
        IBaseRepository<Role> roleRepository,
        IMapper mapper,
        JwtOptions jwtOptions,
        IValidator<RegisterRequest> registerValidator,
        IValidator<LoginRequest> loginValidator)
    {
        _userRepository = userRepository;
        _roleRepository = roleRepository;
        _mapper = mapper;
        _jwtOptions = jwtOptions;
        _registerValidator = registerValidator;
        _loginValidator = loginValidator;
        _passwordHasher = new PasswordHasher<User>();
    }

    public async Task<AuthResponse> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        await _registerValidator.ValidateAndThrowAsync(
            request, cancellationToken);

        var email = request.Email.Trim().ToLowerInvariant();

        var existingUser = await _userRepository.FirstOrDefaultAsync(
            user => user.Email == email,
            cancellationToken);

        if (existingUser is not null)
        {
            throw new InvalidOperationException(
                "Пользователь с таким email уже зарегистрирован.");
        }

        var userRole = await _roleRepository.FirstOrDefaultAsync(
            role => role.Name == "user",
            cancellationToken);

        if (userRole is null)
        {
            throw new InvalidOperationException(
                "Роль user не найдена в базе данных.");
        }

        // Данные запроса переносятся маппингом; роль, пароль, баланс
        // и дата регистрации заполняются здесь.
        var user = _mapper.Map<User>(request);

        user.RoleId = userRole.Id;
        user.Role = userRole;
        user.Balance = 0;
        user.CreatedAt = DateTime.SpecifyKind(
            DateTime.UtcNow,
            DateTimeKind.Unspecified);

        user.PasswordHash = _passwordHasher.HashPassword(
            user,
            request.Password);

        await _userRepository.AddAsync(user, cancellationToken);
        try { await _userRepository.SaveChangesAsync(cancellationToken); }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException error)
            when (error.InnerException is Npgsql.PostgresException { SqlState: "23505", ConstraintName: "users_email_key" })
        {
            throw new FluentValidation.ValidationException(new[] { new FluentValidation.Results.ValidationFailure("Email", "Пользователь с таким email уже зарегистрирован.") });
        }

        return CreateAuthResponse(user, userRole.Name);
    }

    public async Task<AuthResponse> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        await _loginValidator.ValidateAndThrowAsync(
            request, cancellationToken);

        var email = request.Email.Trim().ToLowerInvariant();

        var user = await _userRepository.FirstOrDefaultAsync(
            user => user.Email == email,
            cancellationToken);

        if (user is null)
        {
            throw new InvalidOperationException(
                "Неверный email или пароль.");
        }

        if (user.IsBlocked)
        {
            throw new InvalidOperationException(
                "Ваш аккаунт заблокирован. Обратитесь к администрации кинотеатра.");
        }

        var passwordResult = _passwordHasher.VerifyHashedPassword(
            user,
            user.PasswordHash,
            request.Password);


        if (passwordResult == PasswordVerificationResult.Failed)
        {
            throw new InvalidOperationException(
                "Неверный email или пароль.");
        }

        var role = await _roleRepository.FirstOrDefaultAsync(
            role => role.Id == user.RoleId,
            cancellationToken);

        if (role is null)
        {
            throw new InvalidOperationException(
                "Роль пользователя не найдена.");
        }

        return CreateAuthResponse(user, role.Name);
    }

    private AuthResponse CreateAuthResponse(
        User user,
        string roleName)
    {
        if (string.IsNullOrWhiteSpace(_jwtOptions.Secret))
        {
            throw new InvalidOperationException(
                "JWT Secret не настроен.");
        }

        var keyBytes = Encoding.UTF8.GetBytes(_jwtOptions.Secret);

        if (keyBytes.Length < 32)
        {
            throw new InvalidOperationException(
                "JWT Secret должен содержать не менее 32 байт.");
        }

        var expiresAt = DateTime.UtcNow.AddMinutes(
            _jwtOptions.ExpirationMinutes);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, roleName)
        };

        var signingKey = new SymmetricSecurityKey(keyBytes);

        var credentials = new SigningCredentials(
            signingKey,
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _jwtOptions.Issuer,
            audience: _jwtOptions.Audience,
            claims: claims,
            expires: expiresAt,
            signingCredentials: credentials);

        return new AuthResponse
        {
            AccessToken = new JwtSecurityTokenHandler()
                .WriteToken(token),
            ExpiresAt = expiresAt
        };
    }
}