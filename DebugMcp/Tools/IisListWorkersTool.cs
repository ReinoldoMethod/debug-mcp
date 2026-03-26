using System.ComponentModel;
using System.Text.Json;
using DebugMcp.Infrastructure;
using DebugMcp.Models;
using DebugMcp.Services.Iis;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

namespace DebugMcp.Tools;

/// <summary>
/// MCP tool for listing IIS worker processes (w3wp.exe).
/// </summary>
[McpServerToolType]
public sealed class IisListWorkersTool
{
    private readonly IIisService _iisService;
    private readonly ILogger<IisListWorkersTool> _logger;

    public IisListWorkersTool(IIisService iisService, ILogger<IisListWorkersTool> logger)
    {
        _iisService = iisService;
        _logger = logger;
    }

    /// <summary>
    /// List active IIS worker processes, optionally filtered by pool name.
    /// </summary>
    /// <param name="poolFilter">Optional pool name filter (case-insensitive contains match).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of worker processes or error response.</returns>
    [McpServerTool(Name = "iis_list_workers", Title = "List IIS Worker Processes",
        ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("List active IIS worker processes (w3wp.exe) with their PID, app pool name, memory usage, and CLR type.")]
    public async Task<string> ListWorkersAsync(
        [Description("Optional pool name filter (case-insensitive contains match)")] string? poolFilter = null,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        _logger.ToolInvoked("iis_list_workers", JsonSerializer.Serialize(new { poolFilter }));

        try
        {
            if (!_iisService.IsAvailable)
            {
                _logger.ToolError("iis_list_workers", ErrorCodes.IisNotInstalled);
                return CreateErrorResponse(ErrorCodes.IisNotInstalled, "IIS is not installed or appcmd.exe was not found on this machine.");
            }

            var workers = await _iisService.ListWorkersAsync(poolFilter, cancellationToken);

            stopwatch.Stop();
            _logger.ToolCompleted("iis_list_workers", stopwatch.ElapsedMilliseconds);

            return JsonSerializer.Serialize(new
            {
                success = true,
                workers = workers.Select(w => new
                {
                    pid = w.Pid,
                    appPoolName = w.AppPoolName,
                    memoryMb = w.MemoryMb,
                    clrType = w.ClrType
                })
            }, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (Exception ex)
        {
            _logger.ToolError("iis_list_workers", ErrorCodes.IisOperationFailed);
            return CreateErrorResponse(
                ErrorCodes.IisOperationFailed,
                $"Failed to list worker processes: {ex.Message}",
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
