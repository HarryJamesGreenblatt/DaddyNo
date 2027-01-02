# 0005 - Producer Review and Categories

**January 1, 2027 (Pacific)**

## Let the Review Page Fit the Project

Reviewing *The Uninvited Guests* as a **Commercial** made the old producer
labels feel off: **Full film** named a format, while **Quick Look** named a
public feature. [PR 32](https://dev.azure.com/sequitur-scrum/DaddyNo/_git/DaddyNo/pullrequest/32)
merged as `07dd66f` and renamed the producer controls and panel headings to
**Full** and **Preview**. The full upload and teaser still use the same
playback routes. Public Quick Look kept its name and behavior.
[PBI 165](https://dev.azure.com/sequitur-scrum/DaddyNo/_workitems/edit/165)
and [Task 166](https://dev.azure.com/sequitur-scrum/DaddyNo/_workitems/edit/166) are Done.

[PR 33](https://dev.azure.com/sequitur-scrum/DaddyNo/_git/DaddyNo/pullrequest/33)
merged as `6561603`. It changed the redundant **Media preview** heading to
**Content** and centered the back arrow beside **All projects**. The other
producer back links use the same decorative arrow. Local Edge checks measured
the alignment at 375px and 1280px.

The same [category list](../../src/DaddyNo.Video/VideoCategories.cs) now drives
the producer forms and public filters: **Film, Show, Sketch, Commercial,
Experiment, Instructional**. Show and Instructional are new; existing keys
stay put. For example, a saved `short` project now displays as **Film** and
still matches that filter without a data migration. Watch URLs are unchanged.
The producer and viewer integration run passed 23 tests, including the
commercial review, the new categories, and the existing film key.
[PBI 167](https://dev.azure.com/sequitur-scrum/DaddyNo/_workitems/edit/167)
and [Tasks 168](https://dev.azure.com/sequitur-scrum/DaddyNo/_workitems/edit/168)
and [169](https://dev.azure.com/sequitur-scrum/DaddyNo/_workitems/edit/169) are Done.

## What Slowed Validation

The first attempt of [build 32](https://dev.azure.com/sequitur-scrum/DaddyNo/_build/results?buildId=32)
spent over three minutes refreshing Ubuntu apt indexes and was still
downloading FFmpeg dependencies when canceled. The preview smoke test had
not started. Hosted runners install FFmpeg and FFprobe when missing; that
setup is separate from the App Service runtime. Retrying the same approved
commit passed without bypassing validation or changing the pipeline.
[Build 34](https://dev.azure.com/sequitur-scrum/DaddyNo/_build/results?buildId=34)
validated PR 33 before it merged.

## What Reached Staging

The automatic staging runs for both merges passed:
[build 33](https://dev.azure.com/sequitur-scrum/DaddyNo/_build/results?buildId=33)
for the labels and [build 35](https://dev.azure.com/sequitur-scrum/DaddyNo/_build/results?buildId=35)
for the final review and categories. The live staging app served the exact
build 35 revision and a healthy `/healthz`. The signed-out lineup showed all
six filters in order and still linked to *The Uninvited Guests*. Neither PR
changed public-domain routing.

Previous entry: [0004 - Producer Portal and Staging Rollout](0004-producer-portal-and-staging-rollout.md).
