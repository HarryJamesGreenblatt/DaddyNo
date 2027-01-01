# 0002 - Azure Deployment and Build Validation

**December 31, 2026 (Pacific)**

## From Templates to a Running App

[PR 22](https://dev.azure.com/sequitur-scrum/DaddyNo/_git/DaddyNo/pullrequest/22)
introduced [Bicep infrastructure](../../infra/main.bicep), separate scoped
[data-role assignments](../../infra/access.bicep), and the first Azure Pipelines
job. With the `pipelines` domain enabled in the `ado-scrum` connection, the
pipeline was registered from `main`. Its [first hosted run](https://dev.azure.com/sequitur-scrum/DaddyNo/_build/results?buildId=1)
linted and compiled the templates without provisioning resources.

Azure provider validation exposed a zero App Service quota for this
subscription in West US 2. West US 3 passed validation and was selected for
development. The first deployment used `-staging` names; the owner chose to
keep a single `rg-daddyno` and remove that suffix from the app and plan.
After the owner deleted the original group, the approved template rebuilt
`rg-daddyno` and its resources in West US 3.

The group contains the Linux B1 plan `asp-daddyno`, a .NET 10 App Service,
and Azure Storage with private `drafts` and `published` containers and a
`VideoCatalog` table. The app's managed identity has roles scoped to those
three data resources. App Service and storage need globally unique names,
so Bicep uses `uniqueString(resourceGroup().id)` to derive their suffix.
It is deterministic, not random: the same subscription and group name reuse
the same names. A repeat ARM what-if reported zero creates or deletes.

[PR 23](https://dev.azure.com/sequitur-scrum/DaddyNo/_git/DaddyNo/pullrequest/23)
added the Razor Pages scaffold and unsuffixed deployment definitions. The
approved merge `a7f3908` was mirrored to GitHub. The
[main build](https://dev.azure.com/sequitur-scrum/DaddyNo/_build/results?buildId=5)
built and smoke-tested the app and published the `web-app` ZIP. An operator
deployed that exact artifact to the [development host](https://app-daddyno-x2ez4c5lkdkle.azurewebsites.net)
using Microsoft Entra authentication. The landing page, stylesheet, badge,
and `/healthz` were verified live.

## What CI Does (and Does Not Do)

[Azure Pipelines](../../azure-pipelines.yml) lints and compiles Bicep,
publishes the .NET app, smoke-tests the output, and archives the ZIP. The
owner configured automatic, required **Build validation** on Azure Repos
`main` so non-draft PRs can exercise those same checks before merge. The
branch policy does not deploy anything; nor does a successful `main` build
by itself. The federated service connection and automated deployment remain
tracked in [PBI 117](https://dev.azure.com/sequitur-scrum/DaddyNo/_workitems/edit/117).

## Next Application Slice

The live page is a branded baseline, not the catalog. Next, use C# page
models to render published entries and resolve `/watch/{slug}`. Keep CSS and
JavaScript for the presentation and playback controls. Producer sign-in,
uploads, real video playback, and custom-domain bindings are not live.

Previous entry: [0001 - Project Foundations](0001-project-foundations.md).
