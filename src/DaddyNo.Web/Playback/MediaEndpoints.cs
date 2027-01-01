using DaddyNo.Video;

namespace DaddyNo.Web.Playback;

/// <summary>Delivers approved MP4 responses using ASP.NET Core's range handling.</summary>
internal static class MediaEndpoints
{
    #region Constants

    /// <summary>The route used by the shared video player to build its media URL.</summary>
    public const string PlaybackRouteName = "PublishedMedia";

    #endregion

    #region Methods

    /// <summary>Maps the public playback endpoint.</summary>
    /// <param name="endpoints">The app's route builder.</param>
    public static void MapPublishedMedia(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapMethods("/media/{slug}", [HttpMethods.Get, HttpMethods.Head], StreamVideoAsync)
            .WithName(PlaybackRouteName);

    /// <summary>Returns a seekable media response only after the shared publication check.</summary>
    private static async Task<IResult> StreamVideoAsync(
        string slug, PublishedVideoService videos, HttpResponse response, CancellationToken cancellationToken)
    {
        response.Headers.CacheControl = "no-store";
        var stream = await videos.OpenMediaAsync(slug, cancellationToken);
        return stream is null ? Results.NotFound() : Results.File(stream, "video/mp4", enableRangeProcessing: true);
    }

    #endregion
}
