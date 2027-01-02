using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using DaddyNo.Video;
using DaddyNo.Web.Pages;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace DaddyNo.Web.Tests;

public sealed class ViewingTests(ViewingTests.SeededSite site) : IClassFixture<ViewingTests.SeededSite>
{
    [Fact]
    public async Task Index_ServesTheRenderedBadgeAndFavicon()
    {
        using var client = site.CreateClient();
        var page = await client.GetStringAsync("/");
        var badge = Regex.Match(page, """<img\b[^>]*\bsrc="([^"]+)"[^>]*>""").Groups[1].Value;
        var favicon = Regex.Match(page, """<link rel="icon"[^>]*\bhref="([^"]+)"[^>]*>""").Groups[1].Value;

        foreach (var path in new[] { badge, favicon }.Distinct())
        {
            Assert.StartsWith("/images/", path);
            using var response = await client.GetAsync(path);
            response.EnsureSuccessStatusCode();
            Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
            var png = await response.Content.ReadAsByteArrayAsync();
            Assert.Equal<byte>([137, 80, 78, 71, 13, 10, 26, 10], png.Take(8));
        }
    }

    [Fact]
    public async Task Index_ShowsTheSelectedFeatureAndKeepsTheLineupOrder()
    {
        using var client = site.CreateClient();
        var page = await client.GetStringAsync("/");

        var featuredLink = page.IndexOf("href=\"/watch/the-uninvited-guests\"", StringComparison.Ordinal);
        var earlierCard = page.IndexOf("href=\"/watch/second-spot\"", StringComparison.Ordinal);
        var featuredCard = page.LastIndexOf("href=\"/watch/the-uninvited-guests\"", StringComparison.Ordinal);
        Assert.True(featuredLink >= 0 && featuredLink < earlierCard && earlierCard < featuredCard);
        Assert.Contains("href=\"/#work\">Watch</a>", page);
        Assert.DoesNotContain(">Produce</a>", page);
        Assert.Contains(">Featuring</p>", page);
        Assert.Contains("<h1 id=\"feature-title\">The Uninvited Guests</h1>", page);
        Assert.Contains("data-kind=\"sketch\"", page);
        Assert.Contains("href=\"#art-delivery\"", page);
        Assert.DoesNotContain("Private Draft", page);
    }

    [Fact]
    public async Task Index_UsesAShortTabTitleAndKeepsTheOnPageTagline()
    {
        using var client = site.CreateClient();
        var page = await client.GetStringAsync("/");

        Assert.Contains("<title>Daddy No!</title>", page);
        Assert.Contains("<span class=\"brand-line\">Fake commercials. Odd little films.</span>", page);
        Assert.Contains("<h2 id=\"studio-title\">Fake commercials.<br>Odd little films.</h2>", page);
    }

    [Fact]
    public async Task Index_ShowsTheSimplifiedCategoryFiltersInOrder()
    {
        using var client = site.CreateClient();
        var page = await client.GetStringAsync("/");

        var filters = Regex.Matches(page, """data-filter="([^"]+)"[^>]*>([^<]+)</button>""")
            .Select(match => (match.Groups[1].Value, match.Groups[2].Value));
        Assert.Equal([("all", "All"), ("short", "Film"), ("show", "Show"), ("sketch", "Sketch"),
            ("commercial", "Commercial"), ("experiment", "Experiment"), ("instructional", "Instructional")], filters);
    }

    [Fact]
    public async Task Watch_RendersTheNativePlayerWithASameSiteSource()
    {
        using var client = site.CreateClient();
        var page = await client.GetStringAsync("/watch/the-uninvited-guests");

        Assert.Contains("<title>The Uninvited Guests | Daddy No!</title>", page);
        Assert.Contains("<video", page);
        Assert.Contains("src=\"/media/the-uninvited-guests\" type=\"video/mp4\"", page);
    }

    [Fact]
    public async Task WatchPreview_ReturnsOnlyTheOptionalTeaserAndAFullFilmLink()
    {
        using var client = site.CreateClient();
        var fragment = await client.GetStringAsync("/watch/second-spot?handler=Preview");

        Assert.Contains("data-preview-content", fragment);
        Assert.Contains("class=\"screen vertical\"", fragment);
        Assert.Contains("src=\"/media/second-spot/teaser\"", fragment);
        Assert.Contains("src=\"/media/second-spot/poster\"", fragment);
        Assert.Contains("href=\"/watch/second-spot\">Watch full film</a>", fragment);
        Assert.DoesNotContain("src=\"/media/second-spot\"", fragment);
        Assert.DoesNotContain("<html", fragment);
    }

    [Fact]
    public async Task WatchPreview_ShowsIllustrationAndSynopsisWithoutAnAvailableTeaser()
    {
        using var client = site.CreateClient();
        var fragment = await client.GetStringAsync("/watch/the-uninvited-guests?handler=Preview");

        Assert.Contains("href=\"#art-delivery\"", fragment);
        Assert.Contains("A short film.", fragment);
        Assert.Contains("Watch full film", fragment);
        Assert.DoesNotContain("<video", fragment);
        using var missingTeaser = await client.GetAsync("/media/the-uninvited-guests/teaser");
        Assert.Equal(HttpStatusCode.NotFound, missingTeaser.StatusCode);
    }

    [Theory]
    [InlineData("private-draft")]
    [InlineData("unknown-video")]
    [InlineData("not_a_slug")]
    public async Task ViewingRoutes_RejectSlugsOutsideThePublicCatalog(string slug)
    {
        using var client = site.CreateClient();
        using var watch = await client.GetAsync($"/watch/{slug}");
        using var preview = await client.GetAsync($"/watch/{slug}?handler=Preview");
        using var media = await client.GetAsync($"/media/{slug}");
        using var poster = await client.GetAsync($"/media/{slug}/poster");
        using var teaser = await client.GetAsync($"/media/{slug}/teaser");

        Assert.Equal(HttpStatusCode.NotFound, watch.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, preview.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, media.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, poster.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, teaser.StatusCode);
    }

    [Fact]
    public async Task Media_ReturnsOnlyTheRequestedBytes()
    {
        using var client = site.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/media/the-uninvited-guests");
        request.Headers.Range = new RangeHeaderValue(2, 4);
        using var response = await client.SendAsync(request);
        var bytes = await response.Content.ReadAsByteArrayAsync();

        Assert.Equal(HttpStatusCode.PartialContent, response.StatusCode);
        Assert.Equal("bytes 2-4/7", response.Content.Headers.ContentRange?.ToString());
        Assert.Equal("video/mp4", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal<byte>([30, 40, 50], bytes);
    }

    [Fact]
    public async Task Media_ReturnsNotFoundWhenTheWebCopyIsAbsent()
    {
        using var client = site.CreateClient();
        using var response = await client.GetAsync("/media/missing-copy");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Media_ServesDistinctPosterAndTeaserAssets()
    {
        using var client = site.CreateClient();
        using var poster = await client.GetAsync("/media/second-spot/poster");
        poster.EnsureSuccessStatusCode();
        Assert.Equal("image/jpeg", poster.Content.Headers.ContentType?.MediaType);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/media/second-spot/teaser");
        request.Headers.Range = new RangeHeaderValue(0, 1);
        using var teaser = await client.SendAsync(request);
        var data = await teaser.Content.ReadAsByteArrayAsync();
        Assert.Equal(HttpStatusCode.PartialContent, teaser.StatusCode);
        Assert.Equal<byte>([91, 92], data);
    }

    public sealed class SeededSite : WebApplicationFactory<IndexModel>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IPublishedVideoCatalog>();
                services.RemoveAll<IPublishedMediaStore>();
                services.AddSingleton<IPublishedVideoCatalog, CatalogFixture>();
                services.AddSingleton<IPublishedMediaStore, MediaFixture>();
            });
    }

    private sealed class CatalogFixture : IPublishedVideoCatalog
    {
        private readonly IReadOnlyList<VideoCatalogEntry> _entries =
        [
            new(new("second-spot", "Second Spot", "")
                { Kind = "experiment", IsVertical = true, HasPoster = true, HasTeaser = true }, true, 10),
            new(new("private-draft", "Private Draft", "") { HasPoster = true, HasTeaser = true }, false, 0),
            new(new("the-uninvited-guests", "The Uninvited Guests", "A short film.")
                { Kind = "sketch", DurationSeconds = 30, Artwork = "delivery", IsFeatured = true }, true, 20),
            new(new("missing-copy", "Missing Copy", ""), true, 30)
        ];

        public Task<IReadOnlyList<VideoCatalogEntry>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromResult(_entries);

        public Task<VideoCatalogEntry?> FindAsync(string slug, CancellationToken cancellationToken) =>
            Task.FromResult(_entries.SingleOrDefault(entry => entry.Video.Slug == slug));
    }

    private sealed class MediaFixture : IPublishedMediaStore
    {
        public Task<Stream?> OpenReadAsync(string slug, PublishedAsset asset, CancellationToken cancellationToken) =>
            Task.FromResult<Stream?>(slug == "missing-copy" ? null : new MemoryStream(asset switch
            {
                PublishedAsset.Poster => [255, 216, 255, 217],
                PublishedAsset.Teaser => [91, 92, 93],
                _ => [10, 20, 30, 40, 50, 60, 70]
            }));
    }
}
