
using AutoMapper;
using CinemaWebsite.BLL.Models.Movies;
using CinemaWebsite.Data.Entities;

namespace CinemaWebsite.BLL.Models.Mapping;

public class MovieMappingProfile : Profile
{
    public MovieMappingProfile()
    {
        CreateMap<Movie, MovieResponse>()
            .ForMember(x => x.Genres, o => o.Ignore())
            .ForMember(x => x.PosterUrl, o => o.MapFrom(x => x.MediaPosterUrl))
            .ForMember(x => x.YoutubeTrailerId, o => o.MapFrom(x => YoutubeTrailer.Id(x.TrailerUrl)))
            .ForMember(x => x.TrailerUrl, o => o.MapFrom(x => YoutubeTrailer.Id(x.MediaTrailerUrl) == null ? x.MediaTrailerUrl : null));

        CreateMap<MovieCreateRequest, Movie>()
            .ForMember(destination => destination.Id,
                options => options.Ignore())
            .ForMember(destination => destination.Documents, options => options.Ignore())
            .ForMember(destination => destination.PosterUrl,
                options => options.Ignore())
            .ForMember(destination => destination.TrailerUrl,
                options => options.Ignore());

        CreateMap<MovieUpdateRequest, Movie>()
            .ForMember(destination => destination.Id,
                options => options.Ignore())
            .ForMember(destination => destination.Documents, options => options.Ignore())
            .ForMember(destination => destination.PosterUrl,
                options => options.Ignore())
            .ForMember(destination => destination.TrailerUrl,
                options => options.Ignore());
    }
}
