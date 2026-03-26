using System.ComponentModel;
using System.Text.Json;
using DebugMcp.Infrastructure;
using DebugMcp.Models;
using DebugMcp.Services.Iis;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

namespace DebugMcp.Tools;

/// <summary>
/// MCP tool for listing IIS application pools.
/// </summary>
[McpServerToolType]
public sealed class IisListPoolsTool
{
    private readonly IIisService _iisService;
    private readonly ILogger<IisListPoolsTool> _logger;

    public IisListPoolsTool(IIisService iisService, ILogger<IisListPoolsTool> logger)
    {
        _iisService = iisService;
        _logger = logger;
    }

    /// <summary>
    /// List IIS application pools, optionally filtered by name.
    /// </summary>
    /// <param name="nameFilter">Optional name filter (case-insensitive contains match).</param>
    /// <param name="includeWorkers">Include worker process information (default: true).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of application pools or error response.</returns>
    [McpServerTool(Name = "iis_list_pools", Title = "List IIS Application Pools",
        ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("List IIS application pools with their state, runtime version, pipeline mode, and optional worker process info.")]
    public async Task<string> ListPoolsAsync(
        [Description("Optional name filter (case-insensitive contains match)")] string? nameFilter = null,
        [Description("Include worker process information (default: true)")] bool includeWorkers = true,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        _logger.ToolInvoked("iis_list_pools", JsonSerializer.Serialize(new { nameFilter, includeWorkers }));

        try
        {
            if (!_iisService.IsAvailable)
            {
                _logger.ToolError("iis_list_pools", ErrorCodes.IisNotInstalled);
                return CreateErrorResponse(ErrorCodes.IisNotInstalled, "IIS is not installed or appcmd.exe was not found on this machine.");
            }

            var pools = await _iisService.ListPoolsAsync(nameFilter, cancellationToken);

            stopwatch.Stop();
            _logger.ToolCompleted("iis_list_pools", stopwatch.ElapsedMilliseconds);

            return JsonSerializer.Serialize(new
            {
                success = true,
                pools = pools.Select(p => new
                {
                    name = p.Name,
                    state = p.State,
                    managedRuntimeVersion = p.ManagedRuntimeVersion,
                    pipelineMode = p.PipelineMode,
                    clrType = p.ClrType,
                    workerPid = includeWorkers ? p.WorkerPid : null
                })
            }, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (Exception ex)
        {
            _logger.ToolError("iis_list_pools", ErrorCodes.IisOperationFailed);
            return CreateErrorResponse(
                ErrorCodes.IisOperationFailed,
                $"Failed to list application pools: {ex.Message}",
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
