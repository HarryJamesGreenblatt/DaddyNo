#!/usr/bin/env bash
set -euo pipefail

group=rg-daddyno
app=${DADDYNO_STAGING_APP:?Set DaddyNoStagingApp on the pipeline}
package=${DADDYNO_PACKAGE:?Expected the web-app artifact from this run}
build_id=${BUILD_BUILDID:?Expected an Azure Pipelines build ID}
revision=${BUILD_SOURCEVERSION:?Expected an Azure Pipelines source revision}
[[ "$app" =~ ^app-daddyno-[a-z0-9]+$ && "$build_id" =~ ^[0-9]+$ && "$revision" =~ ^[0-9a-f]{40}$ ]]
[[ "$(unzip -p "$package" "wwwroot/build-$build_id.txt")" == "$revision" ]]

hostname=$(az webapp show --resource-group "$group" --name "$app" --query defaultHostName -o tsv)
[[ "$hostname" == "$app.azurewebsites.net" ]]
url="https://$hostname"

if ! az webapp deploy --resource-group "$group" --name "$app" --src-path "$package" \
    --type zip --async true --track-status false --restart true --output none; then
    # SCM can return an error after accepting the ZIP; verify the exact run before failing or retrying.
    echo 'Deployment submission returned an error; checking whether App Service accepted this build.'
fi

for attempt in {1..36}; do
    if served=$(curl --fail --silent --max-time 5 "$url/build-$build_id.txt") &&
        [[ "$served" == "$revision" ]] &&
        health=$(curl --fail --silent --max-time 5 "$url/healthz") && [[ "$health" == Healthy ]]; then
        echo "App Service is healthy and serving build $build_id ($revision)."
        exit 0
    fi
    sleep 5
done

echo "App Service did not serve healthy build $build_id ($revision)." >&2
exit 1
