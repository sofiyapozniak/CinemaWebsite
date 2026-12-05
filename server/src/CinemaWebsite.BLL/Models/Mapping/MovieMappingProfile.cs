
using AutoMapper;
using CinemaWebsite.BLL.Models.Movies;
using CinemaWebsite.Data.Entities;

namespace CinemaWebsite.BLL.Models.Mapping;

public class MovieMappingProfile : Profile
{
    public MovieMappingProfile()
    {
        CreateMap<Movie, MovieResponse>();

        CreateMap<MovieCreateRequest, Movie>()
            .ForMember(destination => destination.Id,
                options => options.Ignore())
            .ForMember(destination => destination.PosterUrl,
                options => options.Ignore())
            .ForMember(destination => destination.TrailerUrl,
                options => options.Ignore());

        CreateMap<MovieUpdateRequest, Movie>()
            .ForMember(destination => destination.Id,
                options => options.Ignore())
            .ForMember(destination => destination.PosterUrl,
                options => options.Ignore())
            .ForMember(destination => destination.TrailerUrl,
                options => options.Ignore());
    }
}
