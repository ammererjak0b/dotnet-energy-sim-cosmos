using EnergySim.Messaging;
using EnergySim.Persistence;
using InfluxDB.Client.Writes;
using Microsoft.Extensions.Logging.Abstractions;

namespace EnergySim.UnitTests;

public sealed class PersistenceTests
{
    private static TelemetryMessage createMessage()
    {
        TelemetryMessage message = new TelemetryMessage();
        message.DeviceId = "battery-1";
        message.DeviceType = "Battery";
        message.RunId = "demo1-20261212-140500";
        message.RunName = "demo1";
        message.SimTimeUtc = new DateTime(2026, 6, 21, 6, 30, 0, DateTimeKind.Utc);
        message.Sequence = 7;
        message.State = "Running";
        message.Quality = TelemetryQuality.Good;
        addMeasurement(message, "ActivePower", -4000);
        addMeasurement(message, "StateOfCharge", 62.5);
        addMeasurement(message, "CellTemperature", 25); // not selected
        return message;
    }

    private static void addMeasurement(TelemetryMessage message, string name, double value)
    {
        Measurement measurement = new Measurement();
        measurement.Name = name;
        measurement.Value = value;
        message.Measurements.Add(measurement);
    }

    [Fact]
    public void map_BatteryMessage_WritesSelectedFieldsAndTags()
    {
        // Arrange
        TelemetryMessage message = createMessage();

        // Act
        string line = PointMapper.map(message)!.ToLineProtocol();

        // Assert
        Assert.StartsWith("battery,deviceId=battery-1,runId=demo1-20261212-140500,runName=demo1 ", line);
        Assert.Contains("activePowerW=-4000", line);
        Assert.Contains("stateOfChargePercent=62.5", line);
        Assert.Contains("sequence=7i", line);
        Assert.Contains("quality=\"Good\"", line);
        Assert.DoesNotContain("25", line.Split(' ')[1].Replace("62.5", string.Empty)); // cell temperature dropped
        Assert.EndsWith(" 1782023400000", line); // simulation time in ms
    }

    [Theory]
    [InlineData(TelemetryQuality.Bad, "Battery")]
    [InlineData(TelemetryQuality.Good, "Toaster")]
    public void map_UnusableMessage_ReturnsNull(TelemetryQuality quality, string deviceType)
    {
        // Arrange
        TelemetryMessage message = createMessage();
        message.Quality = quality;
        message.DeviceType = deviceType;

        // Act
        PointData? point = PointMapper.map(message);

        // Assert
        Assert.Null(point);
    }

    [Fact]
    public async Task storeAsync_DatabaseDownTwice_RetriesUntilStored()
    {
        // Arrange
        int calls = 0;
        TelemetryStore store = new TelemetryStore(delegate (PointData point, CancellationToken token)
        {
            calls++;
            if (calls < 3)
            {
                throw new HttpRequestException("database down");
            }

            return Task.CompletedTask;
        }, TimeSpan.Zero, NullLogger.Instance);

        // Act
        await store.storeAsync(createMessage(), CancellationToken.None);

        // Assert
        Assert.Equal(3, calls);
        Assert.Equal(1, store.StoredCount);
    }

    [Fact]
    public async Task storeAsync_BadMessage_CountsAndDoesNotWrite()
    {
        // Arrange
        int calls = 0;
        TelemetryStore store = new TelemetryStore(delegate (PointData point, CancellationToken token)
        {
            calls++;
            return Task.CompletedTask;
        }, TimeSpan.Zero, NullLogger.Instance);
        TelemetryMessage message = createMessage();
        message.Quality = TelemetryQuality.Bad;

        // Act
        await store.storeAsync(message, CancellationToken.None);

        // Assert
        Assert.Equal(0, calls);
        Assert.Equal(1, store.SkippedCount);
    }
}
