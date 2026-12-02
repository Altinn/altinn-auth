environment                     = "at24"
platform_workflow_principal_ids = []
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
