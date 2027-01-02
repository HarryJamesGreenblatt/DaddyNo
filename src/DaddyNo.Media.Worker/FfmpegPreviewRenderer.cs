using System.Diagnostics;
using System.Globalization;

namespace DaddyNo.Media.Worker;

/// <summary>Uses local FFmpeg tools to render web-ready preview assets.</summary>
internal sealed class FfmpegPreviewRenderer
{
    /// <summary>Reads the first video stream's duration in seconds.</summary>
    public async Task<double> GetDurationAsync(string source, CancellationToken cancellationToken)
    {
        var value = await RunAsync("ffprobe",
            ["-v", "error", "-protocol_whitelist", "file", "-f", "mov", "-select_streams", "V:0",
                "-show_entries", "stream=duration", "-of", "default=noprint_wrappers=1:nokey=1", source],
            cancellationToken);
        return double.TryParse(value.Trim(), CultureInfo.InvariantCulture, out var duration)
            && double.IsFinite(duration) && duration > 0
            ? duration
            : throw new InvalidOperationException("The MP4 has no readable video duration.");
    }

    /// <summary>Samples early frames and saves the first frame that is not nearly black.</summary>
    public Task RenderPosterAsync(string source, string output, double duration, CancellationToken cancellationToken,
        bool skipDarkFrames = true) =>
        RunAsync("ffmpeg",
            ["-nostdin", "-v", "error", "-n", "-protocol_whitelist", "file", "-f", "mov",
                "-t", Seconds(Math.Min(10, duration * 0.6)), "-i", source, "-map", "0:V:0",
                "-vf", (skipDarkFrames ? "fps=6," : "") + "scale=640:640:force_original_aspect_ratio=decrease,setsar=1" +
                       (skipDarkFrames ? ",blackframe=amount=0:threshold=32,metadata=mode=select:key=lavfi.blackframe.pblack:value=95:function=less" : ""),
                "-frames:v", "1", "-pix_fmt", "yuvj420p", "-q:v", "3", "-f", "image2", "-update", "1", output],
            cancellationToken);

    /// <summary>Renders an early, silent excerpt, at most five seconds or a third of the film.</summary>
    public Task RenderTeaserAsync(string source, string output, double duration, CancellationToken cancellationToken) =>
        RunAsync("ffmpeg",
            ["-nostdin", "-v", "error", "-n", "-protocol_whitelist", "file", "-f", "mov",
                "-ss", Seconds(Math.Min(3, duration * 0.12)), "-i", source, "-t", Seconds(Math.Min(5, duration / 3)),
                "-map", "0:V:0", "-an", "-map_metadata", "-1", "-map_chapters", "-1",
                "-vf", "scale=640:640:force_original_aspect_ratio=decrease:force_divisible_by=2,setsar=1",
                "-c:v", "libx264", "-preset", "fast", "-pix_fmt", "yuv420p", "-movflags", "+faststart", output],
            cancellationToken);

    /// <summary>Formats a duration for FFmpeg regardless of the operator's locale.</summary>
    private static string Seconds(double value) => value.ToString("0.######", CultureInfo.InvariantCulture);

    /// <summary>Runs a media tool without a shell and cancels the owned process with the job.</summary>
    private static async Task<string> RunAsync(string executable, string[] arguments, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start) ?? throw new InvalidOperationException($"Could not start {executable}.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) when (process.HasExited) { }
            await process.WaitForExitAsync();
            await Task.WhenAll(stdout, stderr);
            throw;
        }

        var output = await stdout;
        var error = await stderr;
        return process.ExitCode == 0
            ? output
            : throw new InvalidOperationException($"{executable} failed ({process.ExitCode}): {error.Trim()}");
    }
}
