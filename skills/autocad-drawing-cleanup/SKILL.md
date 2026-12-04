---
name: autocad-drawing-cleanup
description: Find and fix clutter in the open AutoCAD drawing through the Autodesk MCP, such as entities on layer 0, empty layers, unused blocks, stray text or tiny entities. Use for drawing cleanup, pre-issue checks, or reducing file bloat.
---

# AutoCAD drawing cleanup

Follow `autodesk-safe-edit`. Run `autodesk-session-check` first. Scan first, change only after a yes.

## Scan (read-only)
1. `autocad_get_session_info`: units, layouts, extents. Extents far from the origin or huge usually mean stray entities.
2. `autocad_list_layers`: find layers that are off, frozen or locked (these hide problems), and empty layers (count entities per layer with `autocad_list_entities` and `layer`).
3. `autocad_list_blocks`: follow `nextOffset`; blocks with zero references are unused. Skip `*` anonymous blocks and xref entries.
4. `autocad_list_entities` in model space (follow `nextOffset`): entities on layer `0`; entities far outside the main extents; zero-length lines; empty text.

## Report
A table: issue, count, examples (handle or name, up to 10), proposed action. Separate **safe** (unused blocks, empty layers) from **judgment calls** (entities on layer 0, far-away entities, which may be intentional).

## Fix (only the items the user approves)
- Move entities to a proper layer: `autocad_modify_entities` with `handles` and `layer` (create the layer first with `autocad_create_layer`).
- Delete specific stray entities: `autocad_modify_entities` with `delete: true`, handles listed in the preview.
- Purge unused blocks and layers, and `AUDIT`: no dedicated tool. Offer `autocad_send_command` (`-PURGE`, `AUDIT`) with a warning that commands may need several undo steps; suggest saving first. Check `allowCodeExecution` in `list_autodesk_instances` first: if it is false the command is refused, so ask the user to run it themselves in AutoCAD.
- Entities on locked layers cannot be modified or deleted (`eOnLockedLayer`). Tell the user, unlock with `autocad_create_layer` (`isLocked: false`), then re-lock afterwards.
- `-PURGE` asks several questions and can leave AutoCAD stuck at a prompt that only the user can clear with Esc. Prefer asking the user to run `PURGE` themselves.

Verify by re-listing and show before/after counts. Xref content belongs to another file; report, do not edit.
