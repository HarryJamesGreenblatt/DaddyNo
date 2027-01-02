using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Azure.Data.Tables;
using Azure.Storage.Blobs;
using DaddyNo.Video;
using DaddyNo.Web.Pages;
using DaddyNo.Web.Producer;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Xunit;

namespace DaddyNo.Web.Tests;

public sealed class ProducerTests
{
    private const string New = "/projects/new/upload";
    private const string Review = "/projects/fresh-spot";
    private static readonly byte[] Film = [0, 0, 0, 20, 102, 116, 121, 112, 105, 115, 111, 109, 1, 2];
    private static readonly byte[] Teaser = [0, 0, 0, 20, 102, 116, 121, 112, 105, 115, 111, 109, 3, 4];
    private static readonly byte[] Poster = [255, 216, 255, 217];

    [Fact]
    public async Task ProducerHierarchy_RequiresBothTheProducerHostAndRole()
    {
        using var site = new PortalSite();
        using var publicSite = Client(site, "daddyno.fun", "Producer");
        using var anonymous = Client(site, "producer.daddyno.fun");
        using var reader = Client(site, "producer.daddyno.fun", "Reader");
        using var producer = Client(site, "producer.daddyno.fun", "Producer");

        var homepage = await publicSite.GetStringAsync("/");
        Assert.Contains("href=\"https://producer.daddyno.fun/projects\">Produce</a>", homepage);
        Assert.Equal(HttpStatusCode.NotFound, (await publicSite.GetAsync("/projects")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await publicSite.GetAsync(Review + "?handler=Film")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await publicSite.GetAsync("/signin-producer")).StatusCode);
        Assert.Equal("/projects", (await producer.GetAsync("/")).Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.NotFound, (await producer.GetAsync("/watch/fresh-spot")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(New)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.GetAsync("/projects")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.PostAsync(Review + "?handler=Publish", null)).StatusCode);
        Assert.Contains("Daddy No! Producer", await producer.GetStringAsync("/projects"));
        Assert.Contains("value=\"commercial\">Commercial</option>", await producer.GetStringAsync(New));
    }

    [Fact]
    public async Task ProjectUrls_PreserveBookmarksAndAllowAProjectNamedNew()
    {
        using var site = new PortalSite();
        using var producer = Client(site, "producer.daddyno.fun", "Producer");
        using var viewer = Client(site, "daddyno.fun");
        using var guest = Client(site, "producer.daddyno.fun", "Reader");
        const string project = "/projects/new";
        const string oldReview = project + "/review";

        using var oldUploadLink = await producer.GetAsync(project);
        Assert.Equal(HttpStatusCode.Redirect, oldUploadLink.StatusCode);
        Assert.Equal(New, oldUploadLink.Headers.Location?.OriginalString);
        using var upload = Upload(await TokenAsync(producer, New), "commercial", Film, Poster, Teaser, slug: "new");
        using var saved = await producer.PostAsync(New, upload);
        Assert.Equal(project, saved.Headers.Location?.OriginalString);

        using var bookmark = await producer.GetAsync(oldReview + "?confirmDelete=true");
        Assert.Equal(HttpStatusCode.MovedPermanently, bookmark.StatusCode);
        Assert.Equal(project + "?confirmDelete=True", bookmark.Headers.Location?.OriginalString);
        Assert.Equal(Film, await producer.GetByteArrayAsync(oldReview + "?handler=Film"));
        Assert.Contains($"href=\"{project}\"", await producer.GetStringAsync("/projects"));
        var review = await producer.GetStringAsync(project);
        Assert.Contains($"src=\"{project}?handler=Film\"", review);
        Assert.Contains($"action=\"{project}?handler=Publish\"", review);
        Assert.Contains($"href=\"{project}/edit\"", review);
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync(oldReview)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await guest.GetAsync(oldReview)).StatusCode);
    }

    [Fact]
    public async Task ProducerLayout_ServesTheAssetUrlsRazorActuallyRenders()
    {
        using var site = new PortalSite();
        using var client = Client(site, "producer.daddyno.fun", "Producer");
        var page = await client.GetStringAsync("/projects");
        foreach (var (extension, contentType) in new[] { ("css", "text/css"), ("js", "javascript") })
        {
            var link = Regex.Match(page, $"(?:href|src)=\"(/producer-assets/producer\\.[^\"/]+\\.{extension})\"");
            Assert.True(link.Success, $"Missing fingerprinted producer {extension} URL.");
            using var asset = await client.GetAsync(link.Groups[1].Value);
            Assert.Equal(HttpStatusCode.OK, asset.StatusCode);
            Assert.Contains(contentType, asset.Content.Headers.ContentType?.MediaType);
        }
    }

    [Fact]
    public async Task ProducerHeader_ReusesThePublicWordmarkAndBadge()
    {
        using var site = new PortalSite();
        using var producer = Client(site, "producer.daddyno.fun", "Producer");
        using var viewer = Client(site, "daddyno.fun");
        var projects = await producer.GetStringAsync("/projects");
        var homepage = await viewer.GetStringAsync("/");
        const string wordmark = "<span class=\"wordmark\">daddyno<span>.fun</span></span>";
        Assert.Contains(wordmark, projects);
        Assert.Contains(wordmark, homepage);
        Assert.Contains("Producer studio", projects);
        Assert.Contains("Private workspace", projects);

        const string badge = "<img src=\"([^\"]*daddyno-badge[^\"/]*)\"";
        var image = Regex.Match(projects, badge).Groups[1].Value;
        Assert.NotEmpty(image);
        Assert.Equal(Regex.Match(homepage, badge).Groups[1].Value, image);
        var icon = Regex.Match(projects, "<link rel=\"icon\"[^>]+href=\"([^\"]+)\"").Groups[1].Value;
        Assert.Equal(image, icon);
        using var response = await producer.GetAsync(WebUtility.HtmlDecode(image));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(await viewer.GetByteArrayAsync(WebUtility.HtmlDecode(image)), await response.Content.ReadAsByteArrayAsync());

        foreach (var extension in new[] { "css", "js" })
        {
            var link = Regex.Match(projects, $"(?:href|src)=\"(/brand-assets/brand\\.[^\"/]+\\.{extension})\"");
            Assert.True(link.Success);
            Assert.Contains(link.Groups[1].Value, homepage);
            Assert.NotEmpty(await producer.GetByteArrayAsync(link.Groups[1].Value));
        }
    }

    [Fact]
    public async Task ProducerSignIn_UsesTheProducerHostForTheEntraCallback()
    {
        using var site = new PortalSite(useTestAuth: false);
        using var producer = Client(site, "producer.daddyno.fun");
        using var response = await producer.GetAsync("/projects");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var redirect = response.Headers.Location!;
        Assert.Equal("login.microsoftonline.com", redirect.Host);
        var query = QueryHelpers.ParseQuery(redirect.Query);
        Assert.Equal("https://producer.daddyno.fun/signin-producer", query["redirect_uri"].ToString());
        Assert.Equal("code", query["response_type"].ToString());
        Assert.Contains("code_challenge", query.Keys);
    }

    [Fact]
    public async Task Publish_MakesOneReviewedUploadVisibleAcrossThePublicSite()
    {
        using var site = new PortalSite();
        using var producer = Client(site, "producer.daddyno.fun", "Producer");
        using var publicSite = Client(site, "daddyno.fun");
        var token = await TokenAsync(producer, New);
        using var upload = Upload(token, "commercial", Film);
        using var saved = await producer.PostAsync(New, upload);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal(Review, saved.Headers.Location?.OriginalString);

        var review = await producer.GetStringAsync(Review);
        Assert.Contains("Private draft", review);
        Assert.Contains("New synopsis from the producer.", review);
        Assert.Contains("handler=Teaser", review);
        Assert.Contains("<h2 id=\"media-title\">Content</h2>", review);
        Assert.Contains("class=\"back-link\" href=\"/projects\"", review);
        Assert.Contains("data-preview=\"full-preview\" aria-controls=\"full-preview\" aria-pressed=\"true\">Full</button>", review);
        Assert.Contains("data-preview=\"quick-preview\" aria-controls=\"quick-preview\" aria-pressed=\"false\">Preview</button>", review);
        Assert.Contains("<h3 id=\"full-film-title\">Full</h3>", review);
        Assert.Contains("<h3 id=\"quick-look-title\">Preview</h3>", review);
        var projects = await producer.GetStringAsync("/projects");
        Assert.Contains("data-project-status=\"draft\"", projects);
        Assert.Contains("handler=Poster", projects);
        Assert.Equal(Teaser, await producer.GetByteArrayAsync(Review + "?handler=Teaser"));
        Assert.DoesNotContain("Fresh Spot", await publicSite.GetStringAsync("/"));
        foreach (var path in new[] { "/watch/fresh-spot", "/watch/fresh-spot?handler=Preview", "/media/fresh-spot",
                     "/media/fresh-spot/poster", "/media/fresh-spot/teaser" })
            Assert.Equal(HttpStatusCode.NotFound, (await publicSite.GetAsync(path)).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await producer.PostAsync(Review + "?handler=Publish", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await publicSite.GetAsync("/watch/fresh-spot")).StatusCode);
        for (var attempt = 0; attempt < 2; attempt++)
            Assert.Equal(HttpStatusCode.Redirect, (await ProjectActionAsync(producer, "Publish")).StatusCode);

        var home = await publicSite.GetStringAsync("/");
        Assert.Contains("<h1 id=\"feature-title\">Fresh Spot</h1>", home);
        Assert.Contains("data-kind=\"commercial\"", home);
        var preview = await publicSite.GetStringAsync("/watch/fresh-spot?handler=Preview");
        Assert.Contains("New synopsis from the producer.", preview);
        Assert.Contains("/media/fresh-spot/teaser", preview);
        Assert.Contains("New synopsis from the producer.", await publicSite.GetStringAsync("/watch/fresh-spot"));
        Assert.Equal(Teaser, await publicSite.GetByteArrayAsync("/media/fresh-spot/teaser"));
        Assert.Equal(Poster, await publicSite.GetByteArrayAsync("/media/fresh-spot/poster"));
        using var range = new HttpRequestMessage(HttpMethod.Get, "/media/fresh-spot")
        {
            Headers = { Range = new RangeHeaderValue(12, 13) }
        };
        using var playback = await publicSite.SendAsync(range);
        Assert.Equal(HttpStatusCode.PartialContent, playback.StatusCode);
        Assert.Equal(new byte[] { 1, 2 }, await playback.Content.ReadAsByteArrayAsync());
        Assert.Contains("Published", await producer.GetStringAsync("/projects"));

        using var duplicate = Upload(await TokenAsync(producer, New), "commercial", Teaser);
        var duplicateResult = await producer.PostAsync(New, duplicate);
        Assert.Contains("already in use", await duplicateResult.Content.ReadAsStringAsync());
        Assert.Equal(Film, await publicSite.GetByteArrayAsync("/media/fresh-spot"));
    }

    [Fact]
    public async Task Unpublish_PreservesPrivateFiles_AndDeleteRemovesTheProject()
    {
        using var site = new PortalSite();
        using var producer = Client(site, "producer.daddyno.fun", "Producer");
        using var viewer = Client(site, "daddyno.fun");
        using var upload = Upload(await TokenAsync(producer, New), "commercial", Film);
        Assert.Equal(HttpStatusCode.Redirect, (await producer.PostAsync(New, upload)).StatusCode);
        var obsolete = await RevisionAsync(producer);
        Assert.Equal(HttpStatusCode.Redirect, (await ProjectActionAsync(producer, "Publish")).StatusCode);
        Assert.Contains("On the channel", await producer.GetStringAsync(Review));
        Assert.Equal(HttpStatusCode.Redirect, (await ProjectActionAsync(producer, "Unpublish")).StatusCode);
        foreach (var route in new[] { "/watch/fresh-spot", "/watch/fresh-spot?handler=Preview", "/media/fresh-spot", "/media/fresh-spot/teaser" })
            Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync(route)).StatusCode);
        Assert.Equal(Film, await producer.GetByteArrayAsync(Review + "?handler=Film"));
        var stale = await ProjectActionAsync(producer, "Publish", revision: obsolete);
        Assert.Contains("This project changed.", await stale.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync("/watch/fresh-spot")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await ProjectActionAsync(producer, "Publish")).StatusCode);
        using var confirmation = await producer.GetAsync(Review + "?confirmDelete=true");
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);
        var confirmationPage = await confirmation.Content.ReadAsStringAsync();
        Assert.Matches("<dialog[^>]+id=\"delete-confirmation\"[^>]+open=\"open\"", confirmationPage);
        Assert.Contains("Its public watch link will stop working.", confirmationPage);
        Assert.Contains("type=\"submit\" name=\"confirmDelete\" value=\"true\">Delete project", confirmationPage);
        Assert.DoesNotContain("type=\"checkbox\" name=\"confirmDelete\"", confirmationPage);
        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync("/watch/fresh-spot")).StatusCode);
        using var unconfirmed = await ProjectActionAsync(producer, "Delete");
        Assert.Contains("Confirm that you want to delete", await unconfirmed.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync("/watch/fresh-spot")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await ProjectActionAsync(producer, "Delete", confirm: true)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync("/media/fresh-spot")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await producer.GetAsync(Review + "?handler=Film")).StatusCode);
        Assert.Contains("No projects yet.", await producer.GetStringAsync("/projects"));

        using var second = Upload(await TokenAsync(producer, New), "commercial", Film);
        Assert.Equal(HttpStatusCode.Redirect, (await producer.PostAsync(New, second)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await ProjectActionAsync(producer, "Delete", confirm: true)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await producer.GetAsync(Review)).StatusCode);
    }

    [Fact]
    public async Task Edit_ChangesDraftDetailsWithoutReplacingMediaOrMutatingPublishedProjects()
    {
        const string edit = "/projects/fresh-spot/edit";
        using var site = new PortalSite();
        using var producer = Client(site, "producer.daddyno.fun", "Producer");
        using var viewer = Client(site, "daddyno.fun");
        using var upload = Upload(await TokenAsync(producer, New), "commercial", Film);
        Assert.Equal(HttpStatusCode.Redirect, (await producer.PostAsync(New, upload)).StatusCode);
        Assert.Contains($"href=\"{edit}\"", await producer.GetStringAsync(Review));
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync(edit)).StatusCode);
        var editPage = await producer.GetStringAsync(edit);
        Assert.Contains("value=\"Fresh Spot\"", editPage);
        Assert.Contains("New synopsis from the producer.", editPage);
        var revision = WebUtility.HtmlDecode(Regex.Match(editPage, "name=\"Input.Revision\"[^>]+value=\"([^\"]+)\"").Groups[1].Value);
        Assert.NotEmpty(revision);

        async Task<HttpResponseMessage> SaveAsync(string title)
        {
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = await TokenAsync(producer, Review),
                ["Input.Revision"] = revision,
                ["Input.Title"] = title,
                ["Input.Synopsis"] = "An edited synopsis.",
                ["Input.Category"] = "short",
                ["Input.IsFeatured"] = "false"
            });
            return await producer.PostAsync(edit, form);
        }

        using var saved = await SaveAsync("Updated Feature");
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal(Review, saved.Headers.Location?.OriginalString);
        using var stale = await SaveAsync("Stale Title");
        Assert.Contains("This draft changed while you were editing.", await stale.Content.ReadAsStringAsync());
        var review = await producer.GetStringAsync(Review);
        Assert.Contains("Updated Feature", review);
        Assert.Contains("An edited synopsis.", review);
        Assert.Contains("<dd>Film</dd>", review);
        Assert.DoesNotContain("Stale Title", review);
        Assert.Equal(Film, await producer.GetByteArrayAsync(Review + "?handler=Film"));
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync("/watch/fresh-spot")).StatusCode);

        Assert.Equal(HttpStatusCode.Redirect, (await ProjectActionAsync(producer, "Publish")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await producer.GetAsync(edit)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SaveAsync("Public mutation")).StatusCode);
        Assert.Contains("Updated Feature", await viewer.GetStringAsync("/watch/fresh-spot"));
        Assert.Contains("data-kind=\"short\"", await viewer.GetStringAsync("/"));
        Assert.Equal(Film, await viewer.GetByteArrayAsync("/media/fresh-spot"));
    }

    [Theory]
    [InlineData("show", "Show")]
    [InlineData("instructional", "Instructional")]
    public async Task Upload_AcceptsNewCategoriesAndKeepsThemSelectedInEdit(string key, string label)
    {
        using var site = new PortalSite();
        using var producer = Client(site, "producer.daddyno.fun", "Producer");
        var page = await producer.GetStringAsync(New);
        Assert.Contains($"value=\"{key}\">{label}</option>", page);

        using var upload = Upload(await TokenAsync(producer, New), key, Film);
        using var saved = await producer.PostAsync(New, upload);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Contains($"<dd>{label}</dd>", await producer.GetStringAsync(Review));

        var edit = await producer.GetStringAsync(Review + "/edit");
        Assert.Matches($"""<option\b(?=[^>]*\bvalue="{key}")(?=[^>]*\bselected\b)[^>]*>{label}</option>""", edit);
    }

    [Fact]
    public async Task Upload_RejectsUnknownCategoryAndNonVideo()
    {
        using var site = new PortalSite();
        using var producer = Client(site, "producer.daddyno.fun", "Producer");
        using var form = Upload(await TokenAsync(producer, New), "unknown", new byte[16]);
        using var response = await producer.PostAsync(New, form);
        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains("Choose one of the listed categories.", page);
        Assert.Contains("Upload a valid MP4", page);
        Assert.Contains("No projects yet.", await producer.GetStringAsync("/projects"));
    }

    [AzuriteFact]
    public async Task BackgroundPreviews_ReachTheViewerOnlyAfterPublish()
    {
        var clip = await CreateClipAsync();
        foreach (var suppliedPoster in new[] { false, true })
        {
            using var site = new PortalSite();
            using var producer = Client(site, "producer.daddyno.fun", "Producer");
            using var viewer = Client(site, "daddyno.fun");
            using var form = Upload(await TokenAsync(producer, New), "commercial", clip,
                suppliedPoster ? Poster : null, teaser: null);
            Assert.Equal(HttpStatusCode.Redirect, (await producer.PostAsync(New, form)).StatusCode);

            using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(25));
            while ((await producer.GetStringAsync(Review + "?handler=PreviewStatus", wait.Token)).Contains("\"pending\":true"))
                await Task.Delay(200, wait.Token);

            var review = await producer.GetStringAsync(Review);
            Assert.Contains("handler=Teaser", review);
            var poster = await producer.GetByteArrayAsync(Review + "?handler=Poster");
            if (suppliedPoster)
                Assert.Equal(Poster, poster);
            else
                Assert.True(poster is [0xff, 0xd8, ..] && poster.Length > 100);
            var teaser = await producer.GetByteArrayAsync(Review + "?handler=Teaser");
            Assert.Equal("ftyp"u8.ToArray(), teaser[4..8]);
            Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync("/media/fresh-spot/poster")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync("/media/fresh-spot/teaser")).StatusCode);

            Assert.Equal(HttpStatusCode.Redirect, (await ProjectActionAsync(producer, "Publish")).StatusCode);
            Assert.Equal(poster, await viewer.GetByteArrayAsync("/media/fresh-spot/poster"));
            Assert.Equal(teaser, await viewer.GetByteArrayAsync("/media/fresh-spot/teaser"));
        }
    }

    private static async Task<byte[]> CreateClipAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo("ffmpeg")
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true
            }
        };
        foreach (var argument in new[] { "-nostdin", "-v", "error", "-f", "lavfi", "-i",
                     "testsrc2=size=160x90:rate=12", "-t", "7", "-c:v", "libx264", "-pix_fmt", "yuv420p",
                     "-movflags", "frag_keyframe+empty_moov", "-f", "mp4", "pipe:1" })
            process.StartInfo.ArgumentList.Add(argument);
        Assert.True(process.Start());
        using var output = new MemoryStream();
        var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.StandardOutput.BaseStream.CopyToAsync(output, timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            Assert.True(process.ExitCode == 0, await stderr);
            return output.ToArray();
        }
        catch
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
            throw;
        }
    }

    private static HttpClient Client(PortalSite site, string host, string? role = null)
    {
        var client = site.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri($"https://{host}"), AllowAutoRedirect = false
        });
        if (role is not null)
            client.DefaultRequestHeaders.Add("Test-Role", role);
        return client;
    }

    private static async Task<string> TokenAsync(HttpClient client, string path)
    {
        var page = await client.GetStringAsync(path);
        var match = Regex.Match(page, "name=\"__RequestVerificationToken\"[^>]+value=\"([^\"]+)\"");
        Assert.True(match.Success);
        return match.Groups[1].Value;
    }

    private static async Task<string> RevisionAsync(HttpClient client)
    {
        var page = await client.GetStringAsync(Review);
        return WebUtility.HtmlDecode(Regex.Match(page, "name=\"Revision\" value=\"([^\"]+)\"").Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> ProjectActionAsync(HttpClient client, string handler,
        bool confirm = false, string? revision = null)
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await TokenAsync(client, Review),
            ["Revision"] = revision ?? await RevisionAsync(client),
            ["confirmDelete"] = confirm ? "true" : "false"
        });
        return await client.PostAsync($"{Review}?handler={handler}", form);
    }

    private static MultipartFormDataContent Upload(string token, string category, byte[] film) =>
        Upload(token, category, film, Poster, Teaser);

    private static MultipartFormDataContent Upload(string token, string category, byte[] film, byte[]? poster, byte[]? teaser,
        string slug = "fresh-spot")
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent("Fresh Spot"), "Input.Title" },
            { new StringContent(slug), "Input.Slug" },
            { new StringContent("New synopsis from the producer."), "Input.Synopsis" },
            { new StringContent(category), "Input.Category" },
            { new StringContent("true"), "Input.IsFeatured" },
            { new ByteArrayContent(film), "Input.Film", "spot.mp4" }
        };
        if (poster is not null)
            form.Add(new ByteArrayContent(poster), "Input.Poster", "poster.jpg");
        if (teaser is not null)
            form.Add(new ByteArrayContent(teaser), "Input.Teaser", "teaser.mp4");
        return form;
    }

    private sealed class AzuriteFactAttribute : FactAttribute
    {
        public AzuriteFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("DADDYNO_TEST_AZURITE") != "1")
                Skip = "Requires Azurite and FFmpeg.";
        }
    }

    private sealed class PortalSite(bool useTestAuth = true) : WebApplicationFactory<IndexModel>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Producer:Host"] = "producer.daddyno.fun",
                ["Producer:TenantId"] = "00000000-0000-0000-0000-000000000001",
                ["Producer:ClientId"] = "00000000-0000-0000-0000-000000000002",
                ["Producer:ClientSecret"] = "unused-test-value",
                ["Producer:RunBackgroundJobs"] = Environment.GetEnvironmentVariable("DADDYNO_TEST_AZURITE") == "1" ? "true" : "false",
                ["VideoStorage:AccountName"] = "unusedtest"
            }));
            builder.ConfigureServices(services =>
            {
                if (useTestAuth)
                {
                    services.AddAuthentication(options =>
                    {
                        options.DefaultScheme = "PortalTest";
                        options.DefaultChallengeScheme = "PortalTest";
                    }).AddScheme<AuthenticationSchemeOptions, TestAuth>("PortalTest", _ => { });
                }
                else
                {
                    services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
                        options.Configuration = new OpenIdConnectConfiguration
                        {
                            AuthorizationEndpoint = "https://login.microsoftonline.com/test/oauth2/v2.0/authorize"
                        });
                }
                if (Environment.GetEnvironmentVariable("DADDYNO_TEST_AZURITE") == "1")
                {
                    const string connection = "UseDevelopmentStorage=true";
                    var table = new TableClient(connection, $"Producer{Guid.NewGuid():N}");
                    var blobs = new BlobServiceClient(connection);
                    table.Create();
                    blobs.GetBlobContainerClient("drafts").CreateIfNotExists();
                    blobs.GetBlobContainerClient("published").CreateIfNotExists();
                    services.Replace(ServiceDescriptor.Singleton(table));
                    services.Replace(ServiceDescriptor.Singleton(blobs));
                    return;
                }

                services.AddSingleton<ProjectsFixture>();
                services.Replace(ServiceDescriptor.Singleton<IProducerProjects>(provider => provider.GetRequiredService<ProjectsFixture>()));
                services.Replace(ServiceDescriptor.Singleton<IPublishedVideoCatalog>(provider => provider.GetRequiredService<ProjectsFixture>()));
                services.Replace(ServiceDescriptor.Singleton<IPublishedMediaStore>(provider => provider.GetRequiredService<ProjectsFixture>()));
            });
        }
    }

    private sealed class TestAuth(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(
            Request.Headers.TryGetValue("Test-Role", out var role)
                ? AuthenticateResult.Success(new AuthenticationTicket(
                    new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role.ToString())], Scheme.Name)), Scheme.Name))
                : AuthenticateResult.NoResult());
    }

    private sealed class ProjectsFixture : IProducerProjects, IPublishedVideoCatalog, IPublishedMediaStore
    {
        private ProducerProject? _draft;
        private readonly Dictionary<PublishedAsset, byte[]> _assets = [];

        public Task<IReadOnlyList<ProducerProject>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ProducerProject>>(_draft is null ? [] : [_draft]);
        public Task<ProducerProject?> FindAsync(string slug, CancellationToken cancellationToken) =>
            Task.FromResult(_draft?.Slug == slug ? _draft : null);

        public async Task<bool> SaveAsync(ProducerProject project, IReadOnlyDictionary<PublishedAsset, Func<Stream>> assets,
            CancellationToken cancellationToken)
        {
            if (_draft is not null)
                return false;
            foreach (var (kind, open) in assets)
            {
                await using var stream = open();
                using var copy = new MemoryStream();
                await stream.CopyToAsync(copy, cancellationToken);
                _assets[kind] = copy.ToArray();
            }
            _draft = project with { Revision = Guid.NewGuid().ToString("N") };
            return true;
        }

        public Task<Stream?> OpenAsync(ProducerProject project, PublishedAsset asset, CancellationToken cancellationToken) =>
            Task.FromResult<Stream?>(_assets.TryGetValue(asset, out var bytes) ? new MemoryStream(bytes) : null);

        public Task<bool> UpdateDetailsAsync(ProducerProject project, CancellationToken cancellationToken)
        {
            _draft = project with { Revision = Guid.NewGuid().ToString("N") };
            return Task.FromResult(true);
        }

        public Task<bool> PublishAsync(ProducerProject project, CancellationToken cancellationToken)
        {
            _draft = project with { IsPublished = true, Revision = Guid.NewGuid().ToString("N") };
            return Task.FromResult(true);
        }

        public Task<bool> UnpublishAsync(ProducerProject project, CancellationToken cancellationToken)
        {
            _draft = project with { IsPublished = false, Revision = Guid.NewGuid().ToString("N") };
            return Task.FromResult(true);
        }

        public Task<bool> DeleteAsync(ProducerProject project, CancellationToken cancellationToken)
        {
            _draft = null;
            _assets.Clear();
            return Task.FromResult(true);
        }

        public Task<bool> RetryPreviewsAsync(ProducerProject project, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        private VideoCatalogEntry? Published => _draft is { IsPublished: true } draft ? new(
            new PublishedVideo(draft.Slug, draft.Title, draft.Synopsis)
            {
                Kind = draft.Category, IsFeatured = draft.IsFeatured, MediaVersion = draft.Version,
                HasPoster = draft.HasPoster, HasTeaser = draft.HasTeaser
            }, true, 0) : null;

        Task<IReadOnlyList<VideoCatalogEntry>> IPublishedVideoCatalog.ListAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<VideoCatalogEntry>>(Published is { } entry ? [entry] : []);

        Task<VideoCatalogEntry?> IPublishedVideoCatalog.FindAsync(string slug, CancellationToken cancellationToken) =>
            Task.FromResult(Published is { } entry && entry.Video.Slug == slug ? entry : null);

        public Task<Stream?> OpenReadAsync(string mediaKey, PublishedAsset asset, CancellationToken cancellationToken) =>
            _draft is { IsPublished: true } draft && mediaKey == $"projects/{draft.Version:N}"
                ? OpenAsync(draft, asset, cancellationToken)
                : Task.FromResult<Stream?>(null);
    }
}
