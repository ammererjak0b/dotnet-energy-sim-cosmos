using EnergySim.Messaging;
using InfluxDB.Client.Core.Exceptions;
using InfluxDB.Client.Writes;
using Microsoft.Extensions.Logging;

namespace EnergySim.Persistence;

/// <summary>Stores one message: returns when the message may be acknowledged (saved or deliberately dropped).</summary>
public sealed class TelemetryStore
{
    private readonly Func<PointData, CancellationToken, Task> _write;
    private readonly TimeSpan _retryDelay;
    private readonly ILogger _logger;

    public TelemetryStore(Func<PointData, CancellationToken, Task> write, TimeSpan retryDelay, ILogger logger)
    {
        _write = write;
        _retryDelay = retryDelay;
        _logger = logger;
    }

    public long StoredCount { get; private set; }

    public long SkippedCount { get; private set; } // Bad or unusable, never stored

    public async Task storeAsync(TelemetryMessage message, CancellationToken cancellationToken)
    {
        PointData? point = PointMapper.map(message);
        if (point == null)
        {
            SkippedCount++;
            _logger.LogWarning("skipped {DeviceId} quality {Quality} ({Error}), skipped so far: {Count}", message.DeviceId, message.Quality, message.Error, SkippedCount);
            return;
        }

        while (true)
        {
            try
            {
                await _write(point, cancellationToken);
                StoredCount++;
                return;
            }
            catch (Exception exception) when (exception is BadRequestException || exception is UnprocessableEntityException)
            {
                SkippedCount++; // the database refuses this point, a retry would loop forever
                _logger.LogError("rejected {DeviceId} seq {Sequence}: {Reason}", message.DeviceId, message.Sequence, exception.Message);
                return;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogError("write failed, next try in {Seconds} s: {Reason}", _retryDelay.TotalSeconds, exception.Message);
                await Task.Delay(_retryDelay, cancellationToken);
            }
        }
    }
}
