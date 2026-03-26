namespace DebugMcp.Models.Iis;

public record IisWorkerProcess(int Pid, string AppPoolName, double MemoryMb, string ClrType);
