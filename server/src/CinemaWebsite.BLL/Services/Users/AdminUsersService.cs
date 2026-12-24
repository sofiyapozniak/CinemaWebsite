using AutoMapper;
using CinemaWebsite.DAL;
using Microsoft.EntityFrameworkCore;
using CinemaWebsite.BLL.Models.Users;
using CinemaWebsite.DAL.Abstractions;
using CinemaWebsite.Data.Entities;

namespace CinemaWebsite.BLL.Services.Users;

public class AdminUsersService : IAdminUsersService
{
    private readonly IBaseRepository<User> _userRepository;
    private readonly IBaseRepository<Role> _roleRepository;
    private readonly IMapper _mapper;
    private readonly CinemaWebsiteDatabaseContext _db;

    public AdminUsersService(
        IBaseRepository<User> userRepository,
        IBaseRepository<Role> roleRepository,
        IMapper mapper,
        CinemaWebsiteDatabaseContext db)
    {
        _userRepository = userRepository;
        _roleRepository = roleRepository;
        _mapper = mapper;
        _db = db;
    }

    public async Task<AdminUsersPage> SearchAsync(string? search, int page, CancellationToken token = default)
    {
        page = Math.Clamp(page, 1, 100000);
        var query = _db.Users.AsNoTracking().Where(x => x.Role.Name == "user");
        var term = search?.Trim().ToLowerInvariant();
        if (term?.Length > 150) throw new ArgumentException("Поисковый запрос не должен превышать 150 символов.");
        if (!string.IsNullOrEmpty(term)) query = query.Where(x => x.FirstName.ToLower().Contains(term) || x.LastName.ToLower().Contains(term) || x.Email.ToLower().Contains(term));
        var total = await query.CountAsync(token);
        var items = await query.OrderBy(x => x.LastName).ThenBy(x => x.FirstName).ThenBy(x => x.Id).Skip((page - 1) * 20).Take(20)
            .Select(x => new AdminUserResponse { Id = x.Id, FirstName = x.FirstName, LastName = x.LastName, Email = x.Email,
                Phone = x.Phone, Balance = x.Balance, CreatedAt = x.CreatedAt, IsBlocked = x.IsBlocked, AvatarUrl = x.AvatarUrl }).ToListAsync(token);
        return new(items, total, page, 20);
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
