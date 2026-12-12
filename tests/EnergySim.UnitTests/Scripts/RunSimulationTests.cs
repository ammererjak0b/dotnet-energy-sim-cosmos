using System.Diagnostics;
using System.Text;

namespace EnergySim.UnitTests.Scripts;

/// <summary>Checks broker detection with a native Docker fake and no running services.</summary>
public class RunSimulationTests
{
    private const string DOCKER_FAKE = """
        @echo off
        if "%~1"=="inspect" (
            if "%ENERGYSIM_TEST_BROKER_STATE%"=="missing" (
                echo error: no such object: energysim-rabbitmq 1>&2
                exit /b 1
            )
            echo %ENERGYSIM_TEST_BROKER_STATE%
            exit /b 0
        )
        if "%~1"=="ps" (
            if "%ENERGYSIM_TEST_BROKER_STATE%"=="true" echo energysim-rabbitmq
            exit /b 0
        )
        echo unexpected Docker command 1>&2
        exit /b 2
        """;

    private const string BROKER_CHECK_HARNESS = """
        $ErrorActionPreference = 'Stop'
        $ProgressPreference = 'SilentlyContinue'
        $tokens = $null
        $parseErrors = $null
        $script = [System.Management.Automation.Language.Parser]::ParseFile(
            $env:ENERGYSIM_TEST_SCRIPT, [ref]$tokens, [ref]$parseErrors)
        if ($parseErrors.Count -gt 0) {
            throw 'Invalid simulation script'
        }
        $busy = @(5672)
        $brokerCheckFound = $false
        foreach ($statement in $script.EndBlock.Statements) {
            if ($statement -is [System.Management.Automation.Language.IfStatementAst] -and
                $statement.Extent.Text.Contains('energysim-rabbitmq')) {
                . ([scriptblock]::Create($statement.Extent.Text))
                $brokerCheckFound = $true
            }
        }
        if (-not $brokerCheckFound) {
            throw 'Broker check missing from simulation script'
        }
        if ($busy -contains 5672) {
            Write-Output 'broker-port-required'
        }
        else {
            Write-Output 'broker-port-exempt'
        }
        """;

    /// <summary>Keeps port protection unless the project's broker is running.</summary>
    [WindowsTheory]
    [InlineData("missing", "broker-port-required")]
    [InlineData("false", "broker-port-required")]
    [InlineData("true", "broker-port-exempt")]
    public async Task CheckBroker_ContainerState_OnlyExemptsRunningBroker(string brokerState, string expectedResult)
    {
        // Arrange
        string repositoryRoot = findRepositoryRoot();
        string temporaryDirectory = Path.Combine(Path.GetTempPath(), "EnergySim-broker-check-" + Environment.ProcessId + "-" + brokerState);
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
            startInfo.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes(BROKER_CHECK_HARNESS)));
            startInfo.Environment["PATH"] = temporaryDirectory + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");
            startInfo.Environment["ENERGYSIM_TEST_BROKER_STATE"] = brokerState;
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
            Assert.Equal(expectedResult, output.Trim());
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
