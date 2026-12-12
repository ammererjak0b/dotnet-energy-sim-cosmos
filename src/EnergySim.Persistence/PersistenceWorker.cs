using EnergySim.Messaging;
using InfluxDB.Client;
using InfluxDB.Client.Writes;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EnergySim.Persistence;

/// <summary>Consumes the durable queue and writes to InfluxDB. Reconnects when the broker is lost.</summary>
public sealed class PersistenceWorker : BackgroundService
{
    private const string QUEUE_NAME = "energysim.persistence";
    private const int RETRY_SECONDS = 20; // team decision
    private const int BACKOFF_START_MS = 1000;
    private const int BACKOFF_MAX_MS = 10000;
    private const int REPORT_EVERY = 100; // stored points per progress line

    private readonly RabbitOptions _rabbit;
    private readonly InfluxOptions _influx;
    private readonly InfluxDBClient _client;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<PersistenceWorker> _logger;
    private readonly TelemetryStore _store;
    private CancellationToken _stoppingToken;

    public PersistenceWorker(RabbitOptions rabbit, InfluxOptions influx, InfluxDBClient client, IHostApplicationLifetime lifetime, ILogger<PersistenceWorker> logger)
    {
        _rabbit = rabbit;
        _influx = influx;
        _client = client;
        _lifetime = lifetime;
        _logger = logger;
        _store = new TelemetryStore(writeAsync, TimeSpan.FromSeconds(RETRY_SECONDS), logger);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _stoppingToken = stoppingToken;
        Task quitWatcher = Task.Run(delegate () { return watchQuitAsync(stoppingToken); }); // own thread: Console.In blocks when stdin is a pipe
        await using TelemetryConsumer consumer = new TelemetryConsumer(_rabbit, Routing.BIND_ALL, storeAsync, reportInvalidAsync, QUEUE_NAME);
        int backoffMs = BACKOFF_START_MS;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await consumer.connectAsync(stoppingToken);
            }
            catch (BrokerUnavailableException exception)
            {
                _logger.LogError("broker: {Reason}, next try in {Delay} ms", exception.Message, backoffMs);
                await Task.Delay(backoffMs, stoppingToken);
                backoffMs = Math.Min(backoffMs * 2, BACKOFF_MAX_MS);
                continue;
            }

            backoffMs = BACKOFF_START_MS;
            _logger.LogInformation("persistence connected, queue {Queue} -> {Url} bucket {Bucket}, Ctrl+C or quit to stop", QUEUE_NAME, _influx.Url, _influx.Bucket);
            await consumer.Closed.WaitAsync(stoppingToken); // returns when the connection is lost
            _logger.LogError("broker connection lost, reconnecting");
        }
    }

    private async Task storeAsync(TelemetryMessage message)
    {
        long storedBefore = _store.StoredCount;
        await _store.storeAsync(message, _stoppingToken);
        if (_store.StoredCount > storedBefore && _store.StoredCount % REPORT_EVERY == 1)
        {
            _logger.LogInformation("stored {Count} points, last {DeviceId} {SimTime:O}", _store.StoredCount, message.DeviceId, message.SimTimeUtc);
        }
    }

    private Task reportInvalidAsync(string reason)
    {
        _logger.LogWarning("invalid message discarded: {Reason}", reason);
        return Task.CompletedTask;
    }

    private async Task writeAsync(PointData point, CancellationToken cancellationToken)
    {
        await _client.GetWriteApiAsync().WritePointAsync(point, _influx.Bucket, _influx.Org, cancellationToken);
    }

    /// <summary>Typing quit on stdin stops the app like Ctrl+C. Closed stdin is ignored.</summary>
    private async Task watchQuitAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                string? line = await Console.In.ReadLineAsync(stoppingToken);
                if (line == null)
                {
                    return; // stdin closed
                }

                if (line.Trim().ToLowerInvariant() == "quit")
                {
                    _lifetime.StopApplication();
                }
            }
        }
        catch (OperationCanceledException)
        {
            // already stopping
        }
    }
}
