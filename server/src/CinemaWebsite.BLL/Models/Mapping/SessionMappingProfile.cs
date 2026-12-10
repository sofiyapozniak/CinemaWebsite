using AutoMapper;
using CinemaWebsite.BLL.Models.Sessions;
using CinemaWebsite.Data.Entities;

namespace CinemaWebsite.BLL.Models.Mapping;

public class SessionMappingProfile : Profile
{
    public SessionMappingProfile()
    {
        CreateMap<SessionCreateRequest, Session>();

        CreateMap<SessionUpdateRequest, Session>();

        CreateMap<Session, SessionResponse>()
            .ForMember(
                destination => destination.MovieTitle,
                options => options.MapFrom(source => source.Movie.Title))
            .ForMember(
                destination => destination.PosterUrl,
                options => options.MapFrom(source => source.Movie.PosterUrl))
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