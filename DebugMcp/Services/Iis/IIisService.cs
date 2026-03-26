namespace DebugMcp.Services.Iis;

using DebugMcp.Models.Iis;

/// <summary>
/// Provides management operations for IIS sites, application pools, and worker processes.
/// </summary>
public interface IIisService
{
    /// <summary>
    /// Whether IIS management tools (appcmd.exe) are available on this machine.
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Lists IIS sites, optionally filtered by name (case-insensitive contains).
    /// </summary>
    Task<IReadOnlyList<IisSite>> ListSitesAsync(string? nameFilter = null, CancellationToken ct = default);

    /// <summary>
    /// Lists application pools, optionally filtered by name (case-insensitive contains).
    /// </summary>
    Task<IReadOnlyList<IisAppPool>> ListPoolsAsync(string? nameFilter = null, CancellationToken ct = default);

    /// <summary>
    /// Lists active IIS worker processes, optionally filtered by pool name (case-insensitive contains).
    /// </summary>
    Task<IReadOnlyList<IisWorkerProcess>> ListWorkersAsync(string? poolFilter = null, CancellationToken ct = default);

    /// <summary>
    /// Returns the worker process for a specific application pool, or null if none is running.
    /// </summary>
    Task<IisWorkerProcess?> GetWorkerForPoolAsync(string poolName, CancellationToken ct = default);

    /// <summary>
    /// Recycles the named application pool.
    /// </summary>
    Task RecyclePoolAsync(string poolName, CancellationToken ct = default);

    /// <summary>
    /// Stops the named application pool.
    /// </summary>
    Task StopPoolAsync(string poolName, CancellationToken ct = default);

    /// <summary>
    /// Starts the named application pool.
    /// </summary>
    Task StartPoolAsync(string poolName, CancellationToken ct = default);

    /// <summary>
    /// Restarts IIS entirely via iisreset.
    /// </summary>
    Task RestartIisAsync(CancellationToken ct = default);

    /// <summary>
    /// Stops the named IIS site.
    /// </summary>
    Task StopSiteAsync(string siteName, CancellationToken ct = default);

    /// <summary>
    /// Starts the named IIS site.
    /// </summary>
    Task StartSiteAsync(string siteName, CancellationToken ct = default);
}
