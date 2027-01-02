using DaddyNo.Web.Playback;
using DaddyNo.Web.Producer;
using DaddyNo.Web.Storage;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorPages(options =>
    options.Conventions.AuthorizeAreaFolder("Producer", "/", ProducerPortal.Policy));
builder.Services.AddHealthChecks();
builder.AddVideoStorage();
builder.AddProducerPortal();

var app = builder.Build();
app.UseRouting();
app.UseProducerHost();
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();
app.MapPublishedMedia();
app.MapHealthChecks("/healthz");
app.Run();
