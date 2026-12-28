using CinemaWebsite.BLL.Models.Movies;
using CinemaWebsite.BLL.Models.Validators;
using CinemaWebsite.BLL.Services.Movies;
using CinemaWebsite.Data.Entities;
using CinemaWebsite.Tests.Helpers;
using FluentValidation;

namespace CinemaWebsite.Tests.Validators;

public class MovieEditingTests
{
    private static MovieUpdateRequest Request() => new()
    {
        Title = "Фильм", DurationMin = 120, AgeRating = "12+",
        RentalStart = new DateOnly(2026, 12, 1), RentalEnd = new DateOnly(2026, 12, 31)
    };

    [Fact]
    public void UpdateWithoutNewPoster_IsValid()
    {
        Assert.True(new MovieUpdateRequestValidator().Validate(Request()).IsValid);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvalidDates_FailBeforeStorageOrDatabase_RegardlessOfPoster(bool replacePoster)
    {
        var request = Request();
        request.RentalEnd = request.RentalStart.AddDays(-1);
        if (replacePoster) request.Poster = TestFormFile.Create("new.png", "image/png", TicketSamples.TinyPng());
        var service = new MoviesService(null!, null!, null!, null!, new MovieCreateRequestValidator(), new MovieUpdateRequestValidator());
        var failure = await Assert.ThrowsAsync<ValidationException>(() => service.UpdateAsync(1, request));
        var error = Assert.Single(failure.Errors);
        Assert.Equal("RentalEnd", error.PropertyName);
        Assert.Equal("Дата окончания проката не может быть раньше даты начала проката.", error.ErrorMessage);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MappingTextEdit_PreservesLegacyAndDocumentMedia(bool newFileSelected)
    {
        var movie = new Movie { Id = 42, PosterUrl = "/posters/old.png", TrailerUrl = "/trailers/old.mp4" };
        var poster = new Document { Id = 10, DocumentType = "poster", IsPrimary = true };
        movie.Documents.Add(poster);
        var request = Request();
        if (newFileSelected) request.Poster = TestFormFile.Create("new.png", "image/png", TicketSamples.TinyPng());
        TestMapper.Create().Map(request, movie);
        Assert.Equal("/posters/old.png", movie.PosterUrl);
        Assert.Equal("/trailers/old.mp4", movie.TrailerUrl);
        Assert.Same(poster, Assert.Single(movie.Documents));
        Assert.True(poster.IsPrimary); // Замена производится только после успешной загрузки, не маппингом формы.
        Assert.Equal(request.RentalEnd, movie.RentalEnd);
    }

    [Fact]
    public void CreateStillRequiresPoster()
    {
        var result = new MovieCreateRequestValidator().Validate(new MovieCreateRequest
        {
            Title = "Фильм", DurationMin = 120, AgeRating = "12+",
            RentalStart = new DateOnly(2026, 12, 1), RentalEnd = new DateOnly(2026, 12, 31)
        });
        Assert.Contains(result.Errors, error => error.PropertyName == "Poster");
    }
}
