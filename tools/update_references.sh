#!/usr/bin/env bash
# update_references.sh GAME_FOLDER: makes the files in lib/ again after a game update.
# They hold only the names of the game's public classes and members, so that the mod can be built without
# the game. Start the game with BepInEx once after the update, because that writes the files read here.
set -euo pipefail
interop=$(realpath "$1/BepInEx/interop")
cd "$(dirname "$0")/.."

dotnet tool restore
for file in lib/*.dll; do
  dotnet refasmer --public --omit-non-api-members true --output "$file" "$interop/$(basename "$file")"
done
