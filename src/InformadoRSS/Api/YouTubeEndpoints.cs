using System.Net;
using InformadoRSS.YouTube;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace InformadoRSS.Api;

public static class YouTubeEndpoints
{
    private const string Example = "{\"input\":\"@handle\"}";

    /// <summary>Maps <c>POST /api/youtube/resolve</c>: turns a pasted handle, channel URL or video URL into the channel's feed URL.</summary>
    public static IEndpointRouteBuilder MapYouTubeApi(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/youtube/resolve", ResolveAsync);
        return endpoints;
    }

    private static async Task<IResult> ResolveAsync(
        HttpRequest request, [FromServices] IYouTubeResolver resolver, CancellationToken cancellationToken)
    {
        var (body, invalid) = await ApiResults.ReadBodyAsync(request, ApiJsonContext.Default.YouTubeResolveRequest, Example, cancellationToken);
        if (body is null)
        {
            return invalid!;
        }

        try
        {
            var channel = await resolver.ResolveAsync(body.Input ?? string.Empty, cancellationToken);
            return TypedResults.Json(
                new YouTubeResolveResponse(channel.ChannelId, channel.Title, channel.FeedUrl), ApiJsonContext.Default.YouTubeResolveResponse);
        }
        catch (YouTubeResolveException e)
        {
            return e.NotFound
                ? ApiResults.NotFound(e.Message)
                : ApiResults.Error(HttpStatusCode.UnprocessableEntity, new ApiError("youtube_unresolved", e.Message));
        }
    }
}
