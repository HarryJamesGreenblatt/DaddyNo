# 0004 - Producer Portal and Staging Rollout

**January 1, 2027 (Pacific)**

## One App, Two Experiences

The public viewer already knew how to render an entry from `VideoCatalog`.
What was missing was a producer workflow for putting a film and its metadata
into that catalog without a command line or a code release.

[PR 28](https://dev.azure.com/sequitur-scrum/DaddyNo/_git/DaddyNo/pullrequest/28)
merged as `5596d34`. It added a [Producer Razor Area](../../src/DaddyNo.Web/Areas/Producer/Pages)
inside `DaddyNo.Web`, not a second web project, deployment, or catalog.
The design borrows a thumbnail-led library from Vimeo, the separation between
upload and publish from YouTube Studio, and a player-first review layout from
Frame.io. The workspace shares DaddyNo's badge, CRT turn-on, and neon wordmark
with the public viewer. Both animations respect reduced motion.

A producer uploads a web-ready MP4, saves a private draft, and reviews it
before explicitly publishing. The title, synopsis, category, and featured
setting can be edited while the project is private without replacing its
media or changing its watch URL. The review page puts **Actions** below the
player, keeps **Visibility** informational, and puts **Edit** beside **Details**.
**Unpublish** takes the film off the viewer while retaining its private copy;
**Delete** uses an explicit confirmation dialog.

The [background worker](../../src/DaddyNo.Web/Storage/ProducerPreviewJobs.cs)
uses the existing FFmpeg generator. It keeps supplied assets, generates missing
posters and muted teasers outside the upload request, and lets producers retry
a failed job. Clips under six seconds get a poster only. Generated assets stay
private through review; publishing copies the reviewed assets before exposing
the catalog entry. The public lineup, Quick Look, and Watch all use that one
entry. [PBI 148](https://dev.azure.com/sequitur-scrum/DaddyNo/_workitems/edit/148)
and [PBI 150](https://dev.azure.com/sequitur-scrum/DaddyNo/_workitems/edit/150)
are Done.

## Prove the Workflow on Azure

[Build 25](https://dev.azure.com/sequitur-scrum/DaddyNo/_build/results?buildId=25)
was deployed manually to the existing Linux App Service. The deployed package
was checked against the build, and App Service was configured to start
`DaddyNo.Web.dll` explicitly with FFmpeg and FFprobe on its runtime `PATH`.
The deployed worker produced a poster and an H.264 teaser from synthetic input.
The [runbook](../../infra/README.md#configure-the-producer-portal) records the
host requirements; installing FFmpeg on the build runner is not enough.

The producer subdomain was bound to that same App Service with Azure-managed
TLS. DaddyNo uses a single-tenant Entra registration and checks the `Producer`
app role. A producer signed in and uploaded a draft. A separate B2B guest
accepted the invitation and signed in without that role, then received
`403 Forbidden`. The invitation had landed in Junk; the earlier Entra
sign-in failures did not count as an application authorization test. A
content collaborator needs the guest invitation and app role, not Azure
DevOps access.

Before publishing the synthetic staging clip, all five signed-out watch and
media routes returned `404`. After the producer published it, the viewer
served the generated JPEG, a distinct 2.7-second silent teaser, and the
8-second film. Both video endpoints returned `206 Partial Content`.
[Task 151](https://dev.azure.com/sequitur-scrum/DaddyNo/_workitems/edit/151)
records the live producer and guest checks.

## Finish Playback, URLs, and Deployment

[PR 27](https://dev.azure.com/sequitur-scrum/DaddyNo/_git/DaddyNo/pullrequest/27)
was reconciled with PR 28's shared branding and squash-merged as `8933e03`
after [build 24](https://dev.azure.com/sequitur-scrum/DaddyNo/_build/results?buildId=24).
This was public playback work, not producer preview generation: Quick Look
autoplays muted when allowed, and both public players frame the actual
video dimensions. Full-film playback stays manual.
[PBI 142](https://dev.azure.com/sequitur-scrum/DaddyNo/_workitems/edit/142)
is Done.

[PR 29](https://dev.azure.com/sequitur-scrum/DaddyNo/_git/DaddyNo/pullrequest/29)
merged as `3220d59`. Projects now open at `/projects/{slug}`, edits stay at
`/projects/{slug}/edit`, and old `/review` bookmarks redirect. The upload form
moved to `/projects/new/upload` so `new` remains a valid slug.
[PBI 160](https://dev.azure.com/sequitur-scrum/DaddyNo/_workitems/edit/160)
is Done.

[PR 30](https://dev.azure.com/sequitur-scrum/DaddyNo/_git/DaddyNo/pullrequest/30)
merged as `5cf8ca5`. PRs still validate only. Successful `main` builds now
deploy that run's tested ZIP to the existing staging app using a staging-scoped
federated identity, separate from the app's managed identity for media storage.
[Build 29](https://dev.azure.com/sequitur-scrum/DaddyNo/_build/results?buildId=29)
was triggered by the merge and deployed without a manual upload. App Service
returned the exact build marker and a healthy `/healthz`, and the shorter
producer URLs were verified live. [PBI 117](https://dev.azure.com/sequitur-scrum/DaddyNo/_workitems/edit/117)
is Done.

## First Approved Film on Staging

The producer published the saved draft of
[*The Uninvited Guests*](https://app-daddyno-x2ez4c5lkdkle.azurewebsites.net/watch/the-uninvited-guests).
Signed-out Edge played the film and resumed after seeking at desktop and
mobile viewport widths. The staging homepage links to it, Quick Look plays
the separate muted teaser when motion is allowed, and the film endpoint
returned `206` for a nonzero byte range. [Task 133](https://dev.azure.com/sequitur-scrum/DaddyNo/_workitems/edit/133)
and [PBI 130](https://dev.azure.com/sequitur-scrum/DaddyNo/_workitems/edit/130)
are Done.

These results are for **staging**. The `daddyno.fun` public-domain cutover
was not performed. Upload progress and keeping **Publish** visible but
disabled while previews prepare were proposed, not shipped.

Previous entry: [0003 - Viewing Experience and Preview Generation](0003-viewing-experience-and-preview-generation.md).
