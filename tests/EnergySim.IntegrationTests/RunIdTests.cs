using EnergySim.Modbus;
using EnergySim.Time;

namespace EnergySim.IntegrationTests;

/// <summary>Real time service: the run id is readable over Modbus and changes at a restart. Contract: docs/contracts/time.md.</summary>
[Trait("Category", "Integration")]
public sealed class RunIdTests
{
    private const int TIMEOUT_SECONDS = 10;

    /// <summary>Settable wall clock, so two runs get different ids. Monotonic timestamps stay real.</summary>
    private sealed class WallClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new DateTimeOffset(2026, 12, 12, 14, 5, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }

    [Fact]
    public async Task runAsync_Restart_PublishesNewRunId()
    {
        // Arrange
        WallClock clock = new WallClock();
        TimeServiceOptions options = new TimeServiceOptions();
        options.Port = findFreePort();
        options.RunName = "demo1";
        TimeAuthority authority = new TimeAuthority(clock, clock.Now, 60, TimeSpan.FromMilliseconds(100));
        using ClockServiceHost host = new ClockServiceHost(authority, clock, options);
        using CancellationTokenSource stop = new CancellationTokenSource(TimeSpan.FromSeconds(TIMEOUT_SECONDS));
        Task running = host.runAsync(stop.Token);
        string firstId = await readRunIdAsync(options.Port, stop.Token);

        // Act
        clock.Now = clock.Now.AddMinutes(1);
        authority.execute(ClockAction.Restart, 60, clock.Now);
        string secondId = firstId;
        while (secondId == firstId)
        {
            await Task.Delay(20, stop.Token); // the timeout fails the test
            secondId = await readRunIdAsync(options.Port, stop.Token);
        }

        stop.Cancel();
        await Task.WhenAny(running);

        // Assert
        Assert.Equal("demo1-20261212-140500", firstId);
        Assert.Equal("demo1-20261212-140600", secondId);
    }

    /// <summary>Retries until the service answers, like the gateway does. A slow machine needs more than one attempt.</summary>
    private static async Task<string> readRunIdAsync(int port, CancellationToken cancellationToken)
    {
        while (true)
        {
            try
            {
                using ClockModbusClient client = new ClockModbusClient("127.0.0.1", port, 1);
                client.connect();
                return RunInfoCodec.decode(client.readInputRegisters(RunInfoCodec.REGISTER_ADDRESS, RunInfoCodec.REGISTER_COUNT)).Id;
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested) // EasyModbus throws many types
            {
                await Task.Delay(100, cancellationToken);
            }
        }
    }

    private static int findFreePort()
    {
        System.Net.Sockets.TcpListener listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
