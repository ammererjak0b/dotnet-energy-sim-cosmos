# LB05 discussion, 2026-12-12

Condensed record of the talk between Jakob and Claude Code (Claude Sonnet 5.5), not verbatim.
**No design decision was taken.** The team discusses LB05 before any implementation.

## Discussion
| Jakob asked | Claude answered |
|---|---|
| Gather everything about LB05, check Leon's InfluxDB and dependency injection, document it, do not implement | A subagent read the course material. Result: [[technical-documentation/lb05-preparation\|preparation note]], requirements INF-1 to INF-21, proposed work packages in [[todo]] |
| Is Leon's InfluxDB ready? | Starts after an indentation fix in `compose.yaml`, bucket `sensordata` exists. Missing: API token in `.env`, healthcheck, client package, run scripts |
| Dependency injection should be fine already? | Only constructor injection by hand. No DI container or Generic Host, which the course demo uses. Not listed as a requirement |
| What do we tell our agents? | First discuss the data model without code, record the choice in `docs/contracts/influxdb.md`, then one prompt per work package |
| Use the local gpt-oss for minor tasks? | Possible through Ollama, logged in [[technical-documentation/workflow\|Workflow]] |
| Ready for LB05? | No open PRs before, `jakob` merged into `main` with PR #5 |

## Claude's suggestions, not accepted or rejected yet
- Test policy: as in LB04, code first, then tests
- DI: Generic Host in the new persistence app only
- Repeated runs: keep them, run id as a tag
- One owner per work package, schema (LB05-2) all together

## To discuss
Open decisions: list in [[technical-documentation/lb05-preparation\|preparation note]].

## Noticed on the way (LB04)
No tag `lb04-2026` exists locally or on GitHub.

Related: [[todo|To-do]], [[index|Home]]

AI-USAGE: Claude Sonnet 5.5: wrote this record of the discussion
