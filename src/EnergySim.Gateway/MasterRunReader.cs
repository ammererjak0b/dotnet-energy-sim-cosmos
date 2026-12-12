using EnergySim.Modbus;

namespace EnergySim.Gateway;

/// <summary>Asks the master for the current run. Keeps the last answer while the master is gone.</summary>
public sealed class MasterRunReader : IDisposable
{
    private const byte MASTER_UNIT_ID = 1;

    private readonly string _host;
    private readonly int _port;
    private ClockModbusClient? _client;

    public MasterRunReader(string host, int port)
    {
        _host = host;
        _port = port;
    }

    public RunInfo? Current { get; private set; } // null until the master answered once

    public string Error { get; private set; } = string.Empty; // reason of the last failed read

    public void refresh()
    {
        try
        {
            if (_client == null)
            {
                _client = new ClockModbusClient(_host, _port, MASTER_UNIT_ID);
                _client.connect();
            }

            Current = RunInfoCodec.decode(_client.readInputRegisters(RunInfoCodec.REGISTER_ADDRESS, RunInfoCodec.REGISTER_COUNT));
            Error = string.Empty;
        }
        catch (Exception exception) // EasyModbus throws many types
        {
            Error = exception.Message;
            Dispose(); // reconnect next time, also after a master restart
        }
    }

    public void Dispose()
    {
        if (_client == null)
        {
            return;
        }

        try
        {
            _client.Dispose();
        }
        catch (IOException)
        {
            // connection already broken
        }

        _client = null;
    }
}
