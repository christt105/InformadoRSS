using System.Net;

namespace InformadoRSS.YouTube;

public static class YouTubeServiceCollectionExtensions
{
    /// <summary>Registers <see cref="YouTubeResolver"/> as the <see cref="IYouTubeResolver"/>, with its own typed <see cref="HttpClient"/>.</summary>
    public static IServiceCollection AddYouTubeResolver(this IServiceCollection services)
    {
        services.AddHttpClient<IYouTubeResolver, YouTubeResolver>(client => client.Timeout = System.Threading.Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.All,
                MaxAutomaticRedirections = 5,
                UseCookies = false,
            });
        return services;
    }
}
