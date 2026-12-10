#!/usr/bin/env bash
# SouqSharm tools (inside the tools container). Single source of truth for the verification steps; the PowerShell
# scripts in scripts/ only start containers and call this.
#
#   souq-tools migrations   add InitialCreate (if missing) for every DbContext, pending-model check, SQL scripts,
#                           and when SOUQ_TEMP_DB is set: update twice (2nd must be a no-op) + migrations list
#   souq-tools test         full test suite (Testcontainers through the mounted Docker socket)
#   souq-tools verify       dotnet format --verify-no-changes + vulnerable packages
#   souq-tools update-db    apply every DbContext's migrations to the main compose database ($POSTGRES_DB)
#   souq-tools migrations-add <Name>
#                           add migration <Name> to every DbContext whose model has pending changes, copy it back
#   souq-tools upgrade-check  on SOUQ_TEMP_DB: the previous release (each InitialCreate; platform absent) -> latest
#                           -> second update is a no-op (upgrade path of an existing database)
#   souq-tools seed         on SOUQ_TEMP_DB: latest migrations, then the first-admin seed twice (second creates nobody)
#   souq-tools shell        interactive shell in the working copy
#
# Sources are copied from /src to /work without bin/obj (no clash with Visual Studio's Windows builds, and fast Linux
# I/O). Only results go back to /src: the Migrations folders and .kmg/temp/*.
set -uo pipefail

SRC=/src/SouqSharm-BackEnd/SouqSharm
WORK=/work/SouqSharm
OUT=/src/.kmg/temp
SOLUTION=SouqSharm.slnx

# Context | project (relative to the backend folder) | migrations folder inside the project
CONTEXTS=(
  "AccountsDbContext|src/Modules/Identity/SouqSharm.Identity.Infrastructure|Persistence/Migrations"
  "NotificationCenterDbContext|src/SharedServices/NotificationCenter/SouqSharm.SharedServices.NotificationCenter.Infrastructure|Persistence/Migrations"
  "AuditDbContext|src/SharedKernel/SouqSharm.SharedKernel.Infrastructure|Auditing/Migrations"
  "PlatformSettingsDbContext|src/SharedKernel/SouqSharm.SharedKernel.Infrastructure|Settings/Migrations"
  "StorageDbContext|src/SharedServices/Storage/SouqSharm.SharedServices.Storage.Infrastructure|Persistence/Migrations"
  "StoresDbContext|src/Modules/Stores/SouqSharm.Stores.Infrastructure|Persistence/Migrations"
  "ListingsDbContext|src/Modules/Listings/SouqSharm.Listings.Infrastructure|Persistence/Migrations"
  "ReviewsDbContext|src/Modules/Reviews/SouqSharm.Reviews.Infrastructure|Persistence/Migrations"
  "CommerceDbContext|src/Modules/Commerce/SouqSharm.Commerce.Infrastructure|Persistence/Migrations"
  "BookablesDbContext|src/Modules/Bookables/SouqSharm.Bookables.Infrastructure|Persistence/Migrations"
)

FAILED=0
SUMMARY=()

step() {
  local name=$1; shift
  echo; echo "=== STEP: $name"
  "$@"; local code=$?
  echo "=== EXIT [$name]: $code"
  SUMMARY+=("$(printf '%-62s %s' "$name" "$([ $code -eq 0 ] && echo OK || echo "FAIL (exit $code)")")")
  [ $code -eq 0 ] || FAILED=1
  return $code
}

finish() {
  echo; echo "=== SUMMARY"
  printf '%s\n' "${SUMMARY[@]}"
  [ $FAILED -eq 0 ] && echo "RESULT: OK" || echo "RESULT: FAILED"
  exit $FAILED
}

sync_sources() {
  rm -rf /work && mkdir -p /work/SouqSharm
  tar -C "$SRC" --exclude=bin --exclude=obj --exclude=.vs --exclude=TestResults -cf - . | tar -C "$WORK" -xf -
}

restore() {
  cd "$WORK" || return 1
  echo "SDK: $(dotnet --version) (global.json: $(grep -o '"version"[^,]*' global.json))"
  dotnet tool restore && dotnet restore "$SOLUTION"
}

build() { (cd "$WORK" && dotnet build "$SOLUTION" -c Debug --no-restore -nologo -v minimal); }

ef() { (cd "$WORK" && dotnet ef "$@"); }

prepare() {
  mkdir -p "$OUT"
  step "copy sources to the container" sync_sources || finish
  step "restore (tools + packages)" restore || finish
  step "build" build || finish
}

cmd_migrations() {
  prepare
  local entry ctx proj dir
  for entry in "${CONTEXTS[@]}"; do
    IFS='|' read -r ctx proj dir <<<"$entry"
    if ls "$WORK/$proj/$dir"/*_InitialCreate.cs >/dev/null 2>&1; then
      echo; echo "=== $ctx: InitialCreate already exists, not added again"
    else
      step "migrations add InitialCreate $ctx" ef migrations add InitialCreate --context "$ctx" --project "$proj" --startup-project "$proj" --output-dir "$dir"
    fi
  done

  for entry in "${CONTEXTS[@]}"; do
    IFS='|' read -r ctx proj dir <<<"$entry"
    step "no pending model changes $ctx" ef migrations has-pending-model-changes --context "$ctx" --project "$proj" --startup-project "$proj"
  done

  mkdir -p "$OUT/migrations-sql"
  for entry in "${CONTEXTS[@]}"; do
    IFS='|' read -r ctx proj dir <<<"$entry"
    step "SQL script $ctx -> .kmg/temp/migrations-sql/$ctx.sql" ef migrations script --context "$ctx" --project "$proj" --startup-project "$proj" --output "$OUT/migrations-sql/$ctx.sql"
  done

  # Generated files back to the repository (only the Migrations folders).
  for entry in "${CONTEXTS[@]}"; do
    IFS='|' read -r ctx proj dir <<<"$entry"
    if [ -d "$WORK/$proj/$dir" ]; then
      mkdir -p "$SRC/$proj/$dir" && cp -a "$WORK/$proj/$dir/." "$SRC/$proj/$dir/"
      echo "copied $proj/$dir"
    fi
  done

  if [ -n "${SOUQ_TEMP_DB:-}" ]; then
    case "$SOUQ_TEMP_DB" in
      souqsharm_migcheck_*) ;;
      *) echo "Refusing to touch database '$SOUQ_TEMP_DB' (only souqsharm_migcheck_* temporary databases)."; FAILED=1; finish ;;
    esac
    local conn="Host=${POSTGRES_HOST};Port=5432;Database=${SOUQ_TEMP_DB};Username=${POSTGRES_USER};Password=${POSTGRES_PASSWORD}"

    for entry in "${CONTEXTS[@]}"; do
      IFS='|' read -r ctx proj dir <<<"$entry"
      step "database update #1 $ctx" ef database update --context "$ctx" --project "$proj" --startup-project "$proj" --connection "$conn"
    done

    for entry in "${CONTEXTS[@]}"; do
      IFS='|' read -r ctx proj dir <<<"$entry"
      step "database update #2 is a no-op $ctx" update_is_noop "$ctx" "$proj" "$conn"
    done

    for entry in "${CONTEXTS[@]}"; do
      IFS='|' read -r ctx proj dir <<<"$entry"
      step "migrations list $ctx" ef migrations list --context "$ctx" --project "$proj" --startup-project "$proj" --connection "$conn" --no-build
    done
  else
    echo; echo "=== SOUQ_TEMP_DB not set: database steps skipped (scripts/docker-migrations.ps1 sets it)."
  fi
  finish
}

# EF prints "No migrations were applied. The database is already up to date." when there is nothing to do.
update_is_noop() {
  local ctx=$1 proj=$2 conn=$3 output
  output=$(ef database update --context "$ctx" --project "$proj" --startup-project "$proj" --connection "$conn" --no-build 2>&1)
  local code=$?
  echo "$output"
  [ $code -eq 0 ] || return $code
  echo "$output" | grep -qiE 'No migrations were applied|already up to date' || { echo "Second update applied something."; return 1; }
}

temp_db_conn() {
  case "${SOUQ_TEMP_DB:-}" in
    souqsharm_migcheck_*) ;;
    *) echo "Refusing to touch database '${SOUQ_TEMP_DB:-}' (only souqsharm_migcheck_* temporary databases)."; FAILED=1; finish ;;
  esac
  echo "Host=${POSTGRES_HOST};Port=5432;Database=${SOUQ_TEMP_DB};Username=${POSTGRES_USER};Password=${POSTGRES_PASSWORD}"
}

# A named migration for every context whose model changed (the names are reviewed before commit: protected path).
cmd_migrations_add() {
  local name=${1:-}
  [[ "$name" =~ ^[A-Z][A-Za-z0-9]{2,80}$ ]] || { echo "usage: souq-tools migrations-add <PascalCaseName>"; exit 2; }
  prepare
  local entry ctx proj dir added=0
  for entry in "${CONTEXTS[@]}"; do
    IFS='|' read -r ctx proj dir <<<"$entry"
    if ! ls "$WORK/$proj/$dir"/*_InitialCreate.cs >/dev/null 2>&1; then
      step "migrations add InitialCreate $ctx" ef migrations add InitialCreate --context "$ctx" --project "$proj" --startup-project "$proj" --output-dir "$dir"
      added=1
    elif ! ef migrations has-pending-model-changes --context "$ctx" --project "$proj" --startup-project "$proj" >/dev/null 2>&1; then
      step "migrations add $name $ctx" ef migrations add "$name" --context "$ctx" --project "$proj" --startup-project "$proj" --output-dir "$dir"
      added=1
    else
      echo "=== $ctx: no pending model changes"
    fi
  done
  for entry in "${CONTEXTS[@]}"; do
    IFS='|' read -r ctx proj dir <<<"$entry"
    step "no pending model changes $ctx" ef migrations has-pending-model-changes --context "$ctx" --project "$proj" --startup-project "$proj"
    if [ -d "$WORK/$proj/$dir" ]; then
      mkdir -p "$SRC/$proj/$dir" && cp -a "$WORK/$proj/$dir/." "$SRC/$proj/$dir/"
    fi
  done
  [ $added -eq 1 ] || echo "=== nothing added"
  finish
}

# Upgrade path: a database at the previous release (every context at InitialCreate; the platform schema did not exist)
# is brought to the latest migrations, then a second update must change nothing.
cmd_upgrade_check() {
  local conn; conn=$(temp_db_conn) || exit 2
  prepare
  local entry ctx proj dir
  for entry in "${CONTEXTS[@]}"; do
    IFS='|' read -r ctx proj dir <<<"$entry"
    if [ "$ctx" = "PlatformSettingsDbContext" ]; then
      echo "=== $ctx: not in the previous release (created by the upgrade)"
      continue
    fi
    step "previous release: $ctx at InitialCreate" ef database update InitialCreate --context "$ctx" --project "$proj" --startup-project "$proj" --connection "$conn" --no-build
  done
  for entry in "${CONTEXTS[@]}"; do
    IFS='|' read -r ctx proj dir <<<"$entry"
    step "upgrade $ctx to latest" ef database update --context "$ctx" --project "$proj" --startup-project "$proj" --connection "$conn" --no-build
  done
  for entry in "${CONTEXTS[@]}"; do
    IFS='|' read -r ctx proj dir <<<"$entry"
    step "second update is a no-op $ctx" update_is_noop "$ctx" "$proj" "$conn"
  done
  finish
}

# First system admin after the migrations: run twice, the second run must create nobody. The password comes from the
# environment (SOUQ_SEED_PASSWORD, set by scripts/docker-seed.ps1) and is never printed.
cmd_seed() {
  local conn; conn=$(temp_db_conn) || exit 2
  [ -n "${SOUQ_SEED_PASSWORD:-}" ] || { echo "SOUQ_SEED_PASSWORD is not set"; exit 2; }
  prepare
  local entry ctx proj dir
  for entry in "${CONTEXTS[@]}"; do
    IFS='|' read -r ctx proj dir <<<"$entry"
    step "database update $ctx" ef database update --context "$ctx" --project "$proj" --startup-project "$proj" --connection "$conn" --no-build
  done
  local run=(env ASPNETCORE_ENVIRONMENT=Development "ConnectionStrings__SouqSharm=$conn"
    "Identity__Staff__Bootstrap__Email=${SOUQ_SEED_EMAIL:-admin@souqsharm.test}"
    "Identity__Staff__Bootstrap__Phone=${SOUQ_SEED_PHONE:-+201000000001}"
    "Identity__Staff__Bootstrap__Password=$SOUQ_SEED_PASSWORD"
    dotnet run --project src/Hosting/SouqSharm.Api --no-build --no-launch-profile -- --seed)
  step "seed #1 (creates the first admin)" bash -c 'cd "$0" && "${@}"' "$WORK" "${run[@]}"
  step "seed #2 (creates nobody)" bash -c 'cd "$0" && "${@}"' "$WORK" "${run[@]}"
  finish
}

# The real (non-temporary) compose database: every context, in order, then the applied list.
cmd_update_db() {
  prepare
  local entry ctx proj dir
  local conn="Host=${POSTGRES_HOST};Port=5432;Database=${POSTGRES_DB};Username=${POSTGRES_USER};Password=${POSTGRES_PASSWORD}"
  for entry in "${CONTEXTS[@]}"; do
    IFS='|' read -r ctx proj dir <<<"$entry"
    if ! ls "$WORK/$proj/$dir"/*_InitialCreate.cs >/dev/null 2>&1; then
      echo "=== $ctx has no migrations: run 'souq-tools migrations' first"; FAILED=1; finish
    fi
  done
  for entry in "${CONTEXTS[@]}"; do
    IFS='|' read -r ctx proj dir <<<"$entry"
    step "database update $ctx -> $POSTGRES_DB" ef database update --context "$ctx" --project "$proj" --startup-project "$proj" --connection "$conn" --no-build
  done
  for entry in "${CONTEXTS[@]}"; do
    IFS='|' read -r ctx proj dir <<<"$entry"
    step "migrations list $ctx" ef migrations list --context "$ctx" --project "$proj" --startup-project "$proj" --connection "$conn" --no-build
  done
  finish
}

cmd_test() {
  prepare
  step "tests" bash -c "cd '$WORK' && dotnet test '$SOLUTION' --no-build -nologo -v minimal --logger trx --results-directory '$OUT/test-results'"
  finish
}

vulnerable() {
  (cd "$WORK" && dotnet list "$SOLUTION" package --vulnerable --include-transitive) | tee "$OUT/vulnerable.txt"
  ! grep -q "has the following vulnerable packages" "$OUT/vulnerable.txt"
}

cmd_verify() {
  prepare
  step "format check" bash -c "cd '$WORK' && dotnet format '$SOLUTION' --verify-no-changes --no-restore -v minimal --report '$OUT'"
  step "no vulnerable packages" vulnerable
  finish
}

# Also keep a copy of everything in .kmg/temp/tools-<command>.log (Windows PowerShell transcripts miss container output).
if [ "${1:-help}" != "shell" ] && [ "${1:-help}" != "help" ]; then
  mkdir -p "$OUT" && exec > >(tee "$OUT/tools-$1.log") 2>&1
fi

case "${1:-help}" in
  migrations) cmd_migrations ;;
  test) cmd_test ;;
  verify) cmd_verify ;;
  update-db) cmd_update_db ;;
  migrations-add) shift; cmd_migrations_add "$@" ;;
  upgrade-check) cmd_upgrade_check ;;
  seed) cmd_seed ;;
  shell) prepare; cd "$WORK" && exec bash ;;
  *) sed -n '2,19p' "$0"; exit 0 ;;
esac
