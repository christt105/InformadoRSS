using InformadoRSS.Core;

namespace InformadoRSS.Pages;

/// <summary>Reads the <see cref="PageMetadata"/> of a web page.</summary>
public interface IPageMetadataReader
{
    /// <summary>
    /// Returns the metadata of the page at <paramref name="url"/>, or <see cref="PageMetadata.Empty"/> when it is not
    /// an http(s) URL or the page cannot be read. Never throws for network or HTTP errors.
    /// </summary>
    Task<PageMetadata> ReadAsync(string url, CancellationToken cancellationToken);
}
