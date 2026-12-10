#!/usr/bin/env bash
# Prints the Azure Container Apps settings of an app vertical as one line of JSON, or nothing
# when its conf.json has no containerApp section. deploy-container-apps-test.yml and
# deploy-container-app-release.yml use it, see .github/actions/deploy-apps/README.md.
#
# Usage: container-app-config.sh <vertical-dir> <short-slug>
set -euo pipefail

if [[ $# -ne 2 ]]; then
  echo "Usage: $0 <vertical-dir> <short-slug>" >&2
  exit 2
fi

conf="$1/conf.json"
short_slug="$2"

if [[ "$(jq '.containerApp != null' "$conf")" != true ]]; then
  exit 0
fi

# Both deploys would write records with the task deploy to <shortSlug>/<environment>, and
# flux-deployment-status.yml completes the newest one, so it could complete the wrong one.
if [[ -d "$1/manifests" ]]; then
  echo "::error::$conf has a containerApp section, but the app also has manifests/ for Flux. Keep one of them." >&2
  exit 1
fi

# The prefix of the app's variables in the GitHub environments apps/<environment> is its short
# slug in upper case, with - replaced by _, for example AMUI. Without testEnvironments, an app
# goes to the same test environments as the Flux apps.
jq -c --arg app "$short_slug" '
  .containerApp
  | if (.image | type) != "string" or (.container | type) != "string" then
      error("containerApp in conf.json needs the strings image and container")
    elif (.appConfiguration // false | type) != "boolean" then
      error("containerApp.appConfiguration in conf.json must be true or false")
    elif (.testEnvironments // [] | type) != "array"
      or any(.testEnvironments[]?; if type == "string" then test("^[a-z0-9]+$") | not else true end) then
      error("containerApp.testEnvironments in conf.json must be a list of environment names such as at22")
    else
      {
        app: $app,
        prefix: ($app | ascii_upcase | gsub("-"; "_")),
        image: .image,
        container: .container,
        appConfiguration: (.appConfiguration // false),
        testEnvironments: (.testEnvironments // ["at22", "at23", "yt01"])
      }
    end
' "$conf"
