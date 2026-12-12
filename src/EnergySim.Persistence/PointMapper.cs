using EnergySim.Messaging;
using InfluxDB.Client.Api.Domain;
using InfluxDB.Client.Writes;

namespace EnergySim.Persistence;

/// <summary>Pure mapping from a message to an InfluxDB point. Only the values the team selected. Contract: docs/contracts/influxdb.md.</summary>
public static class PointMapper
{
    private const string UNKNOWN_RUN = "unknown"; // gateway never reached the master

    private static readonly Dictionary<string, string> FIELD_NAMES = createFieldNames(); // key measurement/value name

    /// <summary>Null when the message cannot be a point: Bad, no simulation time, no device id or unknown type.</summary>
    public static PointData? map(TelemetryMessage message)
    {
        if (message.Quality == TelemetryQuality.Bad || message.SimTimeUtc == null)
        {
            return null;
        }

        if (string.IsNullOrEmpty(message.DeviceId) || string.IsNullOrEmpty(message.DeviceType) || message.Measurements == null || message.WarnFlags == null)
        {
            return null;
        }

        string measurementName = message.DeviceType.ToLowerInvariant();
        if (!FIELD_NAMES.ContainsKey(measurementName + "/ActivePower"))
        {
            return null;
        }

        PointData point = PointData.Measurement(measurementName)
            .Tag("deviceId", message.DeviceId)
            .Tag("runId", nameOrUnknown(message.RunId))
            .Tag("runName", nameOrUnknown(message.RunName))
            .Field("state", message.State)
            .Field("faultCode", (long)message.FaultCode)
            .Field("warnFlags", string.Join(",", message.WarnFlags))
            .Field("quality", message.Quality.ToString())
            .Field("sequence", (long)message.Sequence)
            .Timestamp(message.SimTimeUtc.Value.ToUniversalTime(), WritePrecision.Ms);

        foreach (Measurement measurement in message.Measurements)
        {
            string? fieldName;
            if (FIELD_NAMES.TryGetValue(measurementName + "/" + measurement.Name, out fieldName))
            {
                point = point.Field(fieldName, measurement.Value); // always double, the type of a field must not change
            }
        }

        return point;
    }

    private static string nameOrUnknown(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return UNKNOWN_RUN;
        }

        return text;
    }

    private static Dictionary<string, string> createFieldNames()
    {
        Dictionary<string, string> names = new Dictionary<string, string>();
        names.Add("pv/ActivePower", "activePowerW");
        names.Add("pv/DailyEnergy", "dailyEnergyWh");
        names.Add("pv/Irradiance", "irradianceWm2");
        names.Add("battery/ActivePower", "activePowerW");
        names.Add("battery/StateOfCharge", "stateOfChargePercent");
        names.Add("battery/ChargedEnergy", "chargedEnergyWh");
        names.Add("battery/DischargedEnergy", "dischargedEnergyWh");
        names.Add("charger/ActivePower", "activePowerW");
        names.Add("charger/Port1Power", "port1PowerW");
        names.Add("charger/Port2Power", "port2PowerW");
        names.Add("charger/Port1VehicleSoc", "port1VehicleSocPercent");
        names.Add("charger/Port2VehicleSoc", "port2VehicleSocPercent");
        names.Add("wind/ActivePower", "activePowerW");
        names.Add("wind/WindSpeed", "windSpeedMs");
        names.Add("wind/Energy", "energyWh");
        return names;
    }
}
