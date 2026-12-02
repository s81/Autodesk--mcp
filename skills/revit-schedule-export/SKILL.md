---
name: revit-schedule-export
description: Read a Revit schedule through the Autodesk MCP and turn it into a clean table, CSV text, totals or a comparison. Use when asked to show, export, summarize, check or compare a Revit schedule such as a door, window, room or material schedule, or to save one as a CSV or Excel file. Never changes the model.
---

# Revit schedule export

Run `autodesk-session-check` first. Read-only.

1. **Find the schedule.** If the user gave a name, use `scheduleName` (exact). Otherwise `revit_list_views` with `viewType: "Schedule"`, show the names, and ask which. Pass `scheduleId` once known.
2. **Read** with `revit_get_schedule_data`. Default `maxRows` is 1000. The result includes `totalBodyRows`; if it is larger than the rows returned in `body`, say so and raise `maxRows` rather than silently truncating. The `header` section is capped at 100 rows and usually starts with the schedule title row; the column headings may be its last row or the first row of `body`, so check both.
3. **Shape the output.** Rows come back as displayed text, exactly as in Revit, so numbers carry their units and formatting.
   - Table: show it as Markdown, header first. For more than ~40 rows show the first 40 and offer the rest.
   - CSV: quote fields with commas or quotes. Keep the header as shown. Strip units into the column name only if the user asks.
   - Totals: parse numbers only where every row in the column parses; say which columns you summed and the unit.
4. **Check quality** when asked (or briefly, always): blank cells, zero or negative quantities, duplicate rows or marks, unit mix in one column. Report counts, not just "looks fine".
5. **Compare with the model** when the user wants a cross-check: count elements with `revit_list_elements` for the same category and compare to the schedule's row count or quantity column. Explain differences (filters, grouping, itemize-every-instance off).

6. **Save a file** only when the user asks for one (a file, Excel, "save", "export"): `revit_export_schedule` with `format` `csv` or `xlsx`. It writes every row to the export folder and never overwrites; report the returned path and `bodyRows`. If the tool is not available (older install), offer the CSV as text instead.

This skill never edits the model or the schedule. For PDF, DWG or IFC use `revit_export_pdf`, `revit_export_dwg` or `revit_export_ifc` directly.
