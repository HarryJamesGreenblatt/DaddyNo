namespace DaddyNo.Video;

/// <summary>Reads catalog candidates for public viewing.</summary>
public interface IPublishedVideoCatalog
{
    /// <summary>Lists candidates for the public lineup.</summary>
    /// <param name="cancellationToken">Cancels the catalog read.</param>
    /// <returns>Candidate entries, in no guaranteed order.</returns>
    Task<IReadOnlyList<VideoCatalogEntry>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Finds a candidate by its stable slug.</summary>
    /// <param name="slug">The canonical video slug.</param>
    /// <param name="cancellationToken">Cancels the catalog read.</param>
    /// <returns>The entry, or null if it does not exist.</returns>
    Task<VideoCatalogEntry?> FindAsync(string slug, CancellationToken cancellationToken);
}
