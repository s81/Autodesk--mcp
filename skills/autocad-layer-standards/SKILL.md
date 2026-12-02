---
name: autocad-layer-standards
description: Check the open AutoCAD drawing's layers and entities against a layer naming and property standard (for example AIA/NCS or a company standard), then report or fix the differences through the Autodesk MCP. Use for layer audits, renaming plans, layer cleanup, or moving entities to the correct layers.
---

# AutoCAD layer standards

Run `autodesk-session-check` first.

## Steps
1. **Get the standard.** Ask which one if not given: AIA/NCS (e.g. `A-WALL`, `A-DOOR`, `S-COLS`, `A-ANNO-DIMS`), ISO 13567, or a list/table the user provides. If they give a file or table, restate the rules you will use (name pattern, expected color, linetype) and get a yes.
2. **Read.** `autocad_list_layers` for names, color, linetype, lineweight, on/off, frozen, locked, plottable (follow `nextOffset`). `autocad_list_entities` per layer (use `layer` and `limit`; follow `nextOffset`) to count entities.
3. **Compare.** Flag:
   - Names outside the pattern, and the closest standard name
   - Wrong color, linetype or plot state against the standard
   - Empty layers (0 entities) that can be removed
   - Entities on layer `0` or `Defpoints` that are not block definitions or dimension points
   - Look-alike duplicates (`WALLS`, `Walls`, `A-WALL`)
4. **Report** a table: layer, entities, problem, proposed change. Group by action: create, restyle, move entities, leave.
5. **Fix only after a yes**, following `autodesk-safe-edit`:
   - Create or restyle: `autocad_create_layer` (updates only the properties you pass; the linetype must already be loaded).
   - Move entities: `autocad_modify_entities` with `handles` and `layer` (the target layer must exist, so create it first).
   - Renaming and purging have no dedicated tool. Say so, and offer `autocad_send_command` (`-RENAME`, `-PURGE`) only with the user's approval and a warning that it may take several undo steps. Check `allowCodeExecution` in `list_autodesk_instances` first: if it is false the command is refused, so ask the user to run it themselves in AutoCAD.
6. **Verify.** Re-list layers and counts, and report before/after.

## Notes
- Layers named in the standard but absent are created only on request; do not create the whole standard unasked.
- Locked layers: `autocad_modify_entities` fails on entities on a locked layer (`eOnLockedLayer`, nothing changed), including when moving them off it. Tell the user, unlock with `autocad_create_layer` (`isLocked: false`), move the entities, and re-lock the layers afterwards.
- Xref layers (`xref|layer`) belong to another drawing. Report them but do not change them.
