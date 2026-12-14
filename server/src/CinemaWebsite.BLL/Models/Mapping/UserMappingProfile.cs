using AutoMapper;
using CinemaWebsite.BLL.Models.Auth;
using CinemaWebsite.Data.Entities;

namespace CinemaWebsite.BLL.Models.Mapping;

public class UserMappingProfile : Profile
{
    public UserMappingProfile()
    {
        CreateMap<User, Models.Users.ProfileResponse>();

        CreateMap<User, Models.Users.AdminUserResponse>();

        // Служебные поля заполняет AuthService после маппинга:
        // через маппинг нельзя изменить пароль, роль, баланс и блокировку.
        CreateMap<RegisterRequest, User>()
            .ForMember(destination => destination.Id,
                options => options.Ignore())
            .ForMember(destination => destination.RoleId,
                options => options.Ignore())
            .ForMember(destination => destination.Role,
                options => options.Ignore())
            .ForMember(destination => destination.PasswordHash,
                options => options.Ignore())
            .ForMember(destination => destination.Balance,
                options => options.Ignore())
            .ForMember(destination => destination.CreatedAt,
                options => options.Ignore())
            .ForMember(destination => destination.IsBlocked,
                options => options.Ignore())
            // Фотография профиля загружается отдельно, после регистрации.
            .ForMember(destination => destination.AvatarUrl,
                options => options.Ignore())
            .ForMember(destination => destination.FirstName,
                options => options.MapFrom(source => source.FirstName.Trim()))
            .ForMember(destination => destination.LastName,
                options => options.MapFrom(source => source.LastName.Trim()))
            .ForMember(destination => destination.Email,
                options => options.MapFrom(source =>
                    source.Email.Trim().ToLowerInvariant()))
            .ForMember(destination => destination.Phone,
                options => options.MapFrom(source =>
                    source.Phone == null ? null : source.Phone.Trim()));
    }
}
