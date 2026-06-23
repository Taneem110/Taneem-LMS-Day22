targetScope = 'resourceGroup'

@description('Environment name — dev or prod')
@allowed(['dev', 'prod'])
param environment string

@description('Azure region for all resources')
param location string = resourceGroup().location

@description('Azure region for SQL Server — Central US accepts new servers when East US does not')
param sqlLocation string = 'centralus'

@description('Short app name used as resource name prefix')
param appName string = 'lms'

@description('Existing Container Apps environment name')
param containerAppsEnvironmentName string

@description('SQL Database SKU — Basic for dev, S2 for prod')
param sqlSkuName string

@description('Service Bus SKU — Basic for dev, Standard for prod')
@allowed(['Basic', 'Standard', 'Premium'])
param serviceBusSku string

@description('Container Registry SKU — Basic for dev, Standard for prod')
@allowed(['Basic', 'Standard', 'Premium'])
param registrySku string

@secure()
@description('SQL admin password')
param sqlAdminPassword string

var resourcePrefix = '${appName}-${environment}'

// Key Vault URI is predictable from the name — avoids circular dependency between api and keyVault
var keyVaultUri = 'https://${resourcePrefix}-kv${substring(uniqueString(subscription().subscriptionId), 0, 6)}${az.environment().suffixes.keyvaultDns}/'

// ── App Insights ──────────────────────────────────────────────────────────────
module appInsights './modules/appInsights.bicep' = {
  name: 'appinsights-deploy'
  params: {
    location: location
    resourcePrefix: resourcePrefix
  }
}

// ── SQL Database ──────────────────────────────────────────────────────────────
module sql './modules/sqlDatabase.bicep' = {
  name: 'sql-deploy'
  params: {
    location: sqlLocation
    resourcePrefix: resourcePrefix
    skuName: sqlSkuName
    adminPassword: sqlAdminPassword
  }
}

// ── Service Bus ───────────────────────────────────────────────────────────────
module serviceBus './modules/serviceBus.bicep' = {
  name: 'servicebus-deploy'
  params: {
    location: location
    resourcePrefix: resourcePrefix
    sku: serviceBusSku
  }
}

// ── Container Registry ────────────────────────────────────────────────────────
module acr './modules/containerRegistry.bicep' = {
  name: 'acr-deploy'
  params: {
    location: location
    resourcePrefix: resourcePrefix
    sku: registrySku
  }
}

// ── Container App (deployed first with placeholder, Key Vault wired after) ────
module api './modules/containerApp.bicep' = {
  name: 'api-deploy'
  params: {
    location: location
    resourcePrefix: resourcePrefix
    containerAppsEnvironmentName: containerAppsEnvironmentName
    registryLoginServer: acr.outputs.loginServer
    keyVaultUri: keyVaultUri
  }
}

// ── AcrPull — Container App Managed Identity can pull images ─────────────────
resource acrPullRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(resourceGroup().id, '7f951dda-4ed3-4680-a7ca-43fe172d538d', '${appName}-${environment}-api')
  scope: resourceGroup()
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '7f951dda-4ed3-4680-a7ca-43fe172d538d')
    principalId: api.outputs.principalId
    principalType: 'ServicePrincipal'
  }
}

// ── Key Vault (needs api principalId to grant access) ────────────────────────
module keyVault './modules/keyVault.bicep' = {
  name: 'keyvault-deploy'
  params: {
    location: location
    resourcePrefix: resourcePrefix
    appPrincipalId: api.outputs.principalId
    sqlConnectionString: sql.outputs.connectionString
    serviceBusConnectionString: serviceBus.outputs.connectionString
    appInsightsConnectionString: appInsights.outputs.connectionString
  }
}

// ── Static Web App (Angular frontend) ────────────────────────────────────────
module staticWebApp './modules/staticWebApp.bicep' = {
  name: 'swa-deploy'
  params: {
    location: location
    resourcePrefix: resourcePrefix
    apiUrl: api.outputs.appUrl
  }
}

// ── Outputs ───────────────────────────────────────────────────────────────────
output apiUrl string = api.outputs.appUrl
output swaUrl string = staticWebApp.outputs.swaUrl
output sqlServerName string = sql.outputs.serverName
output registryLoginServer string = acr.outputs.loginServer
output keyVaultName string = keyVault.outputs.keyVaultName
