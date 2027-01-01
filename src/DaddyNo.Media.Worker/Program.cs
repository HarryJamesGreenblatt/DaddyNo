using System.ComponentModel;
using DaddyNo.Media.Worker;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: DaddyNo.Media.Worker <approved-web-copy.mp4> <private-preview-directory>");
    return 2;
}

using var cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(2));
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

try
{
    var worker = new PreviewGenerationService(new FfmpegPreviewRenderer());
    await worker.GenerateMissingAsync(args[0], args[1], cancellation.Token);
    Console.WriteLine("Preview generation finished. Review any poster.jpg and teaser.mp4 in the output directory before publishing.");
    return 0;
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Preview generation was cancelled or exceeded the two-minute limit.");
    return 1;
}
catch (Win32Exception error)
{
    Console.Error.WriteLine($"Could not start FFmpeg or FFprobe. Verify both tools are on PATH. {error.Message}");
    return 1;
}
catch (Exception error) when (error is IOException or ArgumentException or UnauthorizedAccessException or InvalidOperationException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
