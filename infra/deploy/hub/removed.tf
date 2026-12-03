# The VPN client certificates were stored in storage account staltinnauth001hub,
# which has been deleted manually. Forget the blobs instead of destroying them:
# the provider cannot delete (or even read) a blob whose account no longer exists.
# These blocks can be deleted once an apply has removed the blobs from state.

removed {
  from = azurerm_storage_blob.client_pfx_cert

  lifecycle {
    destroy = false
  }
}

removed {
  from = azurerm_storage_blob.client_pem_cert

  lifecycle {
    destroy = false
  }
}

removed {
  from = azurerm_storage_blob.client_key_cert

  lifecycle {
    destroy = false
  }
}
