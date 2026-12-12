# LB05 discussion, 2026-12-12

Condensed record of the LB05 discussion of the team (Jakob, Jonas, Leon), not verbatim. Jakob operated the agent, Claude Code (Claude Sonnet 5.5).
**Decided so far: which data to store (step 2), data model and runs (step 3), error handling (step 4).** No implementation yet.

## Discussion
| Team asked | Claude answered |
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

## Step by step, later on 2026-12-12
Plan: go through LB05 together, decide before implementing.

1. Course demo run by Jakob: done
2. Which data to store, justified by history questions: done
3. Data model incl. repeated runs: done, see [[contracts/influxdb]] and [[technical-documentation/decisions]]
4. Error handling and ack: done, see [[contracts/influxdb]] (Errors)
5. App, tests, evidence: open

### Data to store (decided by the team: Jakob, Jonas, Leon)
Rule: InfluxDB stores only useful values, not every value of a message. All times are simulation time.

| History question | Values | Reason |
|---|---|---|
| Q1 How much did PV produce on one day? | `DailyEnergy` | production result |
| Q2 How did the battery charge change over a day? | `StateOfCharge`, `ChargedEnergy`, `DischargedEnergy` | storage behaviour |
| Q3 What did all four devices deliver or draw at one time? | `ActivePower` | system balance |
| Q4 When did a device have a fault or bad data? | `state`, `faultCode`, `warnFlags`, `quality` | failures visible |
| Q5 How were the charger ports used? | `Port1Power`, `Port2Power`, `Port1VehicleSoc`, `Port2VehicleSoc` | charger coverage |
| Q6 Did PV and wind produce enough for battery and charger charging? | `ActivePower` of all four | query only: in the simulators wind does not charge the battery |

- Always stored: device id and type, simulation time, sequence number, quality
- To explain production: PV `Irradiance`, wind `WindSpeed` and `Energy`
- Not stored: `ModuleTemperature`, `CellTemperature`, `SunElevation`, `RotorSpeed`, `NacelleDirection`
- Limit for Q4: `Bad` messages have no simulation time, they are counted, not stored (step 4)

### Test of the data shapes
Method: write sample points by hand into a temporary bucket `schematest`, run questions as Flux queries, write the same point twice and with another value, delete the bucket.
- Shape A: measurement per device type, one field per value
- Shape B: one measurement `telemetry`, tags `name` and `unit`, field `value`
- Both written and queried once, team chose shape A

## To discuss
Open decisions: list in [[technical-documentation/lb05-preparation\|preparation note]].

## Noticed on the way (LB04)
No tag `lb04-2026` exists locally or on GitHub.

Related: [[todo|To-do]], [[index|Home]]

AI-USAGE: Claude Sonnet 5.5: wrote this record of the discussion
