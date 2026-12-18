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
  default = "accessmgmt"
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

variable "platform_workflow_principal_ids" {
  type    = list(string)
  default = []
}

variable "configuration" {
  type = object({
    consent = optional(object({
      events_page_size = optional(number, 100)
    }), {})
    core = optional(object({
      request_notify_request_approved_in_seconds = optional(number, 60 * 15) # Deprecated
      request_notify_request_pending_in_seconds  = optional(number, 60 * 15) # Deprecated

      notifications = optional(object({
        request_reviewed_notify_in_seconds    = optional(number, 60 * 15)
        request_pending_notify_in_seconds     = optional(number, 60 * 15)
        rightholder_added_notify_in_seconds   = optional(number, 60 * 15)
        rightholder_removed_notify_in_seconds = optional(number, 60 * 15)
        access_added_notify_in_seconds        = optional(number, 60 * 15)
        access_removed_notify_in_seconds      = optional(number, 60 * 15)
        instance_added_notify_in_seconds      = optional(number, 60 * 15)
        instance_removed_notify_in_seconds    = optional(number, 60 * 15)
      }), {})
    }), {})
    serviceowner_delegation = optional(object({
      package_whitelist = optional(map(list(string)), {})
    }), {})
  })
  default = {}
}

