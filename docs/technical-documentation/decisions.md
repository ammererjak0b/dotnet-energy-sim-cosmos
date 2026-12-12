# Decisions

## LB01 to LB02 (2026-10)
| Decision | Reason |
|---|---|
| Merge 3 LB01 repos into one, old code in `legacy/<name>/` with history | one solution, history kept |
| Slim core (8 projects) instead of a 25-assembly agent draft | draft was out of scope, discarded completely. Lesson: define clearly what the agent should do |
| One `Cli` executable for all devices | each simulator is still its own process, no copied start code. New device = 1 project + 1 line |
| Device projects reference only `Core` | model + adapter, testable without UI or I/O |
| Spectre.Console only in `Terminal` | one UI for all |

## LB02 integration (2026-11-07)
| Decision | Reason |
|---|---|
| Master is the only time authority | devices never drift apart |
| Definition at a future common instant + heartbeat | all devices switch together, master loss is visible |
| Device keeps last definition if master is gone | survives master restart |
| Weather as own HTTP process, stateless | one weather for all |
| Client floors time to the minute | two devices with offset ticks get identical values |
| Weather outage: last valid value + `stale` | simulation keeps running |
| Register contract in `docs/contracts`, code is the source of truth | code and contract change together |
| Invalid write: accept, restore, warn flag b2 | EasyModbus cannot return exception 03 |
| Port in use: probe with `TcpListener` first | `Listen()` does not throw, bind error would kill the process |
| One agent per module in own git worktree and branch, merged into `teamarbeit` | parallel work, each agent saw only its files and the contract |
| Tests added afterwards instead of test-first | team decision. Later the integration-phase tests were removed again, `testrun_task2.sh` replaces them (commit 4d807f4) |
| Tolerance 50 ms virtual (measured 0 to -16 ms) | sampling latency times speed, no drift |

## LB03 (2026-11-08)
| Decision | Reason |
|---|---|
| AMQP 0-9-1 (`RabbitMQ.Client` 7.x) | exchange/routing/binding fits the task, async, no plugin. MQTT and AMQP 1.0 rejected (1.0 forces persistent messages) |
| One gateway process for all devices | simple, errors handled per device |
| Broker `rabbitmq:4.3.7-management`, pinned | no `latest`, credentials via `.env` only |
| Ports bound to `127.0.0.1` in Compose | this machine only |
| `HeaderSnapshot` moved into `Modbus` | shared by diagnostic and gateway (DRY) |
| `Messaging` is the only project with `RabbitMQ.Client` | broker library stays behind one boundary |
| Viewer queue exclusive, auto-delete, no backlog | viewer shows live data only |
| Publish only on new state | pause produces no spam, one message on state change |
| `Bad` message once per outage, no old values | no fake data |
| No test-first in LB03 | team decision |
| Agent skills in `.agents/skills`, copy in `.claude/skills` | agent neutral (Claude, Codex, Copilot) |

## LB04 (2026-11-21)
| Decision | Reason |
|---|---|
| Lift the loopback limit for time endpoints, defaults stay `127.0.0.1` | containers must join the master over a Docker network, standalone start stays unchanged |
| Master dials the device id as hostname (compose service name = device id) | registration carries only a port (holding register 0), no spike for the client IP, KISS |
| Single step = one device tick (200 ms real x speed), only while paused | needs no new unit, same common-instant mechanism as other controls |
| Step is ONE definition: status stays Paused, virtual anchor jumps forward. Not resume + pause | `TimeAuthority` allows one pending change, devices need revision + 1 per change. Two timed changes would be fragile |
| Device loop: step = difference of two clock readings in every state (was: only while Running) | a forward jump while paused must reach the model as one step. Paused time stands still, so the difference stays 0 without a jump. Clamp (`MaxStepSeconds`) and backward guard stay. Code review finding: while not running only a jump up to 200 ms x speed counts, bigger jumps are ignored with a warning |
| Containers: Jakob WeatherSim, Jonas Wind, Leon Master | keeps module ownership traceable |
| No gateway container | not required, gateway reaches containers over published ports |
| Test projects split: unit and integration. WP3 renames the existing project to `EnergySim.UnitTests`, the integration project is created in WP5 together with its first test | clear separation as required, an empty project with 0 tests would prove nothing |
| Hand-written fakes, no FakeItEasy | matches `AGENTS.md`, fakes already exist |
| No test-first in LB04: code first, then all tests, then run and fix | team decision |
| To-do list as repo file `docs/todo.md` | reachable by all members and the teacher, versioned |
| Registration carries port + device id (19 registers), the old 1-register form stays accepted | the master only learns the id by dialing the device, but needs the id to know the host name. EasyModbus does not expose the client IP at a write, so an announced id is the simple way. Old form keeps old devices working |
| Master option `--dial-device-id`, default off | loopback stays the default for native runs. Compose service name = device id is then the DNS name |
| Bind addresses by option (`--host`, `--clock-host`), default `127.0.0.1`; `--time-host` any host name or IP | containers must listen on `0.0.0.0` and find the master by name, native runs unchanged |
| Master option `--autostart` | an unattended container run needs a started clock, no manual `start` over attach |
| One image for all four devices, device chosen by compose `command` | no copied Dockerfile, same as one `Cli` executable |
| Runtime image `dotnet/runtime:10.0`, not `aspnet` | `HttpListener` (weather) and Modbus need no ASP.NET, smaller image |
| Compose healthchecks with bash `/dev/tcp` | image has no curl, bash is there. `wind-1` waits for healthy master and weather |
| `stdin_open: true` for master and devices | headless devices end at end of stdin |
| SIGTERM handled like Ctrl+C in Cli, Time.Cli, WeatherService | `docker stop` sends SIGTERM, exit code 0 instead of 143/137 |
| Fix: headless stdin reader runs in `Task.Run` (found by the container test: wind-1 exit 137) | `Console.In` reads synchronously and blocked `HeadlessRunner.runAsync`, so Ctrl+C or SIGTERM never ended a headless device with open stdin. Old bug, unit test `HeadlessRunnerTests` added (the test hangs without the fix) |
| Participants keyed by host:port (code review) | two containers with the same default clock port overwrote each other |
| Warning log at non-loopback bind (master and device), documented trust assumption | no authentication on Modbus. A flag to opt in was rejected as over-engineering, default stays loopback |
| `ClockEndpointOptions.validateHost` is the one host rule (CLI reuses it) | DRY, the two checks could drift |
| Integration test = device Modbus server <-> register client, real PV model, fixed weather sample | the register map is the contract of diagnostic client and gateway, expected values follow from the PV formula. The clock endpoints and RabbitMQ stay in the manual runs |
| Free port from the OS, started and stopped by the test (`IAsyncLifetime`) | no fixed port clash with a running simulator, no manual start, cleanup also after a failure |
| Integration project has no Spectre, `TimeProvider.Testing` or UI packages | needs only Core, Modbus, Pv |
| Consolidation by evidence, not by rebuild: fix what a check showed (no tests for 3 projects, console in a formatter, style breaks, stale docs), note the rest as consistent | LB04 asks for real problems and a short record, see [[technical-documentation/consolidation-lb04]] |
| Viewer text formatting is a pure class `TelemetryFormat` | testable without console |
| Gateway device behavior tested with the real device Modbus server, not with a hand-written fake of `ModbusRegisterClient` | the class is a thin wrapper over a sync library, the real server shows what really happens (torn read check, Bad once). A fake would test the fake |
| New skill `check-srs-vs-code` is report-only | a status must never be changed by the tool alone, a member reads the result |
| Lambdas removed from test code instead of an exemption in `AGENTS.md` | the Definition of done says no forbidden syntax, 31 lines were a mechanical change, so no exception is needed |
| `ModbusRegisterClient.readHoldingRegisters` added (FC03) | the integration test must prove that a rejected write restores the old value, the client could only read input registers |
| Portainer CE `2.21.5` as a normal compose service, port 9443 on `127.0.0.1` only, admin created by hand at the first visit | a graphical overview of the containers asked by the team. No credentials in the repo. The Docker socket mount is root-equivalent, accepted for a local team tool and written into `docker.md` |
| Scripts: one pair per OS for the whole run (`run-simulation.sh/.ps1`) and one for the headless proof run (`proof-run.sh/.ps1`), old `testrun_task2/3.sh` deleted | LB02/LB03 shaped bash scripts had no Windows twin and did not know the docker mode. Delete the old approach in the same change (repo rule) |
| `run-simulation` modes `native`, `pv2`, `docker`, `stop` | native = no Docker for the simulators, docker = the container setup from WP4. `stop` always stops both |
| `proof-run.ps1` uses `System.Diagnostics.Process` with a small C# log sink (`Add-Type`) | PowerShell has no named pipes like the bash fifos, the sink writes output and markers thread safe to the same file |
| Windows `stop` and the weather service in `proof-run.ps1` end with Kill (not exit code 0) | Windows cannot send Ctrl+C to a background process. All other programs still end by `quit` with exit code 0. Known difference, written into the scripts |
| Every project README starts with the same short table (what, type, uses, used by, owner, start, tests, docs), older long text stays below | short common overview for all 17 projects without deleting the register plans and details that contracts link to |
| Viewer and gateway start their quit-watcher with `Task.Run` | found by the shared run: `Console.In` blocks the starting thread when stdin is a pipe, nothing connected. Same fix as in `HeadlessRunner`. A shared quit-watcher class would be cleaner (`Terminal` has one), not done because Viewer does not reference Terminal |
| Evidence for LB04 is console logs of a scripted run, no screenshots | the task allows short console logs, they can be diffed and stay in the repo |
| Gateway, viewer, diagnostic stay native | decided earlier: no gateway container |
| Each WP is a ticket: work, check by the user, then commit and push | traceable merges, nothing lands unchecked |

## LB05 (2026-12-12, team decision, not implemented yet)
| Decision | Reason | Rejected |
|---|---|---|
| Store only useful values, chosen by 6 history questions ([[technical-documentation/lb05-discussion]]) | every stored value answers a question or explains a power value | every value of every message |
| One measurement per device type, one field per value ([[contracts/influxdb]]) | one message = one point, state and quality next to the values, the value list is fixed | one generic measurement with `name` and `unit` tags: new values need no code, but one point per value and awkward state/quality |
| Unit in the field name | unit stays visible in every query | unit as tag |
| Keep all runs, tags `runId` and `runName` | simulation time repeats, without a run tag a later run overwrites points | no run id: old and new points get mixed |
| Master defines the run: new one on start and restart, automatic name, optional `--run-name` | the master owns start and restart of the clock | persistence app names the run: its own restart splits a run |
| Gateway asks the master and puts the run id into the message | stamped when the device is read, few programs change | through the devices (time protocol, register map, all device servers change); app asks the master (late messages get the wrong run) |
| Ack only after InfluxDB saved the message | nothing is lost when a write fails | auto-ack on receive |
| InfluxDB down: keep the message, retry every 20 s | no gaps in the history, the simulation can wait | drop and log; retry every few seconds |
| Own durable queue for the persistence app | messages wait while the app is down | exclusive auto-delete queue like the viewer |
| Invalid JSON: log and discard | a retry would fail forever | requeue |
| `Bad` messages: count and log, do not store | no simulation time, not needed for the history | store at an invented time |
| Wrong `runId` for a message at the restart moment: accepted limit | small window, rare | extra synchronisation |
| LB05 without test-first: code first, then unit tests | team decision, saves AI tokens | TDD as in the LB02 base work |
| New project `EnergySim.Persistence` with Generic Host and dependency injection | like the course demo, Ctrl+C and SIGTERM handled by the host; existing apps unchanged | manual wiring like the viewer |
| Client `InfluxDB.Client` 5.1.0 | latest stable release | prerelease 4.19 of the course demo; own HTTP line protocol calls |
| Time precision milliseconds | simulation times have milliseconds | nanoseconds, seconds |
| Points rejected by the database (400, 422): count and discard | a retry would loop forever | retry |
| `run-simulation.sh` shows tmux in the current terminal | no second terminal window | always a new window |
| PV + wind versus charging is a query only | devices do not exchange power, real energy flow is outside LB05 | new control logic in the simulators |

