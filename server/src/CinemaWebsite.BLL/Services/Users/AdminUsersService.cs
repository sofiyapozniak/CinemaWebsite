using AutoMapper;
using CinemaWebsite.BLL.Models.Users;
using CinemaWebsite.DAL.Abstractions;
using CinemaWebsite.Data.Entities;

namespace CinemaWebsite.BLL.Services.Users;

public class AdminUsersService : IAdminUsersService
{
    private readonly IBaseRepository<User> _userRepository;
    private readonly IBaseRepository<Role> _roleRepository;
    private readonly IMapper _mapper;

    public AdminUsersService(
        IBaseRepository<User> userRepository,
        IBaseRepository<Role> roleRepository,
        IMapper mapper)
    {
        _userRepository = userRepository;
        _roleRepository = roleRepository;
        _mapper = mapper;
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
            .Select(user => _mapper.Map<AdminUserResponse>(user))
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

        // Пользователь уже отслеживается контекстом, поэтому сохраняется
        // только изменённое поле: устарёвшее значение баланса не перезапишет
        // результат параллельной покупки билета или пополнения.

        await _userRepository.SaveChangesAsync(cancellationToken);

        return _mapper.Map<AdminUserResponse>(user);
    }
}
