#!/usr/bin/env bash
set -euo pipefail

cd "${1:?Pass the dotnet publish output directory}"
url="${DADDYNO_SMOKE_URL:-http://127.0.0.1:5080}"
log=$(mktemp)
dotnet DaddyNo.Web.dll --urls "$url" > "$log" 2>&1 &
server=$!
trap 'status=$?; kill "$server" 2>/dev/null || true; wait "$server" 2>/dev/null || true; if (( status != 0 )); then cat "$log"; fi; rm -f "$log"; exit "$status"' EXIT

for attempt in {1..30}; do
  if health=$(curl --fail --silent --max-time 2 "$url/healthz") && [[ "$health" == Healthy ]]; then
    break
  fi
  kill -0 "$server"
  sleep 1
done
[[ "$health" == Healthy ]]
if [[ -n "${BUILD_BUILDID:-}" ]]; then
  [[ "$(curl --fail --silent --max-time 5 "$url/build-$BUILD_BUILDID.txt")" == "$BUILD_SOURCEVERSION" ]]
fi
page=$(curl --fail --silent --show-error --max-time 5 "$url/")
grep -Fq '<span class="wordmark">daddyno<span>.fun</span></span>' <<< "$page"
grep -Fq '<h1 id="feature-title">Stand by</h1>' <<< "$page"
brand_css=$(sed -nE 's@.*href="(/brand-assets/brand[^"]*\.css)".*@\1@p' <<< "$page")
brand_js=$(sed -nE 's@.*src="(/brand-assets/brand[^"]*\.js)".*@\1@p' <<< "$page")
[[ -n "$brand_css" && -n "$brand_js" ]]
curl --fail --silent --show-error --max-time 5 -o /dev/null "$url/css/site.css"
curl --fail --silent --show-error --max-time 5 "$url$brand_css" | grep -Fq 'badge-crt'
curl --fail --silent --show-error --max-time 5 -o /dev/null "$url$brand_js"
curl --fail --silent --show-error --max-time 5 -o /dev/null "$url/js/site.js"
badge_path=$(sed -nE 's@.*<img [^>]*src="(/images/[^"]+)".*@\1@p' <<< "$page")
badge_info=$(curl --fail --silent --show-error --max-time 5 -o /dev/null -w '%{content_type} %{size_download}' "$url$badge_path")
[[ "$badge_info" =~ ^image/png[[:space:]][1-9][0-9]*$ ]]
echo 'Verified the published channel shell, badge, stylesheet, script, and /healthz.'
