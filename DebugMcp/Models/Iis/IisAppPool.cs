namespace DebugMcp.Models.Iis;

/// <param name="ClrType">Derived: "FrameworkV4" if ManagedRuntimeVersion starts with "v", "CoreClr" if empty.</param>
public record IisAppPool(
    string Name,
    string State,
    string ManagedRuntimeVersion,
    string PipelineMode,
    string ClrType,
    int? WorkerPid);
