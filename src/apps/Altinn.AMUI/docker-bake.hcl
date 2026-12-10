# Nothing in altinn-auth builds this image yet. The default group is empty, so
# `repoctl vertical containers build` builds nothing here. The target is still defined,
# because `docker buildx bake --push` fails on a file that has no targets.

variable "TAG" {
  default = "latest"
}

group "default" {
  targets = []
}

target "amui" {
  dockerfile = "src/apps/Altinn.AMUI/Dockerfile"
  platforms  = ["linux/amd64"]
  tags       = ["ghcr.io/altinn/altinn-auth/amui:${TAG}"]
}
