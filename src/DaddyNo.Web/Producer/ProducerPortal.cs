using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace DaddyNo.Web.Producer;

/// <summary>Hosts an Entra-protected Razor Area alongside the anonymous viewer.</summary>
internal static class ProducerPortal
{
    internal const string Policy = "InvitedProducer";
    private const string Cookie = "ProducerSession";
    private const string Callback = "/signin-producer";

    /// <summary>Configures the private portal when an explicit hostname and identity are supplied.</summary>
    internal static void AddProducerPortal(this WebApplicationBuilder builder)
    {
        builder.Services.AddAuthentication(options =>
        {
            options.DefaultScheme = Cookie;
            options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
        }).AddCookie(Cookie, options =>
        {
            options.Cookie.Name = "__Host-DaddyNo.Producer";
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.Path = "/";
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        }).AddOpenIdConnect();

        builder.Services.AddAuthorizationBuilder().AddPolicy(Policy, policy =>
            policy.RequireAuthenticatedUser().RequireRole("Producer"));

        builder.Services.AddOptions<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme)
            .Configure<IConfiguration>((options, configuration) =>
            {
                var config = configuration.GetSection("Producer");
                var tenant = Guid.TryParse(config["TenantId"], out var id) ? id : Guid.Empty;
                options.Authority = $"https://login.microsoftonline.com/{tenant:D}/v2.0";
                options.ClientId = Guid.TryParse(config["ClientId"], out var client) ? client.ToString("D") : "disabled";
                options.ClientSecret = config["ClientSecret"];
                options.CallbackPath = Callback;
                options.ResponseType = "code";
                options.MapInboundClaims = false;
                options.TokenValidationParameters.RoleClaimType = "roles";
                options.TokenValidationParameters.NameClaimType = "name";
            });
    }

    /// <summary>Keeps producer endpoints off public hosts and viewer endpoints off the producer host.</summary>
    internal static void UseProducerHost(this WebApplication app)
    {
        var config = app.Configuration.GetSection("Producer");
        var host = config["Host"];
        if (!string.IsNullOrWhiteSpace(host) && (Uri.CheckHostName(host) != UriHostNameType.Dns ||
            string.IsNullOrWhiteSpace(app.Configuration["VideoStorage:AccountName"]) ||
            !Guid.TryParse(config["TenantId"], out _) ||
            !Guid.TryParse(config["ClientId"], out _) ||
            string.IsNullOrWhiteSpace(config["ClientSecret"])))
            throw new InvalidOperationException("Producer:Host requires a DNS name, video storage, and Entra tenant, client, and secret settings.");

        app.Use(async (context, next) =>
        {
            var request = context.Request;
            var producerHost = !string.IsNullOrWhiteSpace(host) &&
                string.Equals(request.Host.Host, host, StringComparison.OrdinalIgnoreCase);
            var producerPage = IsProducerPage(context);
            var callback = request.Path == Callback;

            if (producerHost)
            {
                context.Response.Headers.CacheControl = "no-store";
                if (request.Path == "/" && HttpMethods.IsGet(request.Method))
                {
                    context.Response.Redirect("/projects");
                    return;
                }
            }

            var producerAsset = request.Path.StartsWithSegments("/producer-assets") ||
                request.Path.StartsWithSegments("/brand-assets") || IsBrandBadge(request.Path);
            if ((producerPage || callback) && !producerHost ||
                producerHost && !(producerPage || callback || producerAsset || request.Path == "/healthz"))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            await next(context);
        });
    }

    private static bool IsProducerPage(HttpContext context) =>
        context.GetEndpoint()?.Metadata.GetMetadata<PageActionDescriptor>()?.AreaName == "Producer";

    private static bool IsBrandBadge(PathString path) =>
        path.StartsWithSegments("/images", out var relative) && relative.Value is { } filename &&
        filename.StartsWith("/daddyno-badge.", StringComparison.Ordinal) &&
        filename.EndsWith(".png", StringComparison.Ordinal) && !filename.AsSpan(1).Contains('/');
}
