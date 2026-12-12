# LB05 preparation (InfluxDB)

State on 2026-12-12 before implementation: **nothing of LB05 was implemented**. Progress: [[todo]]. This note is the starting point for LB05 work.
Requirements: [[requirements]] (section LB05). Work plan: [[todo]].

## Task in one line
New .NET 10 app consumes the telemetry from RabbitMQ and stores it in InfluxDB 2.x, so device history can be queried by simulation time.

```mermaid
flowchart LR
    Dev[Device simulators] -->|Modbus| Gw[Gateway] -->|AMQP| Rabbit[(RabbitMQ)]
    Rabbit --> Viewer
    Rabbit --> Persist[Persistence app: new] --> Influx[(InfluxDB)]
```

## Source material (not in the repo)
Jakob's vault, `05SEMESTER/05DOTNETPROGRAMMIERUNG/05/`: assignment PDF, InfluxDB handout, `InfluxDB_Demo2026.zip`, `DependencyInjection_Demo.zip`, course `docker-compose.yml`. The DI handout and video are on Moodle only.

## What exists
| Part | State |
|---|---|
| InfluxDB in `compose.yaml` | `influxdb:2.9.1`, `127.0.0.1:8086`, org `dotnet`, bucket `sensordata`, two volumes. Added by Leon |
| Check 2026-12-12 | container healthy, `/health` pass, bucket `sensordata` retention infinite. `compose.yaml` indentation fixed first (the service was nested inside `wind-1`). Fix is on `main` since PR #5 |
| Login | `INFLUXDB_USER`, `INFLUXDB_PASSWORD` in `.env`, applied only when the volume is empty |
| Message contract | [[contracts/messaging]] |
| Build and tests | 0 warnings, 619 unit + 9 integration tests green |

## Missing before coding can run end to end
- No API token in the config: InfluxDB generates one on first start. Either create one in the UI, or preset it with `DOCKER_INFLUXDB_INIT_ADMIN_TOKEN` from `.env` (only works on an empty volume). Add `INFLUXDB_TOKEN` to `.env.example`
- No `healthcheck` for `influxdb` in compose (`up --wait` only waits for "running" or the image default)
- No InfluxDB client package in the solution. The course demo uses `InfluxDB.Client` `4.19.0-dev.15190` (prerelease)
- `scripts/run-simulation.*`: native mode starts only `rabbitmq`. Proof-run scripts know nothing of InfluxDB or a persistence app

## Facts that shape the design
| Fact | Consequence |
|---|---|
| `TelemetryConsumer` uses auto-ack | LB05 wants an ack after a successful write: consumer needs manual ack |
| Viewer queue is exclusive, auto-delete | persistence app needs its own queue. Durable or not decides what is lost while it is down |
| Messages are non-persistent | lost on broker restart, document as limit |
| `quality = Bad` has `simTimeUtc = null` | no simulation timestamp: skip, log, or decide another rule |
| Same series + same timestamp overwrites in InfluxDB | redelivery is harmless. A repeated run overwrites unless a tag separates runs |
| `generation` changes on restart/reset of the device | not a unique run id across process restarts |
| Gateway also publishes on state change while paused | two messages can share one `simTimeUtc` |
| Simulation time is virtual (e.g. 2026-06-21) | query ranges use that time, not `-15m`. Retention must not cut old points (infinite today) |

## Dependency injection
- Today: **no DI container** (no `IServiceCollection`, no Generic Host). Objects are built by hand in the runners (`CliRunner`, `GatewayRunner`, `ViewerRunner`), dependencies go in through constructors, several behind interfaces (`IClockSource`, `IWeatherClient`, `ISimulationSink`, ...)
- Course: the InfluxDB demo uses `Host.CreateDefaultBuilder`, `AddSingleton<IInfluxDbClientService, ...>`, `AddHostedService<SensorDataWorker>`
- Assignment: DI is explained as part of the demo. It is not listed as a requirement or grading criterion for the own app
- Proposal (not decided): only the new persistence app uses the Generic Host like the demo. Existing apps stay unchanged

## Open decisions (team)
Decided on 2026-12-12: 1, 3, 5, 6, and most of 2 ([[technical-documentation/decisions]], [[contracts/influxdb]]). Open: types, precision, bucket and retention (4), DI (7), test policy (8), owner (9).

1. Which data to store, and which history questions justify it
2. Measurements, tags, fields, types, units, timestamp precision
3. Keep earlier runs or overwrite, and how to tell them apart
4. Bucket and retention
5. Handling of `Bad` messages and invalid JSON
6. Queue type, ack, retry when the database is down
7. DI: Generic Host or manual wiring
8. Test policy for LB05 (`AGENTS.md` defines test-first rules up to LB04 only)
9. Project name and owner of the persistence app

The assignment asks to discuss data models with an AI assistant **before** implementing and to record the choice with reasons in the interface documentation (`docs/contracts/`).
