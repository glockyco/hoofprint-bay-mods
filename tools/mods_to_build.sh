#!/usr/bin/env bash
# Prints the mods that GitHub has to build as a JSON list of their folders in mods/.
#
#   mods_to_build.sh tag TAG       the mod that a tag such as grooming-hints-v0.1.0 releases
#   mods_to_build.sh since COMMIT  the mods that changed, or all if something they share changed
set -euo pipefail
cd "$(dirname "$0")/.."
mapfile -t mods < <(cd mods && printf '%s\n' */ | tr -d /)

case $1 in
  tag)
    for mod in "${mods[@]}"; do
      name=$(sed -E 's/([a-z])([A-Z])/\1-\2/g' <<<"$mod" | tr '[:upper:]' '[:lower:]')
      [[ $2 == "$name"-v* ]] && chosen=("$mod")
    done
    [[ -n ${chosen-} ]] || { echo "No mod belongs to the tag $2." >&2; exit 1; }
    ;;
  since)
    chosen=()
    # The first push of a branch has no commit before it.
    if ! git cat-file -e "$2^{commit}" 2>/dev/null; then
      chosen=("${mods[@]}")
    else
      changed=$(git diff --name-only --no-renames "$2...HEAD" -- ':!*.md' ':(exclude,glob)mods/*/docs/**')
      if grep -qv '^mods/' <<<"${changed:-mods/}"; then
        chosen=("${mods[@]}")
      else
        for mod in "${mods[@]}"; do
          if grep -q "^mods/$mod/" <<<"$changed"; then chosen+=("$mod"); fi
        done
      fi
    fi
    ;;
  *)
    echo "Unknown argument: $1" >&2
    exit 1
    ;;
esac
jq -cn '$ARGS.positional' --args -- "${chosen[@]}"
