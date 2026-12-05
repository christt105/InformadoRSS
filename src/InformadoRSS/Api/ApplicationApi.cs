namespace InformadoRSS.Api;

public static class ApplicationApi
{
    /// <summary>
    /// Maps the management API used by the web UI: <see cref="FeedEndpoints"/>, <see cref="FeedItemEndpoints"/>, <see cref="RouteEndpoints"/>,
    /// <see cref="RoutePreviewEndpoints"/>, <see cref="SettingsEndpoints"/> and <see cref="MetaEndpoints"/>. Requires the storage, source,
    /// preview and scheduler services.
    /// </summary>
    public static IEndpointRouteBuilder MapApplicationApi(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapFeedApi().MapFeedItemApi().MapRouteApi().MapRoutePreviewApi().MapSettingsApi().MapMetaApi();
}
