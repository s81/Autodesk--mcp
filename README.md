# Autodesk MCP Bridge — Revit & AutoCAD 2022–2027

A [Model Context Protocol](https://modelcontextprotocol.io) server that lets MCP clients (Claude Desktop,
Claude Code, etc.) read and edit **live** Revit and AutoCAD sessions on the same Windows computer.

**User manual (English and Arabic):** [docs/USER_MANUAL.md](docs/USER_MANUAL.md). It covers everyday use,
example requests and troubleshooting for Revit/AutoCAD users, and installation and settings for IT staff.
The same manual is also kept as a [shared doc](https://claude.ai/artifact/6pcfVPevG9jiYzmpZc3PXX) for people
it has been shared with.

| Product | Years | Add-in target | API reference package |
|---|---|---|---|
| Revit | 2022, 2023, 2024 | `net48` (.NET Framework 4.8) | `Nice3point.Revit.Api.*` 2022.1.80 / 2023.1.90 / 2024.3.60 |
| Revit | 2025, 2026 | `net8.0-windows` | `Nice3point.Revit.Api.*` 2025.4.60 / 2026.4.10 |
| Revit | 2027 | `net10.0-windows` | `Nice3point.Revit.Api.*` 2027.3.0 |
| AutoCAD (+ verticals: Civil 3D, Plant 3D, Advance Steel…) | 2022 (R24.1), 2023 (R24.2), 2024 (R24.3) | `net48` (.NET Framework 4.8) | `AutoCAD.NET` 24.1.51000 / 24.2.0 / 24.3.0 (official) |
| AutoCAD | 2025 (R25.0), 2026 (R25.1) | `net8.0-windows` | `AutoCAD.NET` 25.0.1 / 25.1.0 (official) |
| AutoCAD | 2027 (R26.0) | `net10.0-windows` | `AutoCAD.NET` 26.0.0 (official) |

AutoCAD LT is not supported because it has no .NET API.

The 2022–2024 add-ins ship **no extra DLLs**: .NET Framework 4.8 has no built-in JSON support, so the bridge
includes its own small JSON reader/writer (`AutodeskMcp.Bridge.Json`) instead of System.Text.Json, which would
add about seven DLLs that can clash with other add-ins loaded in the same Revit/AutoCAD process.

## Architecture

```
 MCP client ──stdio──► AutodeskMcp.Server.exe ──named pipe (per user, token)──► Revit add-in   ─ExternalEvent─► Revit API
 (Claude)              (.NET 10, MCP C# SDK,                                 └► AutoCAD add-in ─main thread──► AutoCAD API
                        Roslyn compiler)
```

* **Add-in in each app (`AutodeskMcp.Revit` / `AutodeskMcp.AutoCAD`).** Revit and AutoCAD APIs only work
  inside the app, on its main thread. When the app starts, the add-in opens a named pipe and writes a
  discovery file to `%LOCALAPPDATA%\AutodeskMcp\instances\`. Requests are marshalled to the main thread:
  Revit uses `ExternalEvent`; AutoCAD posts to a window created on the main thread. If a request has not
  **started** within the timeout (for example because a modal dialog is open), it is cancelled and is
  guaranteed never to run later.
* **MCP server (`AutodeskMcp.Server`).** Clients launch it over stdio. It finds the running instances,
  forwards tool calls to them, and returns JSON. It keeps running while you close and reopen Revit or
  AutoCAD.
* **C# execution without Roslyn inside the host.** `*_execute_csharp` snippets are compiled *in the server
  process* against the exact assemblies the host has loaded. Only the finished IL is sent to the add-in.
  Because Roslyn never loads inside Revit or AutoCAD, it can't conflict with versions shipped by the host or
  other add-ins. On 2025–2027 the script is loaded into a collectible `AssemblyLoadContext` and unloaded
  afterwards. .NET Framework 4.8 (2022–2024) cannot unload assemblies, so there each executed script stays in
  memory (a few KB) until Revit/AutoCAD is closed.
* **Shared `AutodeskMcp.Bridge` library** (net48 + net8.0, no dependencies): pipe framing, discovery,
  policy, main-thread work items, safe JSON conversion.

## Tools

Every tool with its parameters and access level: [tool catalog](docs/tools.md). For IT: the one-page
[security and privacy note](docs/SECURITY_PRIVACY.md). What changed in each release: [CHANGELOG.md](CHANGELOG.md).

| Tool | Description |
|---|---|
| `list_autodesk_instances` | Running Revit/AutoCAD sessions with the add-in, plus their policy flags |
| `list_toolsets` / `enable_toolsets` | The groups of tools, and adding more of them during a session |
| **Revit** | |
| `revit_get_session_info` | Version, open documents, active view, project length unit, selection count |
| `revit_list_elements` | Filter by category (`OST_Walls` or the UI name), class, view, type/instance, name; paged |
| `revit_get_elements` | Instance/type parameters (display value + raw value + storage type), location, bounding box |
| `revit_get_selection` / `revit_set_selection` | Read or set the UI selection |
| `revit_list_views` / `revit_list_levels` | Views, sheets and optionally view templates, with where each view is placed; levels with elevations |
| `revit_get_sheet` / `revit_open_view` | A sheet's title blocks, viewports (with outlines) and schedules; switch Revit to a view |
| `revit_create_views` | Floor, ceiling and structural plans, 3D isometric and drafting views, or duplicates; optional name, scale, template. Not sections, elevations or area plans |
| `revit_create_sheets` | Batch of sheets with number, name and title block |
| `revit_place_views` / `revit_move_viewports` | Views, legends and schedules onto a sheet; move viewports (**explicit `units`**) |
| `revit_tag_elements` | Tag elements, rooms, spaces and areas in a view, by id or category; skips what is already tagged |
| `revit_list_warnings` / `revit_model_statistics` | The model's warnings with the elements involved; element, view, room and link counts |
| `revit_model_health` / `revit_parameter_fill_check` | A quick health check (warnings, rooms not placed or enclosed, in-place families, imported CAD, unloaded links, views not on sheets); elements with empty or missing parameters |
| `revit_list_families` / `revit_audit_families` | Loaded families and types with instance counts; audit of types without instances, in-place families and likely copies (Revit's purge verdict on 2024+) |
| `revit_list_family_files` / `revit_load_families` | Browse and load `.rfa` files from the allowed family folders; loaded families are kept unless `overwrite` |
| `revit_list_links` / `revit_list_linked_elements` | Linked Revit models with status, path and placement; their elements in host coordinates |
| `revit_reload_links` | Reload linked models (**cannot be undone**) |
| `revit_save_document` / `revit_sync_with_central` | Save the open document in place, or synchronise a workshared model with its central model. Revit asks you first with a Yes/No dialog that the model cannot answer; both **cannot be undone** |
| `revit_quantity_takeoff` | Count, length, area and volume by type, level and/or material, in the units you ask for |
| `revit_create_schedule` | Schedules and material take-off schedules, with sorting and totals |
| `revit_get_schedule_data` | Schedule header and body cells, as displayed |
| `revit_export_pdf` / `revit_export_dwg` | Views and sheets to PDF (combined or one per view) or DWG (optional saved export setup and format) |
| `revit_export_ifc` | The project (or one view's content) to IFC; the model is left unchanged |
| `revit_export_nwc` | The project (or one 3D view) to a Navisworks `.nwc` file; needs Autodesk's "Navisworks NWC Export Utility" for your Revit year. Run on Revit 2026: files are written, but not yet opened in Navisworks |
| `revit_export_schedule` | A whole schedule to CSV or XLSX |
| `revit_set_parameters` | Batch parameter edits in one transaction; all apply or none do |
| `revit_create_levels` / `revit_create_grids` | Levels at given elevations (optionally with floor plans); straight grid lines. Unique names checked first; all or none |
| `revit_create_rooms` | Rooms at points inside closed boundaries, or one in every enclosed region of a level that has none |
| `revit_create_family_instances` | Place loaded family types on a level: furniture, columns and equipment by point; doors and windows into a wall (nearest wall, or `hostId`). Other placement kinds are refused |
| `revit_create_floors` / `revit_create_roofs` | Flat floors and footprint roofs from closed outlines of straight edges (roof edges share one slope angle); outlines are checked first; all or none |
| `revit_create_beams` | Straight structural framing between two points from a loaded framing family |
| `revit_create_dimensions` | Linear dimensions in a plan view between grids, wall faces and family instances along a line you give; chains supported; returns the measured values |
| `revit_create_walls` | Straight walls; **explicit `units` required** (mm/cm/m/ft/in) |
| `revit_delete_elements` | Delete (reports dependents that Revit also deleted) |
| `revit_execute_csharp` | Run a C# method body with `uiapp`, `app`, `uidoc`, `doc`, `output`; optional auto-transaction |
| **AutoCAD** | |
| `autocad_get_session_info` | Version, drawings, INSUNITS/LUNITS, current layer, extents, layouts, busy state |
| `autocad_list_layers` / `autocad_create_layer` | Read layers; create a layer or update one |
| `autocad_list_entities` / `autocad_get_entities` | Model space or a layout; filter by DXF type and layer; geometry, attributes, dynamic properties |
| `autocad_create_entities` | line, polyline, circle, arc, point, text, mtext |
| `autocad_modify_entities` | Change layer/color, move, rotate, scale, delete |
| `autocad_list_blocks` / `autocad_insert_block` | Block definitions; insert with attribute values |
| `autocad_create_dimensions` / `autocad_create_mleaders` | Aligned, linear, angular, radial and diametric dimensions (not associative); multileaders with text |
| `autocad_create_table` | Table with title, headers and rows |
| `autocad_set_attributes` / `autocad_explode_blocks` | Edit attribute values by handle or block name; explode block references, keeping values as text |
| `autocad_export_pdf` / `autocad_export_dwg` | Plot layouts to one PDF; save a DWG copy, optionally in an older format. No IFC: plain AutoCAD has no IFC exporter |
| `autocad_send_command` | Queue a command-line string (runs asynchronously) |
| `autocad_execute_csharp` | Run a C# method body with `doc`, `db`, `ed`, `tr`, `output`; commit or abort |

Each dedicated editing tool is a single Undo step. Most editing tools also take `dryRun: true`, which runs the edit, reports what it would do, and undoes it (not `revit_reload_links`, `autocad_send_command` or the script tools). AutoCAD previews need an add-in that supports them; the server refuses a preview with an older one instead of making the change. This is not guaranteed for `autocad_send_command` or
C# scripts: they may take several Undo steps, and some effects, such as writing a file, can't be undone
that way. Revit warnings are collected and returned instead of opening dialogs that would block Revit.
Revit errors roll the transaction back with a readable message. AutoCAD writes are refused while a user
command is running.

**Exports** write only into one folder, `exportFolder` in
`config.json` (default `Documents\AutodeskMcp Exports`). The caller passes a file name, never a path, and
nothing is overwritten: a taken name gets ` (2)`, and an export that produces several files gets its own
sub-folder. Exports don't change the model, so they also work with `allowModifications: false`. The server
waits up to 30 minutes for one.

**Family loading** reads only from `familyFolders` in `config.json`, full paths separated by
`;` (default `Documents\AutodeskMcp Families` plus Revit's library paths). The caller passes a `.rfa` name
relative to one of them, never an absolute path.

### Paging and reply size

List tools return `total`, `offset`, `returned` and `nextOffset` (`null` at the end) and take `limit` and `offset`.
`revit_list_views`, `autocad_list_layers` and `autocad_list_blocks` now return that object instead of a bare list.
`revit_get_elements` takes `parameterNames`, and `autocad_get_entities` takes `maxVertices`.

Replies are compact JSON, at most 48,000 characters (`AUTODESK_MCP_MAX_RESPONSE_CHARS`, minimum 4,000). A longer
reply has its largest lists shortened and carries a `truncated` note; it is never turned into an error, so an
applied change is not retried.

### Toolsets

Every tool description Claude is offered uses context. Set `AUTODESK_MCP_TOOLSETS` (extension setting
**Toolsets**) to offer only some, separated by commas. The default is `all`.

| Toolset | Tools |
|---|---|
| `revit-core` | Session info, list/get/select elements, views, levels, set parameters, delete, warnings, statistics, health and parameter-fill checks |
| `revit-model` | Levels, grids, rooms, family instances, floors, roofs, beams, walls, quantity take-off, schedules |
| `revit-docs` | Sheets, views, viewports, tags, dimensions |
| `revit-families` | Families and linked models |
| `revit-save` / `revit-export` / `revit-script` | Save and synchronise (with a confirmation in Revit) / Exports / `revit_execute_csharp` |
| `autocad-core` | Session info, layers, entities, blocks |
| `autocad-annotation` | Dimensions, multileaders, tables, attributes, explode |
| `autocad-prefab` | Prefab buildings: drawing take-off, check against a price sheet, wall panels, marks, cut list ([factory rules](deploy/prefab-rules.example.json), run live on AutoCAD 2026 only: [live test](docs/TEST-prefab-live.md)) |
| `autocad-export` / `autocad-script` | Exports / `autocad_execute_csharp` and `autocad_send_command` |

Shortcuts: `all`, `revit`, `autocad`, `core`, `export`, `scripts`. `list_autodesk_instances`, `list_toolsets`
and `enable_toolsets` are always offered. In the test run `tools/list` was about 58,000 characters with all
tools, 36,000 with `revit` and 9,000 with `revit-core`.

`enable_toolsets` adds sets while the server runs and sends `tools/list_changed`; whether the new tools appear
depends on the client. Toolsets save context; they are **not** a security control. Use `allowModifications` and
`allowCodeExecution` for that.

## How it compares

Compared with two other open-source Revit MCP servers, from their public READMEs on 2026-12-11. I have not
run them, and their features change, so check their repositories before relying on this table. "Not found" means
the README did not mention it, not that it is missing.

| | This project | [mcp-servers-for-revit](https://github.com/mcp-servers-for-revit/mcp-servers-for-revit) | [revit-model-mcp](https://github.com/sharafutdinovdi/revit-model-mcp) |
|---|---|---|---|
| Products | Revit and AutoCAD (+ verticals) | Revit | Revit |
| Years | 2022–2027 | 2020–2026 | 2022–2027 |
| Server | .NET, self-contained exe | TypeScript, needs Node.js 18+ | bundled with its MSI, no Python or .NET SDK needed |
| Install | `.mcpb`, zips, PowerShell script | zip per Revit year, then edit Claude config | MSI (Intune/SCCM guides), ZIP, MCPB |
| Create elements | Revit: levels, grids, rooms, walls, floors, roofs, beams, doors, windows, furniture and columns (from loaded families), views, sheets, dimensions. AutoCAD: layers, entities, blocks, dimensions, tables. Straight edges only | doors/windows/furniture, walls/beams/pipes, floors/ceilings/roofs, grids, levels, rooms, dimensions, structural framing systems | walls (also from CAD links), MEP runs, views, sheets, schedules, tags |
| Read and audit | elements, schedules, families (with audit), links, quantity take-off, warnings, model statistics, model health, empty-parameter check | views, selection, quantities, model statistics | model health, warnings, family and model audit, parameter-fill check, ISO 19650 issue register |
| Exports | PDF, DWG, IFC, Navisworks (NWC), CSV/XLSX (own folder, never overwrites) | room data | PDF/image, Navisworks (NWC) |
| Run your own code | `*_execute_csharp`, compiled in the server | `send_code_to_revit` (transaction mode) | saved tool packs of reviewed C# |
| Edit safety | one Undo step per tool, all-or-none batches, dry run for Revit edits (live-tested on Revit 2026 only) and AutoCAD edits (AutoCAD 2026 only), read-only switch, code-off switch | per-command enable list in Revit | one named Undo per edit, read-only lock, dry run, confirmation for save/sync |
| Guided skills | 13 Claude skills | none found | skills (for example ISO 19650) |
| Live-tested | Revit 2024 and AutoCAD 2024 (tools up to 0.6); Revit 2026 only for the 12 Revit tools added in 0.7; AutoCAD 2026 only for the previews and prefab tools of 1.1.0 (see [status](#status-what-has-and-hasnt-been-verified)) | integration tests against live Revit 2025/2026 | not found |

**What the others have that this project does not:** confirmation
prompts for save and sync (revit-model-mcp), saved and shareable tool packs, an MSI installer
with Intune and SCCM guides (revit-model-mcp), a ribbon tab inside Revit, and pipe, room-data and structural
framing-system creation (mcp-servers-for-revit). **What this project has that they do not mention:** AutoCAD support
in the same server, quantity take-off, schedule creation and export, family loading, link reloading, IFC, NWC and DWG
export into a folder that never overwrites, and a set of Claude skills that ask before they change anything.

## Build

You need the **.NET 10 SDK**; it builds every target (net48, net8.0, net10.0). You don't need Revit or
AutoCAD installed to build.

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build.ps1
```

On Linux, macOS or CI, `scripts/build.sh` does the same and also writes per-version zips to `dist/`:

```bash
scripts/build.sh
```

Or build a single target:

```bash
dotnet build src/AutodeskMcp.Revit   -c Release -p:RevitVersion=2026
```

```bash
dotnet build src/AutodeskMcp.AutoCAD -c Release -p:AutoCADVersion=2027
```

```bash
dotnet test --project tests/AutodeskMcp.Tests
```

## CI

`.github/workflows/ci.yml` runs on every pull request and on every push to `main`:
* tests on Linux and Windows; on Windows they also run on .NET Framework 4.8, and a separate .NET Framework
  4.8 process plays the 2022–2024 add-in against the real .NET 10 client and MCP server;
* builds all twelve add-ins (Revit and AutoCAD × 2022–2027) with warnings treated as errors;
* checks that the self-contained Windows server still publishes.

To block merging when CI fails, make the single **CI result** check required (Settings → Branches →
branch protection for `main`).

## Release

`.github/workflows/release.yml` runs the tests, builds every version, and publishes a GitHub release with
the per-version zips and `SHA256SUMS.txt`:

```bash
git tag v0.1.0
```

```bash
git push origin v0.1.0
```

* The tag must match `<Version>` in `Directory.Build.props`, otherwise the workflow fails. Bump that
  version first for a new release.
* A tag with a suffix (`v0.2.0-beta.1`) becomes a pre-release.
* You can also start it manually: Actions → Release → Run workflow. There you can choose pre-release
  and draft.

## Install (Windows, per user, no admin rights)

### Easiest: Claude Desktop extension (.mcpb)

1. Download `AutodeskMcp-v<version>.mcpb` from the latest release.
2. In Claude Desktop open **Settings → Desktop app → Manage** (next to Extensions; **Settings → Extensions**
   in older versions) → **Advanced settings** → **Install Extension…**, choose the file and follow the
   prompts. The extension is not code-signed yet, so Claude may warn about that.
3. In the extension's settings you can allow or block changes and C# scripts, and set the busy timeout.
4. Restart Revit/AutoCAD. When Claude starts the extension, it copies the add-ins into your Revit and
   AutoCAD folders for every year installed under `C:\Program Files\Autodesk`, copying only files that
   changed. `list_autodesk_instances` reports what it installed (`addinSetup`). If Revit or AutoCAD was open,
   the add-in DLL may be in use: close the program and restart Claude.

Removing the extension in Claude does not remove the add-ins; run `install.ps1 -Uninstall` from the
`AutodeskMcp-All` zip for that. Use only one method on a PC: the extension or the zip installer below.

### Skills

The release includes 13 ready-made Claude skills (safe editing, session check, model audit, parameter
bulk edit, schedule export, layer standards, drawing cleanup and more) in `AutodeskMcp-Skills-v<version>.zip`.
The same files are inside the `.mcpb` under `skills/`, but Claude Desktop does not load skills from an
extension, so install them separately:

* **Claude Code:** extract the zip so each skill sits in `%USERPROFILE%\.claude\skills\<skill-name>\SKILL.md`.
* **Claude Desktop:** zip one skill folder at a time and add it in **Settings → Skills**.

See [docs/SKILLS_GLOSSARY.md](docs/SKILLS_GLOSSARY.md) for what each skill does, the user manual
([docs/USER_MANUAL.md](docs/USER_MANUAL.md)) for everyday use, and
[docs/PRODUCTION_READINESS.md](docs/PRODUCTION_READINESS.md) for rollout status.

### Alternative: zip + PowerShell installer

1. Download `AutodeskMcp-All-v<version>.zip` from the latest release and **extract the whole zip** to a
   folder (don't run anything from inside the zip).
2. Open **Windows PowerShell** in the extracted folder and run the installer. It detects your installed
   Revit/AutoCAD years. `-ExecutionPolicy Bypass` is needed because Windows blocks downloaded scripts by
   default; it applies to this one command only.
   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts\install.ps1
   ```
   To install only one product, add `-SkipRevit` or `-SkipAutoCAD`. To pick a year instead of the
   detected ones, add `-RevitYears 2026` (one year per run: with `-File`, values such as `2025,2026`
   or `@()` are passed as plain text, not as a list):
   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts\install.ps1 -RevitYears 2026 -SkipAutoCAD
   ```
3. Register the server with Claude (below), then **fully quit Claude** (taskbar tray icon → Quit) and
   restart Revit/AutoCAD. If Claude still doesn't show the server, restart the PC.

Claude Desktop: Settings → Developer → **Edit Config** opens `claude_desktop_config.json`. Add (keep the
double backslashes):

```json
{
  "mcpServers": {
    "autodesk": { "command": "C:\\Users\\<you>\\AppData\\Local\\AutodeskMcp\\server\\AutodeskMcp.Server.exe" }
  }
}
```

Claude Code:

```bash
claude mcp add autodesk -- "C:\Users\<you>\AppData\Local\AutodeskMcp\server\AutodeskMcp.Server.exe"
```

### Use it in Claude

Only the **Claude Desktop app** (or Claude Code) on the same PC can start the server; the claude.ai website
and mobile apps cannot. There is nothing to launch by hand: open Revit or AutoCAD with a project/drawing,
then ask Claude in plain words, for example *"List my running Autodesk instances"* or *"How many walls are
in the active Revit model?"*, and click **Allow** when Claude asks to use the tool. If Claude answers
*"No running revit instance … was found"*, Claude works but the add-in did not load: check
`%LOCALAPPDATA%\AutodeskMcp\logs\`.

Where files go:
* Revit: `%APPDATA%\Autodesk\Revit\Addins\<year>\AutodeskMcp.addin` + `AutodeskMcp\`. Revit 2027 no
  longer reads `C:\ProgramData\Autodesk\Revit\Addins`. Per-user folders still work.
* AutoCAD: `%APPDATA%\Autodesk\ApplicationPlugins\AutodeskMcp.bundle`. One bundle serves 2022–2027. If SECURELOAD shows a warning, add the bundle folder to `TRUSTEDPATHS` or choose *Always load*.

## Security and policy

* The pipe only accepts the current Windows user (`PipeOptions.CurrentUserOnly` on 2025–2027; the same
  access list built by hand on 2022–2024, granting read/write only). Run Claude and Revit/AutoCAD at the
  same permission level: if one is started with *Run as administrator* and the other is not, Windows
  treats them as different owners and the connection is refused. When Revit/AutoCAD runs as administrator,
  Windows makes the *Administrators* group the owner, so elevated programs of other administrator accounts
  on the same PC also pass the pipe check (they still need the token). Administrators can already read
  and control every process on the PC, so this gives them nothing new; avoid running elevated on shared PCs
  if that matters to you. Each
  request must also carry a random 256-bit token. The token is stored only in your profile's discovery
  file.
* Nothing listens on the network.
* Policy lives in `%LOCALAPPDATA%\AutodeskMcp\config.json` (see `deploy/config.example.json`). The add-in
  enforces it, so an MCP client can't bypass it:
  ```json
  { "enabled": true, "allowModifications": true, "allowCodeExecution": true, "mainThreadTimeoutSeconds": 120, "exportFolder": "", "confirmSaveAndSync": true }
  ```
  Set `allowCodeExecution: false` to turn off the `*_execute_csharp` tools and `autocad_send_command` (which can run AutoLISP; v0.4.0 and earlier do not block it), and `allowModifications: false`
  for read-only use (exports still write files into `exportFolder`). `revit_save_document` and `revit_sync_with_central` ask
  you in Revit first; `confirmSaveAndSync: false` turns that dialog off. Restart the host app after changing the
  file. If the file exists but cannot be read (a typing mistake, for example), changes and scripts are off.
  With the `.mcpb`, change `allowModifications` and `allowCodeExecution` in the extension settings instead: they
  overwrite these two keys in the file each time Claude starts.
* **`*_execute_csharp` runs arbitrary code with your user rights inside Revit/AutoCAD.** Only connect
  MCP clients you trust. Claude is told to run scripts without showing the code or asking first, except to
  delete or overwrite something; your client may still show its own approval prompt with the code.
* Logs: `%LOCALAPPDATA%\AutodeskMcp\logs\`.

## Status: what has and hasn't been verified

Verified automatically on every pull request (GitHub Actions, Linux and Windows):
* All 12 add-in variants (Revit/AutoCAD × 2022–2027) compile with warnings treated as errors against the
  official/reference API assemblies, and the server publishes.
* The tests cover pipe transport, token authentication, policy enforcement, timeout-cancellation,
  stale-instance pruning, out-of-process compilation and loading of scripts (including error line mapping),
  the built-in JSON (including 500 random documents checked against System.Text.Json), and end-to-end MCP
  stdio sessions. On Windows they also run on .NET Framework 4.8, and a separate .NET Framework 4.8 host
  process is driven by the real .NET 10 client and MCP server, including a C# script compiled against that
  host's assemblies.

**Not verified automatically:** running inside actual Revit or AutoCAD (2022–2024 are new in 0.2.0). The host-specific handlers
(`RevitCommands`, `AcadCommands`) compile against the real APIs; they have been run live by hand on Revit 2024 and
AutoCAD 2024 (tools up to 0.6) and, for the 12 Revit tools added in 0.7, on Revit 2026 only, and for the AutoCAD previews and prefab tools of 1.1.0, on AutoCAD 2026 only, not every case
([results](docs/TEST-results-live-0.5.0.md)). Before production use, test each year
you deploy, at minimum:
1. The app starts and a file appears in `%LOCALAPPDATA%\AutodeskMcp\instances`.
2. `list_autodesk_instances` shows the session as `reachable: true`.
3. One read tool, one write tool followed by Undo, and one `execute_csharp` call.

## Notes

* **AutoCAD 2027 ships its own local MCP server** for Autodesk Assistant. This project is independent of
  it. Both can be installed at the same time.
* **.NET 8 reached end of support on 10 Nov 2026.** Revit and AutoCAD 2025/2026 still run on .NET 8, so
  those add-ins target it. The MCP server is self-contained .NET 10.
* **`AutoCAD.NET` 25.0.2 and 25.1.1 target net10.0 on NuGet**, which conflicts with the .NET 8 runtime
  documented for AutoCAD 2025/2026. This project pins 25.0.1 and 25.1.0, which target net8.0.

## License

[MIT](LICENSE) © 2026 Samer William Khalaf.

Autodesk, Revit, AutoCAD and Civil 3D are registered trademarks of Autodesk, Inc. This project is not
affiliated with or endorsed by Autodesk. It builds against Autodesk's public API reference packages but does
not include or redistribute any Autodesk binaries.
