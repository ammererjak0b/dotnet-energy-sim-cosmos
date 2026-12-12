# InfluxDB contract (LB05)

**State: implemented (`EnergySim.Persistence`), normal path checked live ([[evidence/lb05/step3]]).** Decided by the team (Jakob, Jonas, Leon) on 2026-12-12. Reasons: [[technical-documentation/decisions]] (LB05).

## Point
One measurement per device type, one point per message, one field per value.

```
battery,deviceId=battery-1,runId=demo1-20261212-140500,runName=demo1 activePowerW=-4000,stateOfChargePercent=62.5,state="Running",quality="Good",sequence=1842i 2026-06-21T06:30:00Z
```

| Part | Content |
|---|---|
| measurement | `pv`, `battery`, `charger`, `wind` |
| tags | `deviceId`, `runId`, `runName` |
| time | simulation time (`simTimeUtc`), never real time |
| fields, all | `activePowerW`, `state`, `faultCode`, `warnFlags`, `quality`, `sequence` |
| fields, pv | `dailyEnergyWh`, `irradianceWm2` |
| fields, battery | `stateOfChargePercent`, `chargedEnergyWh`, `dischargedEnergyWh` |
| fields, charger | `port1PowerW`, `port2PowerW`, `port1VehicleSocPercent`, `port2VehicleSocPercent` |
| fields, wind | `windSpeedMs`, `energyWh` |

- Power sign: generation positive, consumption negative ([[contracts/modbus-registers]])
- Unit is part of the field name
- Tags identify a series and are used to filter (`deviceId`, `runId`, `runName`). Fields are what changes with every reading (values, state, quality, sequence)
- Bucket `sensordata`, retention infinite (default kept), so old simulation times are never cut off
- Query ranges use simulation time, not `-15m`
- Types: values float, `faultCode` and `sequence` integer, `state`, `warnFlags` (comma separated), `quality` string
- Time precision: milliseconds
- `runId` and `runName` are `unknown` if the gateway never reached the master
- Queue of the app: `energysim.persistence` (durable, one message at a time)
- Which values and why: [[technical-documentation/lb05-discussion]]

## Runs
- New run: master start and every master restart (`R`)
- `runName`: `run` by default, own name with `--run-name demo1`
- `runId`: `<runName>-<yyyyMMdd-HHmmss>`, real date and time of the run start
- Path: master -> gateway (asks the master) -> message (`runId`, `runName`) -> persistence app
- [[contracts/messaging]] and [[contracts/time]] change together with the code

## Errors
| Case | Behaviour |
|---|---|
| Write succeeds | message is acknowledged, only then |
| InfluxDB down | message is kept (not acknowledged), retry every 20 s |
| Persistence app down | own durable queue, messages wait there |
| Invalid JSON | log, discard, never requeue (no endless loop) |
| `quality = Bad` | not stored, counted and logged, then acknowledged |
| Redelivery | same series and time, overwrites the identical point |

Limits:
- Messages are non-persistent: lost if RabbitMQ restarts
- Queue grows as long as the app or InfluxDB is down
- A message read right at a restart can carry the old `runId`
- History shows faults and `Uncertain`, not `Bad`
- To check when building: RabbitMQ closes the channel if a message stays unacknowledged too long (default 30 min)

## Not tested
- App stopped while the gateway publishes, `Bad` message in the live system, database outage over 30 min

Related: [[technical-documentation/lb05-preparation|LB05 preparation]], [[index|Home]]

AI-USAGE: Claude Sonnet 5.5: wrote this document from the team's decisions
