using System.ComponentModel;
using System.Diagnostics;
using DebugMcp.Models;
using Microsoft.Extensions.Logging;

namespace DebugMcp.Services;

/// <summary>
/// Detects which CLR engine a process is running by examining its loaded modules.
/// </summary>
public sealed class ClrDetector : IClrDetector
{
    private readonly ILogger<ClrDetector> _logger;

    public ClrDetector(ILogger<ClrDetector> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    public ClrType Detect(int pid)
    {
        try
        {
            var process = Process.GetProcessById(pid);
            var modules = process.Modules;

            foreach (ProcessModule module in modules)
            {
                var moduleName = Path.GetFileName(module.FileName)?.ToLowerInvariant();

                if (moduleName is "coreclr.dll" or "libcoreclr.so" or "libcoreclr.dylib")
                {
                    _logger.LogDebug("Detected CoreCLR in process {Pid} via {Module}", pid, moduleName);
                    return ClrType.CoreClr;
                }

                if (moduleName is "clr.dll")
                {
                    _logger.LogDebug("Detected .NET Framework v4 in process {Pid} via {Module}", pid, moduleName);
                    return ClrType.FrameworkV4;
                }

                if (moduleName is "mscorwks.dll")
                {
                    _logger.LogDebug("Detected .NET Framework v2 in process {Pid} via {Module}", pid, moduleName);
                    return ClrType.FrameworkV2;
                }
            }
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogDebug(ex, "Process {Pid} has exited during CLR detection", pid);
        }
        catch (Win32Exception ex)
        {
            _logger.LogDebug(ex, "Access denied when detecting CLR for process {Pid}", pid);
        }

        return ClrType.None;
    }
}
