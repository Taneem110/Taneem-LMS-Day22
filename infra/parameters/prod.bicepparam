using '../main.bicep'

param environment                  = 'prod'
param containerAppsEnvironmentName = 'cae-52rtnrlidzqie'
param sqlSkuName                   = 'S2'
param serviceBusSku                = 'Standard'
param registrySku                  = 'Standard'
param sqlAdminPassword             = readEnvironmentVariable('SQL_ADMIN_PASSWORD')
