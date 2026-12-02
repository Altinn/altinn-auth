environment = "at22"
platform_workflow_principal_ids = [
  "7e85f278-b29c-4e3b-a71f-c7e5cac68810", # am-api
  "4c03feec-d610-495a-850e-645282ba25e8", # am init
]
configuration = {
  consent = {
    events_page_size = 5
  }
  core = {
    request_notify_request_approved_in_seconds = 30
    request_notify_request_pending_in_seconds  = 30
    notifications = {
      access_added_notify_in_seconds        = 30
      access_removed_notify_in_seconds      = 30
      request_pending_notify_in_seconds     = 30
      request_reviewed_notify_in_seconds    = 30
      rightholder_added_notify_in_seconds   = 30
      rightholder_removed_notify_in_seconds = 30
      instance_added_notify_in_seconds      = 30
      instance_removed_notify_in_seconds    = 30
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
