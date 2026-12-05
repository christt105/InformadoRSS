namespace InformadoRSS.YouTube;

/// <summary>What a pasted YouTube input points at.</summary>
public enum YouTubeTargetKind
{
    /// <summary>A channel id (<c>UC...</c>), known without any request.</summary>
    ChannelId,

    /// <summary>A channel page: <c>@handle</c>, <c>/c/name</c> or <c>/user/name</c>.</summary>
    ChannelPage,

    /// <summary>A video, Short or live URL, whose owner is the channel.</summary>
    Video,
}
