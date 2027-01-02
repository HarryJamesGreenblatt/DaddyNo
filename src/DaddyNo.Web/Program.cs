using DaddyNo.Web.Playback;
using DaddyNo.Web.Producer;
using DaddyNo.Web.Storage;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeAreaFolder("Producer", "/", ProducerPortal.Policy);
    options.Conventions.AddAreaPageRouteModelConvention("Producer", "/Projects/Review", model =>
        model.Selectors.Add(new SelectorModel(model.Selectors[0])
        {
            AttributeRouteModel = new AttributeRouteModel
            {
                Template = "/projects/{slug}/{legacy:regex(^review$)}",
                SuppressLinkGeneration = true
            }
        }));
});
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
