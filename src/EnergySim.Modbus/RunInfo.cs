using System.Globalization;

namespace EnergySim.Modbus;

/// <summary>One simulation run, defined by the master: name plus real start time. Contract: docs/contracts/time.md.</summary>
public sealed class RunInfo
{
    public const string DEFAULT_NAME = "run";
    public const int MAX_NAME_LENGTH = 32;
    private const string TIME_FORMAT = "yyyyMMdd-HHmmss";
    private const int SUFFIX_LENGTH = 16; // "-" + time

    private RunInfo(string name, string id)
    {
        Name = name;
        Id = id;
    }

    public string Name { get; }

    public string Id { get; } // <name>-<yyyyMMdd-HHmmss>, UTC

    public static RunInfo create(string name, DateTimeOffset startedUtc)
    {
        validateName(name);
        string time = startedUtc.UtcDateTime.ToString(TIME_FORMAT, CultureInfo.InvariantCulture);
        return new RunInfo(name, name + "-" + time);
    }

    /// <summary>Splits a received run id back into name and id.</summary>
    public static RunInfo parse(string id)
    {
        if (id.Length <= SUFFIX_LENGTH)
        {
            throw new ArgumentException("Run id is too short.", nameof(id));
        }

        string name = id.Substring(0, id.Length - SUFFIX_LENGTH);
        validateName(name);
        return new RunInfo(name, id);
    }

    public static void validateName(string name)
    {
        if (name.Length == 0 || name.Length > MAX_NAME_LENGTH)
        {
            throw new ArgumentException("Run name must contain 1 to " + MAX_NAME_LENGTH + " characters.", nameof(name));
        }

        foreach (char character in name)
        {
            if (!char.IsAsciiLetterOrDigit(character) && character != '-' && character != '_')
            {
                throw new ArgumentException("Run name may contain only ASCII letters, digits, hyphen and underscore.", nameof(name));
            }
        }
    }
}
