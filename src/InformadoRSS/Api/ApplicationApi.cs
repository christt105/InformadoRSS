namespace InformadoRSS.Api;

public static class ApplicationApi
{
    /// <summary>
    /// Maps the management API used by the web UI: <see cref="FeedEndpoints"/>, <see cref="FeedItemEndpoints"/>, <see cref="RouteEndpoints"/>,
    /// <see cref="RoutePreviewEndpoints"/>, <see cref="SettingsEndpoints"/>, <see cref="ConfigEndpoints"/>, <see cref="MetaEndpoints"/> and
    /// <see cref="YouTubeEndpoints"/>. Requires the storage, source, preview and scheduler services.
    /// </summary>
    public static IEndpointRouteBuilder MapApplicationApi(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapFeedApi().MapFeedItemApi().MapRouteApi().MapRoutePreviewApi().MapSettingsApi().MapConfigApi().MapMetaApi().MapYouTubeApi();
}
