using System.Diagnostics;
using System.Text;

namespace EnergySim.UnitTests.Scripts;

/// <summary>Checks container detection with a native Docker fake and no running services.</summary>
public class RunSimulationTests
{
    private const string DOCKER_FAKE = """
        @echo off
        if "%~1"=="inspect" (
            if "%ENERGYSIM_TEST_CONTAINER_STATE%"=="missing" (
                echo error: no such object: %ENERGYSIM_TEST_CONTAINER_NAME% 1>&2
                exit /b 1
            )
            echo %ENERGYSIM_TEST_CONTAINER_STATE%
            exit /b 0
        )
        if "%~1"=="ps" (
            if "%ENERGYSIM_TEST_CONTAINER_STATE%"=="true" echo %ENERGYSIM_TEST_CONTAINER_NAME%
            exit /b 0
        )
        echo unexpected Docker command 1>&2
        exit /b 2
        """;

    private const string CONTAINER_CHECK_HARNESS = """
        $ErrorActionPreference = 'Stop'
        $ProgressPreference = 'SilentlyContinue'
        $tokens = $null
        $parseErrors = $null
        $script = [System.Management.Automation.Language.Parser]::ParseFile(
            $env:ENERGYSIM_TEST_SCRIPT, [ref]$tokens, [ref]$parseErrors)
        if ($parseErrors.Count -gt 0) {
            throw 'Invalid simulation script'
        }
        $containerPort = [int]$env:ENERGYSIM_TEST_CONTAINER_PORT
        function Test-PortBusy([int]$port) {
            return ($port -eq $containerPort -and $env:ENERGYSIM_TEST_PORT_BUSY -eq 'true')
        }
        $busy = @()
        if ($env:ENERGYSIM_TEST_CONTAINER_NAME -eq 'energysim-rabbitmq' -and
            $env:ENERGYSIM_TEST_PORT_BUSY -eq 'true') {
            $busy = @($containerPort)
        }
        $containerCheckFound = $false
        foreach ($statement in $script.EndBlock.Statements) {
            if ($statement -is [System.Management.Automation.Language.IfStatementAst] -and
                $statement.Clauses[0].Item1.Extent.Text.Contains($env:ENERGYSIM_TEST_CONTAINER_NAME)) {
                . ([scriptblock]::Create($statement.Extent.Text))
                $containerCheckFound = $true
            }
        }
        if (-not $containerCheckFound) {
            throw 'Container check missing from simulation script'
        }
        Write-Output ($busy -contains $containerPort)
        """;

    /// <summary>Keeps busy ports protected unless the project's container is running.</summary>
    [WindowsTheory]
    [InlineData("energysim-rabbitmq", 5672, "missing", true, true)]
    [InlineData("energysim-rabbitmq", 5672, "false", true, true)]
    [InlineData("energysim-rabbitmq", 5672, "true", true, false)]
    [InlineData("influxdb", 8086, "missing", false, false)]
    [InlineData("influxdb", 8086, "missing", true, true)]
    [InlineData("influxdb", 8086, "false", false, false)]
    [InlineData("influxdb", 8086, "false", true, true)]
    [InlineData("influxdb", 8086, "true", false, false)]
    [InlineData("influxdb", 8086, "true", true, false)]
    public async Task CheckContainer_ContainerState_OnlyExemptsRunningContainer(string containerName, int containerPort, string containerState, bool portBusy, bool expectedPortBlocked)
    {
        // Arrange
        string repositoryRoot = findRepositoryRoot();
        string temporaryDirectory = Path.Combine(Path.GetTempPath(), "EnergySim-container-check-" + Environment.ProcessId + "-" + containerName + "-" + containerState + "-" + portBusy);
        Directory.CreateDirectory(temporaryDirectory);
        string dockerFakePath = Path.Combine(temporaryDirectory, "docker.cmd");
        await File.WriteAllTextAsync(dockerFakePath, DOCKER_FAKE, CancellationToken.None);
        try
        {
            ProcessStartInfo startInfo = new ProcessStartInfo();
            startInfo.FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
            startInfo.UseShellExecute = false;
            startInfo.CreateNoWindow = true;
            startInfo.RedirectStandardOutput = true;
            startInfo.RedirectStandardError = true;
            startInfo.ArgumentList.Add("-NoProfile");
            startInfo.ArgumentList.Add("-NonInteractive");
            startInfo.ArgumentList.Add("-OutputFormat");
            startInfo.ArgumentList.Add("Text");
            startInfo.ArgumentList.Add("-EncodedCommand");
            startInfo.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes(CONTAINER_CHECK_HARNESS)));
            startInfo.Environment["PATH"] = temporaryDirectory + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");
            startInfo.Environment["ENERGYSIM_TEST_CONTAINER_NAME"] = containerName;
            startInfo.Environment["ENERGYSIM_TEST_CONTAINER_STATE"] = containerState;
            startInfo.Environment["ENERGYSIM_TEST_CONTAINER_PORT"] = containerPort.ToString();
            startInfo.Environment["ENERGYSIM_TEST_PORT_BUSY"] = portBusy.ToString();
            startInfo.Environment["ENERGYSIM_TEST_SCRIPT"] = Path.Combine(repositoryRoot, "scripts", "run-simulation.ps1");
            using Process process = new Process();
            process.StartInfo = startInfo;

            // Act
            process.Start();
            Task<string> outputTask = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
            Task<string> errorTask = process.StandardError.ReadToEndAsync(CancellationToken.None);
            await process.WaitForExitAsync(CancellationToken.None);
            string output = await outputTask;
            string error = await errorTask;

            // Assert
            Assert.True(process.ExitCode == 0, error);
            Assert.Equal(expectedPortBlocked.ToString(), output.Trim());
            Assert.True(string.IsNullOrEmpty(error), error);
        }
        finally
        {
            File.Delete(dockerFakePath);
            Directory.Delete(temporaryDirectory);
        }
    }

    /// <summary>Finds the repository from the test output directory.</summary>
    private static string findRepositoryRoot()
    {
        DirectoryInfo? directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "scripts", "run-simulation.ps1")))
            {
                return directory.FullName;
            }
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException("Simulation script not found.");
    }
}
