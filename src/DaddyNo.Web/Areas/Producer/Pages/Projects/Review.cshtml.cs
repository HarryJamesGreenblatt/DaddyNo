using Azure;
using DaddyNo.Video;
using DaddyNo.Web.Producer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace DaddyNo.Web.Areas.Producer.Pages;

/// <summary>Reviews private uploads and publishes only on an explicit form submission.</summary>
public sealed class ReviewModel(IProducerProjects projects, ILogger<ReviewModel> logger) : PageModel
{
    /// <summary>Gets the selected project.</summary>
    public ProducerProject Project { get; private set; } = null!;

    /// <summary>Shows the confirmation on a direct request when the dialog script is unavailable.</summary>
    public bool ShowDeleteConfirmation { get; private set; }

    /// <summary>The storage revision the producer reviewed before posting an action.</summary>
    [BindProperty]
    public string Revision { get; set; } = "";

    /// <summary>Loads the private review page.</summary>
    public async Task<IActionResult> OnGetAsync(string slug, bool confirmDelete, CancellationToken cancellationToken)
    {
        var project = await projects.FindAsync(slug, cancellationToken);
        var legacy = RouteData.Values.ContainsKey("legacy");
        if (project is null && !legacy && string.Equals(slug, "new", StringComparison.OrdinalIgnoreCase))
            return RedirectToPage("./New");
        if (project is null)
            return NotFound();

        if (legacy)
            return RedirectToPagePermanent("./Review", new { slug, confirmDelete = confirmDelete ? true : (bool?)null });

        Project = project;
        ShowDeleteConfirmation = confirmDelete;
        return Page();
    }

    /// <summary>Streams the private full film.</summary>
    public Task<IActionResult> OnGetFilmAsync(string slug, CancellationToken cancellationToken) =>
        OpenAsync(slug, PublishedAsset.Film, cancellationToken);

    /// <summary>Streams the private poster.</summary>
    public Task<IActionResult> OnGetPosterAsync(string slug, CancellationToken cancellationToken) =>
        OpenAsync(slug, PublishedAsset.Poster, cancellationToken);

    /// <summary>Streams the private teaser.</summary>
    public Task<IActionResult> OnGetTeaserAsync(string slug, CancellationToken cancellationToken) =>
        OpenAsync(slug, PublishedAsset.Teaser, cancellationToken);

    /// <summary>Makes the reviewed project public, without replacing existing published media.</summary>
    public Task<IActionResult> OnPostPublishAsync(string slug, CancellationToken cancellationToken) =>
        ChangeAsync(slug, projects.PublishAsync, delete: false, cancellationToken);

    /// <summary>Removes viewer access but keeps the project available for review and republishing.</summary>
    public Task<IActionResult> OnPostUnpublishAsync(string slug, CancellationToken cancellationToken) =>
        ChangeAsync(slug, projects.UnpublishAsync, delete: false, cancellationToken);

    /// <summary>Deletes a private or published project after explicit confirmation.</summary>
    public Task<IActionResult> OnPostDeleteAsync(string slug, bool confirmDelete, CancellationToken cancellationToken) =>
        ChangeAsync(slug, projects.DeleteAsync, delete: true, cancellationToken, confirmDelete);

    /// <summary>Retries a failed background preview job.</summary>
    public Task<IActionResult> OnPostRetryPreviewsAsync(string slug, CancellationToken cancellationToken) =>
        ChangeAsync(slug, projects.RetryPreviewsAsync, delete: false, cancellationToken);

    /// <summary>Reports preview readiness without interrupting playback on the review page.</summary>
    public async Task<IActionResult> OnGetPreviewStatusAsync(string slug, CancellationToken cancellationToken)
    {
        var project = await projects.FindAsync(slug, cancellationToken);
        return project is null ? NotFound() : new JsonResult(new { pending = project.Previews == PreviewStatus.Pending });
    }

    private async Task<IActionResult> ChangeAsync(string slug, Func<ProducerProject, CancellationToken, Task<bool>> change,
        bool delete, CancellationToken cancellationToken, bool confirmed = true)
    {
        var project = await projects.FindAsync(slug, cancellationToken);
        if (project is null)
            return NotFound();

        Project = project;
        if (!confirmed)
            ModelState.AddModelError("", "Confirm that you want to delete this project and its uploads.");
        else if (!string.Equals(project.Revision, Revision, StringComparison.Ordinal))
            ModelState.AddModelError("", "This project changed. Review its current state before trying again.");
        else
        {
            try
            {
                if (await change(Project, cancellationToken))
                    return delete ? RedirectToPage("./Index") : RedirectToPage("./Review", new { slug });
                ModelState.AddModelError("", "This project changed. Review its current state before trying again.");
            }
            catch (Exception error) when (error is RequestFailedException or IOException)
            {
                logger.LogError(error, "Could not complete project action for {Slug}.", slug);
                ModelState.AddModelError("", "The change could not be confirmed. Refresh to check the current status.");
            }
        }
        return Page();
    }

    /// <summary>Opens the selected draft asset with browser range support.</summary>
    private async Task<IActionResult> OpenAsync(string slug, PublishedAsset asset, CancellationToken cancellationToken)
    {
        var project = await projects.FindAsync(slug, cancellationToken);
        if (project is null || !project.Includes(asset))
            return NotFound();

        var stream = await projects.OpenAsync(project, asset, cancellationToken);
        return stream is null ? NotFound() : new FileStreamResult(stream, ProducerProject.ContentType(asset))
        {
            EnableRangeProcessing = true
        };
    }
}
