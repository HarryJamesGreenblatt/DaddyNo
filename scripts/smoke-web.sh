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
page=$(curl --fail --silent --show-error --max-time 5 "$url/")
grep -Fq '<h1>Daddy No<span>!</span></h1>' <<< "$page"
curl --fail --silent --show-error --max-time 5 "$url/css/site.css" | grep -Fq 'tune-in'
[[ "$(curl --fail --silent --show-error --max-time 5 -o /dev/null -w '%{content_type}' "$url/images/daddyno-badge.png")" == image/png ]]
echo 'Verified the published landing page, badge, stylesheet, and /healthz.'
