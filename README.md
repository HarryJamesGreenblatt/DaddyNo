# Daddy No!

![Daddy No! badge: a yellow deadpan face crossed out in red](assets/daddyno-badge.png)

Fake commercials. Odd little films.

Source repository for the [Daddy No!](https://daddyno.fun) short-form video portfolio. Azure Repos is the primary repository; GitHub is a read-only mirror for contributors.

## Run locally

With the .NET 10 SDK installed:

```powershell
dotnet run --project src/DaddyNo.Web -- --urls http://localhost:5080
```

Open <http://localhost:5080> for the landing page or
<http://localhost:5080/healthz> for the liveness check.
