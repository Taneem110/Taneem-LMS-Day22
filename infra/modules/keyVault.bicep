@description('Azure region')
param location string

@description('Resource name prefix e.g. lms-dev')
param resourcePrefix string

@description('Object ID of the Container App managed identity — to grant read access')
param appPrincipalId string

@secure()
@description('SQL connection string to store as a secret')
param sqlConnectionString string

@secure()
@description('Service Bus connection string to store as a secret')
param serviceBusConnectionString string

@description('App Insights connection string to store as a secret')
param appInsightsConnectionString string

// Key Vault names are globally unique — append subscription-scoped hash to avoid collisions
var keyVaultName = '${resourcePrefix}-kv${substring(uniqueString(subscription().subscriptionId), 0, 6)}'

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: keyVaultName
  location: location
  properties: {
    sku: {
      family: 'A'
      name: 'standard'
    }
    tenantId: subscription().tenantId
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 7
  }
}

// Grant Container App identity permission to read secrets
resource secretsReaderRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(keyVault.id, appPrincipalId, 'secrets-reader')
  scope: keyVault
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '4633458b-17de-408a-b874-0445c86b69e6')
    principalId: appPrincipalId
    principalType: 'ServicePrincipal'
  }
}

resource sqlSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'SqlConnectionString'
  properties: {
    value: sqlConnectionString
  }
}

resource serviceBusSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'ServiceBusConnectionString'
  properties: {
    value: serviceBusConnectionString
  }
}

resource appInsightsSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'AppInsightsConnectionString'
  properties: {
    value: appInsightsConnectionString
  }
}

output keyVaultName string = keyVault.name
output keyVaultUri string = keyVault.properties.vaultUri
output sqlSecretUri string = sqlSecret.properties.secretUri
output serviceBusSecretUri string = serviceBusSecret.properties.secretUri
output appInsightsSecretUri string = appInsightsSecret.properties.secretUri
