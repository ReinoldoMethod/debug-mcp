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
/// MCP tool for recycling an IIS application pool. Useful for releasing DLL locks so builds can succeed.
/// </summary>
[McpServerToolType]
public sealed class IisRecyclePoolTool
{
    private readonly IIisService _iisService;
    private readonly IDebugSessionManager _sessionManager;
    private readonly ILogger<IisRecyclePoolTool> _logger;

    public IisRecyclePoolTool(IIisService iisService, IDebugSessionManager sessionManager, ILogger<IisRecyclePoolTool> logger)
    {
        _iisService = iisService;
        _sessionManager = sessionManager;
        _logger = logger;
    }

    /// <summary>
    /// Recycle an IIS application pool to release DLL locks and restart the worker process.
    /// </summary>
    /// <param name="appPoolName">Name of the application pool to recycle.</param>
    /// <param name="confirm">Must be true to confirm the recycle operation.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Recycle result or error response.</returns>
    [McpServerTool(Name = "iis_recycle_pool", Title = "Recycle IIS App Pool",
        ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description("Recycle an IIS application pool. This gracefully restarts the worker process, releasing DLL file locks so builds can succeed. Requires administrator privileges.")]
    public async Task<string> RecyclePoolAsync(
        [Description("Name of the application pool to recycle")] string appPoolName,
        [Description("Must be true to confirm the recycle operation")] bool confirm,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        _logger.ToolInvoked("iis_recycle_pool", JsonSerializer.Serialize(new { appPoolName, confirm }));

        try
        {
            if (!confirm)
            {
                _logger.ToolError("iis_recycle_pool", ErrorCodes.InvalidParameter);
                return CreateErrorResponse(ErrorCodes.InvalidParameter, "The confirm parameter must be true to proceed with the recycle operation.");
            }

            if (!IisPrivilegeChecker.IsElevated())
            {
                _logger.ToolError("iis_recycle_pool", ErrorCodes.ElevationRequired);
                return CreateErrorResponse(ErrorCodes.ElevationRequired, "This operation requires administrator privileges. Restart with elevated permissions.");
            }

            if (!_iisService.IsAvailable)
            {
                _logger.ToolError("iis_recycle_pool", ErrorCodes.IisNotInstalled);
                return CreateErrorResponse(ErrorCodes.IisNotInstalled, "IIS is not installed or appcmd.exe was not found on this machine.");
            }

            if (string.IsNullOrWhiteSpace(appPoolName))
            {
                _logger.ToolError("iis_recycle_pool", ErrorCodes.AppPoolNotFound);
                return CreateErrorResponse(ErrorCodes.AppPoolNotFound, "Application pool name is required.");
            }

            // Get the current worker PID before recycle (if any)
            var workerBefore = await _iisService.GetWorkerForPoolAsync(appPoolName, cancellationToken);
            var oldPid = workerBefore?.Pid;

            // If currently attached to this pool's worker, disconnect first
            if (_sessionManager.CurrentSession != null && oldPid.HasValue &&
                _sessionManager.CurrentSession.ProcessId == oldPid.Value)
            {
                await _sessionManager.DisconnectAsync(false, cancellationToken);
            }

            // Perform the recycle
            await _iisService.RecyclePoolAsync(appPoolName, cancellationToken);

            stopwatch.Stop();
            _logger.ToolCompleted("iis_recycle_pool", stopwatch.ElapsedMilliseconds);

            return JsonSerializer.Serialize(new
            {
                success = true,
                appPoolName,
                oldWorkerPid = oldPid,
                message = $"Application pool '{appPoolName}' has been recycled. DLL file locks have been released."
            }, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
        {
            _logger.ToolError("iis_recycle_pool", ErrorCodes.AppPoolNotFound);
            return CreateErrorResponse(ErrorCodes.AppPoolNotFound, $"Application pool '{appPoolName}' was not found.", new { appPoolName });
        }
        catch (Exception ex)
        {
            _logger.ToolError("iis_recycle_pool", ErrorCodes.RecycleFailed);
            return CreateErrorResponse(
                ErrorCodes.RecycleFailed,
                $"Failed to recycle application pool '{appPoolName}': {ex.Message}",
                new { appPoolName, exceptionType = ex.GetType().Name });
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
