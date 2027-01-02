# Live test: AutoCAD preview and prefab tools

Run on AutoCAD 2026 only (2026-12-30, add-in 1.1.0+11e1aa3, by direct tool calls): steps 1 to 11 passed. Other years and step 12 are not run. The logic is covered by automated tests with a fake drawing; the steps below cover what only a real AutoCAD can show. Run them in every AutoCAD year you use, on a **copy** of a drawing.

Setup: install the new server **and** the new add-in, copy `prefab-rules.example.json` to `%LOCALAPPDATA%\AutodeskMcp\prefab-rules.json`, restart AutoCAD and allow changes in the settings.

Sample drawing (mm): layer `WALLS`, layer `OUTLINE`, a closed polyline on `OUTLINE` through 0,0 / 6000,0 / 6000,2500 / 0,2500, and on `WALLS` these lines: 50,50 to 2100,50 · 3100,50 to 5950,50 · 5950,50 to 5950,2450 · 5950,2450 to 2100,2450 · 1100,2450 to 50,2450 · 50,2450 to 50,1700 · 50,800 to 50,50. Add a block `DOOR-SYMBOL` drawn from -900,800 to 0,1700.

| # | Do | Expect | AutoCAD 2026 |
|---|---|---|---|
| 1 | `dryRun: true` on each of the nine older editing tools | The reply describes the edit; the drawing looks the same; nothing new to undo | Pass: all nine left nothing behind; UNDOMARKS was 0 after the first five (not read after the other four). The drawing was flagged as modified, though (DBMOD 0 to 5); fixed in 1.1.3: DBMOD stayed 0 after a preview with each of the nine tools, `autocad_prefab_register_panels` and `autocad_prefab_number`, and after a refused edit (2027-01-02, installed 1.1.3) |
| 2 | `autocad_create_layer` with `makeCurrent` and `dryRun` | The current layer is unchanged and the layer does not exist | Pass |
| 3 | `dryRun` on a locked layer | The same refusal as the real edit | Pass: `eOnLockedLayer` both times |
| 4 | `autocad_prefab_takeoff` with outline and wall layer | 6000 x 2500 mm, 2 windows, 1 door | Pass |
| 5 | Copy a block onto itself, then `autocad_prefab_check` | Counted once and listed under `stacked` | Pass (block inserted twice at one point) |
| 6 | `autocad_prefab_register_panels` without `leftover` | Refused: A and C 800 mm, B and D 300 mm | Pass |
| 7 | The same with `leftover: narrowPanel`, first `dryRun`, then for real | 18 panels; the rectangles fill the walls; one Ctrl+Z removes them all | Pass: one `U` also removed the new layer and block |
| 8 | `autocad_prefab_number`, twice | 6 panel types; the second run changes 0; marks are readable in the drawing | Pass: marks visible, 70 mm high and centred by their data; not looked at on screen |
| 9 | Set one panel's `MP_STATUS` to `Issued`, then register again with `replace` | Refused | Pass |
| 10 | `autocad_prefab_quantities`, then `autocad_create_table` with its table | 18 panels, 38.88 m2 | Pass |
| 11 | Save, close, reopen, `autocad_prefab_list_panels` | All 18 panels with their data | Pass: saved copy opened from disk; marks, `Issued` and the table kept too |
| 12 | One finished real project | Counts match a hand count, and the cut list matches the factory's | Not run |

Also passed on AutoCAD 2026: with the last panel of wall A erased, `autocad_prefab_validate` reported `missing-panel` (panel 5 of 6).
