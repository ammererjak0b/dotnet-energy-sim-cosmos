#!/usr/bin/env bash
# EnergySim: start the whole simulation in tmux tabs and panes, in the current terminal (new window only if there is none) (Linux, bash)
#   scripts/run-simulation.sh              native: everything as dotnet processes, RabbitMQ from Docker
#   scripts/run-simulation.sh pv2          native plus a second PV (same weather check)
#   scripts/run-simulation.sh docker       Docker: master, weather, wind-1, RabbitMQ, Portainer as containers,
#                                          gateway, viewer, diagnostic as dotnet processes
#   scripts/run-simulation.sh stop         stop all EnergySim programs and the containers
# own run name (native): RUN_NAME=demo1 scripts/run-simulation.sh
# needs: dotnet 10 SDK, docker + compose, .env (cp .env.example .env), tmux, one terminal: kitty, alacritty, ghostty, konsole or xterm
# tabs: control, devices, telemetry. switch: click the tab name. detach with Ctrl+B D, closing the window keeps everything running (tmux attach -t energysim)
# master window (native): P start/pause/resume, S step (paused), V speed, R restart, Q quit
set -u
session=energysim # tmux session name

cd "$(dirname "$0")/.." || exit 2
config=Debug/net10.0 # build configuration
programPattern='EnergySim\.(Cli|Time\.Cli|WeatherService|Diagnostic|Gateway|Viewer|Persistence)\.dll'
masterDll=src/EnergySim.Time.Cli/bin/$config/EnergySim.Time.Cli.dll
weatherDll=src/EnergySim.WeatherService/bin/$config/EnergySim.WeatherService.dll
deviceDll=src/EnergySim.Cli/bin/$config/EnergySim.Cli.dll
diagnosticDll=src/EnergySim.Diagnostic/bin/$config/EnergySim.Diagnostic.dll
gatewayDll=src/EnergySim.Gateway/bin/$config/EnergySim.Gateway.dll
viewerDll=src/EnergySim.Viewer/bin/$config/EnergySim.Viewer.dll
persistenceDll=src/EnergySim.Persistence/bin/$config/EnergySim.Persistence.dll
startTime=${START_TIME:-2026-06-21T04:00:00Z} # native master start (virtual UTC), the Docker master start is in compose.yaml
mode=${1:-native}

if [ "$mode" = "stop" ]; then
  pkill -f "$programPattern" # SIGTERM = clean stop, exit code 0
  for _ in $(seq 50); do pgrep -f "$programPattern" > /dev/null || break; sleep 0.1; done # max 5 s
  tmux kill-session -t $session 2> /dev/null
  docker compose down
  echo "stopped"
  exit 0
fi
if [ "$mode" != "native" ] && [ "$mode" != "docker" ] && [ "$mode" != "pv2" ]; then
  echo "usage: scripts/run-simulation.sh [native|pv2|docker|stop]"
  exit 2
fi

if [ ! -f .env ]; then
  echo ".env missing: cp .env.example .env and set RABBITMQ_PASSWORD"
  exit 1
fi

portIsBusy() { (exec 3<>"/dev/tcp/127.0.0.1/$1") 2>/dev/null; }

waitForPort() { # port timeoutSeconds
  for _ in $(seq $(($2 * 10))); do
    portIsBusy "$1" && return 0
    sleep 0.1
  done
  echo "timeout: nothing listens on port $1"
  return 1
}

terminal=""
for candidate in kitty alacritty ghostty konsole xterm; do
  if command -v "$candidate" > /dev/null 2>&1; then
    terminal=$candidate
    break
  fi
done
if [ -z "$terminal" ]; then
  echo "no terminal found (kitty, alacritty, ghostty, konsole, xterm): start the programs by hand, see README.md"
  exit 1
fi

if ! command -v tmux > /dev/null 2>&1; then
  echo "tmux missing: sudo pacman -S tmux"
  exit 1
fi

# one pane per program, .env loaded (RabbitMQ user and password), stays open after the program ends
openPane() { # tab title command
  local tab=$1 title=$2
  local command="set -a; source .env; set +a; $3; code=\$?; echo; echo \"[$title] exited with code \$code\"; read -r -p 'Enter to close '"
  local pane
  if ! tmux has-session -t $session 2> /dev/null; then
    pane=$(tmux new-session -d -P -F '#{pane_id}' -s $session -n "$tab" -x 250 -y 60 -c "$PWD" bash -c "$command")
    tmux set-option -t $session mouse on
  elif ! tmux list-windows -t $session -F '#{window_name}' | grep -qx "$tab"; then
    pane=$(tmux new-window -d -P -F '#{pane_id}' -t $session: -n "$tab" -c "$PWD" bash -c "$command")
  else
    pane=$(tmux split-window -d -P -F '#{pane_id}' -t "$session:$tab" -c "$PWD" bash -c "$command")
  fi
  tmux select-pane -t "$pane" -T "$title"
  tmux set-option -w -t "$pane" pane-border-status top # program name above each pane
  tmux select-layout -t "$pane" tiled > /dev/null
}

# shows the tmux session: in the terminal the script was started from, otherwise in a new window
openTerminal() {
  if [ -t 0 ] && [ -t 1 ]; then
    tmux select-window -t "$session:^" # first tab
    if [ -n "${TMUX:-}" ]; then
      tmux switch-client -t $session # already inside tmux: switch to the new session
    else
      tmux attach -t $session # blocks until detached (Ctrl+B then D)
    fi
    return
  fi
  local attach=(env -u TMUX tmux attach -t $session) # -u TMUX: also works when started inside tmux
  tmux select-window -t "$session:^" # first tab, whatever tmux base-index is
  case $terminal in
    kitty) kitty --title EnergySim "${attach[@]}" > /dev/null 2>&1 & ;;
    alacritty) alacritty --title EnergySim -e "${attach[@]}" > /dev/null 2>&1 & ;;
    ghostty) ghostty --title=EnergySim -e "${attach[@]}" > /dev/null 2>&1 & ;;
    konsole) konsole -e "${attach[@]}" > /dev/null 2>&1 & ;;
    xterm) xterm -T EnergySim -e "${attach[@]}" > /dev/null 2>&1 & ;;
  esac
}

tmux kill-session -t $session 2> /dev/null # leftover panes of an earlier run

# ports that must be free before the start
if [ "$mode" = "docker" ]; then
  ports="1502 1514 5200 5672 9443" # container ports on this machine
else
  ports="1502 1511 1512 1513 1514 1521 1601 1602 1603 1604 1611 5200 5672"
fi
if [ "$(docker ps --filter 'name=^/energysim-rabbitmq$' --filter 'status=running' --format '{{.Names}}')" = "energysim-rabbitmq" ]; then
  ports=${ports/5672 /} # our broker already runs: fine
  ports=${ports% 5672}
fi
if [ "$(docker ps --filter 'name=^/influxdb$' --filter 'status=running' --format '{{.Names}}')" != "influxdb" ]; then
  ports="$ports 8086" # InfluxDB, only checked if our container is not running
fi
busyPorts=""
for port in $ports; do
  if portIsBusy "$port"; then busyPorts="$busyPorts $port"; fi
done
if [ -n "$busyPorts" ]; then
  echo "ports busy:$busyPorts - old programs or containers running? try: scripts/run-simulation.sh stop"
  exit 1
fi

dotnet build EnergySim.sln -v q --nologo || exit 1 # 0 warnings expected

device() { # name type modbusPort clockPort
  echo "dotnet $deviceDll --device $2 --id $1 --clock shared --clock-port $4 --Modbus:Port $3"
}

if [ "$mode" = "docker" ]; then
  docker compose up -d --build --wait || exit 1 # master, weather, wind-1, rabbitmq, influxdb, portainer
  openPane telemetry persistence "dotnet $persistenceDll" # first: its queue must exist before the gateway publishes
  openPane telemetry viewer "dotnet $viewerDll --Rabbit:Routing 'telemetry.wind.*'"
  openPane telemetry gateway "dotnet $gatewayDll"
  openPane telemetry diagnostic "dotnet $diagnosticDll --Host 127.0.0.1 --Port 1514"
  echo "containers: docker compose ps. master commands: docker attach master (pause, resume, step, speed 600, quit with Ctrl+P Ctrl+Q)"
  echo "overview: https://localhost:9443 (Portainer), broker UI: http://localhost:15672"
  echo "the gateway reports pv-1, battery-1, charger-1 as not reachable once, they do not run in this mode"
  echo "stop everything: scripts/run-simulation.sh stop"
  openTerminal
  exit 0
fi

docker compose up -d --wait rabbitmq influxdb || exit 1 # broker and database, the simulators run native
openPane control master "dotnet $masterDll --start $startTime --speed 60 --run-name ${RUN_NAME:-run}"
waitForPort 1502 15 || exit 1
openPane control weather "dotnet $weatherDll"
waitForPort 5200 15 || exit 1
openPane devices battery-1 "$(device battery-1 battery 1512 1602)"
openPane devices charger-1 "$(device charger-1 charger 1513 1603)"
openPane devices pv-1 "$(device pv-1 pv 1511 1601)"
openPane devices wind-1 "$(device wind-1 wind 1514 1604)"
if [ "$mode" = "pv2" ]; then
  openPane devices pv-2 "$(device pv-2 pv 1521 1611)"
fi
sleep 3
openPane telemetry diagnostic "dotnet $diagnosticDll --Port 1511"
openPane telemetry persistence "dotnet $persistenceDll" # before the gateway: its queue must exist
openPane telemetry viewer "dotnet $viewerDll"
openPane telemetry gateway "dotnet $gatewayDll"

echo "started (tmux session $session). control tab, master pane: P start, S step, V speed, R restart, Q quit"
echo "diagnostic window: header | device | write limit 40 | write on|off | target | quit"
echo "broker UI: http://localhost:15672, database UI: http://localhost:8086 (logins from .env)"
echo "stop everything: scripts/run-simulation.sh stop"
openTerminal
