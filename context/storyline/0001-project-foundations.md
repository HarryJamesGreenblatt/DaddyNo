# 0001 - Project Foundations

**December 30, 2026**

## From Prototype to Project

Daddy No! is a short-form motion media portfolio: fake commercials, comedy
sketches, and odd little films. The public site should feel like a late-night
channel without pretending to have an endless catalog: one featured spot, a
curated lineup, and a shareable watch page for each production.

The standalone HTML mockup established the yellow-and-red badge, CRT turn-on,
and monospace `.fun` neon sign. It uses sample stills, not playable media, and
has not been added to the repository. `daddyno.fun` was registered for the
public site. `producer.daddyno.fun` was selected for the private dashboard.

## Repository Baseline

- `sequitur-scrum/DaddyNo` is a private Azure DevOps project on the same
  `sequitur-scrum Scrum` process as SpeakerSplitter. Azure Repos is the source
  of truth and the only place to open PRs.
- [GitHub](https://github.com/HarryJamesGreenblatt/DaddyNo) is the public
  mirror. Local `main` tracks `ado/main`; `git push origin main` sends the
  merged branch to both remotes.
- The [initial commit](https://github.com/HarryJamesGreenblatt/DaddyNo/commit/6d937d3949f2ca997b10ae8d673941c2c5e18765)
  seeded the README. The [first ADO PR](https://dev.azure.com/sequitur-scrum/DaddyNo/_git/DaddyNo/pullrequest/20)
  added the [square badge](../../src/DaddyNo.Web/wwwroot/images/daddyno-badge.png) and squash-merged as
  `83848e2`. Both remotes were verified at that commit, and the source branch
  was removed. The ADO project avatar is separate from the README badge.
- For future PRs, leave them open for the owner's explicit approval. Opening a
  PR does not authorize merge or auto-complete. After approval, squash-merge
  in ADO, remove the source branch, and sync the GitHub mirror.

## Launch Direction, Not Yet Deployed

The current direction is ASP.NET Core Razor Pages on Azure App Service,
reusing the prototype's HTML, CSS, and JavaScript. Viewers need no account.
The producer dashboard would use Microsoft Entra ID to authorize invited
editors to upload, preview, and publish without a code release. Azure
Pipelines is the intended code deployment path; the GitHub mirror is not a
second production deployer.

*The Uninvited Guests* is the intended launch spot. Keep Studios masters and
review cuts private; publish only web-ready copies to separate Azure Blob
Storage for playback. The site, authentication, storage, CI/CD, and domain
bindings are not yet deployed.
