# Azure staging

`main.bicep` targets `rg-daddyno` in West US 2 and creates the Linux B1 app,
private draft and published containers, and `VideoCatalog` table. Storage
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

## Bootstrap staging after the foundation is merged

Use the approved non-production subscription. Select it before running these
commands; do not use the production subscription or add a custom domain.
An authorized operator creates the empty resource group if needed:

```powershell
$group = 'rg-daddyno'
az group create --name $group --location westus2
az deployment group validate --resource-group $group --template-file infra/main.bicep
az deployment group what-if --resource-group $group --template-file infra/main.bicep
```

Run the next block only if validation succeeds and what-if shows the expected
staging resources. Verify that the deployment succeeds and that the outputs
identify the new app and storage account before granting data access:

```powershell
$outputs = az deployment group create --name daddyno-foundation --resource-group $group `
    --template-file infra/main.bicep --query properties.outputs -o json | ConvertFrom-Json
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

For the Razor deployment, create a `daddyno-staging` Azure Pipelines
environment and an Azure Resource Manager service connection using workload
identity federation scoped to `rg-daddyno`. Authorize only the pipeline that
deploys the app. The connection must not be able to grant Azure roles.
