using DaddyNo.Video;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace DaddyNo.Web.Pages;

/// <summary>Prepares the public lineup for the homepage.</summary>
/// <param name="videos">The public video service.</param>
public sealed class IndexModel(PublishedVideoService videos) : PageModel
{
    #region Properties

    /// <summary>Gets the ordered public lineup.</summary>
    public IReadOnlyList<PublishedVideo> Videos { get; private set; } = [];

    /// <summary>Gets the selected feature, defaulting to the first published video.</summary>
    public PublishedVideo? Featured => Videos.FirstOrDefault(video => video.IsFeatured) ?? Videos.FirstOrDefault();

    #endregion

    #region Methods

    /// <summary>Loads the featured spot and any remaining lineup entries.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Videos = await videos.ListAsync(cancellationToken);

    #endregion
}
