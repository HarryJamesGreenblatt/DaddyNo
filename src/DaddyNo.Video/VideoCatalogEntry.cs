namespace DaddyNo.Video;

/// <summary>Holds viewer metadata and its publication state.</summary>
/// <param name="Video">The display metadata.</param>
/// <param name="IsPublished">Whether the entry is approved for the public catalog.</param>
/// <param name="SortOrder">The lineup position, lowest first.</param>
public sealed record VideoCatalogEntry(PublishedVideo Video, bool IsPublished, int SortOrder);
