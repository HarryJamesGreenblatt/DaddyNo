using DaddyNo.Media.Worker;
using DaddyNo.Video;
using DaddyNo.Web.Producer;

namespace DaddyNo.Web.Storage;

/// <summary>Processes durable preview jobs outside upload and playback requests.</summary>
internal sealed class ProducerPreviewJobs(IServiceProvider services, IConfiguration configuration,
    ILogger<ProducerPreviewJobs> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (string.IsNullOrWhiteSpace(configuration["Producer:Host"]) ||
            !configuration.GetValue("Producer:RunBackgroundJobs", true))
            return;

        var projects = services.GetRequiredService<AzureProducerProjects>();
        var renderer = new PreviewGenerationService();
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var project = await projects.ClaimPreviewAsync(stoppingToken);
                if (project is not null)
                {
                    await GenerateAsync(projects, renderer, project, stoppingToken);
                    continue;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception error) { logger.LogError(error, "Could not process the producer preview queue."); }

            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }

    private async Task GenerateAsync(AzureProducerProjects projects, PreviewGenerationService renderer,
        ProducerProject project, CancellationToken stoppingToken)
    {
        var scratch = Directory.CreateTempSubdirectory("daddyno-preview-");
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(2));
            var token = timeout.Token;
            var input = Path.Combine(scratch.FullName, "film.mp4");
            await using (var source = await projects.OpenAsync(project, PublishedAsset.Film, token)
                ?? throw new IOException("The draft film is missing."))
            await using (var target = File.Create(input))
                await source.CopyToAsync(target, token);

            await renderer.GenerateMissingAsync(input, scratch.FullName, token,
                generatePoster: !project.HasPoster, generateTeaser: !project.HasTeaser, allowDarkPoster: true);
            var poster = Path.Combine(scratch.FullName, "poster.jpg");
            var teaser = Path.Combine(scratch.FullName, "teaser.mp4");
            await projects.CompletePreviewAsync(project, File.Exists(poster) ? poster : null,
                File.Exists(teaser) ? teaser : null, failed: false, token);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { throw; }
        catch (Exception error)
        {
            logger.LogWarning(error, "Could not generate previews for {Slug}. Check the input and FFmpeg installation.", project.Slug);
            await projects.CompletePreviewAsync(project, null, null, failed: true, stoppingToken);
        }
        finally
        {
            try { scratch.Delete(recursive: true); }
            catch (IOException error) { logger.LogWarning(error, "Could not remove preview scratch files."); }
        }
    }
}
