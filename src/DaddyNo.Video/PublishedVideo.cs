namespace DaddyNo.Video;

/// <summary>Describes a video shown to public viewers.</summary>
/// <param name="Slug">The stable URL segment for the video.</param>
/// <param name="Title">The display title.</param>
/// <param name="Description">The optional display description.</param>
public sealed record PublishedVideo(string Slug, string Title, string Description)
{
    /// <summary>Gets the immutable media version for producer uploads, if any.</summary>
    public Guid? MediaVersion { get; init; }

    /// <summary>Gets the optional lineup category key.</summary>
    public string? Kind { get; init; }

    /// <summary>Gets the clip's running time in seconds, if supplied.</summary>
    public int? DurationSeconds { get; init; }

    /// <summary>Gets whether the clip uses a vertical frame.</summary>
    public bool IsVertical { get; init; }

    /// <summary>Gets whether the video is preferred for the featured slot.</summary>
    public bool IsFeatured { get; init; }

    /// <summary>Gets the optional illustrated artwork key.</summary>
    public string? Artwork { get; init; }

    /// <summary>Gets optional editorial copy for the featured artwork.</summary>
    public string? FrameNote { get; init; }

    /// <summary>Gets whether the catalog advertises a published poster.</summary>
    public bool HasPoster { get; init; }

    /// <summary>Gets whether the catalog advertises a published teaser.</summary>
    public bool HasTeaser { get; init; }
}
