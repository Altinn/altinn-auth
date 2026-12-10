variable "organization" {
  type    = string
  default = "altinn"
}

variable "product_name" {
  type    = string
  default = "auth"
}

variable "name" {
  type    = string
  default = "register"
}

variable "instance" {
  type    = string
  default = "001"
}

variable "environment" {
  type = string
}

variable "hub_subscription_id" {
  type    = string
  default = "01de49cb-48ef-4494-bc9d-b9e19a90bcd5"
}

variable "deploy_app_principal_id" {
  type = string
}

variable "aks_federation" {
  type = list(object({
    issuer_url      = string
    namespace       = string
    service_account = string
  }))
}

variable "platform_workflow_principal_ids" {
  type    = list(string)
  default = []
}

variable "db_max_pool_size" {
  type    = number
  default = 4
}

variable "db_compute_sku" {
  type = string
}

variable "db_storage_tier" {
  type    = string
  default = "P10"
}

variable "db_postgres_version" {
  type    = string
  default = "16"
}

variable "sbl_endpoint" {
  type = string
}

variable "use_pgbouncer" {
  type    = bool
  default = false
}

variable "enable_high_availability" {
  type    = bool
  default = false
}

variable "key_vault_rbac" {
  type = list(object({
    id       = string
    rolename = string
  }))

  default = []
}

variable "features" {
  type = object({
    maskinporten = optional(bool, false),

    party = optional(object({
      create_party_id = optional(bool, false)
    }), {})

    a2_party_import = optional(object({
      parties  = optional(bool, false),
      user_ids = optional(bool, false),
      profiles = optional(bool, false),
    }), {})

    party_import = optional(object({
      system_users = optional(bool, false),
      npr = optional(object({
        # note: this also gates whether the "CreatePartyId" feature flag is applied, since NPR import requires the ability to create parties.
        enable = optional(bool, false),

        # legacy - remove after A2 is fully decommissioned
        guardianships = optional(bool, false),
      }), {})
      sire = optional(object({
        # gates the other two
        enable = optional(bool, false)

        # whether to listen to SIRE events (requires "CreatePartyId" to be enabled as well)
        listen = optional(bool, false)

        # whether to enrich SIRE organizations with data from SIRE during party import
        enrich = optional(bool, true)
      }), {})
    }), {})

    ccr_proxy = optional(object({
      enable  = optional(bool, false)
      record  = optional(bool, false)
      process = optional(bool, false)
    }), {})
  })
  default = {}
}

variable "config" {
  type = object({
    a2_party_import = optional(object({
      max_db_size_in_gib = optional(number, 20)
    }), {})

    maskinporten = optional(object({
      client_id = string
      scope     = string
    }))

    api_source = optional(object({
      default = optional(string, "a2")

      endpoints = optional(map(string), {})
    }), {})

    ccr = optional(object({
      clients = optional(map(object({   # map key is username
        password = string               # key vault secret name
        networks = list(string)         # whitelist of CIDR ranges allowed to use this client
        federate = optional(bool, true) # whether to federate ccr updates that arrive from this client to other environments
      })), {})

      flatfiles = optional(object({
        enable = optional(bool, false)
        local = optional(object({
          user      = string
          container = string
        }))
        remote = optional(object({
          host = string # key-vault reference
          user = string # key-vault reference
          pass = string # key-vault reference
          path = string # key-vault reference
          port = optional(number, 22)
        }))
      }), {})

      federate = optional(object({
        enable  = optional(bool, false),
        targets = optional(list(string), []) # list of environments to federate ccr updates to
        source = optional(object({
          queue  = string
          poison = string
        }))
      }), {})
    }), {})
  })
  default = {}
}
