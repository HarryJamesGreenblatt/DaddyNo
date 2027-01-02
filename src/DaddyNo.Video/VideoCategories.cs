namespace DaddyNo.Video;

/// <summary>The category keys and labels shared by producers and viewers.</summary>
public static class VideoCategories
{
    /// <summary>Gets the categories in channel display order.</summary>
    public static IReadOnlyList<VideoCategory> All { get; } = Array.AsReadOnly<VideoCategory>(
    [
        new("short", "Short Film", "Short Films"),
        new("sketch", "Comedy Sketch", "Sketches"),
        new("commercial", "Fake Commercial", "Commercials"),
        new("experiment", "Motion Experiment", "Experiments")
    ]);

    /// <summary>Finds a supported category by its stable key.</summary>
    public static VideoCategory? Find(string? key) => All.FirstOrDefault(category => category.Key == key);
}

/// <summary>A catalog key with labels for an individual film and its lineup filter.</summary>
public sealed record VideoCategory(string Key, string Label, string FilterLabel);
