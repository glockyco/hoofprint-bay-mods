#!/usr/bin/env bash
# nexus_package.sh TAG FOLDER : packs FOLDER/MOD.dll of a release for Nexus Mods, so that players unzip it into the
# game folder, and prints what the upload needs as GitHub step outputs.
set -euo pipefail
cd "$(dirname "$0")/.."
tag=$1 folder=$(cd "$2" && pwd)
mod=$(tools/mods_to_build.sh tag "$tag" | jq -r '.[0]')
version=${tag##*-v}
title=$(sed -E 's/([a-z])([A-Z])/\1 \2/g' <<<"$mod")

mkdir -p "$folder/BepInEx/plugins/$mod"
cp "$folder/$mod.dll" "$folder/BepInEx/plugins/$mod/"
(cd "$folder" && zip -qr "$mod-$version.zip" BepInEx)

echo "zip=$folder/$mod-$version.zip"
echo "version=$version"
echo "title=$title $version"
jq -er '"file=\(.file)\nmod=\(.mod)"' "mods/$mod/nexus.json"
# Nexus Mods makes a list of the changelog, with one line for each entry.
echo "changelog<<END_OF_CHANGELOG"
awk -v heading="## $version" '$0 == heading { on = 1; next } /^## / { on = 0 } on && NF' "mods/$mod/CHANGELOG.md" | sed 's/^- //'
echo "END_OF_CHANGELOG"
