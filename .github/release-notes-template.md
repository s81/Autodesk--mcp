Autodesk MCP Bridge: an MCP server plus add-ins that let MCP clients (Claude Desktop, Claude Code, …) read and edit live **Revit** and **AutoCAD** 2022–2027 sessions on the same Windows PC.

## What's new in 0.6.3
Safety and reliability fixes.
- A `config.json` that cannot be read now turns changes and scripts off. Before, everything was allowed.
- A long call is no longer reported as unanswered just because it passed the busy timeout.
- `autocad_send_command` is refused while AutoCAD is busy with a command.
- `revit_set_parameters` refuses when several writable parameters share the name, and lists them.
- `autocad_insert_block` now handles multi-line and justified attributes.
- A file in use no longer stops the rest of an add-in update, and a program that cannot be checked is no longer removed from the instance list for good.
- Skills wait for a yes before changing anything, unless you gave all the details and said "go ahead". Deletes, scripts and the Revit to AutoCAD handoff always ask.
- The skills zip now has the skill folders at the top level.

Replace your installed skill folders with the ones from this release. If you have a `.claude\skills\skills\` folder from an earlier release, delete it.

**Upgrading from 0.6.2:** fix or delete a broken `config.json`, or Revit and AutoCAD refuse changes and scripts. The server no longer reads `AUTODESK_MCP_TIMEOUT_SECONDS` as its own time limit.

**Upgrading from 0.6.0:** since 0.6.1, with an annotative style, give text heights and widths as paper sizes. Values you scaled by hand to work around 0.6.0 would now come out too large by the annotation scale.

**Upgrading from 0.5.x:** since 0.6.0, anything that read column headings from a schedule's `body`, or relied on its row positions, should use `columnHeadings`.

**Upgrading from 0.4.0:** 0.5.0 had breaking changes (paged lists, lower default limits, `allowCodeExecution: false` also refuses `autocad_send_command`). See the [changelog](https://github.com/s81/Autodesk--mcp/blob/v{{VERSION}}/CHANGELOG.md).

**Live testing:** tools were run by direct calls on Revit 2024 and AutoCAD 2024 only, and not every case ([results](https://github.com/s81/Autodesk--mcp/blob/v{{VERSION}}/docs/TEST-results-live-0.5.0.md)). Other years are built, not run. The skills and their write steps were last tried in Claude Code on 0.6.2. The 0.6.3 changes are covered by builds and automated tests but have not been run in Revit, AutoCAD or Claude, and Claude Desktop has not been tried. Try it on copies of your files.

## Downloads

**Easiest install (Claude Desktop):** download `AutodeskMcp-v{{VERSION}}.mcpb`, then in Claude Desktop open **Settings → Desktop app → Manage** (next to Extensions; **Settings → Extensions** in older versions) → **Advanced settings** → **Install Extension…**, choose the file and follow the prompts. When Claude starts the extension, it installs the Revit/AutoCAD add-ins for every year on the PC; restart Revit/AutoCAD afterwards. The extension is not code-signed yet, so Claude may show a warning.

| File | What it is | Extract to |
|---|---|---|
| `AutodeskMcp-v{{VERSION}}.mcpb` | Claude Desktop extension: server + all add-ins | install from Claude Desktop (no extracting) |
| `AutodeskMcp-Skills-v{{VERSION}}.zip` | 12 Claude skills for Revit and AutoCAD work (also inside the .mcpb under `skills/`) | Claude Code: `%USERPROFILE%\.claude\skills\`; Claude Desktop: add each skill folder as a zip in Settings → Skills |
| `AutodeskMcp-All-v{{VERSION}}.zip` | Everything + `scripts/install.ps1` (auto-detects your installed years) | anywhere, then run `powershell -ExecutionPolicy Bypass -File scripts\install.ps1` inside the extracted folder |
| `AutodeskMcp-Server-win-x64-v{{VERSION}}.zip` | MCP server, self-contained (no .NET install needed) | anywhere; point your MCP client at `AutodeskMcp.Server.exe` |
| `AutodeskMcp-Revit2022-v{{VERSION}}.zip` | Revit 2022 add-in (.NET Framework 4.8) | `%APPDATA%\Autodesk\Revit\Addins\2022\` |
| `AutodeskMcp-Revit2023-v{{VERSION}}.zip` | Revit 2023 add-in (.NET Framework 4.8) | `%APPDATA%\Autodesk\Revit\Addins\2023\` |
| `AutodeskMcp-Revit2024-v{{VERSION}}.zip` | Revit 2024 add-in (.NET Framework 4.8) | `%APPDATA%\Autodesk\Revit\Addins\2024\` |
| `AutodeskMcp-Revit2025-v{{VERSION}}.zip` | Revit 2025 add-in (.NET 8) | `%APPDATA%\Autodesk\Revit\Addins\2025\` |
| `AutodeskMcp-Revit2026-v{{VERSION}}.zip` | Revit 2026 add-in (.NET 8) | `%APPDATA%\Autodesk\Revit\Addins\2026\` |
| `AutodeskMcp-Revit2027-v{{VERSION}}.zip` | Revit 2027 add-in (.NET 10) | `%APPDATA%\Autodesk\Revit\Addins\2027\` |
| `AutodeskMcp-AutoCAD2022-v{{VERSION}}.zip` | AutoCAD 2022 bundle (R24.1, .NET Framework 4.8) | `%APPDATA%\Autodesk\ApplicationPlugins\` |
| `AutodeskMcp-AutoCAD2023-v{{VERSION}}.zip` | AutoCAD 2023 bundle (R24.2, .NET Framework 4.8) | `%APPDATA%\Autodesk\ApplicationPlugins\` |
| `AutodeskMcp-AutoCAD2024-v{{VERSION}}.zip` | AutoCAD 2024 bundle (R24.3, .NET Framework 4.8) | `%APPDATA%\Autodesk\ApplicationPlugins\` |
| `AutodeskMcp-AutoCAD2025-v{{VERSION}}.zip` | AutoCAD 2025 bundle (R25.0, .NET 8) | `%APPDATA%\Autodesk\ApplicationPlugins\` |
| `AutodeskMcp-AutoCAD2026-v{{VERSION}}.zip` | AutoCAD 2026 bundle (R25.1, .NET 8) | `%APPDATA%\Autodesk\ApplicationPlugins\` |
| `AutodeskMcp-AutoCAD2027-v{{VERSION}}.zip` | AutoCAD 2027 bundle (R26.0, .NET 10) | `%APPDATA%\Autodesk\ApplicationPlugins\` |
| `SHA256SUMS.txt` | Checksums for the zips and the .mcpb | |

AutoCAD bundles work in AutoCAD and its verticals (Civil 3D, Plant 3D, Advance Steel, …), but not in AutoCAD LT. If you install several AutoCAD years, extract them into the same `AutodeskMcp.bundle` folder.

## Register the server with your MCP client (not needed with the .mcpb)
Claude Code:
```
claude mcp add autodesk -- "C:\path\to\AutodeskMcp.Server.exe"
```
Claude Desktop (`claude_desktop_config.json`):
```json
{ "mcpServers": { "autodesk": { "command": "C:\\path\\to\\AutodeskMcp.Server.exe" } } }
```
Restart Revit or AutoCAD, then call `list_autodesk_instances`.

## Security
The `*_execute_csharp` tools run arbitrary code with your Windows user rights inside Revit or AutoCAD. To turn them and `autocad_send_command` off, set `"allowCodeExecution": false` in `%LOCALAPPDATA%\AutodeskMcp\config.json`. For read-only use, set `"allowModifications": false`. Export tools (PDF, DWG, IFC, CSV/XLSX) still work then; they write only into `exportFolder` (default `Documents\AutodeskMcp Exports`) and never overwrite.

Built from commit {{COMMIT}}. See the [tool catalog](https://github.com/s81/Autodesk--mcp/blob/v{{VERSION}}/docs/tools.md) and the [security and privacy note](https://github.com/s81/Autodesk--mcp/blob/v{{VERSION}}/docs/SECURITY_PRIVACY.md).
