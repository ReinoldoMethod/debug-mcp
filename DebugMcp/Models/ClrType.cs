namespace DebugMcp.Models;

/// <summary>
/// Identifies which CLR engine a process is running.
/// </summary>
public enum ClrType
{
    /// <summary>No .NET runtime detected.</summary>
    None,
    /// <summary>.NET Framework 2.0/3.5 (mscorwks.dll).</summary>
    FrameworkV2,
    /// <summary>.NET Framework 4.0-4.8 (clr.dll).</summary>
    FrameworkV4,
    /// <summary>.NET Core 2.0+ / .NET 5+ (coreclr.dll).</summary>
    CoreClr
}
