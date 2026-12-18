environment                     = "yt01"
platform_workflow_principal_ids = []
configuration = {
  consent = {
    events_page_size = 1000
  }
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
