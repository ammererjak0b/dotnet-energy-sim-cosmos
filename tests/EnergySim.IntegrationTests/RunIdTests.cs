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
        using ClockModbusClient client = new ClockModbusClient("127.0.0.1", options.Port, 1);
        client.connect();
        string firstId = readRunId(client);

        // Act
        clock.Now = clock.Now.AddMinutes(1);
        authority.execute(ClockAction.Restart, 60, clock.Now);
        while (readRunId(client) == firstId)
        {
            await Task.Delay(20, stop.Token); // the timeout fails the test
        }

        string secondId = readRunId(client);
        client.Disconnect();
        stop.Cancel();
        await Task.WhenAny(running);

        // Assert
        Assert.Equal("demo1-20261212-140500", firstId);
        Assert.Equal("demo1-20261212-140600", secondId);
    }

    private static string readRunId(ClockModbusClient client)
    {
        return RunInfoCodec.decode(client.readInputRegisters(RunInfoCodec.REGISTER_ADDRESS, RunInfoCodec.REGISTER_COUNT)).Id;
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
