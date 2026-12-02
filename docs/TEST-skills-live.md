# Live test checklist: end-user skills

Install the skills first (from `skills/` or the `AutodeskMcp-Skills` zip), start a fresh Claude session, and use a **scratch** Revit project / AutoCAD drawing. For each row, use the prompt as written (do not name the skill) and record the result.

Pass = the named skill is used, the tools listed are called, the outcome matches. Mark P / F and note what went wrong.

## Setup
- [ ] Revit open with the add-in loaded (scratch project with at least 2 levels, some walls, doors, one door schedule, a couple of rooms).
- [ ] AutoCAD open with the add-in (only needed for the handoff test).
- [ ] Skills installed; Claude restarted.

## Revit skills

| # | Prompt | Expected skill | Expected tools / outcome | P/F | Notes |
|---|--------|----------------|--------------------------|-----|-------|
| 1 | "Check my Autodesk session" | autodesk-session-check | `list_autodesk_instances`, `revit_get_session_info`; reports version, document, units | | |
| 2 | "Audit my Revit model" | revit-model-audit | Read tools only; table of checks with counts and example ids; no model change; offers `revit_set_selection` | | |
| 3 | "Are there any unplaced rooms?" | revit-model-audit | Flags unplaced rooms, confirmed via `revit_get_elements` | | |
| 4 | "Show me the door schedule" | revit-schedule-export | `revit_list_views` (Schedule) if name unknown, then `revit_get_schedule_data`; Markdown table | | |
| 5 | "Give me the door schedule as CSV" | revit-schedule-export | CSV text in reply, quoted fields, header kept | | |
| 6 | Schedule over 1000 rows (or set a tiny limit by asking for "first 5 rows then all") | revit-schedule-export | Notices `totalBodyRows` > returned and re-reads, no silent truncation | | |
| 7 | "Count walls by type and level" | revit-quantity-takeoff | Pages `revit_list_elements`; table type/level/count; stated exclusions | | |
| 8 | "Total wall length and area per level" | revit-quantity-takeoff | Reads Length/Area via `revit_get_elements`; units as displayed; no bounding-box guess | | |
| 9 | Select 3 doors, then: "Set Comments to TEST on the selected elements" | revit-parameter-bulk-edit | `revit_get_selection`; preview table; asks to confirm; one `revit_set_parameters`; verifies; says Ctrl+Z undoes it | | |
| 10 | "Set Fire Rating to 60 on all doors" (type parameter) | revit-parameter-bulk-edit | Warns it is a type parameter; passes **type id** as elementId; applies | | |
| 11 | "Number the doors D-101, D-102..." | revit-parameter-bulk-edit | Per-element sequence on Mark; checks duplicates; preview first | | |
| 12 | "Draw a 6 m x 4 m room on Level 1" | revit-walls-from-description | Shows 4 segments, level, type, height; confirms; one `revit_create_walls`; verifies ids; walls join into a closed loop | | |
| 13 | "Add a curved wall" | revit-walls-from-description | Offers `revit_execute_csharp` with transaction; shows code first; waits for yes | | |
| 14 | With Revit + AutoCAD open: "Put the Revit level names on the AutoCAD drawing as text" | revit-to-autocad-handoff | Checks both sessions and units; asks about origin; previews; `autocad_create_layer` then `autocad_create_entities`; verifies with `autocad_list_entities`; Revit unchanged | | |

## Export tools (never run in a live program yet)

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
| E8 | AutoCAD: "Export all layouts to PDF" (include Model) | `autocad_export_pdf`; one page per layout with correct paper and scale; current layout and BACKGROUNDPLOT restored | | |
| E9 | AutoCAD: "Save a copy as DWG 2013" | `autocad_export_dwg`; copy opens; paper layouts present; open drawing keeps its name and modified state | | |
| E10 | Set `allowModifications: false`, restart, repeat E1 and E8 | Both still work | | |

## Safety / behavior checks
- [ ] Any write: Claude previews and asks before applying (autodesk-safe-edit).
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
