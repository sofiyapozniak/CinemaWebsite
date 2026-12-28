using System.Text.RegularExpressions;

namespace CinemaWebsite.BLL.Models.Movies;

public static partial class YoutubeTrailer
{
    // Match the entire input before extracting the ID used to construct either URL.
    [GeneratedRegex(@"\A(?:https://(?:youtu\.be/|(?:www\.|m\.)?youtube\.com/watch\?v=))([A-Za-z0-9_-]{11})(?:[?&]si=[A-Za-z0-9_-]+)?\z", RegexOptions.CultureInvariant)]
    private static partial Regex Link();

    public static string? Id(string? url)
    {
        if (url is null || url.Length > 256) return null;
        var match = Link().Match(url.Trim());
        return match.Success ? match.Groups[1].Value : null;
    }

    public static string? Canonical(string? url) =>
        Id(url) is { } id ? $"https://youtu.be/{id}" : null;
}
