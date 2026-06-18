@description('Azure region')
param location string

@description('Resource name prefix e.g. lms-dev')
param resourcePrefix string

@description('ACR SKU — Basic for dev, Standard for prod')
@allowed(['Basic', 'Standard', 'Premium'])
param sku string

// ACR name must be alphanumeric only — no dashes, suffix ensures global uniqueness
var registryName = '${replace(resourcePrefix, '-', '')}${substring(uniqueString(resourceGroup().id), 0, 6)}'

resource registry 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: registryName
  location: location
  sku: {
    name: sku
  }
  properties: {
    adminUserEnabled: false
  }
}

output registryName string = registry.name
output loginServer string = registry.properties.loginServer
output registryId string = registry.id
