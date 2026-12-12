<#
EnergySim: start the whole simulation in one Windows Terminal window with tabs and panes (Windows, PowerShell 5.1 or 7)
  .\scripts\run-simulation.ps1               native: everything as dotnet processes, RabbitMQ from Docker
  .\scripts\run-simulation.ps1 pv2           native plus a second PV (same weather check)
  .\scripts\run-simulation.ps1 docker        Docker: master, weather, wind-1, RabbitMQ, Portainer as containers,
                                             gateway, viewer, diagnostic as dotnet processes
  .\scripts\run-simulation.ps1 stop          stop all EnergySim programs and the containers
tabs: control, devices, telemetry. Without Windows Terminal (wt) every program gets its own window
needs: dotnet 10 SDK, Docker Desktop with compose, .env (copy .env.example to .env, set RABBITMQ_PASSWORD)
if scripts are blocked: powershell -ExecutionPolicy Bypass -File .\scripts\run-simulation.ps1
master window (native): P start/pause/resume, S step (paused), V speed, R restart, Q quit
#>
param(
    [ValidateSet('native', 'pv2', 'docker', 'stop')]
    [string]$Mode = 'native'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

$config = 'Debug/net10.0' # build configuration
$programPattern = 'EnergySim\.(Cli|Time\.Cli|WeatherService|Diagnostic|Gateway|Viewer|Persistence)\.dll'
$masterDll = "src/EnergySim.Time.Cli/bin/$config/EnergySim.Time.Cli.dll"
$weatherDll = "src/EnergySim.WeatherService/bin/$config/EnergySim.WeatherService.dll"
$deviceDll = "src/EnergySim.Cli/bin/$config/EnergySim.Cli.dll"
$diagnosticDll = "src/EnergySim.Diagnostic/bin/$config/EnergySim.Diagnostic.dll"
$gatewayDll = "src/EnergySim.Gateway/bin/$config/EnergySim.Gateway.dll"
$viewerDll = "src/EnergySim.Viewer/bin/$config/EnergySim.Viewer.dll"
$persistenceDll = "src/EnergySim.Persistence/bin/$config/EnergySim.Persistence.dll"
$startTime = '2026-06-21T04:00:00Z' # native master start (virtual UTC), the Docker master start is in compose.yaml
if ($env:START_TIME) { $startTime = $env:START_TIME }
$runName = 'run' # own run name (native): $env:RUN_NAME = 'demo1'
if ($env:RUN_NAME) { $runName = $env:RUN_NAME }

function Test-PortBusy([int]$port) {
    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $task = $client.ConnectAsync('127.0.0.1', $port)
        return ($task.Wait(300) -and $client.Connected)
    }
    catch { return $false }
    finally { $client.Dispose() }
}

function Wait-Port([int]$port, [int]$timeoutSeconds) {
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        if (Test-PortBusy $port) { return }
        Start-Sleep -Milliseconds 200
    }
    throw "timeout: nothing listens on port $port"
}

function Invoke-Native([string]$command) { # stops the script when a command fails
    Invoke-Expression $command
    if ($LASTEXITCODE -ne 0) { throw "failed (exit code $LASTEXITCODE): $command" }
}

$shell = 'powershell'
if (Get-Command pwsh -ErrorAction SilentlyContinue) { $shell = 'pwsh' }

# one pane per program, .env loaded (RabbitMQ user and password), stays open after the program ends
$useTerminal = [bool](Get-Command wt -ErrorAction SilentlyContinue)
$openedTabs = @()

function Invoke-Terminal([string[]]$arguments) { # all calls go to the same window "energysim"
    Start-Process wt -ArgumentList (@('-w', 'energysim') + $arguments) | Out-Null
    Start-Sleep -Milliseconds 700 # keep the order of tabs and panes
}

function Open-Pane([string]$tab, [string]$title, [string]$command) {
    $text = @"
`$Host.UI.RawUI.WindowTitle = '$title'
Get-Content .env | ForEach-Object { if (`$_ -match '^\s*([^#=\s]+)\s*=\s*(.*)$') { [Environment]::SetEnvironmentVariable(`$Matches[1], `$Matches[2]) } }
$command
Write-Host ''
Write-Host "[$title] exited with code `$LASTEXITCODE"
"@
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($text))
    if (-not $useTerminal) {
        Start-Process $shell -WorkingDirectory $root -ArgumentList '-NoExit', '-EncodedCommand', $encoded | Out-Null
        return
    }

    $program = @('--title', $title, '--suppressApplicationTitle', '-d', "`"$root`"", $shell, '-NoExit', '-EncodedCommand', $encoded)
    $panes = @($script:openedTabs | Where-Object { $_ -eq $tab }).Count
    $script:openedTabs += $tab
    if ($panes -eq 0) {
        Invoke-Terminal (@('new-tab') + $program)
        return
    }

    $direction = '-V' # second pane: right of the first
    if ($panes -ge 2) { $direction = '-H' } # further panes: below
    if ($panes -eq 3) { Invoke-Terminal @('move-focus', 'left') } # fourth pane: below the first
    Invoke-Terminal (@('split-pane', $direction) + $program)
}

if ($Mode -eq 'stop') {
    # hard stop (TerminateProcess). Controlled shutdown: press Q / Ctrl+C / type quit in each window first
    Get-CimInstance Win32_Process -Filter "Name = 'dotnet.exe'" |
        Where-Object { $_.CommandLine -match $programPattern } |
        ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
    docker compose down
    Write-Host 'stopped'
    return
}

if (-not (Test-Path .env)) {
    Write-Host '.env missing: copy .env.example to .env and set RABBITMQ_PASSWORD'
    exit 1
}

$ports = @(1502, 1511, 1512, 1513, 1514, 1521, 1601, 1602, 1603, 1604, 1611, 5200, 5672)
if ($Mode -eq 'docker') { $ports = @(1502, 1514, 5200, 5672, 9443) } # container ports on this machine
$busy = @($ports | Where-Object { Test-PortBusy $_ })
if ((docker ps --filter 'name=^/energysim-rabbitmq$' --filter 'status=running' --format '{{.Names}}') -eq 'energysim-rabbitmq') {
    $busy = @($busy | Where-Object { $_ -ne 5672 }) # our broker already runs: fine
}
if ((docker ps --filter 'name=^/influxdb$' --filter 'status=running' --format '{{.Names}}') -ne 'influxdb') {
    if (Test-PortBusy 8086) { $busy += 8086 } # InfluxDB, only checked if our container is not running
}
if ($busy.Count -gt 0) {
    Write-Host ("ports busy: " + ($busy -join ' ') + " - old programs or containers running? try: .\scripts\run-simulation.ps1 stop")
    exit 1
}

Invoke-Native 'dotnet build EnergySim.sln -v q --nologo' # 0 warnings expected

function Get-DeviceCommand([string]$name, [string]$type, [int]$modbusPort, [int]$clockPort) {
    return "dotnet $deviceDll --device $type --id $name --clock shared --clock-port $clockPort --Modbus:Port $modbusPort"
}

if ($Mode -eq 'docker') {
    Invoke-Native 'docker compose up -d --build --wait' # master, weather, wind-1, rabbitmq, influxdb, portainer
    Open-Pane 'telemetry' 'persistence' "dotnet $persistenceDll" # first: its queue must exist before the gateway publishes
    Open-Pane 'telemetry' 'viewer' "dotnet $viewerDll --Rabbit:Routing 'telemetry.wind.*'"
    Open-Pane 'telemetry' 'gateway' "dotnet $gatewayDll"
    Open-Pane 'telemetry' 'diagnostic' "dotnet $diagnosticDll --Host 127.0.0.1 --Port 1514"
    Write-Host 'containers: docker compose ps. master commands: docker attach master (pause, resume, step, speed 600, detach with Ctrl+P Ctrl+Q)'
    Write-Host 'overview: https://localhost:9443 (Portainer), broker UI: http://localhost:15672'
    Write-Host 'the gateway reports pv-1, battery-1, charger-1 as not reachable once, they do not run in this mode'
    Write-Host 'stop everything: .\scripts\run-simulation.ps1 stop'
    return
}

Invoke-Native 'docker compose up -d --wait rabbitmq influxdb' # broker and database, the simulators run native
Open-Pane 'control' 'master' "dotnet $masterDll --start $startTime --speed 60 --run-name $runName"
Wait-Port 1502 15
Open-Pane 'control' 'weather' "dotnet $weatherDll"
Wait-Port 5200 15
Open-Pane 'devices' 'battery-1' (Get-DeviceCommand 'battery-1' 'battery' 1512 1602)
Open-Pane 'devices' 'charger-1' (Get-DeviceCommand 'charger-1' 'charger' 1513 1603)
Open-Pane 'devices' 'pv-1' (Get-DeviceCommand 'pv-1' 'pv' 1511 1601)
Open-Pane 'devices' 'wind-1' (Get-DeviceCommand 'wind-1' 'wind' 1514 1604)
if ($Mode -eq 'pv2') {
    Open-Pane 'devices' 'pv-2' (Get-DeviceCommand 'pv-2' 'pv' 1521 1611)
}
Start-Sleep -Seconds 3
Open-Pane 'telemetry' 'diagnostic' "dotnet $diagnosticDll --Port 1511"
Open-Pane 'telemetry' 'persistence' "dotnet $persistenceDll" # before the gateway: its queue must exist
Open-Pane 'telemetry' 'viewer' "dotnet $viewerDll"
Open-Pane 'telemetry' 'gateway' "dotnet $gatewayDll"

Write-Host 'started. control tab, master pane: P start, S step, V speed, R restart, Q quit'
Write-Host 'diagnostic window: header | device | write limit 40 | write on|off | target | quit'
Write-Host 'broker UI: http://localhost:15672, database UI: http://localhost:8086 (logins from .env)'
Write-Host 'stop everything: .\scripts\run-simulation.ps1 stop'
