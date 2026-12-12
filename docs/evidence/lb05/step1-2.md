# LB05 step 1 and 2: live check, 2026-12-12

Run: `RUN_NAME=demo_test_step1_and2 scripts/run-simulation.sh` (native, Linux), started by Jakob, checked by Claude Code on the running system.

| Check | Result |
|---|---|
| `influxdb` started by the script | ok, container healthy, `/health` pass, version 2.9.1 |
| API token from `.env` | ok, lists bucket `sensordata`, retention 0 (infinite) |
| Data in `sensordata` | none, expected: the persistence app does not exist yet |
| Gateway reads the run id from the master | ok, one line `run demo_test_step1_and2-20261212-132421` (master start, UTC) |
| Run id in real RabbitMQ messages | ok, `runId` and `runName` seen for `battery-1`, `charger-1`, `pv-1`, after the restart also `wind-1` |
| New run id after master restart (`R`, new time `2025-07-02 12:00`) | ok, master and gateway show `demo_test_step1_and2-20261212-132833`, messages of all 4 devices carry it with `generation` 2 |

Not checked: `run-simulation.ps1` (Windows), InfluxDB web login.

AI-USAGE: Claude Sonnet 5.5: ran the checks and wrote this note
