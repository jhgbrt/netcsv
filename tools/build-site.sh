#!/usr/bin/env bash
# Builds the documentation site: publishes the playground into <output>/playground, then builds the pages from docs/
# with Net.Code.Csv.Site, which checks every link, including the links into the playground, and gives the playground
# the site header. Fails when the publish or a link fails. Needs no workload. Usage, from the repository root:
#
#   tools/build-site.sh [output folder, default _site]
set -euo pipefail

output="${1:-_site}"

# The latest version of Net.Code.Csv on nuget.org, shown on the site and put in place of {{version}} in the pages.
# release.yml builds the site again once nuget.org serves a new version. SITE_VERSION overrides it (offline).
version="${SITE_VERSION:-$(curl -fsS --retry 3 https://api.nuget.org/v3-flatcontainer/net.code.csv/index.json | grep -o '"[^"]*"' | tail -1 | tr -d '"')}"
[ -n "$version" ] || { echo "No version of Net.Code.Csv found on nuget.org." >&2; exit 1; }

mkdir -p "$output"

# The playground: the Blazor WebAssembly app, published into <output>/playground. Its base href is relative, so it
# works under any path.
publish=$(mktemp -d)
dotnet publish Net.Code.Csv.Playground/Net.Code.Csv.Playground.csproj -c Release -v q -nologo --output "$publish"
rm -rf "$output/playground"
mv "$publish/wwwroot" "$output/playground"
rm -rf "$publish"

dotnet run --project Net.Code.Csv.Site/Net.Code.Csv.Site.csproj -c Release -- docs "$output" --keep playground --version "$version"
