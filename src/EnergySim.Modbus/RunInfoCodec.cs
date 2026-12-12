namespace EnergySim.Modbus;

/// <summary>Run id in the master's input registers: version, length, one ASCII character per register.</summary>
public static class RunInfoCodec
{
    public const int REGISTER_ADDRESS = 200;
    public const int REGISTER_COUNT = 50;
    private const int VERSION = 1;
    private const int HEADER_REGISTERS = 2;
    private const int MAX_ID_LENGTH = REGISTER_COUNT - HEADER_REGISTERS;

    public static int[] encode(RunInfo run)
    {
        ArgumentNullException.ThrowIfNull(run);
        int[] registers = new int[REGISTER_COUNT];
        registers[0] = VERSION;
        registers[1] = run.Id.Length;
        for (int index = 0; index < run.Id.Length; index++)
        {
            registers[HEADER_REGISTERS + index] = run.Id[index];
        }

        return registers;
    }

    public static RunInfo decode(int[] registers)
    {
        ArgumentNullException.ThrowIfNull(registers);
        if (registers.Length != REGISTER_COUNT || registers[0] != VERSION || registers[1] < 1 || registers[1] > MAX_ID_LENGTH)
        {
            throw new ArgumentException("Invalid run information block.", nameof(registers));
        }

        char[] characters = new char[registers[1]];
        for (int index = 0; index < characters.Length; index++)
        {
            characters[index] = (char)registers[HEADER_REGISTERS + index];
        }

        return RunInfo.parse(new string(characters));
    }
}
