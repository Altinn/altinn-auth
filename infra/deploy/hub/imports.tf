# Feature flags that already exist in the App Configuration store but are
# missing from state. Import them instead of creating them, so their current
# enabled state is kept. Delete this file once an apply has imported them.

locals {
  feature_flag_imports = {
    "AccessManagement.Enduser.ConnectionsChangeInfo"           = ["at22", "at23", "at24", "prod", "tt02", "yt01"]
    "AccessManagement.Maskinporten.ValidateScopePrefixWithApi" = ["at22", "tt02"]
  }

  feature_flag_import_ids = merge([
    for name, envs in local.feature_flag_imports : {
      for env in envs : "${name}|${env}" => { name = name, env = env }
    }
  ]...)
}

import {
  for_each = local.feature_flag_import_ids

  to = module.access_management_feature_flags[each.value.name].azurerm_app_configuration_feature.flags[each.value.env]
  id = "https://${azurerm_app_configuration.app_configuration.name}.azconfig.io/kv/.appconfig.featureflag%2F${each.value.name}?label=${each.value.env}-access-management"
}
