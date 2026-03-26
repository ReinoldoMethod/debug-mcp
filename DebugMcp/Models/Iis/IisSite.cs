namespace DebugMcp.Models.Iis;

public record IisSite(
    string Name,
    int Id,
    string State,
    string PhysicalPath,
    string AppPoolName,
    IReadOnlyList<IisBinding> Bindings);
