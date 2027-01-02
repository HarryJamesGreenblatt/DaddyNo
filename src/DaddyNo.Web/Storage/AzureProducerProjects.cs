using Azure;
using Azure.Data.Tables;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using DaddyNo.Video;
using DaddyNo.Web.Producer;

namespace DaddyNo.Web.Storage;

/// <summary>Manages producer-owned catalog rows and private versioned media.</summary>
internal sealed class AzureProducerProjects(TableClient table, BlobServiceClient blobs, ILogger<AzureProducerProjects> logger) : IProducerProjects
{
    private const string Drafts = "drafts";
    private const string Published = "published";
    private const string Partition = AzureTableVideoCatalog.Partition;

    /// <inheritdoc />
    public async Task<IReadOnlyList<ProducerProject>> ListAsync(CancellationToken cancellationToken)
    {
        var filter = TableClient.CreateQueryFilter($"PartitionKey eq {Partition} and ManagedByProducer eq {true} and Deleted eq {false}");
        var entries = new List<ProducerProject>();
        await foreach (var row in table.QueryAsync<TableEntity>(filter, cancellationToken: cancellationToken))
            entries.Add(Map(row));

        return entries.OrderBy(project => project.Title, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    /// <inheritdoc />
    public async Task<ProducerProject?> FindAsync(string slug, CancellationToken cancellationToken)
    {
        if (!PublishedVideoService.IsCanonicalSlug(slug))
            return null;

        var row = await FindRowAsync(slug, cancellationToken);
        return row?.GetBoolean("ManagedByProducer") == true && row.GetBoolean("Deleted") == false ? Map(row) : null;
    }

    /// <inheritdoc />
    public async Task<bool> SaveAsync(ProducerProject project, IReadOnlyDictionary<PublishedAsset, Func<Stream>> assets,
        CancellationToken cancellationToken)
    {
        if (await FindRowAsync(project.Slug, cancellationToken) is not null)
            return false;

        foreach (var (asset, open) in assets)
        {
            await using var stream = open();
            await WriteAssetAsync(Drafts, project, asset, stream, cancellationToken);
        }

        try
        {
            await table.AddEntityAsync(CreateRow(project), cancellationToken);
            return true;
        }
        catch (RequestFailedException error) when (error.Status == 409 && error.ErrorCode == "EntityAlreadyExists")
        {
            var existing = await FindRowAsync(project.Slug, cancellationToken);
            if (existing?.GetGuid("MediaVersion") == project.Version)
                return true;

            foreach (var asset in assets.Keys)
                await Asset(Drafts, project, asset).DeleteIfExistsAsync(cancellationToken: cancellationToken);
            return false;
        }
    }

    /// <inheritdoc />
    public Task<Stream?> OpenAsync(ProducerProject project, PublishedAsset asset, CancellationToken cancellationToken) =>
        project.Includes(asset) ? AzureBlobPublishedMediaStore.OpenAsync(Asset(Drafts, project, asset), cancellationToken)
            : Task.FromResult<Stream?>(null);

    /// <inheritdoc />
    public Task<bool> UpdateDetailsAsync(ProducerProject project, CancellationToken cancellationToken) =>
        project.IsPublished ? Task.FromResult(false) :
            ChangeAsync(project, new TableEntity(Partition, project.Slug)
            {
                ["Title"] = project.Title,
                ["Description"] = project.Synopsis,
                ["Kind"] = project.Category,
                ["IsFeatured"] = project.IsFeatured
            }, cancellationToken);

    /// <inheritdoc />
    public async Task<bool> PublishAsync(ProducerProject project, CancellationToken cancellationToken)
    {
        if (project.IsPublished)
            return true;
        if (project.Previews == PreviewStatus.Pending)
            return false;

        foreach (var asset in Enum.GetValues<PublishedAsset>().Where(project.Includes))
        {
            await using var source = await OpenAsync(project, asset, cancellationToken)
                ?? throw new IOException("A required draft upload is no longer available.");
            await WriteAssetAsync(Published, project, asset, source, cancellationToken);
        }

        // Only the revision-checked row makes copied assets visible.
        var committed = await ChangeAsync(project, new TableEntity(Partition, project.Slug)
            { ["IsPublished"] = true }, cancellationToken);
        if (!committed)
        {
            var current = await FindRowAsync(project.Slug, cancellationToken);
            if (current?.GetGuid("MediaVersion") != project.Version || current.GetBoolean("Deleted") == true)
                await DeleteAssetsAsync(Published, project, cancellationToken);
        }
        return committed;
    }

    /// <inheritdoc />
    public Task<bool> UnpublishAsync(ProducerProject project, CancellationToken cancellationToken) =>
        ChangeAsync(project, new TableEntity(Partition, project.Slug)
            { ["IsPublished"] = false }, cancellationToken);

    /// <inheritdoc />
    public Task<bool> RetryPreviewsAsync(ProducerProject project, CancellationToken cancellationToken) =>
        project.IsPublished || project.Previews != PreviewStatus.Failed ? Task.FromResult(false) :
            ChangeAsync(project, new TableEntity(Partition, project.Slug)
            {
                ["PreviewState"] = nameof(PreviewStatus.Pending), ["PreviewClaimUntil"] = DateTimeOffset.UnixEpoch
            }, cancellationToken);

    /// <summary>Cleans previously removed projects and claims a single persistent preview job.</summary>
    internal async Task<ProducerProject?> ClaimPreviewAsync(CancellationToken cancellationToken)
    {
        var deleted = TableClient.CreateQueryFilter($"PartitionKey eq {Partition} and ManagedByProducer eq {true} and Deleted eq {true}");
        await foreach (var row in table.QueryAsync<TableEntity>(deleted, cancellationToken: cancellationToken))
        {
            try { await PurgeAsync(row, cancellationToken); }
            catch (RequestFailedException error) { logger.LogWarning(error, "Producer media cleanup will retry for {Slug}.", row.RowKey); }
        }

        var now = DateTimeOffset.UtcNow;
        var pending = nameof(PreviewStatus.Pending);
        var waiting = TableClient.CreateQueryFilter($"PartitionKey eq {Partition} and ManagedByProducer eq {true} and Deleted eq {false} and IsPublished eq {false} and PreviewState eq {pending} and PreviewClaimUntil lt {now}");
        await foreach (var row in table.QueryAsync<TableEntity>(waiting, cancellationToken: cancellationToken))
        {
            try
            {
                var claim = Guid.NewGuid();
                var lease = await table.UpdateEntityAsync(new TableEntity(Partition, row.RowKey)
                {
                    ["PreviewClaimUntil"] = now.AddMinutes(3),
                    ["PreviewClaim"] = claim
                },
                    row.ETag, TableUpdateMode.Merge, cancellationToken);
                if (lease.Headers.ETag is { } revision)
                    return Map(row) with { Revision = revision.ToString(), PreviewClaim = claim };
            }
            catch (RequestFailedException error) when (error.Status is 404 or 412) { }
        }
        return null;
    }

    /// <summary>Persists generated files and marks the claimed version ready or failed.</summary>
    internal async Task CompletePreviewAsync(ProducerProject project, string? poster, string? teaser, bool failed,
        CancellationToken cancellationToken)
    {
        var row = await FindRowAsync(project.Slug, cancellationToken);
        if (!OwnsPreviewClaim(row, project))
            return;

        foreach (var (asset, path) in new[] { (PublishedAsset.Poster, poster), (PublishedAsset.Teaser, teaser) })
        {
            if (path is null)
                continue;
            await using var source = File.OpenRead(path);
            await WriteAssetAsync(Drafts, project, asset, source, cancellationToken);
        }
        var changes = new TableEntity(Partition, project.Slug)
        {
            ["PreviewState"] = failed ? nameof(PreviewStatus.Failed) : nameof(PreviewStatus.Ready),
            ["HasPoster"] = project.HasPoster || poster is not null,
            ["HasTeaser"] = project.HasTeaser || teaser is not null
        };
        // Metadata edits can change the ETag without replacing the worker's claim.
        while (OwnsPreviewClaim(row, project))
        {
            if (await ChangeAsync(project with { Revision = row!.ETag.ToString() }, changes, cancellationToken))
                return;
            row = await FindRowAsync(project.Slug, cancellationToken);
        }
        if (row?.GetGuid("MediaVersion") != project.Version || row.GetBoolean("Deleted") == true)
            await DeleteAssetsAsync(Drafts, project, cancellationToken);
    }

    private static bool OwnsPreviewClaim(TableEntity? row, ProducerProject project) =>
        row?.GetGuid("MediaVersion") == project.Version && row.GetBoolean("Deleted") == false &&
        row.GetString("PreviewState") == nameof(PreviewStatus.Pending) &&
        project.PreviewClaim is { } claim && row.GetGuid("PreviewClaim") == claim;

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(ProducerProject project, CancellationToken cancellationToken)
    {
        if (!await ChangeAsync(project, new TableEntity(Partition, project.Slug)
            { ["IsPublished"] = false, ["Deleted"] = true }, cancellationToken))
            return false;

        var row = await FindRowAsync(project.Slug, cancellationToken);
        if (row?.GetGuid("MediaVersion") == project.Version && row.GetBoolean("Deleted") == true)
        {
            try { await PurgeAsync(row, cancellationToken); }
            catch (RequestFailedException error) { logger.LogWarning(error, "Producer media cleanup will retry for {Slug}.", project.Slug); }
        }
        return true;
    }

    /// <summary>Finishes removal of a project that is no longer visible to viewers or producers.</summary>
    private async Task PurgeAsync(TableEntity row, CancellationToken cancellationToken)
    {
        var project = Map(row);
        await DeleteAssetsAsync(Drafts, project, cancellationToken);
        await DeleteAssetsAsync(Published, project, cancellationToken);
        try { await table.DeleteEntityAsync(Partition, project.Slug, row.ETag, cancellationToken); }
        catch (RequestFailedException error) when (error.Status is 404 or 412) { }
    }

    private async Task DeleteAssetsAsync(string container, ProducerProject project, CancellationToken cancellationToken)
    {
        foreach (var asset in Enum.GetValues<PublishedAsset>())
            await Asset(container, project, asset).DeleteIfExistsAsync(DeleteSnapshotsOption.IncludeSnapshots,
                cancellationToken: cancellationToken);
    }

    /// <summary>Rejects changes to deleted, replaced or otherwise edited projects.</summary>
    private async Task<bool> ChangeAsync(ProducerProject project, TableEntity changes, CancellationToken cancellationToken)
    {
        try
        {
            await table.UpdateEntityAsync(changes, new ETag(project.Revision), TableUpdateMode.Merge, cancellationToken);
            return true;
        }
        catch (RequestFailedException error) when (error.Status is 404 or 412)
        {
            return false;
        }
    }

    /// <summary>Writes the immutable version without overwriting a completed upload on retry.</summary>
    private async Task WriteAssetAsync(string container, ProducerProject project, PublishedAsset asset,
        Stream stream, CancellationToken cancellationToken)
    {
        try
        {
            await Asset(container, project, asset).UploadAsync(stream, new BlobUploadOptions
            {
                Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All },
                HttpHeaders = new BlobHttpHeaders { ContentType = ProducerProject.ContentType(asset) }
            }, cancellationToken);
        }
        catch (RequestFailedException error) when (error.ErrorCode is "BlobAlreadyExists" or "ConditionNotMet")
        {
        }
    }

    /// <summary>Resolves an asset in the explicitly selected private container.</summary>
    private BlobClient Asset(string container, ProducerProject project, PublishedAsset asset) =>
        blobs.GetBlobContainerClient(container)
            .GetBlobClient(AzureBlobPublishedMediaStore.BlobName(project.MediaKey, asset));

    /// <summary>Reads one row without treating a missing slug as an exception.</summary>
    private async Task<TableEntity?> FindRowAsync(string slug, CancellationToken cancellationToken)
    {
        var response = await table.GetEntityIfExistsAsync<TableEntity>(Partition, slug, cancellationToken: cancellationToken);
        return response.HasValue ? response.Value : null;
    }

    /// <summary>Maps the producer view of a private or published catalog row.</summary>
    private static ProducerProject Map(TableEntity row) =>
        new(row.GetGuid("MediaVersion") ?? throw new InvalidDataException("Draft has no media version."),
            row.RowKey, row.GetString("Title")!, row.GetString("Description")!, row.GetString("Kind")!,
            row.GetBoolean("IsFeatured") == true, row.GetBoolean("HasPoster") == true, row.GetBoolean("HasTeaser") == true)
        {
            IsPublished = row.GetBoolean("IsPublished") == true,
            Revision = row.ETag.ToString(),
            Previews = Enum.TryParse<PreviewStatus>(row.GetString("PreviewState"), out var state) ? state : PreviewStatus.Ready
        };

    /// <summary>Reserves the public slug with a private row before anything can be published.</summary>
    private static TableEntity CreateRow(ProducerProject project) => new(Partition, project.Slug)
    {
        ["ManagedByProducer"] = true,
        ["Deleted"] = false,
        ["IsPublished"] = false,
        ["PreviewState"] = project.Previews.ToString(),
        ["PreviewClaimUntil"] = DateTimeOffset.UnixEpoch,
        ["MediaVersion"] = project.Version,
        ["Title"] = project.Title,
        ["Description"] = project.Synopsis,
        ["Kind"] = project.Category,
        ["IsFeatured"] = project.IsFeatured,
        ["HasPoster"] = project.HasPoster,
        ["HasTeaser"] = project.HasTeaser
    };
}
