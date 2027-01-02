# 0003 - Viewing Experience and Preview Generation

**December 31, 2026 (Pacific)**

## Restore the Original Channel

The first Razor preview used the deployed **Stand by** scaffold as its visual
starting point. The owner caught the mismatch: the standalone HTML mockup was
the design baseline, not the placeholder. We recovered it and ported its CRT
badge animation, neon `.fun`, broadcast stripe, illustrated hero, and responsive
filterable lineup into shared Razor views and static assets. The original five
sample titles returned to the local preview. The samples use generated footage,
not the launch film.

[PR 25](https://dev.azure.com/sequitur-scrum/DaddyNo/_git/DaddyNo/pullrequest/25)
squash-merged as `3a1d202` after [build 10](https://dev.azure.com/sequitur-scrum/DaddyNo/_build/results?buildId=10)
passed. The same work separated the [public video service](../../src/DaddyNo.Video)
from the Razor views and Azure storage adapters. The video service gates catalog
and playback requests; the dedicated media endpoint reads only from the private
`published` container and delegates MP4 byte ranges to ASP.NET Core.

The rendered badge originally returned an empty HTTP 200 in the local preview
because the linked PNG was outside `wwwroot`. Moving the unchanged PNG into
the web root fixed the masthead and favicon. Both tests and publish smoke now
follow the badge URL Razor actually renders.

## Give Quick Look and Watch Different Jobs

The first modal reused the full-film player, so the owner could see essentially
the same experience twice. [PR 26](https://dev.azure.com/sequitur-scrum/DaddyNo/_git/DaddyNo/pullrequest/26)
made the modal a quick look: artwork, synopsis, and an optional distinct teaser.
**Watch full film** opens `/watch/{slug}`. If there is no teaser, the still and
synopsis remain useful; the modal never falls back to playing the full film.
The separate poster and teaser routes use the same publication gate as the film.

The [media worker](../../src/DaddyNo.Media.Worker) prepares missing assets out
of the web request. It skips near-black frames for the JPEG, generates a short
silent excerpt when the source is long enough, and leaves supplied assets alone.
The owner chose to keep FFmpeg and FFprobe as subprocesses in the .NET worker:
a fluent wrapper still runs those binaries, and in-process bindings add native
library deployment and lower-level codec work. For now the
[publishing runbook](../../infra/README.md#publish-the-first-web-copy) invokes
the worker on an approved web export; nothing is triggered by upload yet.
Hosted [build 14](https://dev.azure.com/sequitur-scrum/DaddyNo/_build/results?buildId=14)
passed the HTTP, FFmpeg, and packaged-app smoke checks. PR 26 squash-merged as
`a54d8b5`, with Azure Repos and GitHub `main` synchronized.

## Playback Follow-up and Launch Handoff

In the local preview, the teaser was present but waited for a Play click.
[PBI 142](https://dev.azure.com/sequitur-scrum/DaddyNo/_workitems/edit/142)
starts eligible teasers muted when the modal opens, while retaining manual
controls and respecting reduced motion. The full watch page still waits for
the viewer. *Echo Chamber* is intentionally portrait; both players now take
their framing from the loaded video's display dimensions. The catalog flag
is only a hint before playback metadata is available.

Edge verified that a teaser starts on opening, stays paused under reduced
motion, and uses a 9:16 frame even when the catalog incorrectly says landscape.
The full watch page preserved the same portrait framing without autoplay.
All 11 local HTTP tests and the published-app smoke test passed.

These iterations were verified with local samples and PR builds, not deployed
to the development host or `daddyno.fun`. The next launch step is to deploy the
approved build, publish only the approved web-ready export of *The Uninvited
Guests* and its reviewed previews, and verify signed-out playback and seeking
on desktop and mobile ([Task 133](https://dev.azure.com/sequitur-scrum/DaddyNo/_workitems/edit/133)).
The federated deploy connection ([PBI 117](https://dev.azure.com/sequitur-scrum/DaddyNo/_workitems/edit/117)),
public DNS binding, and producer upload automation remain separate.

Previous entry: [0002 - Azure Deployment and Build Validation](0002-azure-deployment-and-build-validation.md).
