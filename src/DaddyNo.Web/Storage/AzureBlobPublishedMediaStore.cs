using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using DaddyNo.Video;

namespace DaddyNo.Web.Storage;

/// <summary>Opens seekable web copies from the private published container.</summary>
/// <param name="service">The blob service client for the media account.</param>
internal sealed class AzureBlobPublishedMediaStore(BlobServiceClient service) : IPublishedMediaStore
{
    #region Fields

    /// <summary>The only container visible to this adapter.</summary>
    private readonly BlobContainerClient _published = service.GetBlobContainerClient("published");

    #endregion

    #region Methods

    /// <inheritdoc />
    public Task<Stream?> OpenReadAsync(string mediaKey, PublishedAsset asset, CancellationToken cancellationToken) =>
        OpenAsync(_published.GetBlobClient(BlobName(mediaKey, asset)), cancellationToken);

    /// <summary>Maps an internal media key and asset to its blob name.</summary>
    internal static string BlobName(string mediaKey, PublishedAsset asset)
    {
        var suffix = asset switch
        {
            PublishedAsset.Film => ".mp4",
            PublishedAsset.Poster => ".poster.jpg",
            PublishedAsset.Teaser => ".teaser.mp4",
            _ => throw new ArgumentOutOfRangeException(nameof(asset))
        };
        return mediaKey + suffix;
    }

    /// <summary>Opens a private blob with range support, returning null only for a missing blob.</summary>
    internal static async Task<Stream?> OpenAsync(BlobClient blob, CancellationToken cancellationToken)
    {
        try
        {
            return await blob.OpenReadAsync(new BlobOpenReadOptions(allowModifications: false), cancellationToken);
        }
        catch (RequestFailedException error) when (error.Status == 404 && error.ErrorCode == BlobErrorCode.BlobNotFound.ToString())
        {
            return null;
        }
    }

    #endregion
}
