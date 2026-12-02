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
  features {}
}


provider "azurerm" {
  alias           = "hub"
  subscription_id = var.hub_subscription_id
  features {}
}

locals {
  hub_suffix                = lower("${var.organization}${var.product_name}${var.instance}hub")
  hub_resource_group_name   = lower("rg${local.hub_suffix}")
  spoke_suffix              = lower("${var.organization}${var.product_name}${var.instance}${var.environment}")
  spoke_resource_group_name = lower("rg${local.spoke_suffix}")
  suffix                    = lower("${var.organization}${var.product_name}${var.name}${var.instance}${var.environment}")
  conf_json                 = jsondecode(file(local.conf_json_path))
  conf_json_path            = abspath("${path.module}/../conf.json")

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

module "rbac_platform_app" {
  source       = "../../../../infra/modules/rbac"
  principal_id = each.value
  hub_suffix   = local.hub_suffix
  spoke_suffix = local.spoke_suffix

  use_app_configuration = true

  providers = {
    azurerm.hub = azurerm.hub
  }

  for_each = toset(var.platform_workflow_principal_ids)
}

module "appsettings" {
  source     = "../../../../infra/modules/appsettings"
  hub_suffix = local.hub_suffix

  labels = {
    "${var.environment}-access-management" = {
      values = merge({
        "Consent:EventsPageSize"                      = { value = tostring(var.configuration.consent.events_page_size) }
        "Core:Request:NotifyRequestApprovedInSeconds" = { value = tostring(var.configuration.core.request_notify_request_approved_in_seconds) } # Deprecated
        "Core:Request:NotifyRequestPendingInSeconds"  = { value = tostring(var.configuration.core.request_notify_request_pending_in_seconds) }  # Deprecated

        "Core:Notifications:RequestReviewedNotifyInSeconds"    = { value = tostring(var.configuration.core.notifications.request_reviewed_notify_in_seconds) }
        "Core:Notifications:RequestPendingNotifyInSeconds"     = { value = tostring(var.configuration.core.notifications.request_pending_notify_in_seconds) }
        "Core:Notifications:RightholderAddedNotifyInSeconds"   = { value = tostring(var.configuration.core.notifications.rightholder_added_notify_in_seconds) }
        "Core:Notifications:RightholderRemovedNotifyInSeconds" = { value = tostring(var.configuration.core.notifications.rightholder_removed_notify_in_seconds) }
        "Core:Notifications:AccessAddedNotifyInSeconds"        = { value = tostring(var.configuration.core.notifications.access_added_notify_in_seconds) }
        "Core:Notifications:AccessRemovedNotifyInSeconds"      = { value = tostring(var.configuration.core.notifications.access_removed_notify_in_seconds) }
        "Core:Notifications:InstanceAddedNotifyInSeconds"      = { value = tostring(var.configuration.core.notifications.instance_added_notify_in_seconds) }
        "Core:Notifications:InstanceRemovedNotifyInSeconds"    = { value = tostring(var.configuration.core.notifications.instance_removed_notify_in_seconds) }
        },
        {
          for kv in flatten([
            for orgnumber, packages in var.configuration.serviceowner_delegation.package_whitelist :
            [
              for i, package in packages :
              {
                key   = "ServiceOwnerDelegation:PackageWhitelist:${orgnumber}:${i}"
                value = package
              }
            ]
          ]) : kv.key => { value = kv.value }
      })
    }
  }

  providers = {
    azurerm.hub = azurerm.hub
  }
}
