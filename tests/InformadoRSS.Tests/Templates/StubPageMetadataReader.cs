using InformadoRSS.Core;
using InformadoRSS.Pages;

namespace InformadoRSS.Tests.Templates;

/// <summary>Returns <see cref="Metadata"/> for every page and records the URLs it was asked for.</summary>
public sealed class StubPageMetadataReader : IPageMetadataReader
{
    public PageMetadata Metadata { get; set; } = PageMetadata.Empty;

    public List<string> Urls { get; } = [];

    public Task<PageMetadata> ReadAsync(string url, CancellationToken cancellationToken)
    {
        Urls.Add(url);
        return Task.FromResult(Metadata);
    }
}
