using CinemaWebsite.BLL.Models.Movies;

namespace CinemaWebsite.Tests.Validators;

public class YoutubeTrailerTests
{
    [Theory]
    [InlineData("https://youtu.be/JOKfYCEn1j0")]
    [InlineData("https://www.youtube.com/watch?v=JOKfYCEn1j0")]
    [InlineData("https://youtu.be/JOKfYCEn1j0?si=shared")]
    public void ExtractsOnlyVideoId(string url) =>
        Assert.Equal("JOKfYCEn1j0", YoutubeTrailer.Id(url));

    [Theory]
    [InlineData("https://youtube.com.example.org/watch?v=JOKfYCEn1j0")]
    [InlineData("https://www.youtube.com@site.example/watch?v=JOKfYCEn1j0")]
    [InlineData("http://youtu.be/JOKfYCEn1j0")]
    [InlineData("https://youtu.be/JOKfYCEn1j")]
    [InlineData("https://youtu.be/JOKfYCEn1j00")]
    [InlineData("https://youtu.be/JOKfYCEn1j0/other")]
    [InlineData("<iframe src='https://youtu.be/JOKfYCEn1j0'></iframe>")]
    public void RejectsInvalidSource(string url) => Assert.Null(YoutubeTrailer.Id(url));
}
