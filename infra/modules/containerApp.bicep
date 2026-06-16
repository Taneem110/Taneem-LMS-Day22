@description('Azure region')
param location string

@description('Resource name prefix e.g. lms-dev')
param resourcePrefix string

@description('Existing Container Apps environment name')
param containerAppsEnvironmentName string

@description('Container registry login server e.g. lmsdevacr.azurecr.io')
param registryLoginServer string

@description('Container image to run — placeholder until CI/CD is set up')
param containerImage string = 'mcr.microsoft.com/dotnet/samples:aspnetapp'

@description('Key Vault URI e.g. https://lms-dev-kv.vault.azure.net/')
param keyVaultUri string

var appName = '${resourcePrefix}-api'

// Reference the existing Container Apps environment
resource environment 'Microsoft.App/managedEnvironments@2024-03-01' existing = {
  name: containerAppsEnvironmentName
}

// Container App with system-assigned managed identity
resource containerApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: appName
  location: location
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    environmentId: environment.id
    configuration: {
      ingress: {
        external: true
        targetPort: 8080
      }
    }
    template: {
      containers: [
        {
          name: 'lms-api'
          image: containerImage
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          env: [
            {
              name: 'ASPNETCORE_ENVIRONMENT'
              value: 'Production'
            }
          ]
        }
      ]
      scale: {
        minReplicas: 0
        maxReplicas: 3
      }
    }
  }
}

output appName string = containerApp.name
output appUrl string = 'https://${containerApp.properties.configuration.ingress.fqdn}'
output principalId string = containerApp.identity.principalId
