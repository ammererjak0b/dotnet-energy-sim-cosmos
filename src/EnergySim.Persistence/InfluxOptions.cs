using Microsoft.Extensions.Configuration;

namespace EnergySim.Persistence;

/// <summary>Database settings. Url, org, bucket from configuration, the token only from the environment (INFLUXDB_TOKEN).</summary>
public sealed class InfluxOptions
{
    public const string TOKEN_VARIABLE = "INFLUXDB_TOKEN";

    private InfluxOptions(string url, string org, string bucket, string token)
    {
        Url = url;
        Org = org;
        Bucket = bucket;
        Token = token;
    }

    public string Url { get; }

    public string Org { get; }

    public string Bucket { get; }

    public string Token { get; }

    /// <summary>Throws InvalidOperationException for a missing value.</summary>
    public static InfluxOptions load(IConfiguration configuration)
    {
        string url = readRequired(configuration, "Influx:Url");
        string org = readRequired(configuration, "Influx:Org");
        string bucket = readRequired(configuration, "Influx:Bucket");
        string token = readRequired(configuration, TOKEN_VARIABLE); // environment variables are part of the configuration
        return new InfluxOptions(url, org, bucket, token);
    }

    private static string readRequired(IConfiguration configuration, string key)
    {
        string? value = configuration[key];
        if (string.IsNullOrEmpty(value))
        {
            throw new InvalidOperationException(key + " is not set (see .env.example and appsettings.json)");
        }

        return value;
    }
}
