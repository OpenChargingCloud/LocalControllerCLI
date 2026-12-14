#!/bin/bash
#
# Pull and build the solution at its pinned submodule commits.
# Pass --latest to advance every submodule to the tip of its master branch
# instead of keeping the pinned gitlinks.
#
# Nothing has to be fetched by hand first. The ISO 15118 repository is a
# submodule here, but nothing in this solution builds any of it, so ISO's
# schemas are not needed; the TypeScript and SASS compilers the libraries pin
# are installed by "npm ci" on the first build, and the OCPP stylesheets are
# compiled by the build rather than by hand.

set -e

cd "$(dirname "$0")"

git pull --ff-only
git submodule update --init --recursive

if [ "${1:-}" = "--latest" ]; then
    git submodule foreach git checkout master
    git submodule foreach git pull --ff-only
fi

#dotnet build LocalControllerCLI.slnx --configuration Release
dotnet build LocalControllerCLI.slnx
