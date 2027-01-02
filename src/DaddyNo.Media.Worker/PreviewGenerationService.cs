using System.Security.Cryptography;

namespace DaddyNo.Media.Worker;

/// <summary>Prepares missing preview drafts without modifying the source or existing assets.</summary>
public sealed class PreviewGenerationService
{
    private readonly FfmpegPreviewRenderer renderer = new();

    /// <summary>Generates missing assets from a local MP4 in a private, per-export directory.</summary>
    /// <param name="sourcePath">The local web-ready copy, not a production master.</param>
    /// <param name="outputDirectory">The location for draft poster and teaser files.</param>
    /// <param name="cancellationToken">Cancels hashing and any running media process.</param>
    public async Task GenerateMissingAsync(string sourcePath, string outputDirectory, CancellationToken cancellationToken,
        bool generatePoster = true, bool generateTeaser = true, bool allowDarkPoster = false)
    {
        var source = Path.GetFullPath(sourcePath);
        if (!File.Exists(source) || !Path.GetExtension(source).Equals(".mp4", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The source must be an existing local .mp4 file.", nameof(sourcePath));

        var output = Path.GetFullPath(outputDirectory);
        var poster = Path.Combine(output, "poster.jpg");
        var teaser = Path.Combine(output, "teaser.mp4");
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (source.Equals(teaser, comparison))
            throw new ArgumentException("The source cannot also be the teaser output.", nameof(outputDirectory));

        var needsPoster = generatePoster && !File.Exists(poster);
        var needsTeaser = generateTeaser && !File.Exists(teaser);
        if (!needsPoster && !needsTeaser)
            return;

        Directory.CreateDirectory(output);
        var job = Guid.NewGuid().ToString("N");
        var draftPoster = Path.Combine(output, $".{job}.jpg");
        var draftTeaser = Path.Combine(output, $".{job}.mp4");
        try
        {
            var sourceHash = await HashAsync(source, cancellationToken);
            var duration = await renderer.GetDurationAsync(source, cancellationToken);
            if (needsPoster)
            {
                await renderer.RenderPosterAsync(source, draftPoster, duration, cancellationToken);
                if (allowDarkPoster && !File.Exists(draftPoster))
                    await renderer.RenderPosterAsync(source, draftPoster, duration, cancellationToken, skipDarkFrames: false);
            }
            if (needsTeaser && duration >= 6)
                await renderer.RenderTeaserAsync(source, draftTeaser, duration, cancellationToken);

            var currentHash = await HashAsync(source, cancellationToken);
            if (!sourceHash.SequenceEqual(currentHash))
                throw new IOException("The source changed during preview generation. No generated results were saved.");

            PromoteIfMissing(draftPoster, poster);
            PromoteIfMissing(draftTeaser, teaser);
        }
        finally
        {
            File.Delete(draftPoster);
            File.Delete(draftTeaser);
        }
    }

    /// <summary>Hashes the source bytes to reject stale generated assets.</summary>
    private static async Task<byte[]> HashAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        return await SHA256.HashDataAsync(stream, cancellationToken);
    }

    /// <summary>Promotes a successful render without replacing an asset supplied during the job.</summary>
    private static void PromoteIfMissing(string draft, string destination)
    {
        if (!File.Exists(draft) || new FileInfo(draft).Length == 0)
            return;

        try
        {
            File.Move(draft, destination, overwrite: false);
        }
        catch (IOException) when (File.Exists(destination))
        {
        }
    }
}
