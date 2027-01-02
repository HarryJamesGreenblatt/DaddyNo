namespace DaddyNo.Video;

/// <summary>The category keys and labels shared by producers and viewers.</summary>
public static class VideoCategories
{
    /// <summary>Gets the categories in channel display order.</summary>
    public static IReadOnlyList<VideoCategory> All { get; } = Array.AsReadOnly<VideoCategory>(
    [
        new("short", "Film"),
        new("show", "Show"),
        new("sketch", "Sketch"),
        new("commercial", "Commercial"),
        new("experiment", "Experiment"),
        new("instructional", "Instructional")
    ]);

    /// <summary>Finds a supported category by its stable key.</summary>
    public static VideoCategory? Find(string? key) => All.FirstOrDefault(category => category.Key == key);
}

/// <summary>A stable catalog key and its display label.</summary>
public sealed record VideoCategory(string Key, string Label);
