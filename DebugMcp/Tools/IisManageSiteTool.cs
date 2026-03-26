using System.ComponentModel;
using System.Text.Json;
using DebugMcp.Infrastructure;
using DebugMcp.Models;
using DebugMcp.Services.Iis;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

namespace DebugMcp.Tools;

/// <summary>
/// MCP tool for stopping or starting an IIS web site.
/// </summary>
[McpServerToolType]
public sealed class IisManageSiteTool
{
    private readonly IIisService _iisService;
    private readonly ILogger<IisManageSiteTool> _logger;

    public IisManageSiteTool(IIisService iisService, ILogger<IisManageSiteTool> logger)
    {
        _iisService = iisService;
        _logger = logger;
    }

    /// <summary>
    /// Stop or start an IIS web site.
    /// </summary>
    /// <param name="siteName">Name of the IIS site to manage.</param>
    /// <param name="action">Action to perform: "stop" or "start".</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Operation result or error response.</returns>
    [McpServerTool(Name = "iis_manage_site", Title = "Manage IIS Site",
        ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description("Stop or start an IIS web site. Requires administrator privileges.")]
    public async Task<string> ManageSiteAsync(
        [Description("Name of the IIS site to manage")] string siteName,
        [Description("Action to perform: \"stop\" or \"start\"")] string action,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        _logger.ToolInvoked("iis_manage_site", JsonSerializer.Serialize(new { siteName, action }));

        try
        {
            if (!IisPrivilegeChecker.IsElevated())
            {
                _logger.ToolError("iis_manage_site", ErrorCodes.ElevationRequired);
                return CreateErrorResponse(ErrorCodes.ElevationRequired, "This operation requires administrator privileges. Restart with elevated permissions.");
            }

            if (!_iisService.IsAvailable)
            {
                _logger.ToolError("iis_manage_site", ErrorCodes.IisNotInstalled);
                return CreateErrorResponse(ErrorCodes.IisNotInstalled, "IIS is not installed or appcmd.exe was not found on this machine.");
            }

            if (string.IsNullOrWhiteSpace(siteName))
            {
                _logger.ToolError("iis_manage_site", ErrorCodes.SiteNotFound);
                return CreateErrorResponse(ErrorCodes.SiteNotFound, "Site name is required.");
            }

            var normalizedAction = action?.Trim().ToLowerInvariant();
            if (normalizedAction != "stop" && normalizedAction != "start")
            {
                _logger.ToolError("iis_manage_site", ErrorCodes.InvalidParameter);
                return CreateErrorResponse(ErrorCodes.InvalidParameter, $"Invalid action '{action}'. Must be \"stop\" or \"start\".");
            }

            if (normalizedAction == "stop")
            {
                await _iisService.StopSiteAsync(siteName, cancellationToken);
            }
            else
            {
                await _iisService.StartSiteAsync(siteName, cancellationToken);
            }

            stopwatch.Stop();
            _logger.ToolCompleted("iis_manage_site", stopwatch.ElapsedMilliseconds);

            var message = normalizedAction == "stop"
                ? $"IIS site '{siteName}' has been stopped."
                : $"IIS site '{siteName}' has been started.";

            return JsonSerializer.Serialize(new
            {
                success = true,
                siteName,
                action = normalizedAction,
                message
            }, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
        {
            _logger.ToolError("iis_manage_site", ErrorCodes.SiteNotFound);
            return CreateErrorResponse(ErrorCodes.SiteNotFound, $"IIS site '{siteName}' was not found.", new { siteName });
        }
        catch (Exception ex)
        {
            _logger.ToolError("iis_manage_site", ErrorCodes.IisOperationFailed);
            return CreateErrorResponse(
                ErrorCodes.IisOperationFailed,
                $"Failed to {action} IIS site '{siteName}': {ex.Message}",
                new { siteName, action, exceptionType = ex.GetType().Name });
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
