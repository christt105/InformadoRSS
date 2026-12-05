using Microsoft.Extensions.DependencyInjection.Extensions;

namespace InformadoRSS.Preview;

public static class PreviewServiceCollectionExtensions
{
    /// <summary>Registers <see cref="PreviewFeedReader"/> and its <see cref="PreviewItemCache"/>. Requires an <c>ISource</c>.</summary>
    public static IServiceCollection AddPreview(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<PreviewItemCache>();
        services.TryAddTransient<PreviewFeedReader>();
        return services;
    }
}
