# Device history (InfluxDB)

**Built, normal operation checked, failure cases open.** `scripts/run-simulation.sh` starts the persistence app (pane `persistence`).

Look at the data: `http://localhost:8086` -> Data Explorer -> Script Editor. The time range is **simulation time**:
```flux
from(bucket: "sensordata")
  |> range(start: 2026-06-21T00:00:00Z, stop: 2026-07-30T00:00:00Z)
  |> filter(fn: (r) => r._measurement == "battery" and r._field == "stateOfChargePercent")
```

## What you will be able to ask
| Question | Looks at |
|---|---|
| How much did PV produce on one day? | PV daily energy |
| How did the battery charge change? | state of charge, charged and discharged energy |
| What did all devices deliver or draw at one time? | active power |
| When did a device have a fault or bad data? | state, fault code, warnings, quality |
| How were the charger ports used? | port power, vehicle charge |
| Did PV and wind cover the charging? | active power of all four (comparison only: wind does not charge the battery) |

## Runs
- Each master start and each restart (`R`) is a new run
- Automatic name, e.g. `run-20261212-140500`
- Own name: start the master with `--run-name demo1` -> `demo1-20261212-140500`
- Each query picks one run by `runId`, or all runs with one `runName`

## When something fails
| Case | What happens |
|---|---|
| InfluxDB stopped | values wait, a new attempt every 20 s |
| Persistence app stopped | values wait in RabbitMQ until it runs again |
| RabbitMQ restarted | waiting values are lost |
| Broken or `Bad` message | not in the history, visible in the app log |

## Start and stop
| | |
|---|---|
| Everything | `scripts/run-simulation.sh` (Windows: `.ps1`), stop with `stop` |
| App alone | `docker compose up -d --wait rabbitmq influxdb`, `set -a; source .env; set +a`, `dotnet run --project src/EnergySim.Persistence` |
| Order | database and broker, then the app **before** the gateway: the app creates its queue at the first start, earlier messages are not kept |
| Settings | `src/EnergySim.Persistence/appsettings.json` (`Influx:*`, `Rabbit:*`), secrets from `.env` |
| Stop | Ctrl+C or `quit`, exit code 0, unsaved messages stay in the queue |

## Times
All times in the history are simulation time. The real date is only part of the run id.

## Why it is built like this
[[technical-documentation/decisions]] (LB05), data layout: [[contracts/influxdb]].

AI-USAGE: Claude Sonnet 5.5: wrote this page from the team's decisions
