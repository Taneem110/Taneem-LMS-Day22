@description('Azure region')
param location string

@description('Resource name prefix e.g. lms-dev')
param resourcePrefix string

@description('Service Bus SKU — Basic for dev, Standard for prod')
@allowed(['Basic', 'Standard', 'Premium'])
param sku string

var namespaceName = '${resourcePrefix}-bus'

resource namespace 'Microsoft.ServiceBus/namespaces@2024-01-01' = {
  name: namespaceName
  location: location
  sku: {
    name: sku
  }
}

// Single topic — all domain events fan out to subscribers
resource leaveEventsTopic 'Microsoft.ServiceBus/namespaces/topics@2024-01-01' = {
  parent: namespace
  name: 'leave-events'
  properties: {
    maxMessageSizeInKilobytes: 256
    supportOrdering: true
  }
}

// Approval module subscription — records manager/HR approval and rejection
resource approvalSubscription 'Microsoft.ServiceBus/namespaces/topics/subscriptions@2024-01-01' = {
  parent: leaveEventsTopic
  name: 'approval'
  properties: {
    maxDeliveryCount: 5
    lockDuration: 'PT1M'
  }
}

// Notifications module subscription — sends alerts for all event types
resource notificationsSubscription 'Microsoft.ServiceBus/namespaces/topics/subscriptions@2024-01-01' = {
  parent: leaveEventsTopic
  name: 'notifications'
  properties: {
    maxDeliveryCount: 5
    lockDuration: 'PT1M'
  }
}

// Shared access rule — gives the API permission to send and listen
resource authRule 'Microsoft.ServiceBus/namespaces/authorizationRules@2024-01-01' = {
  parent: namespace
  name: 'lms-api'
  properties: {
    rights: ['Send', 'Listen']
  }
}

output namespaceName string = namespace.name
#disable-next-line outputs-should-not-contain-secrets
output connectionString string = authRule.listKeys().primaryConnectionString
