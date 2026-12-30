---
name: autocad-block-placement
description: Insert AutoCAD blocks at many coordinates from a list, table or description through the Autodesk MCP, filling attributes, or change attribute values on blocks already placed. Use for placing fixtures, symbols, tags or title-block instances at known points.
---

# AutoCAD block placement

Follow `autodesk-safe-edit`. Run `autodesk-session-check` first.

1. **Get the inputs.** Block name, a list of positions (x, y or x, y, z in drawing units), and per-block scale, rotation, layer and attribute values. Accept a pasted table. State the drawing units back (from `autocad_get_session_info`) and confirm they match the coordinates.
2. **Check the block exists.** `autocad_list_blocks` (no anonymous blocks; use `nameContains`). Note its attribute tags; every attribute you will fill should match a tag exactly. A tag that does not match is not an error: the insert succeeds and the tag comes back in `unknownAttributeTags`, so check that field after every insert and report it. If the block is missing, stop and say so; there is no tool to load a block from a file.
3. **Check the layer.** `autocad_list_layers` (use `nameContains`). The layer must exist; create it with `autocad_create_layer` only if the user agrees.
4. **Preview.** Count and a sample (position, rotation, attributes). Flag duplicate positions and positions far outside the drawing extents. Get a yes before inserting: show the preview, ask, and end your reply there. A request to insert is not that yes, even when it gives the block and every position. Skip the question only when the user also says to go ahead without asking, such as "go ahead" or "just do it".
5. **Insert** with `autocad_insert_block`, one call per block reference (it takes a single position). Keep going on a per-item failure, then list failures. Large batches (over about 100) are many undo steps; warn the user first.
6. **Verify.** `autocad_list_entities` with `types: ["INSERT"]` and the layer; compare the count and spot-check a few with `autocad_get_entities` (attributes, dynamic block properties).

## Editing attributes on placed blocks
Use `autocad_set_attributes` with `handles`, or `blockName` for every reference (optionally one `space`). Read the current values first, preview which references change, and end your reply with the question. A request to change them is not a yes; skip the question only when the user also says to go ahead without asking. A `blockName` edit always needs the yes. Report the returned `unknownAttributeTags` and `constantAttributeTags`.

Dynamic block properties cannot be set with these tools; use a script (`autocad_execute_csharp`), which runs without asking.
