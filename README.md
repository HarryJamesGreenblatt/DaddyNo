# Daddy No!

![Daddy No! badge: a yellow deadpan face crossed out in red](src/DaddyNo.Web/wwwroot/images/daddyno-badge.png)

Fake commercials. Odd little films.

Source repository for the [Daddy No!](https://daddyno.fun) short-form video portfolio. Azure Repos is the primary repository; GitHub is a read-only mirror for contributors.

## Run locally

With the .NET 10 SDK installed:

```powershell
dotnet run --project src/DaddyNo.Web -- --urls http://localhost:5080
```

Open <http://localhost:5080> for the landing page or
<http://localhost:5080/healthz> for the liveness check.

Without storage configuration the homepage shows the empty lineup. Run the
watch-page and media HTTP tests without Azure credentials:

```powershell
dotnet test .\tests\DaddyNo.Web.Tests\DaddyNo.Web.Tests.csproj -c Release
```

`DaddyNo.Video` owns the publication rules. Razor pages and the playback
endpoint call its service; Azure Tables and Blob Storage are adapters in
`DaddyNo.Web`. See the [Azure runbook](infra/README.md#publish-the-first-web-copy)
for the development deployment and first catalog entry.
