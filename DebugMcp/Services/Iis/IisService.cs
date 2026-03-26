using System.Diagnostics;
using DebugMcp.Models.Iis;
using Microsoft.Extensions.Logging;

namespace DebugMcp.Services.Iis;

/// <summary>
/// Manages IIS sites, application pools, and worker processes by shelling out to appcmd.exe.
/// </summary>
public sealed class IisService : IIisService
{
    private static readonly TimeSpan ProcessTimeout = TimeSpan.FromSeconds(10);

    private readonly string _appcmdPath;
    private readonly string _iisresetPath;
    private readonly ILogger<IisService> _logger;

    public IisService(ILogger<IisService> logger)
    {
        _logger = logger;
        var systemDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
        _appcmdPath = Path.Combine(systemDir, "inetsrv", "appcmd.exe");
        _iisresetPath = Path.Combine(systemDir, "iisreset.exe");
    }

    /// <inheritdoc />
    public bool IsAvailable => File.Exists(_appcmdPath);

    /// <inheritdoc />
    public async Task<IReadOnlyList<IisSite>> ListSitesAsync(string? nameFilter = null, CancellationToken ct = default)
    {
        EnsureAvailable();

        var output = await RunAppcmdAsync("list site /text:*", ct).ConfigureAwait(false);
        var blocks = SplitBlocks(output);
        var sites = new List<IisSite>();

        foreach (var block in blocks)
        {
            var props = ParseBlock(block);

            var name = GetValue(props, "SITE.NAME");
            if (string.IsNullOrEmpty(name))
                continue;

            if (!MatchesFilter(name, nameFilter))
                continue;

            _ = int.TryParse(GetValue(props, "SITE.ID"), out var id);
            var state = GetValue(props, "state") ?? "Unknown";
            var physicalPath = GetValue(props, "physicalPath") ?? "";
            var appPoolName = GetValue(props, "appPool.name") ?? "";

            var bindingsRaw = GetValue(props, "bindings") ?? "";
            var bindings = ParseBindings(bindingsRaw);

            sites.Add(new IisSite(name, id, state, physicalPath, appPoolName, bindings));
        }

        _logger.LogDebug("Listed {Count} IIS sites (filter: {Filter})", sites.Count, nameFilter ?? "(none)");
        return sites;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<IisAppPool>> ListPoolsAsync(string? nameFilter = null, CancellationToken ct = default)
    {
        EnsureAvailable();

        var output = await RunAppcmdAsync("list apppool /text:*", ct).ConfigureAwait(false);
        var blocks = SplitBlocks(output);
        var pools = new List<IisAppPool>();

        // Get worker processes to map PIDs to pools.
        var workers = await ListWorkersAsync(ct: ct).ConfigureAwait(false);
        var pidByPool = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var w in workers)
            pidByPool[w.AppPoolName] = w.Pid;

        foreach (var block in blocks)
        {
            var props = ParseBlock(block);

            var name = GetValue(props, "APPPOOL.NAME") ?? GetValue(props, "apppool.name");
            if (string.IsNullOrEmpty(name))
                continue;

            if (!MatchesFilter(name, nameFilter))
                continue;

            var state = GetValue(props, "state") ?? "Unknown";
            var runtimeVersion = GetValue(props, "managedRuntimeVersion") ?? "";
            var pipelineMode = GetValue(props, "managedPipelineMode") ?? "Integrated";
            var clrType = DeriveClrType(runtimeVersion);
            pidByPool.TryGetValue(name, out var pid);

            pools.Add(new IisAppPool(name, state, runtimeVersion, pipelineMode, clrType, pid == 0 ? null : pid));
        }

        _logger.LogDebug("Listed {Count} application pools (filter: {Filter})", pools.Count, nameFilter ?? "(none)");
        return pools;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<IisWorkerProcess>> ListWorkersAsync(string? poolFilter = null, CancellationToken ct = default)
    {
        EnsureAvailable();

        var output = await RunAppcmdAsync("list wp", ct).ConfigureAwait(false);
        var workers = new List<IisWorkerProcess>();

        // appcmd list wp output format: WP "PID" (applicationPool:POOLNAME)
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith("WP", StringComparison.OrdinalIgnoreCase))
                continue;

            var parsed = ParseWorkerLine(trimmed);
            if (parsed is null)
                continue;

            if (!MatchesFilter(parsed.AppPoolName, poolFilter))
                continue;

            workers.Add(parsed);
        }

        _logger.LogDebug("Listed {Count} worker processes (filter: {Filter})", workers.Count, poolFilter ?? "(none)");
        return workers;
    }

    /// <inheritdoc />
    public async Task<IisWorkerProcess?> GetWorkerForPoolAsync(string poolName, CancellationToken ct = default)
    {
        var workers = await ListWorkersAsync(poolFilter: poolName, ct: ct).ConfigureAwait(false);
        return workers.FirstOrDefault(w => w.AppPoolName.Equals(poolName, StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc />
    public async Task RecyclePoolAsync(string poolName, CancellationToken ct = default)
    {
        EnsureAvailable();
        _logger.LogInformation("Recycling application pool {PoolName}", poolName);
        await RunAppcmdAsync($"recycle apppool \"{poolName}\"", ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task StopPoolAsync(string poolName, CancellationToken ct = default)
    {
        EnsureAvailable();
        _logger.LogInformation("Stopping application pool {PoolName}", poolName);
        await RunAppcmdAsync($"stop apppool \"{poolName}\"", ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task StartPoolAsync(string poolName, CancellationToken ct = default)
    {
        EnsureAvailable();
        _logger.LogInformation("Starting application pool {PoolName}", poolName);
        await RunAppcmdAsync($"start apppool \"{poolName}\"", ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task RestartIisAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Restarting IIS via iisreset");
        await RunProcessAsync(_iisresetPath, "/restart", ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task StopSiteAsync(string siteName, CancellationToken ct = default)
    {
        EnsureAvailable();
        _logger.LogInformation("Stopping IIS site {SiteName}", siteName);
        await RunAppcmdAsync($"stop site \"{siteName}\"", ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task StartSiteAsync(string siteName, CancellationToken ct = default)
    {
        EnsureAvailable();
        _logger.LogInformation("Starting IIS site {SiteName}", siteName);
        await RunAppcmdAsync($"start site \"{siteName}\"", ct).ConfigureAwait(false);
    }

    // ── Private helpers ──────────────────────────────────────────────

    private void EnsureAvailable()
    {
        if (!IsAvailable)
            throw new InvalidOperationException(
                $"IIS management tools not found at {_appcmdPath}. Is IIS installed?");
    }

    private Task<string> RunAppcmdAsync(string arguments, CancellationToken ct)
    {
        return RunProcessAsync(_appcmdPath, arguments, ct);
    }

    private static async Task<string> RunProcessAsync(string fileName, string arguments, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(ProcessTimeout);

        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        using var process = Process.Start(psi)
            ?? throw new InvalidOperationException($"Failed to start process: {fileName}");

        var stdout = await process.StandardOutput.ReadToEndAsync(cts.Token).ConfigureAwait(false);
        var stderr = await process.StandardError.ReadToEndAsync(cts.Token).ConfigureAwait(false);

        await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);

        if (process.ExitCode != 0)
        {
            var message = string.IsNullOrWhiteSpace(stderr) ? stdout : stderr;
            throw new InvalidOperationException(
                $"{Path.GetFileName(fileName)} exited with code {process.ExitCode}: {message.Trim()}");
        }

        return stdout;
    }

    /// <summary>
    /// Splits appcmd /text:* output into per-object blocks separated by blank lines.
    /// </summary>
    private static List<string[]> SplitBlocks(string output)
    {
        var lines = output.Split('\n');
        var blocks = new List<string[]>();
        var current = new List<string>();

        foreach (var raw in lines)
        {
            var line = raw.TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line))
            {
                if (current.Count > 0)
                {
                    blocks.Add(current.ToArray());
                    current = new List<string>();
                }
            }
            else
            {
                current.Add(line);
            }
        }

        if (current.Count > 0)
            blocks.Add(current.ToArray());

        return blocks;
    }

    /// <summary>
    /// Parses a block of key:"value" lines into a dictionary.
    /// SECURITY: Lines containing "password:" are stripped.
    /// </summary>
    private static Dictionary<string, string> ParseBlock(string[] lines)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in lines)
        {
            var line = raw.Trim();

            // SECURITY: Strip any line that contains password information.
            if (line.Contains("password:", StringComparison.OrdinalIgnoreCase))
                continue;

            var colonIndex = line.IndexOf(':');
            if (colonIndex <= 0)
                continue;

            var key = line[..colonIndex].Trim();
            var value = line[(colonIndex + 1)..].Trim();

            // Strip surrounding quotes from value.
            if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
                value = value[1..^1];

            dict[key] = value;
        }

        return dict;
    }

    private static string? GetValue(Dictionary<string, string> props, string key)
    {
        return props.TryGetValue(key, out var value) ? value : null;
    }

    /// <summary>
    /// Parses binding strings like "http/*:80:hostname,https/*:443:hostname" into IisBinding records.
    /// Each binding is formatted as "protocol/information" where information is "*:port:host".
    /// </summary>
    private static IReadOnlyList<IisBinding> ParseBindings(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return Array.Empty<IisBinding>();

        var bindings = new List<IisBinding>();

        foreach (var entry in raw.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = entry.Trim();

            // Format: "protocol/bindingInformation" e.g. "http/*:80:hostname"
            var slashIndex = trimmed.IndexOf('/');
            if (slashIndex <= 0)
                continue;

            var protocol = trimmed[..slashIndex].Trim();
            var bindingInfo = trimmed[(slashIndex + 1)..].Trim();

            // bindingInformation format: "ip:port:hostname"
            var parts = bindingInfo.Split(':');
            if (parts.Length < 2)
                continue;

            _ = int.TryParse(parts[1], out var port);
            var host = parts.Length > 2 ? parts[2] : "";

            bindings.Add(new IisBinding(protocol, host, port));
        }

        return bindings;
    }

    /// <summary>
    /// Parses a worker process line from "appcmd list wp".
    /// Format: WP "PID" (applicationPool:POOLNAME)
    /// </summary>
    private static IisWorkerProcess? ParseWorkerLine(string line)
    {
        // Extract PID from between quotes.
        var firstQuote = line.IndexOf('"');
        var secondQuote = line.IndexOf('"', firstQuote + 1);
        if (firstQuote < 0 || secondQuote < 0)
            return null;

        var pidStr = line[(firstQuote + 1)..secondQuote];
        if (!int.TryParse(pidStr, out var pid))
            return null;

        // Extract pool name from (applicationPool:POOLNAME).
        var poolPrefix = "applicationPool:";
        var poolIndex = line.IndexOf(poolPrefix, StringComparison.OrdinalIgnoreCase);
        if (poolIndex < 0)
            return null;

        var poolStart = poolIndex + poolPrefix.Length;
        var closeParen = line.IndexOf(')', poolStart);
        if (closeParen < 0)
            return null;

        var poolName = line[poolStart..closeParen].Trim();

        // Attempt to get memory usage from the process.
        double memoryMb = 0;
        try
        {
            var proc = Process.GetProcessById(pid);
            memoryMb = Math.Round(proc.WorkingSet64 / (1024.0 * 1024.0), 1);
        }
        catch
        {
            // Process may have exited; leave memory at 0.
        }

        var clrType = DeriveClrTypeFromProcess(pid);

        return new IisWorkerProcess(pid, poolName, memoryMb, clrType);
    }

    /// <summary>
    /// Derives CLR type from ManagedRuntimeVersion: starts with "v" means FrameworkV4, empty means CoreClr.
    /// </summary>
    private static string DeriveClrType(string managedRuntimeVersion)
    {
        if (string.IsNullOrEmpty(managedRuntimeVersion))
            return "CoreClr";

        if (managedRuntimeVersion.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            return "FrameworkV4";

        return "Unknown";
    }

    /// <summary>
    /// Attempts to derive CLR type by inspecting loaded modules of a worker process.
    /// </summary>
    private static string DeriveClrTypeFromProcess(int pid)
    {
        try
        {
            var proc = Process.GetProcessById(pid);
            foreach (ProcessModule module in proc.Modules)
            {
                var moduleName = Path.GetFileName(module.FileName)?.ToLowerInvariant();
                if (moduleName is "coreclr.dll")
                    return "CoreClr";
                if (moduleName is "clr.dll")
                    return "FrameworkV4";
            }
        }
        catch
        {
            // Access denied or process exited.
        }

        return "Unknown";
    }

    private static bool MatchesFilter(string value, string? filter)
    {
        if (string.IsNullOrEmpty(filter))
            return true;

        return value.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }
}
