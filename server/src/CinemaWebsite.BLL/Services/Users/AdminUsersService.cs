using CinemaWebsite.BLL.Models.Users;
using CinemaWebsite.DAL.Abstractions;
using CinemaWebsite.Data.Entities;

namespace CinemaWebsite.BLL.Services.Users;

public class AdminUsersService : IAdminUsersService
{
    private readonly IBaseRepository<User> _userRepository;
    private readonly IBaseRepository<Role> _roleRepository;

    public AdminUsersService(
        IBaseRepository<User> userRepository,
        IBaseRepository<Role> roleRepository)
    {
        _userRepository = userRepository;
        _roleRepository = roleRepository;
    }

    public async Task<IReadOnlyList<AdminUserResponse>> GetUsersAsync(
        CancellationToken cancellationToken = default)
    {
        var userRole = await _roleRepository.FirstOrDefaultAsync(
            role => role.Name == "user",
            cancellationToken);

        if (userRole == null)
        {
            throw new InvalidOperationException(
                "Роль user не найдена в базе данных.");
        }

        var users = await _userRepository.GetAllAsync(
            cancellationToken);

        return users
            .Where(user => user.RoleId == userRole.Id)
            .OrderBy(user => user.LastName)
            .ThenBy(user => user.FirstName)
            .Select(MapToResponse)
            .ToList();
    }

    public async Task<AdminUserResponse?> SetBlockedAsync(
        long userId,
        bool isBlocked,
        CancellationToken cancellationToken = default)
    {
        var userRole = await _roleRepository.FirstOrDefaultAsync(
            role => role.Name == "user",
            cancellationToken);

        if (userRole == null)
        {
            throw new InvalidOperationException(
                "Роль user не найдена в базе данных.");
        }

        var user = await _userRepository.FirstOrDefaultAsync(
            user => user.Id == userId,
            cancellationToken);

        if (user == null || user.RoleId != userRole.Id)
        {
            return null;
        }

        user.IsBlocked = isBlocked;

        _userRepository.Update(user);

        await _userRepository.SaveChangesAsync(cancellationToken);

        return MapToResponse(user);
    }

    private static AdminUserResponse MapToResponse(User user)
    {
        return new AdminUserResponse
        {
            Id = user.Id,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email,
            Phone = user.Phone,
            Balance = user.Balance,
            CreatedAt = user.CreatedAt,
            IsBlocked = user.IsBlocked
        };
    }
}
