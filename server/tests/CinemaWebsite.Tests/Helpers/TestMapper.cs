using AutoMapper;
using CinemaWebsite.BLL.Models.Mapping;
using Microsoft.Extensions.DependencyInjection;

namespace CinemaWebsite.Tests.Helpers;

/// <summary>
/// Маппер, собранный так же, как в приложении (AddAutoMapper по сборке BLL),
/// чтобы тесты проверяли реальные профили проекта.
/// </summary>
internal static class TestMapper
{
    private static readonly Lazy<IMapper> Instance = new(() =>
    {
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddAutoMapper(
            _ => { },
            typeof(MovieMappingProfile).Assembly);

        using var provider = services.BuildServiceProvider();

        return provider.GetRequiredService<IMapper>();
    });

    public static IMapper Create()
    {
        return Instance.Value;
    }
}
