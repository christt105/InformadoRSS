namespace InformadoRSS.Pages;

internal static partial class PageLog
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Reading the metadata of page {Url} failed: {Error}")]
    public static partial void ReadFailed(this ILogger logger, string url, string error);
}
