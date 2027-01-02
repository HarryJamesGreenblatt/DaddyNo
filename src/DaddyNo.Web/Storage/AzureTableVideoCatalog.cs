using Azure.Data.Tables;
using DaddyNo.Video;

namespace DaddyNo.Web.Storage;

/// <summary>Reads viewer catalog candidates from an Azure Storage table.</summary>
/// <param name="table">The client for the VideoCatalog table.</param>
internal sealed class AzureTableVideoCatalog(TableClient table) : IPublishedVideoCatalog
{
    #region Constants

    /// <summary>The shared partition for video entries; row keys are the video slugs.</summary>
    internal const string Partition = "videos";

    #endregion

    #region Methods

    /// <inheritdoc />
    public async Task<IReadOnlyList<VideoCatalogEntry>> ListAsync(CancellationToken cancellationToken)
    {
        var filter = TableClient.CreateQueryFilter($"PartitionKey eq {Partition} and IsPublished eq {true}");
        var entries = new List<VideoCatalogEntry>();
        await foreach (var row in table.QueryAsync<TableEntity>(filter, cancellationToken: cancellationToken))
            entries.Add(Map(row));

        return entries;
    }

    /// <inheritdoc />
    public async Task<VideoCatalogEntry?> FindAsync(string slug, CancellationToken cancellationToken)
    {
        var row = await table.GetEntityIfExistsAsync<TableEntity>(Partition, slug, cancellationToken: cancellationToken);
        return row.HasValue && row.Value is { } entity ? Map(entity) : null;
    }

    /// <summary>Maps an Azure row into the application catalog model.</summary>
    private static VideoCatalogEntry Map(TableEntity row) => new(
        new PublishedVideo(row.RowKey, row.GetString("Title") ?? "", row.GetString("Description") ?? "")
        {
            Kind = row.GetString("Kind"),
            DurationSeconds = row.GetInt32("DurationSeconds"),
            IsVertical = row.GetBoolean("IsVertical") == true,
            IsFeatured = row.GetBoolean("IsFeatured") == true,
            Artwork = row.GetString("Artwork"),
            FrameNote = row.GetString("FrameNote"),
            HasPoster = row.GetBoolean("HasPoster") == true,
            HasTeaser = row.GetBoolean("HasTeaser") == true,
            MediaVersion = row.GetGuid("MediaVersion")
        },
        row.GetBoolean("IsPublished") == true,
        row.GetInt32("SortOrder") ?? int.MaxValue);

    #endregion
}
