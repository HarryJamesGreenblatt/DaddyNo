using DaddyNo.Video;

namespace DaddyNo.Web.Pages;

/// <summary>Formats optional video metadata for the portfolio views.</summary>
internal static class VideoPresentation
{
    /// <summary>Returns a known filter key or the all-only fallback category.</summary>
    public static string Kind(string? kind) => kind is "short" or "sketch" or "commercial" or "experiment" ? kind : "other";

    /// <summary>Returns the category label used in cards and watch details.</summary>
    public static string Label(string? kind) => kind switch
    {
        "short" => "Short film",
        "sketch" => "Comedy sketch",
        "commercial" => "Fake commercial",
        "experiment" => "Motion experiment",
        _ => "Daddy No! production"
    };

    /// <summary>Formats a running time without displaying unknown or invalid durations.</summary>
    public static string? Duration(int? seconds) => seconds is > 0
        ? FormattableString.Invariant($"{seconds.Value / 60}:{seconds.Value % 60:00}")
        : null;

    /// <summary>Combines the available metadata into a compact broadcast label.</summary>
    public static string Summary(PublishedVideo video)
    {
        var label = Label(video.Kind);
        if (Duration(video.DurationSeconds) is { } duration)
            label += $" \u00b7 {duration}";

        return video.IsVertical ? $"{label} \u00b7 9:16" : label;
    }
}
