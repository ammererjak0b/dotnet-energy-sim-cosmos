namespace EnergySim.UnitTests.Scripts;

/// <summary>Runs Windows PowerShell regression tests only on Windows.</summary>
public sealed class WindowsTheoryAttribute : TheoryAttribute
{
    /// <summary>Marks other platforms as skipped.</summary>
    public WindowsTheoryAttribute()
    {
        if (!OperatingSystem.IsWindows())
        {
            Skip = "Requires Windows PowerShell 5.1.";
        }
    }
}
