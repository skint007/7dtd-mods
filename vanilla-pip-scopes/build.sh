#!/usr/bin/env bash
set -euo pipefail

mod_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
game_dir="${1:-${SEVEN_DAYS_TO_DIE:-}}"

if [[ -z "$game_dir" ]]; then
  echo "Usage: $0 /path/to/7-days-to-die"
  echo "You can also set SEVEN_DAYS_TO_DIE."
  exit 2
fi

dotnet build "$mod_dir/Harmony/VanillaPipScopes.csproj" \
  --configuration Release \
  --property:GameDir="$game_dir"

cp "$mod_dir/Harmony/bin/Release/VanillaPipScopes.dll" "$mod_dir/VanillaPipScopes.dll"
echo "Built $mod_dir/VanillaPipScopes.dll"
