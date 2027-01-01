#!/usr/bin/env bash
set -euo pipefail

worker="${1:?Pass the path to DaddyNo.Media.Worker.dll}"
tmp=$(mktemp -d)
trap 'rm -f "$tmp/source.mp4" "$tmp/short.mp4" "$tmp/black.mp4" "$tmp/poster-copy.jpg" "$tmp/drafts/poster.jpg" "$tmp/drafts/teaser.mp4" "$tmp/short-drafts/poster.jpg" "$tmp/black-drafts/poster.jpg" "$tmp/black-drafts/teaser.mp4"; rmdir "$tmp/drafts" "$tmp/short-drafts" "$tmp/black-drafts" "$tmp" 2>/dev/null || true' EXIT

ffmpeg -nostdin -v error -f lavfi -i 'testsrc2=size=160x90:rate=24' \
  -f lavfi -i 'sine=frequency=440' -t 9 -c:v libx264 -c:a aac "$tmp/source.mp4"
ffmpeg -nostdin -v error -i "$tmp/source.mp4" -t 2 -c copy "$tmp/short.mp4"

dotnet "$worker" "$tmp/source.mp4" "$tmp/drafts"
poster="$tmp/drafts/poster.jpg"
teaser="$tmp/drafts/teaser.mp4"
[[ "$(ffprobe -v error -select_streams v:0 -show_entries stream=codec_name -of csv=p=0 "$poster")" == mjpeg ]]
[[ "$(ffprobe -v error -show_entries stream=codec_name -of csv=p=0 "$teaser")" == h264 ]]
duration=$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$teaser")
awk -v duration="$duration" 'BEGIN { exit !(duration > 2.8 && duration < 3.2) }'

ffmpeg -nostdin -v error -f lavfi -i 'color=c=red:s=160x90' -frames:v 1 -update 1 "$tmp/poster-copy.jpg"
cp "$tmp/poster-copy.jpg" "$poster"
rm "$teaser"
dotnet "$worker" "$tmp/source.mp4" "$tmp/drafts"
cmp "$poster" "$tmp/poster-copy.jpg"
[[ -s "$teaser" ]]

dotnet "$worker" "$tmp/short.mp4" "$tmp/short-drafts"
[[ -s "$tmp/short-drafts/poster.jpg" && ! -e "$tmp/short-drafts/teaser.mp4" ]]
ffmpeg -nostdin -v error -f lavfi -i 'color=c=black:s=160x90:r=24' -t 2 -c:v libx264 "$tmp/black.mp4"
dotnet "$worker" "$tmp/black.mp4" "$tmp/black-drafts"
[[ ! -e "$tmp/black-drafts/poster.jpg" && ! -e "$tmp/black-drafts/teaser.mp4" ]]
echo 'Verified thumbnail, silent short teaser, supplied artwork, still-only short clips, and black-frame fallback.'
