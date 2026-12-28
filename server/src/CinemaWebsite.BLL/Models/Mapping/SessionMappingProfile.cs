using AutoMapper;
using CinemaWebsite.BLL.Models.Sessions;
using CinemaWebsite.Data.Entities;

namespace CinemaWebsite.BLL.Models.Mapping;

public class SessionMappingProfile : Profile
{
    public SessionMappingProfile()
    {
        // Id, время окончания, статус и навигации заполняет SessionsService.
        CreateMap<SessionCreateRequest, Session>()
            .ForMember(destination => destination.Id,
                options => options.Ignore())
            .ForMember(destination => destination.EndTime,
                options => options.Ignore())
            .ForMember(destination => destination.Status,
                options => options.Ignore())
            .ForMember(destination => destination.Movie,
                options => options.Ignore())
            .ForMember(destination => destination.Hall,
                options => options.Ignore());

        CreateMap<SessionUpdateRequest, Session>()
            .ForMember(destination => destination.Id,
                options => options.Ignore())
            .ForMember(destination => destination.EndTime,
                options => options.Ignore())
            .ForMember(destination => destination.Status,
                options => options.Ignore())
            .ForMember(destination => destination.Movie,
                options => options.Ignore())
            .ForMember(destination => destination.Hall,
                options => options.Ignore());

        CreateMap<Session, SessionResponse>()
            .ForMember(
                destination => destination.MovieTitle,
                options => options.MapFrom(source => source.Movie.Title))
            .ForMember(
                destination => destination.PosterUrl,
                options => options.MapFrom(source => source.Movie.MediaPosterUrl))
            .ForMember(
                destination => destination.DurationMin,
                options => options.MapFrom(source => source.Movie.DurationMin))
            .ForMember(
                destination => destination.HallName,
                options => options.MapFrom(source => source.Hall.Name))
            .ForMember(
                destination => destination.CinemaId,
                options => options.MapFrom(source => source.Hall.Cinema.Id))
            .ForMember(
                destination => destination.CinemaName,
                options => options.MapFrom(source => source.Hall.Cinema.Name))
            .ForMember(
                destination => destination.CinemaAddress,
                options => options.MapFrom(source => source.Hall.Cinema.Address));
    }
}