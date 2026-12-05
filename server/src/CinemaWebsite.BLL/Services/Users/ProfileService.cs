using CinemaWebsite.BLL.Models.Users;
using CinemaWebsite.DAL.Abstractions;
using CinemaWebsite.Data.Entities;
using FluentValidation;

namespace CinemaWebsite.BLL.Services.Users;

public class ProfileService : IProfileService
{
    private readonly IBaseRepository<User> _userRepository;
    private readonly IBaseRepository<Transaction> _transactionRepository;

    private readonly IValidator<ProfileUpdateRequest> _profileValidator;
    private readonly IValidator<BalanceTopUpRequest> _topUpValidator;

    public ProfileService(
        IBaseRepository<User> userRepository,
        IBaseRepository<Transaction> transactionRepository,
        IValidator<ProfileUpdateRequest> profileValidator,
        IValidator<BalanceTopUpRequest> topUpValidator)
    {
        _userRepository = userRepository;
        _transactionRepository = transactionRepository;
        _profileValidator = profileValidator;
        _topUpValidator = topUpValidator;
    }

    public async Task<ProfileResponse?> GetProfileAsync(
        long userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.FirstOrDefaultAsync(
            x => x.Id == userId,
            cancellationToken);

        return user == null ? null : MapToResponse(user);
    }

    public async Task<ProfileResponse?> UpdateProfileAsync(
        long userId,
        ProfileUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        await _profileValidator.ValidateAndThrowAsync(
            request, cancellationToken);

        var user = await _userRepository.FirstOrDefaultAsync(
            x => x.Id == userId,
            cancellationToken);

        if (user == null)
        {
            return null;
        }

        user.FirstName = request.FirstName.Trim();
        user.LastName = request.LastName.Trim();
        user.Phone = string.IsNullOrWhiteSpace(request.Phone)
            ? null
            : request.Phone.Trim();

        await _userRepository.SaveChangesAsync(cancellationToken);

        return MapToResponse(user);
    }

    public async Task<decimal?> TopUpBalanceAsync(
        long userId,
        BalanceTopUpRequest request,
        CancellationToken cancellationToken = default)
    {
        await _topUpValidator.ValidateAndThrowAsync(
            request, cancellationToken);

        var user = await _userRepository.FirstOrDefaultAsync(
            x => x.Id == userId,
            cancellationToken);

        if (user == null)
        {
            return null;
        }

        user.Balance += request.Amount;

        var transaction = new Transaction
        {
            UserId = user.Id,
            Type = "top_up",
            Amount = request.Amount,
            CreatedAt = DateTime.SpecifyKind(
                DateTime.UtcNow,
                DateTimeKind.Unspecified)
        };

        await _transactionRepository.AddAsync(
            transaction, cancellationToken);

        await _userRepository.SaveChangesAsync(cancellationToken);

        return user.Balance;
    }

    private static ProfileResponse MapToResponse(User user)
    {
        return new ProfileResponse
        {
            Id = user.Id,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email,
            Phone = user.Phone,
            Balance = user.Balance,
            CreatedAt = user.CreatedAt
        };
    }
}