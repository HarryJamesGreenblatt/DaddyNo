using DaddyNo.Web.Playback;
using DaddyNo.Web.Storage;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorPages();
builder.Services.AddHealthChecks();
builder.AddVideoStorage();

var app = builder.Build();
app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();
app.MapPublishedMedia();
app.MapHealthChecks("/healthz");
app.Run();
