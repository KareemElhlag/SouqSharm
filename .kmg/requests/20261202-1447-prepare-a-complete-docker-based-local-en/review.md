<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
# Review: Docker-based local environment

## Plan conformance
Root docker-compose.yml (project souqsharm-devenv: postgres 18-alpine on 127.0.0.1:5434 from .env, tools from
mcr.microsoft.com/dotnet/sdk:<global.json>=11.0.100 GA with NuGet volume and Docker socket), .env.example, .gitignore
(.env), .gitattributes (*.sh LF), docker/tools/Dockerfile + tools.sh (single source of steps), scripts/docker-*.ps1 and
scripts/verify-local.ps1 (only local verification; the old untracked backend script was deleted), docs page.

## Correctness
Karim's run (2026-12-02): verify-local passed. Evidence in .kmg/temp: migrations SQL for 3 contexts; 7 .trx files =
401 tests passed, 0 failed, 0 not executed; vulnerable.txt: no vulnerable packages in every project; format-report.json
empty ([]). Temporary DB souqsharm_migcheck_20261202170456 created and dropped.

## Security and isolation
Own compose project/volumes; port bound to 127.0.0.1; only souqsharm_migcheck_* databases are created/dropped (checked
in both PowerShell and tools.sh). .env git-ignored; .env.example has placeholders only. Docker socket mounted into the
tools container (local dev only, documented).

## Findings and decisions
- Gap (fixed after the run, not re-run): Windows PowerShell transcripts did not capture container/psql output, so the
  schema/table listing and the no-op evidence were missing from docker-migrations.log. Native output now piped through
  Out-Host, and tools.sh also tees to .kmg/temp/tools-<command>.log.
- CI keeps its own steps (GitHub runner); can call tools.sh later.
