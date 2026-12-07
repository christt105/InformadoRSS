using System.Net;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace InformadoRSS.Pages;

public static class PagesServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="PageMetadataReader"/> as the <see cref="IPageMetadataReader"/>, with its own typed
    /// <see cref="HttpClient"/> and a shared <see cref="PageMetadataCache"/>.
    /// </summary>
    public static IServiceCollection AddPageMetadata(this IServiceCollection services, PageMetadataOptions? options = null)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(options ?? new PageMetadataOptions());
        services.TryAddSingleton<PageMetadataCache>();
        services.AddHttpClient<IPageMetadataReader, PageMetadataReader>(client => client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.All,
                MaxAutomaticRedirections = 10,
            });
        return services;
    }
}
