# ci.yml builds and pushes this image with `repoctl vertical containers build` when the
# vertical's tests pass, tagged with the commit. release-container-app.yml builds it the same
# way for a release, tagged v<version>. containerApp in conf.json deploys it to Azure
# Container Apps.

variable "TAG" {
  default = "latest"
}

group "default" {
  targets = ["amui"]
}

target "amui" {
  dockerfile = "src/apps/Altinn.AMUI/Dockerfile"
  platforms  = ["linux/amd64"]
  tags       = ["ghcr.io/altinn/altinn-auth/amui:${TAG}"]
}
