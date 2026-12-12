using EnergySim.Modbus;

namespace EnergySim.UnitTests;

public sealed class RunInfoTests
{
    [Fact]
    public void create_NameAndStart_BuildsIdWithUtcTime()
    {
        // Arrange
        DateTimeOffset started = new DateTimeOffset(2026, 12, 12, 15, 5, 7, TimeSpan.FromHours(1));

        // Act
        RunInfo run = RunInfo.create("demo1", started);

        // Assert
        Assert.Equal("demo1-20261212-140507", run.Id);
        Assert.Equal("demo1", run.Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("demo 1")]
    [InlineData("abcdefghijklmnopqrstuvwxyz1234567")]
    public void validateName_InvalidName_Throws(string name)
    {
        // Arrange, Act, Assert
        Assert.Throws<ArgumentException>(delegate () { RunInfo.validateName(name); });
    }

    [Fact]
    public void decode_EncodedRunWithLongestName_ReturnsSameRun()
    {
        // Arrange
        RunInfo run = RunInfo.create("my-run_with-a-name-of-32-chars-x", new DateTimeOffset(2026, 12, 12, 23, 59, 59, TimeSpan.Zero));

        // Act
        RunInfo decoded = RunInfoCodec.decode(RunInfoCodec.encode(run));

        // Assert
        Assert.Equal(run.Id, decoded.Id);
        Assert.Equal(run.Name, decoded.Name);
    }

    [Fact]
    public void decode_EmptyRegisters_Throws()
    {
        // Arrange
        int[] registers = new int[RunInfoCodec.REGISTER_COUNT];

        // Act, Assert
        Assert.Throws<ArgumentException>(delegate () { RunInfoCodec.decode(registers); });
    }
}
