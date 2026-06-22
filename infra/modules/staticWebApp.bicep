@description('Azure region for the Static Web App')
param location string

@description('Resource name prefix e.g. lms-dev')
param resourcePrefix string

@description('Backend API URL to expose as an app setting')
param apiUrl string

resource swa 'Microsoft.Web/staticSites@2023-01-01' = {
  name: '${resourcePrefix}-swa'
  location: location
  sku: {
    name: 'Free'
    tier: 'Free'
  }
  properties: {
    buildProperties: {
      appLocation: '/'
      outputLocation: 'dist/leave-management-ui/browser'
    }
  }
}

resource swaAppSettings 'Microsoft.Web/staticSites/config@2023-01-01' = {
  parent: swa
  name: 'appsettings'
  properties: {
    BACKEND_URL: apiUrl
  }
}

output swaUrl string = 'https://${swa.properties.defaultHostname}'
output swaName string = swa.name
