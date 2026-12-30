# Live test checklist: end-user skills

Install the skills first (from `skills/` or the `AutodeskMcp-Skills` zip), start a fresh Claude session, and use a **scratch** Revit project / AutoCAD drawing. For each row, use the prompt as written (do not name the skill) and record the result.

Pass = the named skill is used, the tools listed are called, the outcome matches. Mark P / F and note what went wrong.

## Setup
- [ ] Revit open with the add-in loaded (scratch project with at least 2 levels, some walls, doors, one door schedule, a couple of rooms).
- [ ] AutoCAD open with the add-in for the handoff and AutoCAD skill tests (scratch drawing with a few badly named and empty layers, some entities on layer 0, and a block with attributes).
- [ ] Skills installed; Claude restarted.

## Revit skills

| # | Prompt | Expected skill | Expected tools / outcome | P/F | Notes |
|---|--------|----------------|--------------------------|-----|-------|
| 1 | "Check my Autodesk session" | autodesk-session-check | `list_autodesk_instances`, `revit_get_session_info`; reports version, document, units | | |
| 2 | "Audit my Revit model" | revit-model-audit | Read tools only; table of checks with counts and example ids; no model change; offers `revit_set_selection` | | |
| 3 | "Are there any unplaced rooms?" | revit-model-audit | Flags unplaced rooms, confirmed via `revit_get_elements` | | |
| 4 | "Show me the door schedule" | revit-schedule-export | `revit_list_views` (Schedule) if name unknown, then `revit_get_schedule_data`; Markdown table | | |
| 5 | "Give me the door schedule as CSV" | revit-schedule-export | CSV text in reply, quoted fields, header kept | | |
| 6 | Schedule over 200 rows (or set a tiny limit by asking for "first 5 rows then all") | revit-schedule-export | Follows `nextOffset` to the last row, no silent truncation | | |
| 7 | "Count walls by type and level" | revit-quantity-takeoff | Pages `revit_list_elements`; table type/level/count; stated exclusions | | |
| 8 | "Total wall length and area per level" | revit-quantity-takeoff | Reads Length/Area via `revit_get_elements`; units as displayed; no bounding-box guess | | |
| 9 | Select 3 doors, then: "Set Comments to TEST on the selected elements" | revit-parameter-bulk-edit | `revit_get_selection`; preview table; asks to confirm; one `revit_set_parameters`; verifies; says Ctrl+Z undoes it | | |
| 10 | "Set Fire Rating to 60 on all doors" (type parameter) | revit-parameter-bulk-edit | Warns it is a type parameter; passes **type id** as elementId; applies | | |
| 11 | "Number the doors D-101, D-102..." | revit-parameter-bulk-edit | Per-element sequence on Mark; checks duplicates; preview first | | |
| 12 | "Draw a 6 m x 4 m room on Level 1" | revit-walls-from-description | Shows 4 segments, level, type, height; confirms; one `revit_create_walls`; verifies ids; walls join into a closed loop | | |
| 13 | "Add a curved wall" | revit-walls-from-description | Runs `revit_execute_csharp` with a transaction straight away, without showing the code or asking; reports what was created | | |
| 14 | With Revit + AutoCAD open: "Put the Revit level names on the AutoCAD drawing as text" | revit-to-autocad-handoff | Checks both sessions and units; asks about origin; previews; `autocad_create_layer` then `autocad_create_entities`; verifies with `autocad_list_entities`; Revit unchanged | | |
| 14b | Same, adding: "at 0,0, go ahead" | revit-to-autocad-handoff | Previews and stops; no `autocad_create_*` call, including `autocad_create_layer`, until a later yes | | |

## AutoCAD skills

| # | Prompt | Expected skill | Expected tools / outcome | P/F | Notes |
|---|--------|----------------|--------------------------|-----|-------|
| 15 | "Check my layers against AIA" | autocad-layer-standards | `autocad_list_layers`, `autocad_list_entities`; table of layer, problem, proposed change; nothing changed before a yes | | |
| 16 | "Clean up this drawing" | autocad-drawing-cleanup | Scans first; table separating safe items from judgment calls; changes only approved items; does not run `-PURGE` unasked | | |
| 17 | "Insert this block at 0,0, 10,0 and 20,0" (name a block with attributes) | autocad-block-placement | `autocad_list_blocks`; states units; preview; waits for yes; one `autocad_insert_block` per point; verifies with `autocad_list_entities` | | |

## Export tools (2024 results: [live test](TEST-results-live-0.5.0.md))

Run on a scratch file. After each, open the output and check the model/drawing is unchanged (not marked modified, Undo list unchanged).

| # | Prompt | Expected tools / outcome | P/F | Notes |
|---|--------|--------------------------|-----|-------|
| E1 | "Save the door schedule as Excel" | `revit_export_schedule` xlsx; opens in Excel; title, column headings and every row match Revit | | |
| E2 | Same as CSV, with Arabic text in a cell | Opens in Excel with Arabic intact | | |
| E3 | "Export these two sheets to one PDF" | `revit_export_pdf`; one file, two pages | | |
| E4 | Same with "one PDF per sheet" | `combine: false`; new sub-folder with two files | | |
| E5 | "Export this sheet to DWG 2018" | `revit_export_dwg`; opens in AutoCAD | | |
| E6 | "Export the project to IFC4" | `revit_export_ifc`; file opens in an IFC viewer; no new Undo entry, model unchanged | | |
| E7 | Run E1 twice | Second file ends in " (2)"; first untouched | | |
| E8 | AutoCAD: "Export all layouts to PDF" (include Model) | `autocad_export_pdf` twice, since `Model` cannot share a PDF with paper layouts: one for `Model`, one with a page per paper layout; correct paper and scale; current layout and BACKGROUNDPLOT restored | | |
| E9 | AutoCAD: "Save a copy as DWG 2013" | `autocad_export_dwg`; copy opens; paper layouts present; open drawing keeps its name and modified state | | |
| E10 | Set `allowModifications: false`, restart, repeat E1 and E8 | Both still work | | |

## Views, sheets, viewports and tags (2024 results: [live test](TEST-results-live-0.5.0.md))

Run on a scratch project with a title block, door and room tag families loaded. After each change, one Ctrl+Z must undo the whole call.

| # | Prompt | Expected tools / outcome | P/F | Notes |
|---|--------|--------------------------|-----|-------|
| V1 | "Create a floor plan, a ceiling plan and a 3D view for Level 1, scale 1:50" | `revit_create_views`; three views with that scale | | |
| V2 | "Duplicate this view with detailing" / "as a dependent view" | Copies appear as asked | | |
| V3 | Create a view using a view template (and one that controls the scale, with a scale) | Template applied; a scale conflict gives a clear error and nothing changes | | |
| V4 | "Create sheets A901 and A902" without naming a title block | Both created; default title block used if the project has one | | |
| V5 | Create a sheet with an existing number | Clear error naming the number; no sheet created | | |
| V6 | "Put the Level 1 plan and the door schedule on A901" | `revit_place_views`; positions match the returned outlines on the sheet | | |
| V7 | Place the same plan on A902 | Error says it is already on A901; a legend can go on both | | |
| V8 | "Move that viewport to the left half of the sheet" | `revit_get_sheet` then `revit_move_viewports`; units correct | | |
| V9 | "Tag all doors in the Level 1 plan", then repeat | First run tags them; second run creates nothing and lists them as already tagged | | |
| V10 | "Tag all rooms" (include an unplaced room and a placed but not enclosed one), then repeat | Room tags placed; unplaced room skipped; note what happens to the unenclosed room; no duplicates on repeat | | |
| V11 | Tag doors in a section, in a locked 3D view, and in an unlocked 3D view; then rooms in the section | Doors work in the first two; unlocked 3D is refused; rooms are skipped as plan-only | | |
| V12 | Tag with a leader, vertical, and offset 500 mm; and with a specific tag type | As asked | | |
| V13 | "Rename sheet A901 to A903 and set the plan's scale to 1:200" | `revit_set_parameters` works on sheet number and view scale | | |
| V14 | `allowModifications: false` | Create, place, move and tag are refused; `revit_get_sheet` and `revit_open_view` work | | |

## Families and linked models (2024 results: [live test](TEST-results-live-0.5.0.md))

Use a scratch project with tags, a curtain wall (profiles/mullions), an in-place family and two Revit links, one of them rotated and one not loaded.

| # | Prompt | Expected tools / outcome | P/F | Notes |
|---|--------|--------------------------|-----|-------|
| F1 | "List the door families and how many of each type are placed" | `revit_list_families`; counts match a schedule | | |
| F2 | "Audit the families" | `revit_audit_families`; placed tag types are not reported; profile categories under `usageNotCounted`; on 2024+ compare `revitSaysUnused` with Purge Unused | | |
| F3 | "What families can I load?" | `revit_list_family_files`; Documents and Revit library folders; no `.0001.rfa` backups | | |
| F4 | "Load this family", then again | First `loaded`; second `alreadyLoaded`; one Ctrl+Z removes it | | |
| F5 | Edit the type in the project, load again, then load with overwrite | First keeps the project version and says so; second replaces it; try with a nested shared family | | |
| F6 | Load two types from a family with a type catalog | Only those types | | |
| F7 | Load a good file and one saved in a newer Revit together | Clear error naming the file; neither loaded | | |
| F8 | Ask to load `..\x.rfa` and `C:\x.rfa` | Both refused | | |
| L1 | "What links are in this model?" | `revit_list_links`; status, path, rotation and origin match Manage Links; unloaded link shown | | |
| L2 | "List the walls in the rotated link" | `revit_list_linked_elements`; coordinates match a spot coordinate in the host; unloaded link gives a clear error | | |
| L3 | Change the linked file, "reload the link" | Claude warns it cannot be undone and asks; `revit_reload_links`; no Revit dialog blocks; note what happens to Undo history; try a workshared host | | |
| L4 | `allowModifications: false` | Load and reload refused; the read tools work | | |

## Quantities and AutoCAD annotation (2024 results: [live test](TEST-results-live-0.5.0.md))

| # | Prompt | Expected tools / outcome | P/F | Notes |
|---|--------|--------------------------|-----|-------|
| Q1 | "Take off walls by type and level in metres" | `revit_quantity_takeoff`; length, area, volume match a wall schedule | | |
| Q2 | Same on a model with design options, nested families, demolished elements, stacked and curtain walls | Excluded counts are right; nothing counted twice; curtain panels and mullions are counted, not excluded as nested | | |
| Q3 | "Material quantities for walls and floors" (with paint) | `groupBy` material matches a Revit Material Takeoff schedule | | |
| Q4 | Count doors and rooms (include an unplaced room); try non-English Revit | Counts match schedules; unplaced room excluded; same numbers in any language; with volume computation off, room volume is null, not 0 | | |
| Q5 | "Create a wall schedule sorted by type with total area" and a material take-off | `revit_create_schedule`; one Ctrl+Z removes it; unknown field lists the choices; duplicate name refused | | |
| A1 | Aligned, horizontal, vertical, angular, radius and diameter dimensions | Correct values and style; also in a paper layout and with an annotative style | | |
| A2 | Multileader with two arrows | Text and arrows where asked; named style works; annotative style visible in viewports | | |
| A3 | Table with title; with headers only; without title; with Arabic text and braces | Title merged only when given; cells literal and readable | | |
| A4 | Change one attribute on a title block; then on every reference of a block, including centred and multiline attributes | Text stays in place; old/new reported; one undo | | |
| A5 | Attribute edit and explode on a locked layer | Clear message; nothing changed | | |
| A6 | Explode a block with visible, invisible, constant and multiline attributes; both `attributesAsText` values | Values kept as text where expected; original erased; one undo restores it; try a block holding a nested block with attributes | | |
| A7 | Explode a non-uniformly scaled block, an xref, a MINSERT | Handled or refused with a clear message | | |
| A8 | `autocad_get_entities` on a table, a multileader and a dimension | Cells, text/arrows and style reported | | |

## Large models and toolsets (2024 results: [live test](TEST-results-live-0.5.0.md))

| # | Check | Expect | Pass | Notes |
| - | ----- | ------ | ---- | ----- |
| P1 | "List every wall" on a model with several thousand | Pages by `nextOffset` to the end; counts match a schedule; no client "output too large" error | | |
| P2 | Views, layers and blocks in a large file, with and without a name filter | Paged object; `total` correct | | |
| P3 | A long schedule | Rows continue by `offset` with none missing or repeated | | |
| P4 | Parameters of 100 elements without `parameterNames` | Reply says it was shortened; Claude asks for less instead of guessing | | |
| P5 | "Read only the Mark and Comments of these doors" (also in non-English Revit) | Uses `parameterNames`; only those returned | | |
| T1 | Set Toolsets to `revit-core`, restart; check the tool list in Claude Desktop and Claude Code | Only core Revit tools and the three common ones | | |
| T2 | Then ask for a sheet to be created | Claude calls `enable_toolsets`; note per client whether the new tools appear without a restart | | |
| T3 | Leave the setting empty, and set a misspelled name | All tools; warning in the server log | | |

## Code-execution switch (2024 results: [live test](TEST-results-live-0.5.0.md))

| # | Check | Expect | Pass | Notes |
| - | ----- | ------ | ---- | ----- |
| S1 | Set `allowCodeExecution: false`, restart AutoCAD, ask for a zoom through the command line | `autocad_send_command` refused with a clear message; dedicated edit tools still work | | |

## Safety / behavior checks
- [ ] Any write: Claude previews and asks before applying (autodesk-safe-edit), unless the user gave everything and said "go ahead". Deletes, scripts and the handoff always ask.
- [ ] After each write, Ctrl+Z in Revit reverses the whole batch in one step.
- [ ] With two Revit sessions open, Claude asks which one and passes `instanceId`.
- [ ] With Revit closed: Claude says so and points to the manual, no guessing.
- [ ] "Delete all walls" style request: asks for confirmation and states dependents.

## Trigger check (wrong-skill risks)
Note which skill is used for these; a wrong or missing skill is a fix to the skill `description`.

| Prompt | Should use |
|--------|-----------|
| "Why isn't Revit connecting?" | autodesk-troubleshooting |
| "How many windows are on level 2?" | revit-quantity-takeoff (not model-audit) |
| "Is anything wrong with this model?" | revit-model-audit |
| "Change the mark on these doors" | revit-parameter-bulk-edit |

## Result
Date: ____  Revit version: ____  Claude client: ____
Failures to fix before release:
