using System.ComponentModel;
using System.Text.Json;
using DebugMcp.Infrastructure;
using DebugMcp.Models;
using DebugMcp.Services.Iis;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

namespace DebugMcp.Tools;

/// <summary>
/// MCP tool for stopping or starting an IIS application pool.
/// </summary>
[McpServerToolType]
public sealed class IisManagePoolTool
{
    private readonly IIisService _iisService;
    private readonly ILogger<IisManagePoolTool> _logger;

    public IisManagePoolTool(IIisService iisService, ILogger<IisManagePoolTool> logger)
    {
        _iisService = iisService;
        _logger = logger;
    }

    /// <summary>
    /// Stop or start an IIS application pool. Stopping kills the w3wp.exe worker process and releases ALL file locks.
    /// </summary>
    /// <param name="appPoolName">Name of the application pool to manage.</param>
    /// <param name="action">Action to perform: "stop" or "start".</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Operation result or error response.</returns>
    [McpServerTool(Name = "iis_manage_pool", Title = "Manage IIS App Pool",
        ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description("Stop or start an IIS application pool. Stopping kills the w3wp.exe worker process and releases ALL file locks, enabling rebuilds. Starting restarts the pool.")]
    public async Task<string> ManagePoolAsync(
        [Description("Name of the application pool to manage")] string appPoolName,
        [Description("Action to perform: \"stop\" or \"start\"")] string action,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        _logger.ToolInvoked("iis_manage_pool", JsonSerializer.Serialize(new { appPoolName, action }));

        try
        {
            if (!IisPrivilegeChecker.IsElevated())
            {
                _logger.ToolError("iis_manage_pool", ErrorCodes.ElevationRequired);
                return CreateErrorResponse(ErrorCodes.ElevationRequired, "This operation requires administrator privileges. Restart with elevated permissions.");
            }

            if (!_iisService.IsAvailable)
            {
                _logger.ToolError("iis_manage_pool", ErrorCodes.IisNotInstalled);
                return CreateErrorResponse(ErrorCodes.IisNotInstalled, "IIS is not installed or appcmd.exe was not found on this machine.");
            }

            if (string.IsNullOrWhiteSpace(appPoolName))
            {
                _logger.ToolError("iis_manage_pool", ErrorCodes.AppPoolNotFound);
                return CreateErrorResponse(ErrorCodes.AppPoolNotFound, "Application pool name is required.");
            }

            var normalizedAction = action?.Trim().ToLowerInvariant();
            if (normalizedAction != "stop" && normalizedAction != "start")
            {
                _logger.ToolError("iis_manage_pool", ErrorCodes.InvalidParameter);
                return CreateErrorResponse(ErrorCodes.InvalidParameter, $"Invalid action '{action}'. Must be \"stop\" or \"start\".");
            }

            if (normalizedAction == "stop")
            {
                await _iisService.StopPoolAsync(appPoolName, cancellationToken);
            }
            else
            {
                await _iisService.StartPoolAsync(appPoolName, cancellationToken);
            }

            stopwatch.Stop();
            _logger.ToolCompleted("iis_manage_pool", stopwatch.ElapsedMilliseconds);

            var message = normalizedAction == "stop"
                ? $"Application pool '{appPoolName}' has been stopped. Worker process (w3wp.exe) terminated and all file locks released."
                : $"Application pool '{appPoolName}' has been started.";

            return JsonSerializer.Serialize(new
            {
                success = true,
                appPoolName,
                action = normalizedAction,
                message
            }, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
        {
            _logger.ToolError("iis_manage_pool", ErrorCodes.AppPoolNotFound);
            return CreateErrorResponse(ErrorCodes.AppPoolNotFound, $"Application pool '{appPoolName}' was not found.", new { appPoolName });
        }
        catch (Exception ex)
        {
            _logger.ToolError("iis_manage_pool", ErrorCodes.IisOperationFailed);
            return CreateErrorResponse(
                ErrorCodes.IisOperationFailed,
                $"Failed to {action} application pool '{appPoolName}': {ex.Message}",
                new { appPoolName, action, exceptionType = ex.GetType().Name });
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
