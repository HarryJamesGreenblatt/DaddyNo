using Azure.Core;
using Azure.Data.Tables;
using Azure.Identity;
using Azure.Storage.Blobs;
using DaddyNo.Video;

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
        var account = builder.Configuration["VideoStorage:AccountName"];
        if (string.IsNullOrEmpty(account))
        {
            services.AddSingleton<IPublishedVideoCatalog, EmptyVideoStorage>();
            services.AddSingleton<IPublishedMediaStore, EmptyVideoStorage>();
            return;
        }

        if (account.Length is < 3 or > 24 || !account.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9'))
            throw new InvalidOperationException("VideoStorage:AccountName must be an Azure storage account name.");

        TokenCredential credential = builder.Environment.IsDevelopment()
            ? new AzureCliCredential()
            : new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned);
        services.AddSingleton(new TableClient(new Uri($"https://{account}.table.core.windows.net"), "VideoCatalog", credential));
        services.AddSingleton(new BlobServiceClient(new Uri($"https://{account}.blob.core.windows.net"), credential));
        services.AddSingleton<IPublishedVideoCatalog, AzureTableVideoCatalog>();
        services.AddSingleton<IPublishedMediaStore, AzureBlobPublishedMediaStore>();
    }
}
