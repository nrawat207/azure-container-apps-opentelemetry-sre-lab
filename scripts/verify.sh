#!/usr/bin/env bash
# Quality gate for the lab. Runs every gate and exits non-zero if any gate fails.
# Gates whose inputs do not exist yet are reported as SKIPPED, never as PASSED.
set -uo pipefail
cd "$(dirname "$0")/.."

declare -a names=()
declare -a statuses=()

record() { names+=("$1"); statuses+=("$2"); }

run_gate() {
  local name="$1"; shift
  echo "== $name"
  if "$@"; then record "$name" PASSED; else record "$name" FAILED; fi
}

skip_gate() {
  echo "== $1"
  echo "SKIPPED: $2"
  record "$1" "SKIPPED ($2)"
}

run_gate "dotnet format" dotnet format SreLab.sln --verify-no-changes

run_gate "dotnet build (warnings as errors)" dotnet build SreLab.sln -c Release -warnaserror --nologo

if [ -n "$(find tests -name '*.csproj' 2>/dev/null)" ]; then
  run_gate "dotnet test" dotnet test SreLab.sln -c Release --nologo
else
  skip_gate "dotnet test" "no test projects under tests/"
fi

if [ -f infra/main.bicep ]; then
  bicep_gate() { az bicep build --file infra/main.bicep --stdout >/dev/null && az bicep lint --file infra/main.bicep; }
  run_gate "bicep build and lint" bicep_gate
else
  skip_gate "bicep build and lint" "infra/main.bicep not present yet"
fi

if [ -f docker-compose.yml ]; then
  run_gate "docker compose config" docker compose -f docker-compose.yml config --quiet
else
  skip_gate "docker compose config" "docker-compose.yml not present yet"
fi

scan_gate() {
  local paths=()
  for p in src tests infra scripts; do [ -e "$p" ] && paths+=("$p"); done
  [ ${#paths[@]} -eq 0 ] && return 0
  local hits
  hits=$(grep -rInE 'TODO|NotImplementedException|AccountKey=|SharedAccessKey=|left as an exercise' "${paths[@]}" \
    --exclude-dir=bin --exclude-dir=obj --exclude='verify.*' 2>/dev/null)
  if [ -n "$hits" ]; then echo "$hits"; return 1; fi
  return 0
}
run_gate "secret and stub scan" scan_gate

echo
echo "== Summary"
failed=0
for i in "${!names[@]}"; do
  printf '%-40s %s\n' "${names[$i]}" "${statuses[$i]}"
  [ "${statuses[$i]}" = FAILED ] && failed=1
done
exit $failed
