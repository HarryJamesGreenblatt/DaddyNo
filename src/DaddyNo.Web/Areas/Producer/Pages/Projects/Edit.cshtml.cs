using System.ComponentModel.DataAnnotations;
using Azure;
using DaddyNo.Video;
using DaddyNo.Web.Producer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace DaddyNo.Web.Areas.Producer.Pages;

/// <summary>Edits draft metadata without changing the watch slug or uploaded media.</summary>
public sealed class EditModel(IProducerProjects projects, ILogger<EditModel> logger) : PageModel
{
    /// <summary>The draft being edited.</summary>
    public ProducerProject Project { get; private set; } = null!;

    /// <summary>The submitted draft details.</summary>
    [BindProperty]
    public EditInput Input { get; set; } = new();

    /// <summary>Loads the editable draft details.</summary>
    public async Task<IActionResult> OnGetAsync(string slug, CancellationToken cancellationToken)
    {
        var project = await projects.FindAsync(slug, cancellationToken);
        if (project is null || project.IsPublished)
            return NotFound();

        Project = project;
        Input = new EditInput
        {
            Title = project.Title, Synopsis = project.Synopsis, Category = project.Category,
            IsFeatured = project.IsFeatured, Revision = project.Revision
        };
        return Page();
    }

    /// <summary>Saves only valid, current draft details and returns to review.</summary>
    public async Task<IActionResult> OnPostAsync(string slug, CancellationToken cancellationToken)
    {
        var project = await projects.FindAsync(slug, cancellationToken);
        if (project is null || project.IsPublished)
            return NotFound();

        Project = project;
        if (VideoCategories.Find(Input.Category) is null)
            ModelState.AddModelError("Input.Category", "Choose one of the listed categories.");
        if (!ModelState.IsValid)
            return Page();

        try
        {
            if (Input.Revision == project.Revision && await projects.UpdateDetailsAsync(project with
            {
                Title = Input.Title.Trim(), Synopsis = Input.Synopsis.Trim(),
                Category = Input.Category, IsFeatured = Input.IsFeatured
            }, cancellationToken))
                return RedirectToPage("./Review", new { slug });

            ModelState.AddModelError("", "This draft changed while you were editing. Reopen Edit from Review before saving.");
        }
        catch (RequestFailedException error)
        {
            logger.LogError(error, "Could not save details for draft {Slug}.", slug);
            ModelState.AddModelError("", "The details could not be saved. Check the draft and try again.");
        }
        return Page();
    }

    /// <summary>The producer-editable fields and the revision to which they apply.</summary>
    public sealed class EditInput
    {
        /// <summary>The public title.</summary>
        [Required, StringLength(120)]
        public string Title { get; set; } = "";

        /// <summary>The public description.</summary>
        [Required, StringLength(2000)]
        public string Synopsis { get; set; } = "";

        /// <summary>The stable category key.</summary>
        [Required]
        public string Category { get; set; } = "";

        /// <summary>Whether the project is eligible for the featured spot.</summary>
        public bool IsFeatured { get; set; }

        /// <summary>The revision from the original edit form.</summary>
        [Required]
        public string Revision { get; set; } = "";
    }
}
