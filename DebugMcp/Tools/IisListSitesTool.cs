using System.ComponentModel;
using System.Text.Json;
using DebugMcp.Infrastructure;
using DebugMcp.Models;
using DebugMcp.Services.Iis;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

namespace DebugMcp.Tools;

/// <summary>
/// MCP tool for listing IIS web sites.
/// </summary>
[McpServerToolType]
public sealed class IisListSitesTool
{
    private readonly IIisService _iisService;
    private readonly ILogger<IisListSitesTool> _logger;

    public IisListSitesTool(IIisService iisService, ILogger<IisListSitesTool> logger)
    {
        _iisService = iisService;
        _logger = logger;
    }

    /// <summary>
    /// List IIS web sites, optionally filtered by name.
    /// </summary>
    /// <param name="nameFilter">Optional name filter (case-insensitive contains match).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of IIS sites or error response.</returns>
    [McpServerTool(Name = "iis_list_sites", Title = "List IIS Sites",
        ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("List IIS web sites with their bindings, app pool, and state. Optionally filter by name.")]
    public async Task<string> ListSitesAsync(
        [Description("Optional name filter (case-insensitive contains match)")] string? nameFilter = null,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        _logger.ToolInvoked("iis_list_sites", JsonSerializer.Serialize(new { nameFilter }));

        try
        {
            if (!_iisService.IsAvailable)
            {
                _logger.ToolError("iis_list_sites", ErrorCodes.IisNotInstalled);
                return CreateErrorResponse(ErrorCodes.IisNotInstalled, "IIS is not installed or appcmd.exe was not found on this machine.");
            }

            var sites = await _iisService.ListSitesAsync(nameFilter, cancellationToken);

            stopwatch.Stop();
            _logger.ToolCompleted("iis_list_sites", stopwatch.ElapsedMilliseconds);

            return JsonSerializer.Serialize(new
            {
                success = true,
                sites = sites.Select(s => new
                {
                    name = s.Name,
                    id = s.Id,
                    state = s.State,
                    physicalPath = s.PhysicalPath,
                    appPoolName = s.AppPoolName,
                    bindings = s.Bindings.Select(b => new
                    {
                        protocol = b.Protocol,
                        host = b.Host,
                        port = b.Port
                    })
                })
            }, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (Exception ex)
        {
            _logger.ToolError("iis_list_sites", ErrorCodes.IisOperationFailed);
            return CreateErrorResponse(
                ErrorCodes.IisOperationFailed,
                $"Failed to list IIS sites: {ex.Message}",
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
