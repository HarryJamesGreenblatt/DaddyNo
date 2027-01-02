using System.Text.RegularExpressions;

namespace DaddyNo.Video;

/// <summary>Applies the same publication rules to the lineup, watch pages, and playback.</summary>
public sealed partial class PublishedVideoService
{
    #region Fields

    /// <summary>The source of catalog entries.</summary>
    private readonly IPublishedVideoCatalog _catalog;

    /// <summary>The reader for approved web copies.</summary>
    private readonly IPublishedMediaStore _media;

    #endregion

    #region Constructors

    /// <summary>Creates the public video service.</summary>
    /// <param name="catalog">The source of catalog entries.</param>
    /// <param name="media">The reader for approved web copies.</param>
    public PublishedVideoService(IPublishedVideoCatalog catalog, IPublishedMediaStore media)
    {
        _catalog = catalog;
        _media = media;
    }

    #endregion

    #region Methods

    /// <summary>Gets the ordered public lineup.</summary>
    /// <param name="cancellationToken">Cancels the catalog read.</param>
    /// <returns>Public metadata in lineup order.</returns>
    public async Task<IReadOnlyList<PublishedVideo>> ListAsync(CancellationToken cancellationToken)
    {
        var entries = await _catalog.ListAsync(cancellationToken);
        return entries.Where(IsPublishable)
            .OrderBy(entry => entry.SortOrder)
            .ThenBy(entry => entry.Video.Slug, StringComparer.Ordinal)
            .Select(entry => entry.Video)
            .ToArray();
    }

    /// <summary>Finds an entry that is safe to show publicly.</summary>
    /// <param name="slug">The requested video slug.</param>
    /// <param name="cancellationToken">Cancels the catalog read.</param>
    /// <returns>Public metadata, or null if the video is not visible.</returns>
    public async Task<PublishedVideo?> FindAsync(string slug, CancellationToken cancellationToken)
    {
        if (!IsCanonicalSlug(slug))
            return null;

        var entry = await _catalog.FindAsync(slug, cancellationToken);
        return entry is not null && IsPublishable(entry) && entry.Video.Slug == slug
            ? entry.Video
            : null;
    }

    /// <summary>Opens an asset only if its catalog entry and that asset are public.</summary>
    /// <param name="slug">The requested video slug.</param>
    /// <param name="asset">The requested film, poster, or teaser.</param>
    /// <param name="cancellationToken">Cancels the catalog or media read.</param>
    /// <returns>A seekable stream owned by the caller, or null if the video is not available.</returns>
    public async Task<Stream?> OpenMediaAsync(string slug, PublishedAsset asset, CancellationToken cancellationToken)
    {
        var video = await FindAsync(slug, cancellationToken);
        if (video is null)
            return null;

        var available = asset switch
        {
            PublishedAsset.Film => true,
            PublishedAsset.Poster => video.HasPoster,
            PublishedAsset.Teaser => video.HasTeaser,
            _ => false
        };
        var mediaKey = video.MediaVersion is { } version ? $"projects/{version:N}" : video.Slug;
        return available ? await _media.OpenReadAsync(mediaKey, asset, cancellationToken) : null;
    }

    /// <summary>Checks whether an entry belongs in the public catalog.</summary>
    private static bool IsPublishable(VideoCatalogEntry entry) =>
        entry.IsPublished && IsCanonicalSlug(entry.Video.Slug) && !string.IsNullOrWhiteSpace(entry.Video.Title);

    /// <summary>Checks the public URL and media filename convention.</summary>
    public static bool IsCanonicalSlug(string? slug) => slug is { Length: <= 80 } && SlugPattern().IsMatch(slug);

    /// <summary>Matches lowercase ASCII words separated by single hyphens.</summary>
    [GeneratedRegex(@"\A[a-z0-9]+(?:-[a-z0-9]+)*\z")]
    private static partial Regex SlugPattern();

    #endregion
}
