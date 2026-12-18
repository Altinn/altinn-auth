environment = "at23"
platform_workflow_principal_ids = [
  "8e6903ec-9028-4712-9721-c0c3d83db691", # dis: am-api
  "c7320b9c-5877-4c0c-89b0-d34205c79eed", # dis: am-ffb
  "d67a4560-b59c-48ec-87fb-b2f725422ffb"  # dis: am-init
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
