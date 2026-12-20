#!/usr/bin/env bash
set -euo pipefail

# Regenerate every file derived from specs/openapi.yaml with NSwag (backend and Blazor front client), then post-process the enums.
# Usage: ./scripts/generate-api.sh   (needs `dotnet tool restore` once)
#
# The generated files (src/*/Generated/*.g.cs, src/HouseFlow.Web/Api/Generated/ApiClient.g.cs) are COMMITTED: the Docker
# images have no nswag tool and publish with -p:SkipNswagGeneration=true. The api-codegen-drift job of .github/workflows/pr.yml runs this script and fails
# when the result differs from what is committed, so the contract and the generated code cannot drift apart.
#
# The MSBuild targets (GenerateContracts / GenerateControllers / GenerateApiClient) run the same nswag configuration and the same
# post-processing; keep the regular expression below identical to the one of the PostProcessGeneratedEnums task.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT_DIR="$(dirname "$SCRIPT_DIR")"

cd "$ROOT_DIR"

# NSwag writes [EnumMember(Value = @"up_to_date")], which System.Text.Json ignores (it would write "Up_to_date").
# Replace it with the attribute System.Text.Json honours (.NET 9+).
postprocess_enums() {
  local file="$1" tmp
  tmp="$(mktemp)"
  sed -E 's/System\.Runtime\.Serialization\.EnumMember\(Value = @"([^"]*)"\)/System.Text.Json.Serialization.JsonStringEnumMemberName("\1")/g' "$file" > "$tmp"
  cat "$tmp" > "$file"
  rm -f "$tmp"
}

shopt -s nullglob
configs=(nswag-*.json)
if [ "${#configs[@]}" -eq 0 ]; then
  echo "No nswag-*.json found in $ROOT_DIR" >&2
  exit 1
fi

for config in "${configs[@]}"; do
  echo "Generating from $config..."
  dotnet nswag run "$config"
  # Every output declared by the configuration ("output": "<path>" ; "output": null is the in-memory document).
  while IFS= read -r output; do
    echo "  post-processing $output"
    postprocess_enums "$output"
  done < <(grep -oE '"output": *"[^"]+"' "$config" | sed -E 's/.*: *"([^"]+)"/\1/')
done

echo "Code generation complete."
