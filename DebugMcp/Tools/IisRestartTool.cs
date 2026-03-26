using System.ComponentModel;
using System.Text.Json;
using DebugMcp.Infrastructure;
using DebugMcp.Models;
using DebugMcp.Services;
using DebugMcp.Services.Iis;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

namespace DebugMcp.Tools;

/// <summary>
/// MCP tool for restarting IIS entirely via iisreset.
/// </summary>
[McpServerToolType]
public sealed class IisRestartTool
{
    private readonly IIisService _iisService;
    private readonly IDebugSessionManager _sessionManager;
    private readonly ILogger<IisRestartTool> _logger;

    public IisRestartTool(IIisService iisService, IDebugSessionManager sessionManager, ILogger<IisRestartTool> logger)
    {
        _iisService = iisService;
        _sessionManager = sessionManager;
        _logger = logger;
    }

    /// <summary>
    /// Restart IIS entirely via iisreset. This restarts ALL sites and application pools.
    /// </summary>
    /// <param name="confirm">Must be true to confirm the restart operation.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Restart result or error response.</returns>
    [McpServerTool(Name = "iis_restart", Title = "Restart IIS",
        ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description("Restart IIS entirely via iisreset. WARNING: This restarts ALL IIS sites and pools on the machine. Requires administrator privileges.")]
    public async Task<string> RestartAsync(
        [Description("Must be true to confirm the restart operation")] bool confirm,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        _logger.ToolInvoked("iis_restart", JsonSerializer.Serialize(new { confirm }));

        try
        {
            if (!confirm)
            {
                _logger.ToolError("iis_restart", ErrorCodes.InvalidParameter);
                return CreateErrorResponse(ErrorCodes.InvalidParameter, "The confirm parameter must be true to proceed with the IIS restart.");
            }

            if (!IisPrivilegeChecker.IsElevated())
            {
                _logger.ToolError("iis_restart", ErrorCodes.ElevationRequired);
                return CreateErrorResponse(ErrorCodes.ElevationRequired, "This operation requires administrator privileges. Restart with elevated permissions.");
            }

            if (!_iisService.IsAvailable)
            {
                _logger.ToolError("iis_restart", ErrorCodes.IisNotInstalled);
                return CreateErrorResponse(ErrorCodes.IisNotInstalled, "IIS is not installed or appcmd.exe was not found on this machine.");
            }

            // If any debug session is active, disconnect first
            if (_sessionManager.CurrentSession != null)
            {
                await _sessionManager.DisconnectAsync(false, cancellationToken);
            }

            await _iisService.RestartIisAsync(cancellationToken);

            stopwatch.Stop();
            _logger.ToolCompleted("iis_restart", stopwatch.ElapsedMilliseconds);

            return JsonSerializer.Serialize(new
            {
                success = true,
                message = "IIS restarted via iisreset.",
                warning = "This restarts ALL IIS sites and pools"
            }, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (Exception ex)
        {
            _logger.ToolError("iis_restart", ErrorCodes.IisOperationFailed);
            return CreateErrorResponse(
                ErrorCodes.IisOperationFailed,
                $"Failed to restart IIS: {ex.Message}",
                new { exceptionType = ex.GetType().Name });
        }
    }

    private static string CreateErrorResponse(string code, string message, object? details = null)
    {
        var response = new
        {
            success = false,
            error = new
            {
                code,
                message,
                details
            }
        };

        return JsonSerializer.Serialize(response, new JsonSerializerOptions { WriteIndented = true });
    }
}
