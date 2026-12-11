environment             = "tt02"
deploy_app_principal_id = "a9585a64-20f0-4d18-aba6-9930f92b809c" # GitHub: altinn/altinn-auth - Prod
platform_workflow_principal_ids = [
  "1f5bc37d-3a69-4fbb-b2f2-c1da190cd0d2", # altinn-access-management-app-tt02-aks01
  "7df20147-fff7-4c9b-a28d-07a0005687d3"  # altinn-access-management-app-tt02-aks02
]
configuration = {
  core = {
    request_notify_request_approved_in_seconds = 600
    request_notify_request_pending_in_seconds  = 960
    notifications = {
      access_added_notify_in_seconds        = 960
      access_removed_notify_in_seconds      = 600
      request_pending_notify_in_seconds     = 960
      request_reviewed_notify_in_seconds    = 600
      rightholder_added_notify_in_seconds   = 120
      rightholder_removed_notify_in_seconds = 120
      instance_added_notify_in_seconds      = 960
      instance_removed_notify_in_seconds    = 960
    }
  }
  serviceowner_delegation = {
    package_whitelist = {
      "974761076" = [ # SKATTEETATEN
        "innbygger-skatteforhold-privatpersoner"
      ]
      "991825827" = [ # DIGDIR
        "innbygger-stotte-tilskudd",
        "teknisk-samhandling-digdir"
      ]
    }
  }
}

