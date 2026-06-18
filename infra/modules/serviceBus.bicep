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

// One queue per domain event type
resource leaveSubmittedQueue 'Microsoft.ServiceBus/namespaces/queues@2024-01-01' = {
  parent: namespace
  name: 'leave-submitted'
  properties: {
    maxDeliveryCount: 5
    lockDuration: 'PT1M'
  }
}

resource managerApprovedQueue 'Microsoft.ServiceBus/namespaces/queues@2024-01-01' = {
  parent: namespace
  name: 'manager-approved'
  properties: {
    maxDeliveryCount: 5
    lockDuration: 'PT1M'
  }
}

resource hrApprovedQueue 'Microsoft.ServiceBus/namespaces/queues@2024-01-01' = {
  parent: namespace
  name: 'hr-approved'
  properties: {
    maxDeliveryCount: 5
    lockDuration: 'PT1M'
  }
}

resource managerRejectedQueue 'Microsoft.ServiceBus/namespaces/queues@2024-01-01' = {
  parent: namespace
  name: 'manager-rejected'
  properties: {
    maxDeliveryCount: 5
    lockDuration: 'PT1M'
  }
}

resource hrRejectedQueue 'Microsoft.ServiceBus/namespaces/queues@2024-01-01' = {
  parent: namespace
  name: 'hr-rejected'
  properties: {
    maxDeliveryCount: 5
    lockDuration: 'PT1M'
  }
}

resource leaveWithdrawnQueue 'Microsoft.ServiceBus/namespaces/queues@2024-01-01' = {
  parent: namespace
  name: 'leave-withdrawn'
  properties: {
    maxDeliveryCount: 5
    lockDuration: 'PT1M'
  }
}

resource leaveCancelledQueue 'Microsoft.ServiceBus/namespaces/queues@2024-01-01' = {
  parent: namespace
  name: 'leave-cancelled'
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
