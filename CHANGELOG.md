# Changelog

## 1.1.3 (2027-01-02)

One fix for AutoCAD previews. No new tools (75 in all) and no skill changes.

### Fixed
- An AutoCAD preview (`dryRun`) no longer marks an unchanged drawing as modified, so AutoCAD does not ask to save it. A drawing that already had unsaved changes stays marked. Needs the new add-in. Checked on AutoCAD 2026; built for every year.

## 1.1.2 (2026-12-31)

C# scripts run without asking. No new tools (75 in all) and no add-in changes.

### Changed
- **C# scripts run without asking.** Claude no longer shows the code of `revit_execute_csharp` and `autocad_execute_csharp` first, waits for a yes, or pastes the code into its answer. It still asks before a script that deletes or overwrites something, and before `autocad_send_command`. This is an instruction to Claude, not an enforced check: set `allowCodeExecution: false` to block scripts. The Claude app's own permission prompt is separate. Not yet run live.

## 1.1.1 (2026-12-30)

Fixes for the prefab tools of 1.1.0. No new tools (75 in all).

### Fixed
- `autocad_prefab_validate` reports a panel missing at the start or end of a wall (`missing-panel`). Before, only a gap between two panels was noticed, so the cut list could be short. `MP_SEQUENCE` now also holds the number of panels on the wall (`3/6`). For panels registered with 1.1.0 only a missing first panel is found; set the unit out again to get both checks. A wall with no panels left is still not noticed.
- `prefab-rules.example.json` is in the AutoCAD bundle, so every AutoCAD download has it, and the error for a missing rules file says where it is.
- Links in the release notes of a pre-release point to its own tag.
- Outdated versions, counts and descriptions in the README, manual, glossary, readiness and remaining-work pages.

### Tested
- The AutoCAD previews and prefab tools of 1.1.0 passed the [live test](docs/TEST-prefab-live.md) on AutoCAD 2026 (steps 1 to 11, sample drawing). Other AutoCAD years and a finished real project are not run.

## 1.1.0 (2026-12-30)

AutoCAD previews and seven tools for prefabricated buildings (75 tools in all). Covered by automated tests with a fake drawing and built for every AutoCAD year. **Not yet run in AutoCAD**: see the [live test](docs/TEST-prefab-live.md).

### Added
- **`dryRun` on the nine AutoCAD editing tools**, as the Revit ones have: the edit runs in full, the reply says what it would do, and the transaction is aborted. An older add-in would ignore the parameter and make the change, so the server refuses to send it a preview. Update the add-in together with the server.
- **`autocad_prefab_takeoff` and `autocad_prefab_check`** (read-only): count what is drawn in one unit and compare it with a price sheet or offer. Blocks stacked on a twin are counted once and reported.
- **`autocad_prefab_register_panels`, `_list_panels`, `_validate`, `_number` and `_quantities`**: work out wall panels from the outline and the interrupted wall lines, add one block with attributes per panel, check them against the factory rules, mark them, and make a cut list. Issued marks are never changed or reused.
- **Factory rules file** `prefab-rules.json` beside `config.json`. A missing, misspelt or impossible value stops the tool. `deploy/prefab-rules.example.json` holds invented values.
- Skill `autocad-prefab-panels`.

### Limits
- Straight walls with right-angled corners, model space only. Opening heights are not in a plan, so areas and weights are gross.
- No panel elevations, drawing sets or revision comparison yet.

## 1.0.0 (2026-12-11)

A version-number change only. There are no code, tool, skill or setting changes since 0.8.4: 68 tools, the same parameters and behaviour. The version number does not mean more testing: the untested items in [remaining work](docs/REMAINING_WORK.md) (other Revit and AutoCAD years, Claude Desktop, opening the `.nwc` files in Navisworks) are still untested.

## 0.8.4 (2026-12-11)

Safer defaults in the `.mcpb` extension and a smaller pre-authentication read limit in the add-ins. No tool changes: 68 tools, the same parameters and behaviour. Built and covered by automated tests (CI passed on the Revit 2022 to 2027 and AutoCAD 2024 to 2027 builds); not run in Revit, AutoCAD or Claude Desktop.

### Changed
- **Safer `.mcpb` defaults:** "Allow changes to models and drawings" and "Allow scripts and AutoCAD commands" now default to off. Turn them on in the extension settings when needed. The policy is rewritten from these settings each time Claude starts, so an existing install that keeps the defaults is switched to read-only.
- The add-in no longer reads more than 32 MB from the pipe before the token is checked (was 256 MB).

## 0.8.3 (2026-12-11)

Three skills changed; no tool changes: 68 tools, the same parameters and behaviour. Replace your installed skill folders with the ones from this release.

### Changed
- **A request to change something is not a yes.** `autodesk-safe-edit` and `revit-parameter-bulk-edit` now say to show the preview and ask, and end the reply there, even for a few elements and a value you named ("Set Comments to TEST on the selected elements"). Claude skips the question only when you also say so ("go ahead", "just do it", "no need to confirm"). On Revit 2026 the old wording let Claude write without asking in 4 of 4 runs; with the new wording it asked in 5 of 5, wrote after a "yes", and still wrote straight away when told "go ahead" (2 of 2).
- **`autocad-block-placement` follows the same rule.** On AutoCAD 2027 it inserted a block at three points without asking in 2 of 4 runs; with the new wording it asked in 5 of 5 and inserted after a "yes". Editing attributes on placed blocks follows it too.

## 0.8.2 (2026-12-11)

One rule changed, in two skills and two tool descriptions. No tool changes: 68 tools, the same parameters and behaviour.

### Changed
- **Script rule.** The "show the code first, read-only code too" request of 0.8.1 did not work (5 of 6 re-runs ran read-only code unseen). The rule is now simpler: code without a `transactionName` (AutoCAD: `commit: false`) may run straight away, and Claude puts the code in its answer afterwards. Code that changes the model or drawing is still shown first and needs a yes. Changed in the `autodesk-safe-edit` and `revit-quantity-takeoff` skills and in both `*_execute_csharp` tool descriptions. 5 of 5 re-runs that used a script showed the code in the answer. Writing scripts were not re-run.

## 0.8.1 (2026-12-11)

Better skills and two tool-description sentences. No tool changes: 68 tools, the same parameters and behaviour.

### Skills
- `revit-quantity-takeoff`: says what a bare count means (placed instances in the active document, grouped by level, linked models stated separately), puts the answer first, and gives counts with and without non-physical families such as "Schematic Opening Cut". Before, "How many windows are on level 2?" gave answers from 6 to 22; 3 of 3 re-runs now agree (6 real windows, 15 with the opening cuts).
- `revit-model-audit`: ends every audit with the answer in the same reply, and answers "are there unplaced rooms?" from `revit_model_health` in one call (3 of 3 re-runs).
- `revit-to-autocad-handoff`: tells the user to expect two or more undo steps in AutoCAD. Not re-run (AutoCAD was not open).
- `autodesk-safe-edit`: says read-only scripts must be shown before they run, too.

### Tool descriptions
- `revit_execute_csharp` and `autocad_execute_csharp` now ask Claude to show the code first, read-only code too. **This did not work reliably**: in 5 of 6 re-runs on questions with no dedicated tool, Claude ran read-only code without showing it. Use `allowCodeExecution: false` if you do not want scripts run at all.

### Docs
- The 0.8.0 entry no longer says no real `.nwc` file was produced. Added a demo recording script, the decision not to sign the releases yet, and the skill re-run results ([results](docs/TEST-results-live-0.5.0.md#skill-re-runs-after-the-skill-fixes-2026-12-11)).

## 0.8.0 (2026-12-11)

Three additions to the Revit tools (68 tools in all). Revit 2026 is the only year they were run in, and the Navisworks export has not yet produced a real file (see the notes under each).

### Added
- **`revit_export_nwc`** exports the project, or one 3D view, to a Navisworks `.nwc` file in the export folder (never overwrites; works with `allowModifications: false`). Options: linked models, shared or internal coordinates, one part per level. It needs Autodesk's "Navisworks NWC Export Utility" for your Revit year (a separate download); without it the call fails and says so. Run live on Revit 2026: the refusal without the utility, and (after the release) real files for the whole model, a 3D view, both coordinate settings and divide-by-level. The files were not opened in Navisworks.

### Upgrading
- If you list toolsets by hand (`AUTODESK_MCP_TOOLSETS`), add `revit-save` to get the new save and synchronise tools. The default, `all`, already includes it.
- `confirmSaveAndSync` is a new setting in `config.json` (default true). Nothing changes if you leave it out.
- **`revit_save_document` and `revit_sync_with_central`** (new toolset `revit-save`). Save the open document in place, or synchronise a workshared model with its central model (with a comment and optional relinquish and compact). Before either acts, Revit shows a Yes/No dialog that only the person at the computer can answer, so the AI cannot approve itself; declining stops it. `confirmSaveAndSync: false` in `config.json` turns the dialog off. Neither can be undone, and both are refused by `allowModifications: false`.
- **Dry run for Revit edits.** The 18 Revit tools that change the model in one transaction take `dryRun: true`: `revit_create_views`, `_sheets`, `_levels`, `_grids`, `_rooms`, `_walls`, `_floors`, `_roofs`, `_beams`, `_dimensions`, `_family_instances`, `_schedule`, `revit_place_views`, `revit_move_viewports`, `revit_tag_elements`, `revit_load_families`, `revit_set_parameters` and `revit_delete_elements`. The edit runs for real inside a transaction group, so Revit applies its own checks and refusals, and the reply says what it would do and carries the same warnings. The group is then rolled back, so nothing stays in the model or the Undo list. Ids of elements the edit would have created do not exist afterwards. `revit_reload_links` and `revit_execute_csharp` do not offer it.

## 0.7.1 (2026-12-11)

Fixes to the new Revit tools, found when they were first run in Revit 2026 ([results](docs/TEST-results-live-0.5.0.md#new-tools-on-070-2026-12-11)). No new tools.

### Fixes
- `revit_create_beams` refused every framing family, because Revit reports them as curve-driven structural. It now places them.
- `revit_create_family_instances` refused structural columns, because Revit reports them as placed between two levels. Columns now go at a point on the level you give.
- `revit_create_rooms` with `fillLevel` added an empty "Redundant Room" in regions that already had a room and reported success. Those are now removed, and the reply counts the regions it skipped.
- `revit_create_dimensions` accepted references that are not square to the dimension line, such as a grid and a wall face, and Revit gave a meaningless value. It now refuses them and says which direction the line should run.
- `revit_create_floors` reported an area of 0 in its reply; the area is now read after Revit recalculates.
- `revit_model_statistics` no longer counts sketch lines, materials and their assets, sun settings, views and sheets, camera markers, project information, base points or legend contents as model elements.
- The `revit_create_dimensions` description now says that a wall's "exterior" and "interior" faces follow the direction the wall was drawn, not the room.

## 0.7.0 (2026-12-11)

Twelve new Revit tools: four read-only checks and eight that create levels, grids, rooms, family instances, floors, roofs, beams and dimensions. The server now has 65 tools. Built and covered by automated tests; not yet run in Revit, AutoCAD or Claude Desktop.

**Upgrading from 0.6.3:** nothing breaks. The new tools appear in the toolsets `revit-core` (checks), `revit-model` (creation) and `revit-docs` (dimensions); if you set `AUTODESK_MCP_TOOLSETS`, a set you already list includes its new tools. Replace your installed skill folders with the ones from this release; `autodesk-safe-edit` and `revit-model-audit` know the new tools.

### Skills
- `autodesk-safe-edit` lists the new creation tools, so they follow the same preview-and-confirm steps as the others.
- `revit-model-audit` starts from `revit_model_health` and `revit_model_statistics`, reads warnings with `revit_list_warnings` and finds empty parameters with `revit_parameter_fill_check`.

### Tools
- `revit_create_dimensions`: linear dimensions in a plan view between grids, wall faces (exterior or interior) and family instances (centre, left, right, front or back), along a line you give. More than two references make a chain. Returns the measured values in the units you ask for. Other views and element kinds are refused with a message.
- `revit_create_floors`: flat floors from closed outlines of straight edges, with floor type, height above the level and structural flag. Outlines are checked first (at least 3 corners, no repeated or crossing edges).
- `revit_create_roofs`: footprint roofs from the same kind of outline; every edge slopes by one angle in degrees (0 is flat). Mixed slopes, gables and extrusion roofs are refused or left to `revit_execute_csharp`.
- `revit_create_beams`: straight beams between two points from a loaded structural framing family; other families are refused with a clear message.
- `revit_create_family_instances`: places loaded family types on a level in one undoable step. Furniture, columns and equipment go at a point (optional rotation and height); doors and windows go into the nearest wall on the level, or a given `hostId`, snapped onto its location line. Families placed on faces, work planes, curves or between levels are refused with a clear message.
- `revit_create_levels`: levels at given elevations in one undoable step, optionally with a floor plan view each. Names are checked first, so a duplicate fails before anything is created.
- `revit_create_grids`: straight grid lines with optional names, all or none.
- `revit_create_rooms`: rooms at points inside closed boundaries, and/or a room in every enclosed region of a level that has none. A point that is not enclosed fails the whole call.
- `revit_list_warnings`: the model's warnings with the elements involved, and the most common descriptions with counts.
- `revit_model_statistics`: element counts by category, and counts of types, levels, grids, views, sheets, schedules, rooms, links, CAD imports, in-place families and worksets, with file size.
- `revit_parameter_fill_check`: for chosen categories and parameter names, how many elements are filled, empty or missing, with element ids.
- `revit_model_health`: one-call check of warnings, rooms not placed or not enclosed, in-place families, imported CAD, links that are not loaded and views not on a sheet.

## 0.6.3 (2026-12-04)

Fixes to the server, the add-ins and the skills. Built and covered by automated tests; not yet run in Revit, AutoCAD or Claude Desktop.

**Upgrading from 0.6.2:** a `config.json` that is already broken now turns changes and scripts off until you fix or delete it. Replace your installed skill folders with the ones from this release.

### Skills
- `AutodeskMcp-Skills` zip: the skill folders are now at the top level, so extracting into `%USERPROFILE%\.claude\skills\` is correct.
- `autodesk-safe-edit` and `autocad-block-placement`: Claude waits for a yes before any change, including inserts and attribute edits, unless you already told it to go ahead. Destructive changes still always need a yes. The manual and glossary now state that exception.
- `revit-to-autocad-handoff` still stops and asks even if you said "go ahead".
- If you followed the old release page and have a `.claude\skills\skills\` folder, delete it and extract the skills again.

### Fixes
- The server no longer uses the busy timeout as its own limit for a whole call. With the Claude Desktop extension, both were 120 seconds, so an applied change could be reported as unanswered. The server now waits at least 300 seconds, and at least 180 seconds longer than the busy timeout. It no longer reads `AUTODESK_MCP_TIMEOUT_SECONDS` as that limit.
- A `config.json` that exists but cannot be read now turns changes and scripts off. Before, everything was allowed. The extension reports such a file and no longer replaces it.
- Setting names in `config.json` are read regardless of case on every year. Before, 2025–2027 ignored for example `AllowCodeExecution`.
- `autocad_send_command` is refused while AutoCAD is busy with a command, like the other changing tools.
- Extension add-in update: a file that is in use no longer stops the files after it, for example other years in the AutoCAD bundle.
- `autocad_insert_block`: multi-line attributes get their value, and justified attributes are re-aligned, as `autocad_set_attributes` already did.
- `revit_set_parameters`: when an element has several writable parameters with the same name, the call is refused and lists them. Before, Revit picked one without saying so.
- A running program is no longer removed from the instance list for good when Windows does not allow checking it. It is left out until a check succeeds.

## 0.6.2 (2026-12-04)

Skill changes only; the tools are unchanged. Checked in Claude Code on Revit and AutoCAD 2024 with edits denied ([results](docs/TEST-results-live-0.5.0.md)).

### Skills
- `revit-model-audit`, `revit-quantity-takeoff` and `revit-parameter-bulk-edit`: descriptions now cover short questions and requests, which often did not load the skill.
- `revit-to-autocad-handoff`: Claude must ask about the origin and wait for a yes before creating anything, including the layer.
- `autocad-drawing-cleanup` and `autodesk-troubleshooting`: did not load when copied from a Windows checkout (CRLF); descriptions reworded.

## 0.6.1 (2026-12-03)

Checked by direct tool calls on AutoCAD 2024 ([results](docs/TEST-results-live-0.5.0.md)). Other years were built, not run. Revit tools are unchanged.

**Upgrading from 0.6.0:** with an annotative style, give text heights and widths as paper sizes. Values you scaled by hand to work around 0.6.0 would now come out too large by the annotation scale.

### Fixes
- `autocad_create_dimensions`: a dimension using an annotative style is now annotative, at the current annotation scale (1:1 in a paper layout), with the style's paper sizes. Before, it came out non-annotative.
- `autocad_create_mleaders`: with an annotative style, text and landing are no longer shrunk by the annotation scale. `textHeight` is then a paper height.
- `autocad_create_entities`: text and mtext with an annotative text style are now annotative, with `height` and `width` as paper sizes.
- `autocad_insert_block`: an annotative block now gets the annotation scale, on the block and its attributes. Before, it drew at scale 1.
- In a paper layout all of these use 1:1. Existing annotative objects are not given extra scales.

## 0.6.0 (2026-12-03)

The changes below were re-run by direct tool calls on Revit 2024 and AutoCAD 2024 ([results](docs/TEST-results-live-0.5.0.md)). Other years were built, not run.

### Changes
- Schedules: `revit_get_schedule_data` returns the column headings in a new `columnHeadings` field. `body`, `totalBodyRows`, `offset` and the `bodyRows` of `revit_create_schedule` and `revit_export_schedule` now count data rows only. Exported files leave out the blank row under the headings. A schedule without that blank row is reported as before.

### Fixes
- `autocad_list_entities` and `autocad_get_entities` report angular dimensions in degrees, not radians.
- `autocad_get_entities` returns table cells as plain text, without MText escapes and formatting codes.
- The `autocad_explode_blocks` description now says that invisible attributes are dropped.

## 0.5.1 (2026-12-03)

The cases behind these fixes were re-run by direct tool calls on Revit 2024 and AutoCAD 2024 ([results](docs/TEST-results-live-0.5.0.md)). Other years were built, not run, and the skills have not been tried in a Claude session.

### Fixes
- AutoCAD multileaders with several arrows no longer fail with `eInvalidContext`.
- AutoCAD PDF export refuses `Model` combined with paper layouts with a clear message, instead of `eInvalidPlotInfo`.
- A failed AutoCAD PDF export now ends its plot, so it no longer leaves AutoCAD in a state that could crash it on the next one.
- `revit_create_views` refuses a `scale` that the view template controls, instead of silently keeping the template scale.
- `revit_tag_elements` applies `offset` to tags with a leader.
- `className` values such as `Level`, `FamilyInstance`, `Floor` and `Grid` are no longer refused.

## 0.5.0 (2026-12-03)

**Not yet run live:** everything under "New" has been built for all years and tested against a fake host only, never in a running Revit or AutoCAD. Revit has not been run live at all. The checklist is [docs/TEST-skills-live.md](docs/TEST-skills-live.md).

### Security
- `allowCodeExecution: false` now also refuses `autocad_send_command`. The AutoCAD command line runs AutoLISP, so **in 0.4.0 and earlier the setting could be bypassed**.

### Breaking changes
- `revit_list_views`, `autocad_list_layers` and `autocad_list_blocks` return a paged object instead of a bare list.
- `revit_get_selection` is paged and reports `total` instead of `count`.
- Lower default limits: `autocad_list_entities` 500 → 200, `revit_get_schedule_data` rows 1000 → 200, `autocad_get_entities` polyline vertices 5000 → 1000.
- Replies are compact JSON of at most 48,000 characters (`AUTODESK_MCP_MAX_RESPONSE_CHARS`). A longer reply has its largest lists shortened and says so in `truncated`; a bare list then arrives as `{items, truncated}`.
- With `allowCodeExecution: false`, `autocad_send_command` stops working (see Security).

### New
- **Exports:** Revit PDF, DWG, IFC and schedule CSV/XLSX; AutoCAD PDF and DWG, into one export folder.
- **Revit documentation:** create views and sheets, place and move viewports, open views, read sheets, tag elements.
- **Revit families and links:** list, audit and load families; list linked models and their elements; reload links.
- **Revit quantities:** quantity and material take-off; create schedules.
- **AutoCAD annotation:** dimensions, multileaders, tables, attribute editing, block explode.
- **Large models:** paging with `nextOffset` on list tools, `parameterNames` on `revit_get_elements`, name filters on views, layers and blocks.
- **Toolsets:** offer Claude only some tools (`AUTODESK_MCP_TOOLSETS`, `list_toolsets`, `enable_toolsets`).
- **Docs:** [tool catalog](docs/tools.md) and [security and privacy note](docs/SECURITY_PRIVACY.md).

## Earlier releases

See the [GitHub releases](https://github.com/s81/Autodesk--mcp/releases).
