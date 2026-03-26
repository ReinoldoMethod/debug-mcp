# Claude Code Setup

Configure debug-mcp as an MCP server for Claude Code.

## Settings Configuration

Add the following to your Claude Code settings file (`~/.claude/settings.json`):

```json
{
  "mcpServers": {
    "dotnet-debugger": {
      "command": "debug-mcp",
      "args": ["--stderr-logging"],
      "env": { "DOTNET_ROOT": "C:\\Program Files\\dotnet" }
    }
  }
}
```

### Configuration options

| Key | Description |
|-----|-------------|
| `command` | The `debug-mcp` executable. Use the full path if it is not on your PATH. |
| `args` | `--stderr-logging` sends diagnostic logs to stderr so they do not interfere with the MCP JSON protocol on stdout. |
| `env.DOTNET_ROOT` | Path to the .NET SDK root. Required on Windows if .NET is not on the system PATH. |

## Alternative: project-level configuration

If you prefer per-project settings, add an `.mcp.json` file to your project root:

```json
{
  "mcpServers": {
    "dotnet-debugger": {
      "command": "debug-mcp",
      "args": ["--stderr-logging"]
    }
  }
}
```

## Permissions Setup

debug-mcp requires specific tool permissions to function. When Claude Code first attempts to use a debug tool, you will be prompted to allow it.

For IIS debugging, several tools are marked as **destructive** because they modify server state:

| Tool | Why destructive |
|------|----------------|
| `iis_attach` | Attaching a debugger affects request processing |
| `iis_recycle_pool` | Restarts the worker process |
| `iis_manage_pool` | Stops or starts the app pool |
| `iis_manage_site` | Stops or starts a site |
| `iis_restart` | Restarts ALL of IIS |

Grant these permissions when prompted if you are working on IIS debugging tasks.

### Running as Administrator

IIS debugging requires administrator privileges. Launch your terminal as Administrator before starting Claude Code:

1. Right-click your terminal application (e.g., Windows Terminal)
2. Select **Run as administrator**
3. Start Claude Code from the elevated terminal

If you attempt IIS operations without elevation, the tools will return an `ELEVATION_REQUIRED` error with a clear message.

## Troubleshooting

### "debug-mcp" is not recognized

The `debug-mcp` tool is not on your PATH. Either:
- Install it globally: `dotnet tool install -g debug-mcp`
- Use the full path in the `command` field

### DOTNET_ROOT not set

If you see errors about the .NET runtime not being found, set `DOTNET_ROOT` in the env section of your MCP configuration to point to your .NET SDK installation directory.

### Connection timeout

If Claude Code reports that the MCP server is not responding:
1. Verify `debug-mcp` runs from the command line: `debug-mcp --version`
2. Check that no firewall or antivirus is blocking the process
3. Ensure `--stderr-logging` is set so logs go to stderr, not stdout

### IIS tools return IIS_NOT_INSTALLED

The tools look for `appcmd.exe` at `%SystemRoot%\System32\inetsrv\appcmd.exe`. If IIS is installed but this path does not exist, the IIS Management Console feature may not be enabled. Enable it via:

```
dism /online /enable-feature /featurename:IIS-ManagementConsole
```

### Tools return ELEVATION_REQUIRED

You are not running as Administrator. Restart your terminal with elevated privileges. See the "Running as Administrator" section above.
