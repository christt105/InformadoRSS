using System.IO.Compression;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace InformadoRSS.Tests;

public sealed class PrecompressedAssetsTests : IDisposable
{
    private const string Script = "console.log('hello hello hello hello hello hello hello');";

    private readonly string _webRoot = Directory.CreateTempSubdirectory("informadorss-wwwroot-").FullName;
    private readonly AppFactory _app = new();
    private readonly WebApplicationFactory<Program> _factory;

    public PrecompressedAssetsTests()
    {
        Directory.CreateDirectory(Path.Combine(_webRoot, "assets"));
        File.WriteAllText(Path.Combine(_webRoot, "index.html"), "<!doctype html><title>plain</title>");
        File.WriteAllBytes(Path.Combine(_webRoot, "index.html.br"), Brotli("<!doctype html><title>plain</title>"));
        File.WriteAllText(Path.Combine(_webRoot, "assets", "app-abc123.js"), Script);
        File.WriteAllBytes(Path.Combine(_webRoot, "assets", "app-abc123.js.br"), Brotli(Script));
        File.WriteAllBytes(Path.Combine(_webRoot, "assets", "app-abc123.js.gz"), Gzip(Script));
        File.WriteAllText(Path.Combine(_webRoot, "logo.png"), "not really a png");
        _factory = _app.WithWebHostBuilder(builder => builder.UseWebRoot(_webRoot));
    }

    [Theory]
    [InlineData("br, gzip", "br")]
    [InlineData("gzip", "gzip")]
    [InlineData("gzip, deflate, br", "br")]
    public async Task HashedAssetIsServedPrecompressedAndImmutable(string acceptEncoding, string expected)
    {
        using var response = await GetAsync("/assets/app-abc123.js", acceptEncoding);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([expected], response.Content.Headers.ContentEncoding);
        Assert.Equal("text/javascript", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("public, max-age=31536000, immutable", response.Headers.CacheControl?.ToString());
        Assert.Contains("Accept-Encoding", response.Headers.Vary);
        Assert.NotNull(response.Headers.ETag);
    }

    [Fact]
    public async Task ClientWithoutEncodingGetsTheOriginalFile()
    {
        using var response = await GetAsync("/assets/app-abc123.js", null);

        Assert.Empty(response.Content.Headers.ContentEncoding);
        Assert.Equal(Script, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AssetWithoutCompressedSiblingIsServedAsIs()
    {
        using var response = await GetAsync("/logo.png", "br, gzip");

        Assert.Empty(response.Content.Headers.ContentEncoding);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task IndexFileIsRevalidatedAndCompressed()
    {
        using var response = await GetAsync("/index.html", "br");

        Assert.Equal(["br"], response.Content.Headers.ContentEncoding);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task RootServesIndexUncompressedWithRevalidation()
    {
        using var response = await GetAsync("/", "br, gzip");

        Assert.Empty(response.Content.Headers.ContentEncoding);
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
        Assert.Contains("plain", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ClientRouteFallsBackToIndexWithRevalidation()
    {
        using var response = await GetAsync("/feeds/42", "br, gzip");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
        Assert.Contains("plain", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task MatchingEtagReturnsNotModified()
    {
        using var first = await GetAsync("/assets/app-abc123.js", "br");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/assets/app-abc123.js", UriKind.Relative));
        request.Headers.AcceptEncoding.ParseAdd("br");
        request.Headers.IfNoneMatch.Add(first.Headers.ETag!);
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.AcceptEncoding.Clear();

        using var second = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
    }

    public void Dispose()
    {
        _factory.Dispose();
        _app.Dispose();
        Directory.Delete(_webRoot, recursive: true);
    }

    private static byte[] Brotli(string text)
    {
        using var output = new MemoryStream();
        using (var stream = new BrotliStream(output, CompressionLevel.Optimal))
        {
            stream.Write(System.Text.Encoding.UTF8.GetBytes(text));
        }

        return output.ToArray();
    }

    private static byte[] Gzip(string text)
    {
        using var output = new MemoryStream();
        using (var stream = new GZipStream(output, CompressionLevel.Optimal))
        {
            stream.Write(System.Text.Encoding.UTF8.GetBytes(text));
        }

        return output.ToArray();
    }

    private async Task<HttpResponseMessage> GetAsync(string path, string? acceptEncoding)
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        if (acceptEncoding is not null)
        {
            request.Headers.AcceptEncoding.ParseAdd(acceptEncoding);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
