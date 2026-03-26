# DLL Lock Workflow

When developing against IIS, rebuilding your project can fail because `w3wp.exe` holds locks on your application DLLs. This document explains the problem and three solutions using debug-mcp's IIS tools.

## The Problem

IIS worker processes (`w3wp.exe`) load your application DLLs into memory and hold file locks on them for the lifetime of the process. When you try to rebuild:

```
error MSB3027: Could not copy "bin\MyApp.dll" to "bin\MyApp.dll".
The process cannot access the file because it is being used by another process.
```

This happens because:
1. `w3wp.exe` loaded your DLL when the first request came in
2. The CLR keeps the file locked while the AppDomain is alive
3. The build system cannot overwrite a locked file

## Solution A: Recycle the Pool (Graceful)

```
iis_recycle_pool(appPoolName: "DefaultAppPool", confirm: true)
```

**What it does:**
- IIS starts a new worker process
- New requests go to the new worker
- The old worker finishes its current requests and then shuts down
- File locks from the old worker are released

**When to use:**
- Your build is failing due to DLL locks
- You want minimal disruption (existing requests complete normally)
- You are fine waiting a few seconds for the old worker to drain

**Trade-offs:**
- There is a brief window where both old and new workers run simultaneously
- The old worker may take a few seconds to shut down if it has active requests
- If the old worker is stuck, the locks may not release immediately

## Solution B: Stop, Build, Start (Guaranteed)

```
iis_manage_pool(appPoolName: "DefaultAppPool", action: "stop")
```

Then build your project:

```
dotnet build
```

Then start the pool again:

```
iis_manage_pool(appPoolName: "DefaultAppPool", action: "start")
```

**What it does:**
- Stopping the pool kills `w3wp.exe` immediately
- ALL file locks are released instantly
- No new requests are accepted while the pool is stopped
- Starting the pool makes it available again (a new worker starts on the next request)

**When to use:**
- Recycle did not release locks fast enough
- You need a guaranteed clean slate
- You are in a development environment and can tolerate brief downtime

**Trade-offs:**
- Any in-flight requests are terminated immediately
- The site returns 503 errors while the pool is stopped
- You must remember to start the pool again after building

## Solution C: Restart IIS (Nuclear Option)

```
iis_restart(confirm: true)
```

**What it does:**
- Runs `iisreset /restart` which stops and restarts the entire IIS service
- ALL sites, ALL pools, ALL workers are stopped and restarted
- Every file lock from every IIS worker is released

**When to use:**
- Multiple pools are locking files you need to rebuild
- IIS is in a bad state (e.g., orphaned workers, stuck pools)
- Nothing else has worked

**Trade-offs:**
- Affects ALL sites on the machine, not just yours
- All active connections and requests are dropped
- Takes several seconds to complete
- Other developers sharing the machine will be affected

## Decision Guide

| Scenario | Recommended Solution |
|----------|---------------------|
| Build fails with DLL lock error | **A** -- Recycle the pool |
| Recycle did not release locks | **B** -- Stop, build, start |
| Multiple pools involved | **B** for each pool, or **C** if too many |
| IIS is misbehaving | **C** -- Full restart |
| Production server | **A** only -- never use B or C without coordination |
| Development machine | **B** -- fastest guaranteed approach |

## Automating with Claude Code

You can ask Claude Code to handle the entire workflow:

> "The build is failing because IIS has my DLLs locked. Recycle the DefaultAppPool, then rebuild."

Claude Code will:
1. Call `iis_recycle_pool` to release the locks
2. Wait for confirmation
3. Run the build command

For the stop/build/start approach:

> "Stop the DefaultAppPool, rebuild my project, then start it again."

Claude Code will execute all three steps in sequence.
