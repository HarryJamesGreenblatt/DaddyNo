using Azure.Core;
using Azure.Data.Tables;
using Azure.Identity;
using Azure.Storage.Blobs;
using DaddyNo.Video;
using DaddyNo.Web.Producer;

namespace DaddyNo.Web.Storage;

/// <summary>Composes the viewer service with credential-free or Azure storage adapters.</summary>
internal static class VideoStorageRegistration
{
    /// <summary>Registers the service and its storage clients once per application instance.</summary>
    /// <param name="builder">The builder providing services and storage configuration.</param>
    public static void AddVideoStorage(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddSingleton<PublishedVideoService>();
        services.AddSingleton<EmptyVideoStorage>();
        services.AddSingleton<AzureTableVideoCatalog>();
        services.AddSingleton<AzureBlobPublishedMediaStore>();
        services.AddSingleton<IPublishedVideoCatalog>(provider => AccountName(provider) is null
            ? provider.GetRequiredService<EmptyVideoStorage>() : provider.GetRequiredService<AzureTableVideoCatalog>());
        services.AddSingleton<IPublishedMediaStore>(provider => AccountName(provider) is null
            ? provider.GetRequiredService<EmptyVideoStorage>() : provider.GetRequiredService<AzureBlobPublishedMediaStore>());
        services.AddSingleton<TokenCredential>(provider => provider.GetRequiredService<IWebHostEnvironment>().IsDevelopment()
            ? new AzureCliCredential()
            : new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned));
        services.AddSingleton(provider => new TableClient(
            new Uri($"https://{RequiredAccount(provider)}.table.core.windows.net"), "VideoCatalog", provider.GetRequiredService<TokenCredential>()));
        services.AddSingleton(provider => new BlobServiceClient(
            new Uri($"https://{RequiredAccount(provider)}.blob.core.windows.net"), provider.GetRequiredService<TokenCredential>()));
        services.AddSingleton<AzureProducerProjects>();
        services.AddSingleton<IProducerProjects>(provider => provider.GetRequiredService<AzureProducerProjects>());
        services.AddHostedService<ProducerPreviewJobs>();
    }

    /// <summary>Gets the configured Azure storage account or selects the empty viewer.</summary>
    private static string? AccountName(IServiceProvider provider)
    {
        var account = provider.GetRequiredService<IConfiguration>()["VideoStorage:AccountName"];
        if (string.IsNullOrEmpty(account))
            return null;
        if (account.Length is < 3 or > 24 || !account.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9'))
            throw new InvalidOperationException("VideoStorage:AccountName must be an Azure storage account name.");
        return account;
    }

    /// <summary>Requires real storage when creating an Azure client.</summary>
    private static string RequiredAccount(IServiceProvider provider) =>
        AccountName(provider) ?? throw new InvalidOperationException("Video storage is not configured.");
}
