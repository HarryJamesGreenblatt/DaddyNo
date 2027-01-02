namespace DaddyNo.Video;

/// <summary>Opens web copies from the published-media store, never the draft store.</summary>
public interface IPublishedMediaStore
{
    /// <summary>Opens a named asset for a published media key.</summary>
    /// <param name="mediaKey">The legacy slug or immutable version key from the catalog.</param>
    /// <param name="asset">The asset to open, without substitution.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A seekable stream owned by the caller, or null if the copy is missing.</returns>
    Task<Stream?> OpenReadAsync(string mediaKey, PublishedAsset asset, CancellationToken cancellationToken);
}
