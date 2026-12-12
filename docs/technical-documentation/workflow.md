# Workflow

## Team
| Person | Owns |
|---|---|
| Jakob | PV, WeatherSim, `Cli`, `Diagnostic` |
| Jonas | Battery, Wind, Modbus device layer |
| Leon | TimeSim, Charger, `Time`, `Time.Cli`, `Terminal`, `Gateway` |
| open | `Messaging`, `Viewer` |

## Rules (`AGENTS.md`, sections "Projekt: EnergySim" and "Git im Team")
- Naming, no inline ifs, no syntactic sugar, keyword comments, one class per file
- LB02 basis: TDD (red, green, refactor). Integration, LB03 and LB04: no test-first, tests written after the code
- Definition of done: 0 warnings, all tests pass, touched README up to date
- After every big change `scripts/run-simulation.sh` / `.ps1` must run. New programs go into these scripts, no new start scripts (`AGENTS.md` section "Run-Skript")
- Repo hygiene: no scratch files, no `_v2`/`_final`, no secrets, generated files ignored
- `legacy/` never changed
- Git: branch per ticket, small commits, PR into `main` after build, tests and diff are checked, never overwrite or discard unfinished work of others. Full list in `AGENTS.md` section "Git im Team"

## Branches
`main`, `teamarbeit` (LB02 integration, merged via PR #2), `lb03`, then one branch per LB04 ticket: `lb04/wp1-docs` (merged via PR #3), `lb04/wp2-step`, `lb04/wp3-tests`, `lb04/wp4-containers`, `lb04/wp5-integration-test`, `lb04/wp6-consolidation`, `lb04/wp7-instructions`. Each branch builds on the previous one, one push and PR at the end.

## Agent skills (`.agents/skills`, copy in `.claude/skills`)
| Skill | Purpose |
|---|---|
| `save-state` | handover snapshot `docs/project-state.md` |
| `update-proof-run-scripts` | keep proof-run scripts in sync |
| `sync-agent-config` | keep `.agents`, `.claude`, `AGENTS.md` in sync |
| `check-srs-vs-code` | report requirement statuses without proof, no changes without confirmation |
| `i-have-adhd` | output style (external skill, only on request) |
| `update-development-journal` | write the next journal entry from git changes |

## Local model (gpt-oss)
Jakob's machine only. `gpt-oss:20b` through Ollama (`http://127.0.0.1:11434`), for minor coding tasks.
- The coding agent sends the task with the needed context, checks the answer (style, build, tests) and applies it. The local model has no access to the repo
- Ran with 4096 tokens context: small, self-contained tasks only
- Every task whose result goes into the repo gets one line below, also if it was changed or rejected

| Date | Task | Files | Result |
|---|---|---|---|
| 2026-12-12 | Connection test: SoC range check method | none | correct, not used in the repo |

Related: [[todo|To-do]], [[technical-documentation/index|Technical documentation]], [[index|Home]]
