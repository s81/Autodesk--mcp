Autodesk MCP Bridge: an MCP server plus add-ins that let MCP clients (Claude Desktop, Claude Code, …) read and edit live **Revit** and **AutoCAD** 2022–2027 sessions on the same Windows PC.

## What's new in 1.1.3
One fix for AutoCAD previews; no new tools (75 in all) and no skill changes. Update the AutoCAD add-in: the fix is in it.
- **A preview no longer marks an unchanged drawing as modified**, so AutoCAD does not ask to save it. A drawing that already had unsaved changes stays marked.
- Run live on AutoCAD 2026 only, for previews of a layer, a line and a table and for a refused preview. Built for every AutoCAD year.

If you came from 1.1.1, 1.1.2 changed when Claude asks:
**C# scripts now run without asking.** No new tools (75 in all) and no add-in changes; the server and four skills changed.
- Claude runs `revit_execute_csharp` and `autocad_execute_csharp` straight away, also when they change the model or drawing, and reports the result. It no longer shows the code first, waits for a yes, or pastes the code into its answer. Ask for the code if you want to see it.
- It is still told to ask before a script that deletes or overwrites something, and before `autocad_send_command`.
- **This is an instruction to Claude, not an enforced check**, and scripts run with your Windows rights. To block them, set `allowCodeExecution: false` (in the `.mcpb`, leave "Allow scripts and AutoCAD commands" off, the default). Your Claude app's own permission prompt is separate and may still appear.
- Covered by automated tests; the new behaviour was not run live in Revit or AutoCAD.

If you came from 1.1.0, 1.1.1 fixed the prefab tools. Update the add-in: the first fix is in it.
- **Missing panels are noticed at the ends of a wall.** `autocad_prefab_validate` reports `missing-panel` when the first or last panel of a wall is gone; before, the cut list could be short without a warning. For panels registered with 1.1.0 only a missing first panel is found: set the unit out again to get both checks (not possible once a panel is issued). A wall with no panels left is still not noticed.
- **The example rules file is in every AutoCAD download**, inside `AutodeskMcp.bundle`, and the error for a missing rules file says where it is.
- **Run live on AutoCAD 2026**: the previews and prefab tools passed the [live test](https://github.com/s81/Autodesk--mcp/blob/{{TAG}}/docs/TEST-prefab-live.md) on a small sample drawing. A preview changes nothing; before 1.1.3, AutoCAD could still ask to save the drawing afterwards.

If you came from 1.0.0 or earlier, 1.1.0 added:
AutoCAD previews and seven tools for prefabricated buildings (75 tools in all). Built for every AutoCAD year and covered by automated tests with a fake drawing, but run live **on AutoCAD 2026 only**, on a small sample: try them on a copy of a drawing ([live test](https://github.com/s81/Autodesk--mcp/blob/{{TAG}}/docs/TEST-prefab-live.md)).
- **Previews in AutoCAD.** `dryRun: true` on the nine AutoCAD editing tools: the edit runs, the reply says what it would do, and everything is undone. Update the add-in together with the server; the server refuses to send a preview to an older add-in, which would make the change for real.
- **Check a prefab drawing.** `autocad_prefab_takeoff` counts what is drawn in one unit, and `autocad_prefab_check` compares it with a price sheet or offer. Both only read.
- **Wall panels, marks and cut list.** `autocad_prefab_register_panels`, `_list_panels`, `_validate`, `_number` and `_quantities`. Straight walls with right-angled corners, model space only; areas and weights are gross, because opening heights are not in a plan.
- **Factory rules file.** The panel tools, and the drawing check when it counts windows and doors, need `prefab-rules.json` beside `config.json` in `%LOCALAPPDATA%\AutodeskMcp\`. Start from the [example](https://github.com/s81/Autodesk--mcp/blob/{{TAG}}/deploy/prefab-rules.example.json) (also in the AutoCAD bundle and the All zip) and replace its values: they are invented.
- New skill `autocad-prefab-panels`. If you list toolsets by hand (`AUTODESK_MCP_TOOLSETS`), add `autocad-prefab`; the default, `all`, already has it.

If you came from 0.8.4, 1.0.0 was a version-number change only.

If you came from 0.8.3, 0.8.4 made the `.mcpb` defaults safer and lowered a read limit:
No tool changes (68 tools, the same parameters and behaviour). Two security changes:
- **Safer `.mcpb` defaults.** "Allow changes to models and drawings" and "Allow scripts and AutoCAD commands" now default to **off**. Turn them on in the extension settings when you need them, then restart Revit/AutoCAD. The policy is rewritten from these settings each time Claude starts, so an existing install that keeps the defaults is switched to read-only.
- **Smaller pre-authentication read.** The add-in reads at most 32 MB from the pipe before the token is checked (was 256 MB).
- Built and covered by automated tests; not run in Revit, AutoCAD or Claude Desktop.

If you came from 0.8.2, 0.8.3 changed three skills (no tool changes). Replace your installed skill folders with the ones from this release.
- **A request to change something is not a yes.** `autodesk-safe-edit`, `revit-parameter-bulk-edit` and `autocad-block-placement` now say to show the preview and ask, and end the reply there, even for a few elements and a value you named. Claude skips the question only when you also say so ("go ahead", "just do it", "no need to confirm"). Before, Claude set a parameter on three selected doors without asking in 4 of 4 runs on Revit 2026, and inserted blocks without asking in 2 of 4 runs on AutoCAD 2027. After: it asked in 5 of 5 runs for each, wrote after a "yes", and still wrote straight away when told "go ahead".
- The runs were separate headless Claude Code sessions, not Claude Desktop ([results](https://github.com/s81/Autodesk--mcp/blob/{{TAG}}/docs/TEST-results-live-0.5.0.md)).

If you came from 0.8.1, 0.8.2 changed one rule in two skills and two tool descriptions: read-only scripts (Revit: no `transactionName`; AutoCAD: `commit: false`) may run straight away and Claude puts the code in its answer; code that changes the model or drawing is still shown first and needs your yes (1.1.2 replaces this rule).

If you came from 0.8.0, 0.8.1 added: a take-off skill that says what a count means (the window count on one level used to vary from 6 to 22; 3 of 3 re-runs now agree), audits that end with the answer in the same reply, and a note that the Revit-to-AutoCAD handoff takes two or more undo steps in AutoCAD (not re-run).

If you came from 0.7.1, 0.8.0 also added: `dryRun: true` on eighteen Revit editing tools (the edit runs, the reply says what would happen, and everything is undone; a dry run left no Undo entry); `revit_save_document` and `revit_sync_with_central`, which ask for a Yes/No in Revit that only the person at the computer can answer (`confirmSaveAndSync: false` in `config.json` turns it off; neither can be undone; both were run on Revit 2026, synchronising against a real central model); and `revit_export_nwc`, which writes a Navisworks `.nwc` file and needs Autodesk's "Navisworks NWC Export Utility" for your Revit year (files were written on Revit 2026 but not opened in Navisworks). If you list toolsets by hand (`AUTODESK_MCP_TOOLSETS`), add `revit-save`; the default, `all`, already has it.

0.7.1 fixed bugs in the twelve Revit tools added in 0.7.0: beams and structural columns are placed, `fillLevel` leaves no redundant rooms, crooked dimensions are refused, floor areas are reported, and model statistics no longer count sketches, materials, sheets and views.

If you came from 0.6.3, 0.7.0 also added: the read-only checks `revit_list_warnings`, `revit_model_statistics`, `revit_parameter_fill_check` and `revit_model_health`, and tools to create levels, grids, rooms, family instances, floors, roofs, beams and dimensions. Each call is one undo step and is all or none. Straight edges only; mixed roof slopes, curved or sloped floors, openings and families placed on faces still need a script.

Replace your installed skill folders with the ones from this release. Nothing breaks when upgrading from 0.6.3, 0.7.0, 0.7.1, 0.8.0, 0.8.1, 0.8.2, 0.8.3, 0.8.4, 1.0.0, 1.1.0, 1.1.1 or 1.1.2, except that Claude runs scripts without asking (see above) and that a `.mcpb` install that keeps the new defaults is read-only until you turn the two settings on.

**Upgrading from 0.6.2:** fix or delete a broken `config.json`, or Revit and AutoCAD refuse changes and scripts. The server no longer reads `AUTODESK_MCP_TIMEOUT_SECONDS` as its own time limit.

**Upgrading from 0.6.0:** since 0.6.1, with an annotative style, give text heights and widths as paper sizes. Values you scaled by hand to work around 0.6.0 would now come out too large by the annotation scale.

**Upgrading from 0.5.x:** since 0.6.0, anything that read column headings from a schedule's `body`, or relied on its row positions, should use `columnHeadings`.

**Upgrading from 0.4.0:** 0.5.0 had breaking changes (paged lists, lower default limits, `allowCodeExecution: false` also refuses `autocad_send_command`). See the [changelog](https://github.com/s81/Autodesk--mcp/blob/{{TAG}}/CHANGELOG.md).

**Live testing:** tools were run by direct calls on Revit 2024 and AutoCAD 2024 only, and not every case ([results](https://github.com/s81/Autodesk--mcp/blob/{{TAG}}/docs/TEST-results-live-0.5.0.md)). Other years are built, not run. The skills and their write steps were tried in headless Claude Code runs on Revit 2026 and AutoCAD 2027 (0.8.2 and 0.8.3). The tools added in 0.7 and 0.8 were run by direct calls on Revit 2026 only; the other Revit years, opening the Navisworks files in Navisworks, a central model used by other people, and Claude Desktop have not been tried. The 0.6.3 changes were run on Revit 2026 and AutoCAD 2027, except the instance list with an elevated program. The AutoCAD previews and prefab tools added in 1.1.0 were run on AutoCAD 2026 only. Try it on copies of your files.

## Downloads

**Easiest install (Claude Desktop):** download `AutodeskMcp-v{{VERSION}}.mcpb`, then in Claude Desktop open **Settings → Desktop app → Manage** (next to Extensions; **Settings → Extensions** in older versions) → **Advanced settings** → **Install Extension…**, choose the file and follow the prompts. When Claude starts the extension, it installs the Revit/AutoCAD add-ins for every year on the PC; restart Revit/AutoCAD afterwards. The extension is not code-signed yet, so Claude may show a warning.

| File | What it is | Extract to |
|---|---|---|
| `AutodeskMcp-v{{VERSION}}.mcpb` | Claude Desktop extension: server + all add-ins | install from Claude Desktop (no extracting) |
| `AutodeskMcp-Skills-v{{VERSION}}.zip` | 13 Claude skills for Revit and AutoCAD work (also inside the .mcpb under `skills/`) | Claude Code: `%USERPROFILE%\.claude\skills\`; Claude Desktop: add each skill folder as a zip in Settings → Skills |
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
The `*_execute_csharp` tools run arbitrary code with your Windows user rights inside Revit or AutoCAD. To turn them and `autocad_send_command` off, set `"allowCodeExecution": false` in `%LOCALAPPDATA%\AutodeskMcp\config.json`. For read-only use, set `"allowModifications": false`. Export tools (PDF, DWG, IFC, CSV/XLSX) still work then; they write only into `exportFolder` (default `Documents\AutodeskMcp Exports`) and never overwrite. With the `.mcpb`, change `allowCodeExecution` and `allowModifications` in the extension settings instead: they overwrite these two keys in `config.json` each time Claude starts. Restart Revit/AutoCAD after a change.

Built from commit {{COMMIT}}. See the [tool catalog](https://github.com/s81/Autodesk--mcp/blob/{{TAG}}/docs/tools.md) and the [security and privacy note](https://github.com/s81/Autodesk--mcp/blob/{{TAG}}/docs/SECURITY_PRIVACY.md).
