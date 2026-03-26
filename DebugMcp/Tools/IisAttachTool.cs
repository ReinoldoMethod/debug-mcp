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
/// MCP tool for attaching the debugger to an IIS application pool's worker process.
/// </summary>
[McpServerToolType]
public sealed class IisAttachTool
{
    private readonly IIisService _iisService;
    private readonly IDebugSessionManager _sessionManager;
    private readonly ILogger<IisAttachTool> _logger;

    public IisAttachTool(IIisService iisService, IDebugSessionManager sessionManager, ILogger<IisAttachTool> logger)
    {
        _iisService = iisService;
        _sessionManager = sessionManager;
        _logger = logger;
    }

    /// <summary>
    /// Attach debugger to the worker process of a named IIS application pool.
    /// </summary>
    /// <param name="appPoolName">Name of the IIS application pool whose worker process to attach to.</param>
    /// <param name="timeout">Maximum time to wait for attachment in milliseconds (default: 30000).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Debug session information or error response.</returns>
    [McpServerTool(Name = "iis_attach", Title = "Attach to IIS App Pool",
        ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description("Attach debugger to the worker process (w3wp.exe) of a named IIS application pool. Requires administrator privileges. Warning: breakpoints will pause ALL requests to the app pool.")]
    public async Task<string> AttachAsync(
        [Description("Name of the IIS application pool whose worker process to attach to")] string appPoolName,
        [Description("Maximum time to wait for attachment in milliseconds")] int timeout = 30000,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        _logger.ToolInvoked("iis_attach", JsonSerializer.Serialize(new { appPoolName, timeout }));

        try
        {
            if (!IisPrivilegeChecker.IsElevated())
            {
                _logger.ToolError("iis_attach", ErrorCodes.ElevationRequired);
                return CreateErrorResponse(ErrorCodes.ElevationRequired, "This operation requires administrator privileges. Restart with elevated permissions.");
            }

            if (!_iisService.IsAvailable)
            {
                _logger.ToolError("iis_attach", ErrorCodes.IisNotInstalled);
                return CreateErrorResponse(ErrorCodes.IisNotInstalled, "IIS is not installed or appcmd.exe was not found on this machine.");
            }

            if (string.IsNullOrWhiteSpace(appPoolName))
            {
                _logger.ToolError("iis_attach", ErrorCodes.AppPoolNotFound);
                return CreateErrorResponse(ErrorCodes.AppPoolNotFound, "Application pool name is required.");
            }

            if (timeout < 1000 || timeout > 300000)
            {
                _logger.ToolError("iis_attach", ErrorCodes.Timeout);
                return CreateErrorResponse(ErrorCodes.Timeout, $"Timeout must be between 1000 and 300000 milliseconds, got: {timeout}");
            }

            // Check if already attached
            if (_sessionManager.CurrentSession != null)
            {
                _logger.ToolError("iis_attach", ErrorCodes.AlreadyAttached);
                return CreateErrorResponse(
                    ErrorCodes.AlreadyAttached,
                    $"Already attached to process {_sessionManager.CurrentSession.ProcessId}. Disconnect first.",
                    new { currentPid = _sessionManager.CurrentSession.ProcessId });
            }

            // Find the worker process for this app pool
            var worker = await _iisService.GetWorkerForPoolAsync(appPoolName, cancellationToken);
            if (worker == null)
            {
                _logger.ToolError("iis_attach", ErrorCodes.AppPoolNoWorker);
                return CreateErrorResponse(
                    ErrorCodes.AppPoolNoWorker,
                    $"Application pool '{appPoolName}' has no running worker process. The pool may be stopped or no requests have been made to it yet.",
                    new { appPoolName });
            }

            // Delegate to session manager
            using var timeoutCts = new CancellationTokenSource(TimeSpan.FromMilliseconds(timeout));
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            var session = await _sessionManager.AttachAsync(worker.Pid, TimeSpan.FromMilliseconds(timeout), linkedCts.Token);

            stopwatch.Stop();
            _logger.ToolCompleted("iis_attach", stopwatch.ElapsedMilliseconds);

            return JsonSerializer.Serialize(new
            {
                success = true,
                session = new
                {
                    processId = session.ProcessId,
                    processName = session.ProcessName,
                    executablePath = session.ExecutablePath,
                    runtimeVersion = session.RuntimeVersion,
                    state = session.State.ToString().ToLowerInvariant(),
                    launchMode = session.LaunchMode.ToString().ToLowerInvariant(),
                    attachedAt = session.AttachedAt.ToString("O")
                },
                iis = new
                {
                    appPoolName
                },
                warning = "Breakpoints will pause ALL requests to this app pool"
            }, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.ToolError("iis_attach", ErrorCodes.Timeout);
            return CreateErrorResponse(ErrorCodes.Timeout, "Operation was cancelled.");
        }
        catch (OperationCanceledException)
        {
            _logger.ToolError("iis_attach", ErrorCodes.Timeout);
            return CreateErrorResponse(ErrorCodes.Timeout, $"Attach operation timed out after {timeout}ms.", new { appPoolName, timeout });
        }
        catch (Exception ex)
        {
            _logger.ToolError("iis_attach", ErrorCodes.AttachFailed);
            return CreateErrorResponse(
                ErrorCodes.AttachFailed,
                $"Failed to attach to worker process for app pool '{appPoolName}': {ex.Message}",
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
