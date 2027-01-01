targetScope = 'resourceGroup'

@description('App Service managed identity principal ID from the main deployment outputs.')
param appPrincipalId string

@description('Storage account name from the main deployment outputs.')
param storageAccountName string

var containerNames = ['drafts', 'published']

resource media 'Microsoft.Storage/storageAccounts@2024-01-01' existing = {
  name: storageAccountName
}

resource blobs 'Microsoft.Storage/storageAccounts/blobServices@2024-01-01' existing = {
  parent: media
  name: 'default'
}

resource mediaContainers 'Microsoft.Storage/storageAccounts/blobServices/containers@2024-01-01' existing = [
  for container in containerNames: {
    parent: blobs
    name: container
  }
]

resource tables 'Microsoft.Storage/storageAccounts/tableServices@2024-01-01' existing = {
  parent: media
  name: 'default'
}

resource catalog 'Microsoft.Storage/storageAccounts/tableServices/tables@2024-01-01' existing = {
  parent: tables
  name: 'VideoCatalog'
}

resource blobContributor 'Microsoft.Authorization/roleDefinitions@2022-04-01' existing = {
  scope: subscription()
  name: 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'
}

resource tableContributor 'Microsoft.Authorization/roleDefinitions@2022-04-01' existing = {
  scope: subscription()
  name: '0a9a7e1f-b9d0-4cc4-a60d-0319b160aaa3'
}

resource mediaAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = [
  for i in range(0, length(containerNames)): {
    scope: mediaContainers[i]
    name: guid(mediaContainers[i].id, appPrincipalId, blobContributor.id)
    properties: {
      principalId: appPrincipalId
      principalType: 'ServicePrincipal'
      roleDefinitionId: blobContributor.id
    }
  }
]

resource catalogAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: catalog
  name: guid(catalog.id, appPrincipalId, tableContributor.id)
  properties: {
    principalId: appPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: tableContributor.id
  }
}
