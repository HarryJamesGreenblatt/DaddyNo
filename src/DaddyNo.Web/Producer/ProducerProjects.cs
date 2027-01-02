using DaddyNo.Video;

namespace DaddyNo.Web.Producer;

/// <summary>A producer project's details and immutable media version.</summary>
public sealed record ProducerProject(Guid Version, string Slug, string Title, string Synopsis, string Category,
    bool IsFeatured, bool HasPoster, bool HasTeaser)
{
    /// <summary>Whether the public catalog currently points at this draft.</summary>
    public bool IsPublished { get; init; }

    /// <summary>The storage revision shown on the review page.</summary>
    public string Revision { get; init; } = "";

    /// <summary>Gets the background preview status, independently of publication.</summary>
    public PreviewStatus Previews { get; init; }

    internal Guid? PreviewClaim { get; init; }

    /// <summary>The storage key for the draft and its published copy.</summary>
    internal string MediaKey => $"projects/{Version:N}";

    /// <summary>Checks whether the draft includes the requested asset.</summary>
    internal bool Includes(PublishedAsset asset) => asset switch
    {
        PublishedAsset.Film => true,
        PublishedAsset.Poster => HasPoster,
        PublishedAsset.Teaser => HasTeaser,
        _ => false
    };

    /// <summary>Gets the content type for a supported asset.</summary>
    internal static string ContentType(PublishedAsset asset) =>
        asset == PublishedAsset.Poster ? "image/jpeg" : "video/mp4";
}

/// <summary>The state of a project's private preview generation.</summary>
public enum PreviewStatus { Ready, Pending, Failed }

/// <summary>The durable storage operations behind the producer portal.</summary>
public interface IProducerProjects
{
    /// <summary>Lists drafts and indicates which have been published.</summary>
    Task<IReadOnlyList<ProducerProject>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Retrieves a draft and its current publication status.</summary>
    Task<ProducerProject?> FindAsync(string slug, CancellationToken cancellationToken);

    /// <summary>Saves the draft and its private uploads, or returns false if the slug is occupied.</summary>
    Task<bool> SaveAsync(ProducerProject project, IReadOnlyDictionary<PublishedAsset, Func<Stream>> assets,
        CancellationToken cancellationToken);

    /// <summary>Opens a private draft asset.</summary>
    Task<Stream?> OpenAsync(ProducerProject project, PublishedAsset asset, CancellationToken cancellationToken);

    /// <summary>Saves only the details of an unpublished project at the reviewed revision.</summary>
    Task<bool> UpdateDetailsAsync(ProducerProject project, CancellationToken cancellationToken);

    /// <summary>Publishes the draft, or returns false if another catalog entry owns its slug.</summary>
    Task<bool> PublishAsync(ProducerProject project, CancellationToken cancellationToken);

    /// <summary>Returns a published project to the private library.</summary>
    Task<bool> UnpublishAsync(ProducerProject project, CancellationToken cancellationToken);

    /// <summary>Removes a project from the catalog and queues any unfinished storage cleanup.</summary>
    Task<bool> DeleteAsync(ProducerProject project, CancellationToken cancellationToken);

    /// <summary>Returns a failed preview job to the generation queue.</summary>
    Task<bool> RetryPreviewsAsync(ProducerProject project, CancellationToken cancellationToken);
}
