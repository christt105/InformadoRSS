using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.Net.Http.Headers;

namespace InformadoRSS.Web;

/// <summary>
/// Serves the web UI from <c>wwwroot</c>, preferring the <c>.br</c> or <c>.gz</c> file next to each asset that the build
/// wrote, with long-lived caching for the hashed files under <c>/assets</c> and revalidation for everything else.
/// </summary>
internal static class PrecompressedAssets
{
    public static readonly PrecompressedEncoding[] Encodings = [new("br", ".br"), new("gzip", ".gz")];

    private const string ImmutableCache = "public, max-age=31536000, immutable";
    private const string Revalidate = "no-cache";

    public static IApplicationBuilder UseWebUi(this WebApplication app)
    {
        app.Use((context, next) => Negotiate(context, next, app.Environment.WebRootFileProvider));
        app.UseStaticFiles(Options());
        return app;
    }

    public static StaticFileOptions Options() => new()
    {
        ContentTypeProvider = new PrecompressedContentTypeProvider(),
        OnPrepareResponse = context =>
            context.Context.Response.Headers.CacheControl =
                context.Context.Request.Path.StartsWithSegments("/assets", StringComparison.Ordinal) ? ImmutableCache : Revalidate,
    };

    private static Task Negotiate(HttpContext context, RequestDelegate next, IFileProvider files)
    {
        var request = context.Request;
        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method) || !request.Path.HasValue || context.GetEndpoint() is not null)
        {
            return next(context);
        }

        var path = request.Path.Value!;
        var accepted = request.Headers.AcceptEncoding;
        if (accepted.Count == 0 || !files.GetFileInfo(path).Exists)
        {
            return next(context);
        }

        context.Response.Headers.Append(HeaderNames.Vary, HeaderNames.AcceptEncoding);
        foreach (var encoding in Encodings)
        {
            if (accepted.Any(value => value is not null && value.Contains(encoding.Token, StringComparison.OrdinalIgnoreCase))
                && files.GetFileInfo(path + encoding.Extension).Exists)
            {
                request.Path += encoding.Extension;
                context.Response.Headers.ContentEncoding = encoding.Token;
                break;
            }
        }

        return next(context);
    }
}
