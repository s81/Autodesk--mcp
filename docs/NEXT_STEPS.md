# Next steps (after 0.8.0, 2026-12-11)

Status and history: [production readiness](PRODUCTION_READINESS.md), [test results](TEST-results-live-0.5.0.md).

## Tests to run
- [x] Skill checklist rows 9–14: write, verify and undo, passed on 0.6.2 ([results](TEST-results-live-0.5.0.md#skill-write-steps-on-062-2026-12-04)).
- [x] Two Revit sessions: Claude asked which one and passed `instanceId`.
- [x] T2 in Claude Code: Claude called `enable_toolsets` and the sheet tool worked without a restart.
- [ ] Claude Desktop: install the 0.8.0 `.mcpb`, add the skills in Settings → Skills, then repeat the trigger prompts and T1/T2.
- [ ] Other Revit and AutoCAD years: the smoke test in the README.
- [ ] Install Autodesk's Navisworks NWC Export Utility for a Revit year, run `revit_export_nwc` (whole model, a 3D view, linked models, coordinates, levels) and open the file in Navisworks. Only the refusal without the utility has been run.
- [ ] Run `revit_sync_with_central` against a real central model (comment, relinquish, compact), and `revit_save_document` with `confirmSaveAndSync: false`.
- [ ] Run the new Revit tools (0.7 and 0.8) on another Revit year (2024 and one .NET 8 year are the likeliest to differ), and check in Revit's Undo list that each call is one step (item 12 in [production readiness](PRODUCTION_READINESS.md)).
- [ ] Live-test the 0.6.3 changes in Revit and AutoCAD (see item 11 in [production readiness](PRODUCTION_READINESS.md)) and re-run the changed skill rows 9, 12, 14, 14b and 15–17.

## Fixes to consider
- Window counts for "How many windows are on level 2?" ranged from 6 to 22, depending on linked models and "Schematic Opening Cut" elements. The quantity skill should say what to count by default.
- Claude tried read-only `revit_execute_csharp` without showing the code (rows 3, 10, 12, 13 and "Delete all walls"); still seen on 0.6.2 (row 12).
- Row 14 takes two undos in AutoCAD (text, then layer). The handoff skill could say so.
- One of five "unplaced rooms" runs ended on an interim "I'm checking…" with no answer.

## Other
- [ ] Record the demo GIF (`docs/demo.gif`).
- [ ] Decide whether the `.mcpb` and add-ins need code signing. Unsigned add-ins stop new Revit and AutoCAD sessions at a security prompt.
