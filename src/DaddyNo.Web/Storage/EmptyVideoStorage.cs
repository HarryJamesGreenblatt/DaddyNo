using DaddyNo.Video;

namespace DaddyNo.Web.Storage;

/// <summary>Keeps the site viewable without an Azure connection or local credentials.</summary>
internal sealed class EmptyVideoStorage : IPublishedVideoCatalog, IPublishedMediaStore
{
    /// <inheritdoc />
    public Task<IReadOnlyList<VideoCatalogEntry>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<VideoCatalogEntry>>([]);

    /// <inheritdoc />
    public Task<VideoCatalogEntry?> FindAsync(string slug, CancellationToken cancellationToken) =>
        Task.FromResult<VideoCatalogEntry?>(null);

    /// <inheritdoc />
    public Task<Stream?> OpenReadAsync(string slug, PublishedAsset asset, CancellationToken cancellationToken) =>
        Task.FromResult<Stream?>(null);
}
