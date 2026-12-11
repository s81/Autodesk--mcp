---
name: revit-to-autocad-handoff
description: Move data from the open Revit model to the open AutoCAD drawing through the Autodesk MCP, for example levels, room names and areas, or schedule data drawn as annotation and layers. Use when both programs are open and the user wants Revit information in a drawing.
---

# Revit to AutoCAD handoff

This writes to AutoCAD and only reads Revit. Follow `autodesk-safe-edit` for the AutoCAD side.

1. **Check both sessions.** `list_autodesk_instances`; confirm one Revit and one AutoCAD (or choose by `instanceId`). `autodesk-session-check` for each. Compare units: Revit length units against AutoCAD INSUNITS. Decide the conversion and state it (for example Revit mm to a drawing in metres).
2. **Define the handoff.** What data and how it should appear: text labels at points, layers per level, a table drawn from a schedule, or markers. Ask for the target layer names and text height; defaults are a clearly named layer and the drawing's TEXTSIZE. With an annotative text or multileader style, the height you pass is a paper height.
3. **Read Revit.** `revit_list_levels`, `revit_list_elements` / `revit_get_elements` (locations are in feet), `revit_get_schedule_data`. Convert coordinates from feet to drawing units explicitly; never mix.
4. **Plan the drawing.** Layers to create, entities to create (text or mtext, lines, polylines), and where. Note that the Revit and AutoCAD coordinate systems are not linked: always ask where the origin sits, or whether the drawing is an export of the same model, even if the drawing is empty or the data is only text. Do not assume 0,0. If unknown, place relative to a point the user gives.
5. **Preview, then stop.** Show counts, layers, a few sample positions and texts, ask the origin question, and end your reply there. Call no `autocad_create_*` tool, **including `autocad_create_layer`**, until the user has answered and said yes. A request to put data on the drawing is not that yes, even one that gives the origin and says "go ahead", and creating a layer is a change too.
6. **Write** (only after that yes). `autocad_create_layer` first (the layer must exist), then `autocad_create_entities` in batches (one undo step each). Draw schedule or room data as a table with `autocad_create_table`, and use `autocad_create_mleaders` for callouts.
7. **Verify** with `autocad_list_entities` by layer and compare counts to the plan.

Do not change Revit in this flow. Revit and AutoCAD each undo separately. In AutoCAD the handoff takes **two undo steps** (one for the layer, one for the entities, or more if you wrote in batches); say so in your final message, so the user presses Ctrl+Z the right number of times.
