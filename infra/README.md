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
check the job log. It does not need an Azure service connection.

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

For the Razor deployment, create a `daddyno` Azure Pipelines
environment and a `sc-daddyno` Azure Resource Manager service connection using workload
identity federation scoped to `rg-daddyno`. Authorize only the pipeline that
deploys the app. The connection must not be able to grant Azure roles.
