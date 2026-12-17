variable "TAG" {
  default = "latest"
}

group "default" {
  targets = ["audit-log"]
}

target "audit-log" {
  dockerfile = "src/apps/Altinn.AuditLog/Dockerfile"
  platforms  = ["linux/amd64"]
  tags       = ["ghcr.io/altinn/altinn-auth/audit-log:${TAG}"]
  args = {
    SOURCE_REVISION_ID = TAG
  }
}
