# DaddyNo Azure infrastructure

Use one resource group, `rg-daddyno`, in West US 3. The template defines
`asp-daddyno`, `app-daddyno-<unique-id>`, private draft and published
containers, and the `VideoCatalog` table. Storage
accepts Entra authorization rather than account keys. `access.bicep` grants
the app's managed identity data access only to those two containers and that
table. It is run by an operator with role-assignment permission, not by the
application deployment pipeline.

## Azure Repos validation

In the DaddyNo ADO project, create a pipeline from **Azure Repos Git** using
the existing `/azure-pipelines.yml`. If setting up before the first merge,
select the PR source branch to find the YAML; use `main` as the default for
manual builds once it contains the YAML. In **Repos > Branches > main >
Branch policies**, add the pipeline under **Build validation** with
**Automatic** trigger and **Required** policy. The YAML's `main` trigger
handles pushes; the branch policy queues PR validation. Run it once and
check the job log. PR validation does not use an Azure service connection.

## Apply infrastructure from approved main

Select the approved non-production subscription before running these commands.
Unsuffixed names do not change the subscription's test-only use. If the
original group is being deleted, wait for deletion to finish. This block
creates the group only if it does not exist:

```powershell
$group = 'rg-daddyno'
$location = 'westus3'
$exists = az group exists --name $group -o tsv
if ($LASTEXITCODE -ne 0) { throw 'Resource group lookup failed.' }
if ($exists -eq 'false') {
    az group create --name $group --location $location --tags application=DaddyNo environment=staging
    if ($LASTEXITCODE -ne 0) { throw 'Resource group creation failed.' }
}
$target = az group show --name $group -o json | ConvertFrom-Json
if ($LASTEXITCODE -ne 0 -or $target.location -ne $location -or $target.properties.provisioningState -ne 'Succeeded') {
    throw 'The resource group is not ready in West US 3. Do not deploy.'
}
az deployment group validate --resource-group $group --template-file infra/main.bicep --validation-level Provider
if ($LASTEXITCODE -ne 0) { throw 'Foundation validation failed.' }
az deployment group what-if --resource-group $group --template-file infra/main.bicep --validation-level Provider
```

Run the next block only if validation succeeds and what-if shows the expected
resources. For an empty group, the preview should show only creates,
including storage. The recreated group keeps the same resource ID, so
the template derives the same storage account name. Use incremental mode.

Verify that the deployment succeeds and that the outputs
identify the new app and storage account before granting data access:

```powershell
$outputs = az deployment group create --name daddyno-foundation --resource-group $group `
    --template-file infra/main.bicep --mode Incremental --query properties.outputs -o json | ConvertFrom-Json
if ($LASTEXITCODE -ne 0 -or -not $outputs.appPrincipalId.value -or -not $outputs.storageAccountName.value) {
    throw 'The staging foundation deployment did not return its expected outputs.'
}
$access = @("appPrincipalId=$($outputs.appPrincipalId.value)", "storageAccountName=$($outputs.storageAccountName.value)")
az deployment group validate --resource-group $group --template-file infra/access.bicep --parameters @access
az deployment group what-if --resource-group $group --template-file infra/access.bicep --parameters @access
```

If access validation and what-if succeed, deploy the assignments and verify
them at the three data resource scopes. Confirm the generated app hostname is
reachable over HTTPS before deploying application code to it.

```powershell
az deployment group create --name daddyno-data-access --resource-group $group `
    --template-file infra/access.bicep --parameters @access
```

## Enable automatic staging deployment

The existing **DaddyNo Infrastructure Validation** pipeline builds and tests all
PRs. On `main` only, it deploys that run's tested `web-app` ZIP to the existing
staging App Service and waits for its build marker and `/healthz`. It does not
provision infrastructure, change settings, or publish media.

1. In **Project settings > Service connections**, create an **Azure Resource
   Manager** connection named `sc-daddyno` using **Workload identity
   federation**. Choose the staging subscription and `rg-daddyno` only.
   Do not grant access to all pipelines. Under **Pipeline permissions** add
   only **DaddyNo Infrastructure Validation**, and under **Approvals and
   checks** add **Branch control** allowing only `refs/heads/main`.
2. In **Pipelines > Environments**, create `daddyno` with no resource. Authorize
   the same pipeline and add an **Exclusive lock** check so deployments
   cannot overlap. No manual approval is needed on this staging environment.
3. In the pipeline's **Variables**, set `DaddyNoStagingApp` to the App Service
   name returned by the foundation deployment's `appName` output. Do not make
   it overridable at queue time.

Keep SCM basic authentication disabled. The pipeline identity must not be
able to grant Azure roles. Its deployment does not use or change the App
Service's managed identity for media storage, producer sign-in settings,
or the host's FFmpeg startup configuration. Confirm the first successful
`main` run records **Deploy to staging** and reports the expected running build
ID. If a run fails the live check, inspect the deployment logs before retrying.

## Publish the first web copy

Wait for the approved `main` build's **Deploy to staging** stage to finish.
The foundation template sets
`VideoStorage__AccountName`; if the existing app predates that setting, set it
to the foundation deployment's `storageAccountName` output before checking the
site. App Service uses its system-assigned managed identity. No storage keys or
public container access are needed.

Use only the approved web export of *The Uninvited Guests*: an MP4 with H.264
video, AAC audio if present, and metadata at the start of the file (fast start).
Keep masters and review cuts out of `published`. An operator needs Entra data
write access to the `published` container and `VideoCatalog` table. Upload the
web copy first, then add its catalog row; the row is what makes it visible.

```powershell
$group = 'rg-daddyno'
$foundation = az deployment group show --resource-group $group --name daddyno-foundation `
    --query properties.outputs -o json | ConvertFrom-Json
if ($LASTEXITCODE -ne 0 -or -not $foundation.storageAccountName.value -or -not $foundation.appUrl.value) {
    throw 'Could not resolve the approved development deployment.'
}
$account = $foundation.storageAccountName.value
$slug = 'the-uninvited-guests'
$webCopy = 'C:\path\to\approved-web-copy.mp4'
```

From the repository root, run the separate preview worker with `ffmpeg` (with
`libx264`) and `ffprobe` on `PATH`. Use a private folder for this specific
export; placing an approved `poster.jpg` or `teaser.mp4` there first overrides
generation for that asset. Use a fresh folder if the source cut changes.

```powershell
$previewDrafts = 'C:\path\to\private-drafts\the-uninvited-guests-v1'
dotnet run --project .\src\DaddyNo.Media.Worker --configuration Release -- $webCopy $previewDrafts
if ($LASTEXITCODE -ne 0) { throw 'Preview generation failed; review the error before publishing.' }
```

Review the draft assets before running the publish block. The worker only
writes files locally; it does not upload or publish anything. It generates a
JPEG from the early part of the film and a silent MP4 excerpt up to five seconds,
unless the source is under six seconds. Omit any asset you don't want published.
The modal falls back to artwork and synopsis without a teaser. Full playback
stays on `/watch/{slug}`.

```powershell
az storage blob upload --auth-mode login --account-name $account --container-name published `
    --name "$slug.mp4" --file $webCopy --content-type video/mp4 --overwrite false
if ($LASTEXITCODE -ne 0) { throw 'Upload failed; do not publish the catalog entry.' }

$entry = @('PartitionKey=videos', "RowKey=$slug", 'Title=The Uninvited Guests',
    'IsPublished=true', 'IsPublished@odata.type=Edm.Boolean',
    'Kind=sketch', 'DurationSeconds=30', 'DurationSeconds@odata.type=Edm.Int32',
    'IsFeatured=true', 'IsFeatured@odata.type=Edm.Boolean',
    'SortOrder=10', 'SortOrder@odata.type=Edm.Int32')

$previews = @(
    @{ File = 'poster.jpg'; Suffix = 'poster.jpg'; Type = 'image/jpeg'; Field = 'HasPoster' },
    @{ File = 'teaser.mp4'; Suffix = 'teaser.mp4'; Type = 'video/mp4'; Field = 'HasTeaser' }
)
foreach ($preview in $previews) {
    $file = Get-Item -LiteralPath (Join-Path $previewDrafts $preview.File) -ErrorAction SilentlyContinue
    if ($null -eq $file) { continue }
    if ($file.Length -le 0) { throw "Empty preview file: $($preview.File)" }
    az storage blob upload --auth-mode login --account-name $account --container-name published `
        --name "$slug.$($preview.Suffix)" --file $file.FullName --content-type $preview.Type --overwrite false
    if ($LASTEXITCODE -ne 0) { throw 'Preview upload failed; do not publish the catalog entry.' }
    $entry += @("$($preview.Field)=true", "$($preview.Field)@odata.type=Edm.Boolean")
}

az storage entity insert --auth-mode login --account-name $account --table-name VideoCatalog `
    --if-exists fail --entity @entry
if ($LASTEXITCODE -ne 0) { throw 'Catalog insert failed.' }
```

Optional lineup metadata: `Description` and `FrameNote` are display strings;
`Kind` is `short`, `sketch`, `commercial`, or `experiment`; `DurationSeconds`
is an integer; `IsVertical` and `IsFeatured` are Boolean. `IsVertical` is a
layout hint for cards and for the player before metadata loads; playback uses
the video file's actual display dimensions. `Artwork` can select a
built-in illustration (`night`, `delivery`, `peel`, `echo`, or `mile`); omit it
for the channel's default illustration. The first featured entry wins, or the
channel uses the first lineup entry if none is marked. The lineup is sorted by
`SortOrder` ascending, then by slug. A slug is at most 80 characters and consists
of lowercase ASCII letters and digits separated by single hyphens. The public
media endpoint resolves `<slug>.mp4` only from `published`. Its optional
`/poster` and `/teaser` routes resolve the companion blobs only when the
matching Boolean catalog flags are set. Setting a catalog
entry's Boolean `IsPublished` to `false` removes it from the lineup and blocks
new watch and media requests without deleting the file.

On the development host, verify the homepage link and signed-out playback and
seeking at `/watch/the-uninvited-guests` on desktop and mobile. Verify that watch
and media URLs for a draft or unknown slug return `404`. Check the range response:

```powershell
curl.exe --fail --silent --show-error --range 0-1 --dump-header - --output NUL `
    "$($foundation.appUrl.value)/media/$slug"
```

Expect `206 Partial Content`, `Content-Type: video/mp4`, and a `Content-Range`
for bytes `0-1`. This checks delivery; it does not replace a browser playback
test.

## Configure the producer portal

Deploy the same `DaddyNo.Web` package for both experiences. Bind `daddyno.fun`
and `producer.daddyno.fun` to the existing App Service, each with its own DNS
validation and TLS binding. Use the App Service custom-domain instructions for
the CNAME and ownership verification TXT record for the producer subdomain.
The public site and its `/watch/{slug}` and `/media/{slug}` routes remain
anonymous. The producer hostname serves `/projects`, the upload form at
`/projects/new/upload`, and individual projects at `/projects/{slug}`. Old
`/projects/{slug}/review` bookmarks redirect to the project page. Private
drafts have a details editor at `/projects/{slug}/edit`. These pages and their
handlers aren't served on the public or default App Service host. Editing changes the title, synopsis,
category, and featured setting without replacing the media or watch slug.

1. Create a single-tenant Entra web app registration with the redirect URI
   `https://producer.daddyno.fun/signin-producer`. Define a user app role with the
   value `Producer` and assign it only to invited producers in the enterprise
   application. The hostname is not a substitute for the role check.
2. Set `Producer__Host=producer.daddyno.fun`, `Producer__TenantId`, and
   `Producer__ClientId` in App Service. Supply `Producer__ClientSecret` as a
   protected setting or Key Vault reference. Leave `Producer__Host` unset to
   keep the portal disabled. Keep App Service's HTTPS forwarding enabled so
   the sign-in callback uses HTTPS (`ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`
   if HTTPS terminates at the App Service proxy and isn't already forwarded).
   Do not require App Service-level sign-in for the entire app; Razor
   authorizes the producer area.
3. Verify a producer can sign in, an account without the role cannot open the
   dashboard, and the dashboard isn't reachable from the public hostname.
   Save a test draft and confirm public watch and media routes return `404`.
   Then publish explicitly and verify the correct filter, synopsis, Quick Look,
   and full-film range playback while signed out.

The portal uses the existing managed identity and scoped storage assignments.
Producer rows reserve their slug in the `videos` partition while still private;
their assets stay in the private `drafts` container. Publish copies the assets
to `published` before flipping that row public. **Unpublish** hides the film and
its previews without removing the private project. **Delete** hides it first
and removes its assets from both containers, subject to storage's soft-delete
retention. Both actions apply to projects created through the portal. Legacy
operator-published rows and blob names continue to work unchanged.

Use a browser-ready H.264 MP4 (AAC if it has audio), up to 64 MiB. The portal
checks the file type header and size, not codecs; play it on the review page
before publishing. Upload a reviewed JPEG poster or short MP4 teaser if
available. If either is missing, a background job calls the packaged .NET
preview worker, which needs `ffmpeg` (with `libx264`) and `ffprobe` on the
web process's `PATH`. Provision and verify these binaries on the deployment
host; installing FFmpeg on the CI runner doesn't install it on App Service.
The worker preserves supplied assets, takes a frame from the film for a
missing poster, and generates a muted excerpt for films of at least six
seconds. The review page reports progress and offers Retry on failure.
Publish uses the assets shown during review; it does not rerender them.

For a credential-free HTTP test against the actual storage adapters, start a
disposable Azurite instance in a scratch folder with its default loopback
ports (`azurite --skipApiVersionCheck --location <scratch-folder>`), make
sure FFmpeg and FFprobe are on `PATH`, then run:

```powershell
$env:DADDYNO_TEST_AZURITE = '1'
dotnet test .\tests\DaddyNo.Web.Tests\DaddyNo.Web.Tests.csproj -c Release --filter FullyQualifiedName~ProducerTests
Remove-Item Env:\DADDYNO_TEST_AZURITE
```
