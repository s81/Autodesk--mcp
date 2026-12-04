---
name: revit-quantity-takeoff
description: Count and measure Revit elements by category, type and level through the Autodesk MCP and summarize quantities. Load this before calling any Autodesk tool, even for a single count question such as "how many windows are on level 2?" or "how many doors are there?". Use for quantity take-offs, door and window counts, wall lengths and areas, room areas, material quantities, or comparing quantities between levels. Read-only.
---

# Revit quantity take-off

Read-only. Run `autodesk-session-check` first; note the project units.

1. **Scope.** Categories, levels, and the measure: count, length, area or volume. Ask only what is missing.
2. **Take off.** `revit_quantity_takeoff` with the categories, `groupBy` (`type`, `level`, `material`) and `units`. It reads built-in quantities, so it works in any Revit language.
3. **Other measures** (width, height, a custom parameter): `revit_list_elements`, then `revit_get_elements` in batches of ~100 ids, with `parameterNames` set to the measures you need. If a measure is missing, say so rather than estimating from the bounding box.
4. **Report.** A table: type, level or material, count, quantity, unit, with totals per category. Repeat the tool's `excluded` counts, point out groups where `elementsWithArea` (or length, volume) is below the count, and say that a null measure means no data, not zero. Wall Area is net of openings and counts one face. With `groupBy` material, do not add up the counts.
5. **Cross-check** against a schedule if one exists (`revit_get_schedule_data`) and explain any difference. If the user wants the take-off to stay in the model, offer `revit_create_schedule` (a change: use `autodesk-safe-edit`).

Linked-model elements are not in the active document's list; say so if the user expects them. For anything this does not measure, offer `revit_execute_csharp` without a `transactionName` (read-only) and show the code first.
