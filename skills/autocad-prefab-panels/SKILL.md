---
name: autocad-prefab-panels
description: Check an AutoCAD drawing of a prefabricated building against its price sheet or offer, and set out, mark and count its wall panels through the Autodesk MCP. Use for portable cabins, caravans, sandwich-panel buildings, take-offs, cut lists, panel marks, or "does the drawing match the quotation".
---

# Prefab drawing check and wall panels

Follow `autodesk-safe-edit`. Run `autodesk-session-check` first. The tools are in the `autocad-prefab` toolset; if they are missing, call `enable_toolsets`.

The factory's rules (panel sizes, limits, item names) live in `prefab-rules.json`. Never invent a value for it, and do not work around a missing file: tell the user where it belongs. When a reply has `rulesNote`, say that nobody has approved the rules yet.

## Find the unit
1. `autocad_prefab_*` needs the handle of the closed polyline along the **outer** face of the walls, and the layer of the wall lines that stop at windows and doors. Look for them with `autocad_list_layers` and `autocad_list_entities` (`types: ["LWPOLYLINE"]`, wall layers).
2. Drawings often hold several copies, a legend and a block library. If more than one outline fits, ask which.
3. If the drawing has no units, ask; then pass `drawingUnits`.

## Check a drawing against a price sheet (read-only)
1. Read the quantities from the user's file or text. Leave out zero quantities. Do not guess a quantity.
2. Call `autocad_prefab_check` with every item. For an item the rules do not map, look at the block names and pass `blocks`; if it is not clear which block it is, ask.
3. Report differences first, in a table: item, price sheet, drawing. Then what was not checked (`notMapped`), stacked duplicates, and drawn blocks the list does not mention.
4. A difference can be intended. Say who should confirm it; do not change the drawing or the price sheet.

## Set out, mark and count panels
1. **Preview:** `autocad_prefab_register_panels` with `dryRun: true`. Show panels per wall, openings, leftover strips and every warning. Check the unit size and the number of windows and doors with the user: a wrong wall layer gives wrong openings.
2. **Leftover strips:** when `needsDecision` is true, ask what the factory does with them. Never pick `leftover` yourself.
3. After a yes, run it again without `dryRun`.
4. **Check:** `autocad_prefab_validate`. Report findings; do not hide them.
5. **Mark:** `autocad_prefab_number` with `dryRun: true`, show it, then after a yes for real.
6. **Count:** `autocad_prefab_quantities`. Offer the table in the drawing (`autocad_create_table` with its `headers` and `rows`). Say that areas and weights are gross.

When a drawing goes to the factory, set `MP_STATUS` to `Issued` and `MP_REVISION` with `autocad_set_attributes`, after a yes. From then on the marks are fixed and the unit cannot be set out again.

## Say this when it applies
- Results need a person's check before they go to the factory.
- The tools do not design structure, check fire ratings, or know opening heights.
- If the walls change after the panels were set out, set them out again; validation does not notice it.
