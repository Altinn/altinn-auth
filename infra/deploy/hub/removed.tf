
# The VPN app registration is no longer managed here. The pipeline identity
# lacks the Entra ID permissions to delete it, so forget it instead.

removed {
  from = azuread_application.vpn

  lifecycle {
    destroy = false
  }
}

removed {
  from = azuread_application_identifier_uri.vpn

  lifecycle {
    destroy = false
  }
}

removed {
  from = azuread_application_pre_authorized.vpn

  lifecycle {
    destroy = false
  }
}

removed {
  from = azuread_service_principal.vpn

  lifecycle {
    destroy = false
  }
}
