using System.Data;
using AutoMapper;
using CinemaWebsite.BLL.Models.Users;
using CinemaWebsite.DAL;
using CinemaWebsite.DAL.Abstractions;
using CinemaWebsite.Data.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CinemaWebsite.BLL.Services.Users;

public class ProfileService : IProfileService
{
    private readonly IBaseRepository<User> _userRepository;
    private readonly IBaseRepository<Transaction> _transactionRepository;
    private readonly CinemaWebsiteDatabaseContext _context;
    private readonly IMapper _mapper;

    private readonly IValidator<ProfileUpdateRequest> _profileValidator;
    private readonly IValidator<BalanceTopUpRequest> _topUpValidator;

    public ProfileService(
        IBaseRepository<User> userRepository,
        IBaseRepository<Transaction> transactionRepository,
        CinemaWebsiteDatabaseContext context,
        IMapper mapper,
        IValidator<ProfileUpdateRequest> profileValidator,
        IValidator<BalanceTopUpRequest> topUpValidator)
    {
        _userRepository = userRepository;
        _transactionRepository = transactionRepository;
        _context = context;
        _mapper = mapper;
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

        return user == null ? null : _mapper.Map<ProfileResponse>(user);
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

        return _mapper.Map<ProfileResponse>(user);
    }

    public async Task<decimal?> TopUpBalanceAsync(
        long userId,
        BalanceTopUpRequest request,
        CancellationToken cancellationToken = default)
    {
        await _topUpValidator.ValidateAndThrowAsync(
            request, cancellationToken);

        await using var transaction = await _context.Database
            .BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        // Сумма добавляется одним SQL-выражением, поэтому параллельная
        // покупка билета не потеряет изменение баланса.
        var updatedRows = await _context.Users
            .Where(x => x.Id == userId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    x => x.Balance,
                    x => x.Balance + request.Amount),
                cancellationToken);

        if (updatedRows == 0)
        {
            return null;
        }

        await _transactionRepository.AddAsync(
            new Transaction
            {
                UserId = userId,
                Type = "top_up",
                Amount = request.Amount,
                // Время кинотеатра — как у покупок и возвратов,
                // чтобы история операций сортировалась корректно.
                CreatedAt = AppClock.Now
            },
            cancellationToken);

        await _userRepository.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await _context.Users
            .AsNoTracking()
            .Where(x => x.Id == userId)
            .Select(x => x.Balance)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
