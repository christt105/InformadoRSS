using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using InformadoRSS.Core;
using InformadoRSS.Filters;
using InformadoRSS.Preview;
using InformadoRSS.Scheduling;
using InformadoRSS.Storage;
using InformadoRSS.Templates;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace InformadoRSS.Api;

public static class RoutePreviewEndpoints
{
    public const int DefaultCount = 5;
    public const int MaxCount = 25;

    private const string Example = "{\"feedId\":1,\"filter\":null,\"template\":{\"content\":\"**{{title}}**\"},\"count\":5}";

    /// <summary>
    /// Maps <c>POST /api/routes/preview</c>: runs the newest items of a feed through an unsaved filter and template with
    /// the same filter evaluator and renderer the scheduler uses, and returns what each item would send.
    /// </summary>
    public static IEndpointRouteBuilder MapRoutePreviewApi(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/routes/preview", PreviewAsync);
        return endpoints;
    }

    private static async Task<IResult> PreviewAsync(
        HttpRequest request,
        [FromServices] IFeedStore feeds,
        [FromServices] PreviewFeedReader reader,
        [FromServices] IMessageRenderer renderer,
        [FromServices] SchedulerOptions options,
        [FromServices] TimeProvider time,
        CancellationToken cancellationToken)
    {
        var (body, invalid) = await ApiResults.ReadBodyAsync(request, ApiJsonContext.Default.RoutePreviewRequest, Example, cancellationToken);
        if (body is null)
        {
            return invalid!;
        }

        if (body.FeedId is not { } feedId)
        {
            return Invalid("$.feedId", "the feed is required");
        }

        var count = body.Count ?? DefaultCount;
        if (count is < 1 or > MaxCount)
        {
            return Invalid("$.count", $"the count must be between 1 and {MaxCount}");
        }

        var feed = await feeds.GetAsync(feedId, cancellationToken);
        if (feed is null)
        {
            return ApiResults.NotFound($"there is no feed {feedId}");
        }

        var (items, error) = await reader.ReadAsync(feed, body.Refresh == true, cancellationToken);
        if (items is null)
        {
            return ApiResults.Error(
                HttpStatusCode.UnprocessableEntity, new ApiError("fetch_failed", $"could not read the feed: {error}"));
        }

        var filter = FilterJson.Parse(RawJson(body.Filter));
        var template = TemplateJson.Parse(RawJson(body.Template));
        var compiled = filter.IsValid ? RouteFilter.Compile(filter.Root) : null;
        var templateJson = template.Template is null ? null : TemplateJson.Serialize(template.Template);
        var oldest = time.GetUtcNow() - options.MaxItemAge;

        var previews = items.Items
            .Take(count)
            .Select(item => Preview(item, compiled, template.IsValid, templateJson, renderer, oldest))
            .ToList();
        return TypedResults.Json(
            new RoutePreviewResponse(
                feed.Id, items.FetchedAt, (long)options.MaxItemAge.TotalSeconds, filter.Errors, template.Errors, previews),
            ApiJsonContext.Default.RoutePreviewResponse);
    }

    private static RoutePreviewItem Preview(
        FeedItem item, RouteFilter? filter, bool templateValid, string? templateJson, IMessageRenderer renderer, DateTimeOffset oldest)
    {
        bool? passes = null;
        string? filterError = null;
        if (filter is not null)
        {
            try
            {
                passes = filter.Matches(item);
            }
            catch (RegexMatchTimeoutException)
            {
                filterError = "a regular expression took too long on this item; the scheduler leaves it for the next cycle";
            }
        }

        RenderedMessage? message = null;
        string? renderError = null;
        if (templateValid)
        {
            try
            {
                message = renderer.Render(templateJson, item);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                renderError = ex.Message;
            }
        }

        return new RoutePreviewItem(
            item.Id, item.Title, item.Link, item.Published, item.Published < oldest, passes, filterError, message, renderError);
    }

    private static JsonHttpResult<ApiError> Invalid(string path, string message) =>
        ApiResults.Error(HttpStatusCode.BadRequest, new ApiError("invalid_request", message, [new ApiFieldError(path, message)]));

    private static string? RawJson(JsonElement? element) =>
        element is { ValueKind: not JsonValueKind.Null and not JsonValueKind.Undefined } value ? value.GetRawText() : null;
}
