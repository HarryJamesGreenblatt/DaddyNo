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
    public async Task<Stream?> OpenReadAsync(string slug, CancellationToken cancellationToken)
    {
        var blob = _published.GetBlobClient($"{slug}.mp4");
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
