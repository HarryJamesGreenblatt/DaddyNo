namespace DaddyNo.Video;

/// <summary>Opens web copies from the published-media store, never the draft store.</summary>
public interface IPublishedMediaStore
{
    /// <summary>Opens the MP4 for a canonical slug.</summary>
    /// <param name="slug">The canonical video slug.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A seekable stream owned by the caller, or null if the copy is missing.</returns>
    Task<Stream?> OpenReadAsync(string slug, CancellationToken cancellationToken);
}
