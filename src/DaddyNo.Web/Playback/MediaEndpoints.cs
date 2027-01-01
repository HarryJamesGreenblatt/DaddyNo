using DaddyNo.Video;

namespace DaddyNo.Web.Playback;

/// <summary>Delivers approved films and preview assets from the same publication gate.</summary>
internal static class MediaEndpoints
{
    #region Constants

    /// <summary>The route for full-film playback.</summary>
    public const string PlaybackRouteName = "PublishedMedia";

    /// <summary>The route for the published poster image.</summary>
    public const string PosterRouteName = "PublishedPoster";

    /// <summary>The route for the separate short preview.</summary>
    public const string TeaserRouteName = "PublishedTeaser";

    #endregion

    #region Methods

    /// <summary>Maps the public asset endpoints.</summary>
    /// <param name="endpoints">The app's route builder.</param>
    public static void MapPublishedMedia(this IEndpointRouteBuilder endpoints)
    {
        MapAsset(endpoints, "/media/{slug}", PlaybackRouteName, PublishedAsset.Film, "video/mp4");
        MapAsset(endpoints, "/media/{slug}/poster", PosterRouteName, PublishedAsset.Poster, "image/jpeg");
        MapAsset(endpoints, "/media/{slug}/teaser", TeaserRouteName, PublishedAsset.Teaser, "video/mp4");
    }

    /// <summary>Maps one fixed asset kind without letting clients supply a blob path.</summary>
    private static void MapAsset(
        IEndpointRouteBuilder endpoints, string route, string name, PublishedAsset asset, string contentType) =>
        endpoints.MapMethods(route, [HttpMethods.Get, HttpMethods.Head],
            async (string slug, PublishedVideoService videos, HttpResponse response, CancellationToken cancellationToken) =>
            {
                response.Headers.CacheControl = "no-store";
                var stream = await videos.OpenMediaAsync(slug, asset, cancellationToken);
                return stream is null
                    ? Results.NotFound()
                    : Results.File(stream, contentType, enableRangeProcessing: asset != PublishedAsset.Poster);
            }).WithName(name);

    #endregion
}
