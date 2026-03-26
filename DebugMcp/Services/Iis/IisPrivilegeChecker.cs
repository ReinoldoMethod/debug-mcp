using System.Runtime.InteropServices;
using System.Security.Principal;

namespace DebugMcp.Services.Iis;

/// <summary>
/// Checks whether the current process is running with elevated (Administrator) privileges,
/// which is required for most IIS management operations.
/// </summary>
public static class IisPrivilegeChecker
{
    /// <summary>
    /// Returns true if the current process is running elevated on Windows; false otherwise.
    /// </summary>
    public static bool IsElevated()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            return false;

        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }
}
