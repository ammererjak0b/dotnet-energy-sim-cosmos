# LB05 step 3: persistence app, live check, 2026-12-12

Run: `RUN_NAME=demo_test_step3 scripts/run-simulation.sh` (native, Linux), started by Jakob, checked by Claude Code. Run id `demo_test_step3-20261212-133256`.

| Check | Result |
|---|---|
| App connects, own queue `energysim.persistence` | ok, durable, 1 consumer |
| Points from all four devices | ok, 89 each for `pv-1`, `battery-1`, `charger-1`, `wind-1` at the time of the query |
| Selected fields only | ok, 18 field names, no temperatures, sun elevation, rotor speed, nacelle direction |
| Queue keeps up | ok, 0 waiting after 420 acknowledged |
| Errors in the pane | none seen |

## One message traced to its point
| | Message (RabbitMQ) | Point (InfluxDB) |
|---|---|---|
| simulation time | `2026-06-24T22:07:46.908Z` | `2026-06-24T22:07:46.908Z` |
| sequence | 509 | 509 |
| active power | -6567 W | `activePowerW` -6567 |
| state of charge | 11.2 % | `stateOfChargePercent` 11.2 |
| quality | Good | Good |

Query (device `battery-1`):
```flux
from(bucket: "sensordata")
  |> range(start: 2020-01-01T00:00:00Z, stop: 2035-01-01T00:00:00Z)
  |> filter(fn: (r) => r.deviceId == "battery-1")
  |> pivot(rowKey: ["_time"], columnKey: ["_field"], valueColumn: "_value")
  |> filter(fn: (r) => r.sequence == 509)
```

## Failure case: database stopped, then started
`docker compose stop influxdb`, later `docker compose start influxdb`, simulation running (Jakob).

| Observation | Result |
|---|---|
| App pane | one line `write failed, next try in 20 s: Connection refused`, app kept running |
| Messages meanwhile | waited in the queue, 48 at the first look |
| After the database was back | queue drained to 4 (normal level), writing continued |
| Lost data | none seen: 764 points against 760 acknowledged messages (broker statistics lag) |
| Same volume | battery point with sequence 509 still there with the same values |

Limits: the outage was short. An outage over the RabbitMQ consumer timeout (default 30 min) is not tested.

Not tested: app stopped and queue waiting, `Bad` message, `run-simulation.ps1`.

AI-USAGE: Claude Sonnet 5.5: ran the checks and wrote this note
