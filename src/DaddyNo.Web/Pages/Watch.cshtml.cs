using DaddyNo.Video;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace DaddyNo.Web.Pages;

/// <summary>Resolves the public metadata for a single watch page.</summary>
/// <param name="videos">The public video service.</param>
public sealed class WatchModel(PublishedVideoService videos) : PageModel
{
    #region Properties

    /// <summary>Gets the selected video after a successful lookup.</summary>
    public PublishedVideo? Video { get; private set; }

    #endregion

    #region Methods

    /// <summary>Renders an approved watch page or returns not found.</summary>
    /// <param name="slug">The requested video slug.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The watch page or a not-found result.</returns>
    public async Task<IActionResult> OnGetAsync(string slug, CancellationToken cancellationToken)
    {
        Video = await videos.FindAsync(slug, cancellationToken);
        return Video is null ? NotFound() : Page();
    }

    /// <summary>Renders the same player and metadata for the homepage watch dialog.</summary>
    /// <param name="slug">The requested video slug.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The watch fragment or a not-found result.</returns>
    public async Task<IActionResult> OnGetPreviewAsync(string slug, CancellationToken cancellationToken)
    {
        var video = await videos.FindAsync(slug, cancellationToken);
        return video is null ? NotFound() : Partial("_WatchContent", video);
    }

    #endregion
}
