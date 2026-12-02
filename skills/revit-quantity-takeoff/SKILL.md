---
name: revit-quantity-takeoff
description: Count and measure Revit elements by category, type and level through the Autodesk MCP and summarize quantities. Use for quantity take-offs, door and window counts, wall lengths and areas, room areas, or comparing quantities between levels. Read-only.
---

# Revit quantity take-off

Read-only. Run `autodesk-session-check` first; note the project units.

1. **Scope.** Categories, levels, and the measure: count, length, area or volume. Ask only what is missing.
2. **Collect.** `revit_list_levels`, then `revit_list_elements` per category (page through all results). Group by type and level using the returned fields.
3. **Measure.** Counts come from the listing. For length, area or volume, read the parameters with `revit_get_elements` in batches of ~100 ids: Length, Area, Volume, Width, Unconnected Height. Use the displayed values and units. If a measure is missing from the parameters, say so rather than estimating from the bounding box.
4. **Report.** A table: type, level, count, quantity, unit. Add totals per category and a grand total. State what was excluded (design options, linked models, groups) and what could double count (wall length counts both faces of nothing; area is one side only unless the parameter says otherwise).
5. **Cross-check** against a schedule if one exists (`revit_get_schedule_data`) and explain any difference.

Linked-model elements are not in the active document's list; say so if the user expects them. For anything this does not measure, offer `revit_execute_csharp` without a `transactionName` (read-only) and show the code first.
