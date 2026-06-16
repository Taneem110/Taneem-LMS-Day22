@description('Azure region')
param location string

@description('Resource name prefix e.g. lms-dev')
param resourcePrefix string

@description('SQL Database SKU — Basic for dev, S2 for prod')
param skuName string

@description('SQL admin login')
param adminLogin string = 'lmsadmin'

@secure()
@description('SQL admin password')
param adminPassword string

var serverName = '${resourcePrefix}-sqlsrv'
var dbName = 'LeaveManagement'

resource sqlServer 'Microsoft.Sql/servers@2023-08-01-preview' = {
  name: serverName
  location: location
  properties: {
    administratorLogin: adminLogin
    administratorLoginPassword: adminPassword
    minimalTlsVersion: '1.2'
  }
}

// Allow Azure services to connect to this SQL server
resource firewallRule 'Microsoft.Sql/servers/firewallRules@2023-08-01-preview' = {
  parent: sqlServer
  name: 'AllowAzureServices'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

resource db 'Microsoft.Sql/servers/databases@2023-08-01-preview' = {
  parent: sqlServer
  name: dbName
  location: location
  sku: {
    name: skuName
  }
  properties: {
    collation: 'SQL_Latin1_General_CP1_CI_AS'
  }
}

output serverName string = sqlServer.name
#disable-next-line outputs-should-not-contain-secrets
output connectionString string = 'Server=tcp:${sqlServer.properties.fullyQualifiedDomainName},1433;Database=${dbName};User Id=${adminLogin};Password=${adminPassword};Encrypt=true;'
