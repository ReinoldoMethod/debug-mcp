namespace DebugMcp.Services;

using DebugMcp.Models;

/// <summary>
/// Detects which CLR engine a process is running.
/// </summary>
public interface IClrDetector
{
    /// <summary>
    /// Detects the CLR type loaded in a process by examining its loaded modules.
    /// </summary>
    ClrType Detect(int pid);
}
