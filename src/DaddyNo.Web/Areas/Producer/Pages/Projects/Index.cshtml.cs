using DaddyNo.Web.Producer;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace DaddyNo.Web.Areas.Producer.Pages;

/// <summary>Shows the projects created through the private portal.</summary>
public sealed class IndexModel(IProducerProjects projects) : PageModel
{
    /// <summary>Gets the producer project list.</summary>
    public IReadOnlyList<ProducerProject> Projects { get; private set; } = [];

    /// <summary>Loads the project list and publication statuses.</summary>
    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Projects = await projects.ListAsync(cancellationToken);
}
