using System.ComponentModel.DataAnnotations;
using Azure;
using DaddyNo.Video;
using DaddyNo.Web.Producer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace DaddyNo.Web.Areas.Producer.Pages;

/// <summary>Validates and saves the fields and files for a new private draft.</summary>
[RequestSizeLimit(86L * 1024 * 1024)]
[RequestFormLimits(MultipartBodyLengthLimit = 64L * 1024 * 1024)]
public sealed class NewModel(IProducerProjects projects, ILogger<NewModel> logger) : PageModel
{
    /// <summary>Gets or sets the submitted metadata and web-ready uploads.</summary>
    [BindProperty]
    public DraftInput Input { get; set; } = new();

    /// <summary>Persists a valid upload without making it visible to viewers.</summary>
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!PublishedVideoService.IsCanonicalSlug(Input.Slug))
            ModelState.AddModelError("Input.Slug", "Enter a slug using lowercase letters, digits, and single hyphens.");
        if (VideoCategories.Find(Input.Category) is null)
            ModelState.AddModelError("Input.Category", "Choose one of the listed categories.");

        var files = new[]
        {
            (PublishedAsset.Film, Input.Film, 64, "Input.Film"),
            (PublishedAsset.Poster, Input.Poster, 4, "Input.Poster"),
            (PublishedAsset.Teaser, Input.Teaser, 16, "Input.Teaser")
        };
        foreach (var (asset, file, limit, field) in files)
            if (file is not null && !await IsSupportedAsync(file, asset, limit, cancellationToken))
                ModelState.AddModelError(field, $"Upload a valid {(asset == PublishedAsset.Poster ? "JPEG" : "MP4")} no larger than {limit} MiB.");

        if (!ModelState.IsValid)
            return Page();

        var project = new ProducerProject(Guid.NewGuid(), Input.Slug, Input.Title.Trim(), Input.Synopsis.Trim(),
            Input.Category, Input.IsFeatured, Input.Poster is not null, Input.Teaser is not null)
        {
            Previews = Input.Poster is not null && Input.Teaser is not null ? PreviewStatus.Ready : PreviewStatus.Pending
        };
        var uploads = new Dictionary<PublishedAsset, Func<Stream>>();
        foreach (var (asset, file, _, _) in files)
            if (file is not null)
                uploads.Add(asset, file.OpenReadStream);

        try
        {
            if (await projects.SaveAsync(project, uploads, cancellationToken))
                return RedirectToPage("./Review", new { slug = project.Slug });

            ModelState.AddModelError("Input.Slug", "That watch URL is already in use. Choose a different slug.");
        }
        catch (Exception error) when (error is RequestFailedException or IOException)
        {
            logger.LogError(error, "Could not save producer draft {Slug}.", project.Slug);
            ModelState.AddModelError("", "The draft could not be saved. Check Projects before trying the upload again.");
        }
        return Page();
    }

    /// <summary>Checks the size and expected file signature; playback compatibility is reviewed before publishing.</summary>
    private static async Task<bool> IsSupportedAsync(IFormFile file, PublishedAsset asset, int maximumMiB, CancellationToken token)
    {
        var jpeg = asset == PublishedAsset.Poster;
        var header = new byte[jpeg ? 3 : 12];
        if (file.Length < header.Length || file.Length > maximumMiB * 1024L * 1024)
            return false;

        await using var stream = file.OpenReadStream();
        if (await stream.ReadAtLeastAsync(header, header.Length, false, token) != header.Length)
            return false;

        return jpeg ? header.AsSpan().SequenceEqual(new byte[] { 0xff, 0xd8, 0xff }) : header.AsSpan(4, 4).SequenceEqual("ftyp"u8);
    }

    /// <summary>The producer's metadata and uploaded assets.</summary>
    public sealed class DraftInput
    {
        /// <summary>Gets or sets the public title.</summary>
        [Required, StringLength(120)]
        public string Title { get; set; } = "";

        /// <summary>Gets or sets the stable watch URL slug.</summary>
        [Required, StringLength(80)]
        public string Slug { get; set; } = "";

        /// <summary>Gets or sets the public description.</summary>
        [Required, StringLength(2000)]
        public string Synopsis { get; set; } = "";

        /// <summary>Gets or sets the selected category key.</summary>
        [Required]
        public string Category { get; set; } = "";

        /// <summary>Gets or sets whether the project is eligible for the featured spot.</summary>
        public bool IsFeatured { get; set; }

        /// <summary>Gets or sets the full web-ready MP4.</summary>
        [Required]
        public IFormFile? Film { get; set; }

        /// <summary>Gets or sets an optional supplied poster.</summary>
        public IFormFile? Poster { get; set; }

        /// <summary>Gets or sets an optional supplied teaser.</summary>
        public IFormFile? Teaser { get; set; }
    }
}
