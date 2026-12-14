terraform {
  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "4.81.0"
    }
    static = {
      source  = "tiwood/static"
      version = "0.1.0"
    }
    time = {
      source  = "hashicorp/time"
      version = "0.14.2"
    }
  }

  backend "azurerm" {
    use_azuread_auth = true
  }
}

provider "azurerm" {
  features {
  }
}

provider "azurerm" {
  alias           = "hub"
  subscription_id = var.hub_subscription_id
  features {
  }
}

locals {
  hub_suffix              = lower("${var.organization}${var.product_name}${var.instance}hub")
  hub_resource_group_name = lower("rg${local.hub_suffix}")

  spoke_suffix              = lower("${var.organization}${var.product_name}${var.instance}${var.environment}")
  spoke_resource_group_name = lower("rg${local.spoke_suffix}")

  suffix         = lower("${var.organization}${var.product_name}${var.name}${var.instance}${var.environment}")
  conf_json      = jsondecode(file(local.conf_json_path))
  conf_json_path = abspath("${path.module}/../conf.json")

  reg_federate_storage_account_name = lower("st${var.organization}${var.product_name}reg${var.instance}")

  default_tags = {
    ProductName = var.product_name
    Environment = var.environment
    Instance    = "001"
    Name        = var.name
    CreatedAt   = try(static_data.static.output.created_at, timestamp())
  }
}

data "azurerm_client_config" "current" {}

resource "static_data" "static" {
  data = {
    created_at = formatdate("EEEE, DD-MMM-YY hh:mm:ss ZZZ", "2018-01-02T23:12:01Z")
  }

  lifecycle {
    ignore_changes = [data]
  }
}

data "azurerm_subnet" "postgres" {
  name                 = "Postgres"
  virtual_network_name = "vnetss${local.spoke_suffix}"
  resource_group_name  = local.spoke_resource_group_name
}

data "azurerm_subnet" "default" {
  name                 = "Default"
  virtual_network_name = "vnetds${local.spoke_suffix}"
  resource_group_name  = local.spoke_resource_group_name
}

data "azurerm_user_assigned_identity" "admin" {
  name                = "mipgsqladmin${local.spoke_suffix}"
  resource_group_name = local.spoke_resource_group_name
}

resource "azurerm_resource_group" "register" {
  name     = "rg${local.suffix}"
  location = "norwayeast"
  tags     = merge({}, local.default_tags)
}

resource "azurerm_user_assigned_identity" "register" {
  name                = "mi${local.suffix}"
  location            = azurerm_resource_group.register.location
  resource_group_name = azurerm_resource_group.register.name
  tags                = merge({}, local.default_tags)
}

# resource "azurerm_federated_identity_credential" "aks_federation" {
#   name                = "Aks"
#   resource_group_name = azurerm_resource_group.register.name
#   parent_id           = azurerm_user_assigned_identity.register.id
#   audience            = ["api://AzureADTokenExchange"]
#   subject             = "system:serviceaccount:${each.value.namespace}:${each.value.service_account}"
#   issuer              = each.value.issuer_url
#   for_each            = { for federation in var.aks_federation : federation.issuer_url => federation }
# }

# Should be removed once migrated from Platform AKS to Authorization AKS cluster
module "rbac_platform_app" {
  source                = "../../../../infra/modules/rbac"
  principal_id          = each.value
  hub_suffix            = local.hub_suffix
  spoke_suffix          = local.spoke_suffix
  use_app_configuration = true
  use_masstransit       = true
  use_lease             = false
  providers = {
    azurerm.hub = azurerm.hub
  }

  for_each = toset(var.platform_workflow_principal_ids)
}

module "rbac" {
  source                = "../../../../infra/modules/rbac"
  principal_id          = azurerm_user_assigned_identity.register.principal_id
  hub_suffix            = local.hub_suffix
  spoke_suffix          = local.spoke_suffix
  use_app_configuration = true
  use_masstransit       = true
  use_lease             = false
  providers = {
    azurerm.hub = azurerm.hub
  }
}

module "key_vault" {
  source              = "../../../../infra/modules/key_vault"
  name                = "reg"
  hub_suffix          = local.hub_suffix
  hub_subscription_id = var.hub_subscription_id
  resource_group_name = azurerm_resource_group.register.name
  suffix              = local.spoke_suffix
  subnet_id           = data.azurerm_subnet.default.id
  key_vault_roles = concat([
    {
      operation_id         = "grant_pgsqlrv_administrator"
      principal_id         = data.azurerm_user_assigned_identity.admin.principal_id
      role_definition_name = "Key Vault Administrator"
    },
    {
      operation_id         = "grant_deploy_app_administrator"
      principal_id         = var.deploy_app_principal_id
      role_definition_name = "Key Vault Administrator"
    },
    {
      operation_id         = "grant_register_app_secret_user"
      principal_id         = azurerm_user_assigned_identity.register.principal_id
      role_definition_name = "Key Vault Secrets User"
    }
    ],
    [
      for rbac in var.key_vault_rbac :
      {
        operation_id         = "grant_${rbac.id}_${replace(lower(rbac.rolename), " ", "_")}"
        principal_id         = rbac.id
        role_definition_name = rbac.rolename
      }
    ],
    [
      for principal_id in var.platform_workflow_principal_ids :
      {
        operation_id         = "grant_register_platform_app_secret_user_${principal_id}"
        principal_id         = principal_id
        role_definition_name = "Key Vault Secrets User"
      }
  ])
}

data "azurerm_key_vault_secret" "postgres_migration" {
  key_vault_id = module.key_vault.id
  name         = "db-${module.postgres_server.name}-${local.conf_json.database.prefix}-migrator"
  depends_on   = [null_resource.bootstrap_database]
}

data "azurerm_key_vault_secret" "postgres_app" {
  key_vault_id = module.key_vault.id
  name         = "db-${module.postgres_server.name}-${local.conf_json.database.prefix}-app"
  depends_on   = [null_resource.bootstrap_database]
}

data "azurerm_key_vault_secret" "register_maskinporten_jwk" {
  count        = var.features.maskinporten ? 1 : 0
  key_vault_id = module.key_vault.id
  name         = "maskinporten-register-jwk"
}

data "azurerm_key_vault_secret" "ccr_client_password_hash" {
  for_each     = var.config.ccr.clients
  key_vault_id = module.key_vault.id
  name         = each.value.password
}

data "azurerm_storage_account" "ccr_federate_storage_account" {
  # this should always exist - keeping for_each for backwards compatibility
  for_each = toset([local.reg_federate_storage_account_name])

  name                = each.value
  resource_group_name = local.hub_resource_group_name

  provider = azurerm.hub
}

data "azurerm_storage_queue" "ccr_federate_source" {
  for_each = (
    var.config.ccr.federate.enable && var.config.ccr.federate.source != null
    ? toset([var.config.ccr.federate.source.queue])
    : toset([])
  )

  name = each.value
  storage_account_id = data.azurerm_storage_account.ccr_federate_storage_account[
    local.reg_federate_storage_account_name
  ].id

  provider = azurerm.hub
}

resource "azurerm_role_assignment" "ccr_federate_queue_reader" {
  for_each = (
    var.config.ccr.federate.enable && var.config.ccr.federate.source != null
    ? toset(var.platform_workflow_principal_ids)
    : toset([])
  )

  scope                = data.azurerm_storage_queue.ccr_federate_source[var.config.ccr.federate.source.queue].id
  principal_id         = each.value
  role_definition_name = "Storage Queue Data Message Processor"

  provider = azurerm.hub
}

data "azurerm_storage_queue" "ccr_federate_source_poison" {
  for_each = (
    var.config.ccr.federate.enable && var.config.ccr.federate.source != null
    ? toset([var.config.ccr.federate.source.poison])
    : toset([])
  )

  name = each.value
  storage_account_id = data.azurerm_storage_account.ccr_federate_storage_account[
    local.reg_federate_storage_account_name
  ].id

  provider = azurerm.hub
}

resource "azurerm_role_assignment" "ccr_federate_poison_writer" {
  for_each = (
    var.config.ccr.federate.enable && var.config.ccr.federate.source != null
    ? toset(var.platform_workflow_principal_ids)
    : toset([])
  )

  scope                = data.azurerm_storage_queue.ccr_federate_source_poison[var.config.ccr.federate.source.poison].id
  principal_id         = each.value
  role_definition_name = "Storage Queue Data Message Sender"

  provider = azurerm.hub
}

data "azurerm_storage_queue" "ccr_federate_target" {
  for_each = (
    var.config.ccr.federate.enable
    ? toset(var.config.ccr.federate.targets)
    : toset([])
  )

  name = each.value
  storage_account_id = data.azurerm_storage_account.ccr_federate_storage_account[
    local.reg_federate_storage_account_name
  ].id

  provider = azurerm.hub
}

resource "azurerm_role_assignment" "ccr_federate_queue_writer" {
  for_each = (
    var.config.ccr.federate.enable
    ? {
      for assignment in setproduct(toset(var.config.ccr.federate.targets), toset(var.platform_workflow_principal_ids)) :
      "${assignment[0]}:${assignment[1]}" => {
        queue        = assignment[0]
        principal_id = assignment[1]
      }
    }
    : {}
  )

  scope                = data.azurerm_storage_queue.ccr_federate_target[each.value.queue].id
  principal_id         = each.value.principal_id
  role_definition_name = "Storage Queue Data Message Sender"

  provider = azurerm.hub
}

module "appsettings" {
  source     = "../../../../infra/modules/appsettings"
  hub_suffix = local.hub_suffix

  labels = {
    "${var.environment}-register" = {
      values = merge(
        {
          "Altinn:MassTransit:register:AzureServiceBus:Endpoint" = { value = "sb://sb${local.spoke_suffix}.servicebus.windows.net" }
          "A2PartyImport:BridgeApiEndpoint"                      = { value = var.sbl_endpoint }

          // features
          "Altinn:register:Party:CreatePartyId" = { value = var.features.party.create_party_id || var.features.party_import.npr.enable }

          "Altinn:register:PartyImport:A2:Enable"                = { value = var.features.a2_party_import.parties }
          "Altinn:register:PartyImport:A2:PartyUserId:Enable"    = { value = var.features.a2_party_import.user_ids }
          "Altinn:register:PartyImport:A2:Profiles:Enable"       = { value = var.features.a2_party_import.profiles }
          "Altinn:register:PartyImport:SystemUsers:Enable"       = { value = var.features.party_import.system_users }
          "Altinn:register:PartyImport:Npr:Guardianships:Enable" = { value = var.features.party_import.npr.guardianships }
          "Altinn:register:PartyImport:Npr:Enable"               = { value = var.features.party_import.npr.enable }
          "Altinn:register:PartyImport:Sire:Enrich"              = { value = var.features.party_import.sire.enable && var.features.party_import.sire.enrich }
          "Altinn:register:PartyImport:Sire:Listen"              = { value = var.features.party_import.sire.enable && var.features.party_import.sire.listen }
          "Altinn:register:PartyImport:Ccr:Enable"               = { value = var.config.ccr.flatfiles.enable }

          "Altinn:register:Ccr:Update:Enabled" = { value = var.features.ccr_proxy.enable }
          "Altinn:register:Ccr:Update:Record"  = { value = var.features.ccr_proxy.record }
          "Altinn:register:Ccr:Update:Process" = { value = var.features.ccr_proxy.process }

          // config
          "Altinn:register:PartyImport:A2:MaxDbSizeInGib" = { value = var.config.a2_party_import.max_db_size_in_gib }

          // services
          "Services:altinn-authentication:http" = { value = "http://altinn-authentication.default.svc.cluster.local/" }

          // api sources default
          "Altinn:register:ApiSource:Default" = { value = var.config.api_source.default }
        },
        // api sources endpoints
        {
          for key, value in var.config.api_source.endpoints :
          "Altinn:register:ApiSource:Endpoints:${key}" => { value = value }
        },
        var.features.maskinporten ? {
          // maskinporten config
          "Altinn:MaskinPorten:Clients:register-freg:ClientId" = { value = var.config.maskinporten.client_id }
          "Altinn:MaskinPorten:Clients:register-freg:Scope"    = { value = var.config.maskinporten.scope }
        } : {},
        // ccr client config
        {
          for client_key, client in var.config.ccr.clients :
          "Altinn:register:Ccr:Clients:${client_key}:Federate" => { value = client.federate }
        },
        merge([
          for client_key, client in var.config.ccr.clients : {
            for network_index, network_value in client.networks :
            "Altinn:register:Ccr:Clients:${client_key}:AllowedSourceNetworks:${network_index}" => { value = network_value }
          }
        ]...),
        // ccr federation config
        var.config.ccr.federate.enable ? merge(
          {
            "Altinn:register:Ccr:Federate:Enable"             = { value = true }
            "Altinn:register:Ccr:Federate:StorageAccountName" = { value = local.reg_federate_storage_account_name }
          },
          {
            for index, target in var.config.ccr.federate.targets :
            "Altinn:register:Ccr:Federate:Targets:${index}:QueueName" => { value = target }
          },
          var.config.ccr.federate.source != null ? {
            "Altinn:register:Ccr:Federate:Source:QueueName"       = { value = var.config.ccr.federate.source.queue }
            "Altinn:register:Ccr:Federate:Source:PoisonQueueName" = { value = var.config.ccr.federate.source.poison }
          } : {}
        ) : {},
      )

      vault_references = merge(
        {
          "Altinn:Npgsql:register:ConnectionString"         = { vault_key_reference = data.azurerm_key_vault_secret.postgres_app.versionless_id }
          "Altinn:Npgsql:register:Migrate:ConnectionString" = { vault_key_reference = data.azurerm_key_vault_secret.postgres_migration.versionless_id }
        },
        var.features.maskinporten ? {
          "Altinn:MaskinPorten:Clients:register-freg:Key" = { vault_key_reference = data.azurerm_key_vault_secret.register_maskinporten_jwk[0].versionless_id }
        } : {},
        {
          for client_key, client in var.config.ccr.clients :
          "Altinn:register:Ccr:Clients:${client_key}:PasswordHash" => { vault_key_reference = data.azurerm_key_vault_secret.ccr_client_password_hash[client_key].versionless_id }
        },
        // ccr flatfiles local config
        var.config.ccr.flatfiles.local != null ? {
          "Altinn:register:PartyImport:Ccr:Sftp:Host"       = { vault_key_reference = resource.azurerm_key_vault_secret.ccr_flatfile_local_host["local"].versionless_id }
          "Altinn:register:PartyImport:Ccr:Sftp:User"       = { vault_key_reference = resource.azurerm_key_vault_secret.ccr_flatfile_local_user["local"].versionless_id }
          "Altinn:register:PartyImport:Ccr:Sftp:Password"   = { vault_key_reference = resource.azurerm_key_vault_secret.ccr_flatfile_local_pass["local"].versionless_id }
          "Altinn:register:PartyImport:Ccr:Sftp:RemotePath" = { vault_key_reference = resource.azurerm_key_vault_secret.ccr_flatfile_local_path["local"].versionless_id }
        } : {},
        // ccr flatfiles remote config
        var.config.ccr.flatfiles.remote != null ? {
          "Altinn:register:PartyImport:Ccr:Sftp:Host"       = { vault_key_reference = data.azurerm_key_vault_secret.ccr_flatfile_remote_host["remote"].versionless_id }
          "Altinn:register:PartyImport:Ccr:Sftp:User"       = { vault_key_reference = data.azurerm_key_vault_secret.ccr_flatfile_remote_user["remote"].versionless_id }
          "Altinn:register:PartyImport:Ccr:Sftp:Password"   = { vault_key_reference = data.azurerm_key_vault_secret.ccr_flatfile_remote_pass["remote"].versionless_id }
          "Altinn:register:PartyImport:Ccr:Sftp:RemotePath" = { vault_key_reference = data.azurerm_key_vault_secret.ccr_flatfile_remote_path["remote"].versionless_id }
        } : {},
      )
    }
  }

  providers = {
    azurerm.hub = azurerm.hub
  }
}

module "postgres_server" {
  source              = "../../../../infra/modules/postgres"
  suffix              = local.suffix
  resource_group_name = azurerm_resource_group.register.name
  location            = "norwayeast"

  hub_suffix = local.hub_suffix

  subnet_id                = data.azurerm_subnet.postgres.id
  postgres_version         = var.db_postgres_version
  use_pgbouncer            = var.use_pgbouncer
  enable_high_availability = var.enable_high_availability
  configurations = {
    "azure.extensions" : "HSTORE,CITEXT"
    "max_locks_per_transaction" : "4096"
  }

  storage_tier = var.db_storage_tier
  compute_sku  = var.db_compute_sku

  entraid_admins = [
    {
      principal_id   = data.azurerm_user_assigned_identity.admin.principal_id
      principal_name = data.azurerm_user_assigned_identity.admin.name
      principal_type = "ServicePrincipal"
    }
  ]

  providers = {
    azurerm.hub = azurerm.hub
  }
}

resource "null_resource" "bootstrap_database" {
  triggers = {
    ts = timestamp()
  }

  depends_on = [module.postgres_server]
  provisioner "local-exec" {
    working_dir = "../../../tools/Altinn.Authorization.Cli/src/Altinn.Authorization.Cli"
    command     = <<EOT
      dotnet run -- db bootstrap ${local.conf_json_path} \
        --max-pool-size=${var.db_max_pool_size} \
        --tenant-id=${data.azurerm_client_config.current.tenant_id} \
        --principal-name=${data.azurerm_user_assigned_identity.admin.name} \
        --server-resource-group=${azurerm_resource_group.register.name} \
        --server-subscription=${data.azurerm_client_config.current.subscription_id} \
        --server-name=${module.postgres_server.name} \
        --kv-resource-group=${azurerm_resource_group.register.name} \
        --kv-subscription=${data.azurerm_client_config.current.subscription_id} \
        --kv-name=${module.key_vault.name} \
        --use-pgbouncer=${var.use_pgbouncer}
  EOT
  }
}
