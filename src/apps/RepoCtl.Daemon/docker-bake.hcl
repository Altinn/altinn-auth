variable "TAG" {
  default = "latest"
}

group "default" {
  targets = ["build"]
}

target "build" {
  contexts = {
    aspnet-builder = "target:aspnet-builder"
    aspnet-runtime = "target:aspnet-runtime"
  }

  dockerfile = "src/apps/RepoCtl.Daemon/containers/Dockerfile"
  platforms  = ["linux/amd64"]
  tags       = ["ghcr.io/altinn/altinn-auth/repoctl-daemon:${TAG}"]
}

target "aspnet-builder" {
  dockerfile = "containers/Dockerfile.aspnet-builder"
}

target "aspnet-runtime" {
  dockerfile = "containers/Dockerfile.aspnet-runtime"
}
