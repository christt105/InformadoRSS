using Microsoft.AspNetCore.StaticFiles;

namespace InformadoRSS.Web;

/// <summary>Resolves the content type of a <c>.br</c> or <c>.gz</c> sibling from the extension underneath it.</summary>
internal sealed class PrecompressedContentTypeProvider : IContentTypeProvider
{
    private readonly FileExtensionContentTypeProvider _inner = new();

    public bool TryGetContentType(string subpath, out string contentType)
    {
        foreach (var encoding in PrecompressedAssets.Encodings)
        {
            if (subpath.EndsWith(encoding.Extension, StringComparison.OrdinalIgnoreCase))
            {
                subpath = subpath[..^encoding.Extension.Length];
                break;
            }
        }

        return _inner.TryGetContentType(subpath, out contentType!);
    }
}
