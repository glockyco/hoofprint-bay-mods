#!/usr/bin/env bash
# test_package.sh BEPINEX_ZIP: packs the built mod, BepInEx and the instructions for a test player.
# A second zip updates a test player who has the mod already. It holds only the mod, so that the settings stay.
# The ride log is on in this package. BepInEx keeps its log over several starts and downloads nothing.
set -euo pipefail
loader=$(realpath "$1")
cd "$(dirname "$0")/.."
stage=$(mktemp -d)
update=$(mktemp -d)
trap 'rm -rf "$stage" "$update"' EXIT

dotnet build RidingPrompts.csproj -c Release --nologo -v q
unzip -q "$loader" -d "$stage"
mkdir -p "$stage/BepInEx/plugins/RidingPrompts" "$stage/BepInEx/config"
cp bin/Release/net6.0/RidingPrompts.dll "$stage/BepInEx/plugins/RidingPrompts/"
cp "packaging/How to install.txt" "$stage/"
printf '[Debug]\nRideLog = true\n' >"$stage/BepInEx/config/glockyco.hoofprintbay.ridingprompts.cfg"
printf '[IL2CPP]\nUnityBaseLibrariesSource =\n\n[Logging.Console]\nEnabled = false\n\n[Logging.Disk]\nAppendLog = true\n' >"$stage/BepInEx/config/BepInEx.cfg"
# Windows line endings.
perl -pi -e 's/\r?\n/\r\n/' "$stage/How to install.txt"

mkdir -p "$update/BepInEx/plugins/RidingPrompts"
cp bin/Release/net6.0/RidingPrompts.dll "$update/BepInEx/plugins/RidingPrompts/"
perl -pe 's/\r?\n/\r\n/' "packaging/How to update.txt" >"$update/How to update.txt"

mkdir -p dist
package="$PWD/dist/RidingPrompts-test.zip"
rm -f "$package"
(cd "$stage" && zip -qr -X "$package" .)
echo "$package"

package="$PWD/dist/RidingPrompts-update.zip"
rm -f "$package"
(cd "$update" && zip -qr -X "$package" .)
echo "$package"
