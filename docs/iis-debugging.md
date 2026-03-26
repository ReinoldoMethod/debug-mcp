# IIS Debugging Guide

This guide covers debugging .NET applications hosted in IIS using debug-mcp's IIS tools.

## Prerequisites

- **Administrator privileges** -- most IIS operations require running as admin
- **IIS installed** with the Management Console feature enabled (`appcmd.exe` must be present at `%SystemRoot%\System32\inetsrv\appcmd.exe`)
- **debug-mcp** installed and configured as an MCP server
- The target application pool must have an active worker process (`w3wp.exe`)

## Listing Sites and Pools

Before attaching, discover what is running on the machine.

### List all IIS sites

```
iis_list_sites
```

Returns site name, state, physical path, app pool, and bindings (protocol/host/port).

### Filter by name

```
iis_list_sites(nameFilter: "TestSite")
```

### List application pools

```
iis_list_pools
```

Returns pool name, state, managed runtime version, pipeline mode, CLR type, and worker PID (if running).

### List worker processes

```
iis_list_workers
```

Returns each `w3wp.exe` PID, its app pool name, memory usage, and detected CLR type.

## Attaching to w3wp.exe by Pool Name

Once you know the app pool name, attach directly:

```
iis_attach(appPoolName: "DefaultAppPool")
```

This finds the `w3wp.exe` worker process for that pool and attaches the debugger. You do not need to know the PID.

### What happens on attach

1. The tool locates the worker process via `appcmd list wp`
2. The debugger attaches using ICorDebug APIs
3. The process continues running -- it is not paused on attach
4. You receive a session object with process info and a warning

**Important:** Once breakpoints are set, they will pause ALL requests to the app pool, not just the one you are testing. Plan accordingly.

## Framework vs CoreCLR Detection

debug-mcp automatically detects the CLR type by inspecting loaded modules:

| Module loaded       | CLR Type     | Runtime                        |
|---------------------|-------------|-------------------------------|
| `coreclr.dll`       | CoreClr     | .NET Core / .NET 5+            |
| `clr.dll`           | FrameworkV4 | .NET Framework 4.0-4.8         |
| `mscorwks.dll`      | FrameworkV2 | .NET Framework 2.0/3.5         |

The `iis_list_pools` and `iis_list_workers` tools report the CLR type so you know before attaching.

Pools configured with a `managedRuntimeVersion` starting with `v` (e.g., `v4.0`) are reported as FrameworkV4. Pools with an empty `managedRuntimeVersion` are reported as CoreClr (ASP.NET Core in-process hosting).

## Safety Rules

### Breakpoints pause all requests

When a breakpoint hits in `w3wp.exe`, the entire process pauses. Every request being handled by that worker process will block until you continue. This includes health checks, keep-alive pings, and unrelated requests from other users.

**Before setting breakpoints:**
- Confirm the site is not handling production traffic
- Consider recycling the pool first to get a fresh worker with minimal active requests
- Set breakpoints only on the specific code paths you need to inspect

### Timeouts

If you hold a breakpoint too long:
- IIS may mark the worker as unhealthy and start a new one
- Load balancers may route traffic away
- Client requests will time out

### Avoid long holds

Continue or detach promptly. If you need to inspect state at length, use `evaluate` to capture values and then continue immediately.

## Detaching Safely

When you are done debugging:

```
debug_disconnect
```

This detaches the debugger cleanly. The worker process continues running normally. All breakpoints are removed and the process resumes.

**Do not kill the debugger process** without disconnecting first -- this can leave the worker in a broken state, requiring an app pool recycle.

## Typical Workflow

1. **List pools** to find your app pool name and confirm it has a worker running
2. **Attach** by pool name
3. **Set breakpoints** on the specific code you need to inspect
4. **Trigger the request** (e.g., via browser or API call)
5. **Inspect state** when the breakpoint hits (variables, stack trace, evaluate expressions)
6. **Continue** to let the request complete
7. **Disconnect** when done
8. **Recycle the pool** if you need to release DLL locks for a rebuild
