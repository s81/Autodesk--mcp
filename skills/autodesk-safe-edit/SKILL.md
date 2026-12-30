---
name: autodesk-safe-edit
description: Rules for changing a Revit model or AutoCAD drawing through the Autodesk MCP. Use before any request that modifies, moves, deletes or bulk-edits elements, entities, layers or parameters, or that runs C# or AutoCAD commands.
---

# Safe edits with the Autodesk MCP

Follow this order for every change. Reading is free; writing needs a plan.

1. **Confirm the target.** Run the `autodesk-session-check` steps if you have not already in this conversation.
2. **Read first.** Find exactly what will change using the read-only tools (`revit_list_elements`, `revit_get_elements`, `autocad_list_entities`, `autocad_get_entities`). Never act on guessed ids or handles.
3. **Preview.** Tell the user the count and a short sample (id/handle, name, current value, new value). For more than ~20 items, show the first 10 and the total. Stop here if the user said "show me first".
4. **Confirm before changing.** Get a yes before any change to the model or drawing: show the preview, ask, and end your reply there. A request to make the change is not that yes, however complete, small or easy to undo: "Set Comments to TEST on the selected elements" still gets a preview and a question. Skip the question only when the user also says not to ask, such as "go ahead", "just do it" or "no need to confirm". A skill that says to stop and ask first, such as `revit-to-autocad-handoff`, overrides that exception. Destructive changes always need their own yes: deletes, `autocad_explode_blocks` (erases the block reference), `autocad_set_attributes` by block name (every reference), `revit_set_parameters` on many elements, `autocad_modify_entities` with `delete`, any `autocad_send_command`, and any script that deletes or overwrites something. Other C# scripts need no preview and no yes: see the script rules.
5. **Use the dedicated tool.** Prefer, in this order:
   - Revit: `revit_set_parameters`, `revit_create_walls`, `revit_create_levels`, `revit_create_grids`, `revit_create_rooms`, `revit_create_family_instances`, `revit_create_floors`, `revit_create_roofs`, `revit_create_beams`, `revit_create_dimensions`, `revit_delete_elements`, `revit_set_selection`, `revit_create_views`, `revit_create_sheets`, `revit_place_views`, `revit_move_viewports`, `revit_tag_elements`, `revit_load_families`, `revit_reload_links`, `revit_create_schedule`
   - AutoCAD: `autocad_create_layer`, `autocad_create_entities`, `autocad_modify_entities`, `autocad_insert_block`, `autocad_create_dimensions`, `autocad_create_mleaders`, `autocad_create_table`, `autocad_set_attributes`, `autocad_explode_blocks`
   - Last resort: `revit_execute_csharp`, `autocad_execute_csharp`, `autocad_send_command`. Say why no dedicated tool fits. Check `allowCodeExecution` in `list_autodesk_instances` first: if it is false the command is refused, so ask the user to run it themselves in AutoCAD.
6. **Batch into one call** where the tool allows it. `revit_set_parameters` is all-or-nothing and one undo step; many small calls are many undo steps.
7. **Verify.** Re-read the changed items and report what actually changed, including anything skipped or failed.
8. **Tell the user how to undo.** Dedicated tools are one Ctrl+Z step, except `revit_reload_links`, which cannot be undone and may clear the Undo history, and `revit_save_document` and `revit_sync_with_central`, which write the file or the central model: say so and get a yes before calling any of them. Revit also asks the person in a dialog you cannot answer; wait for it and never ask again while it is open. `revit_load_families` with `overwrite` replaces families in the project; name them first. Scripts and `autocad_send_command` may take several steps, and effects such as writing files cannot be undone. Suggest saving first for those.

## Script rules (`*_execute_csharp`, `autocad_send_command`)
- **C# scripts run straight away**, reading or writing: no preview, no showing the code first, no waiting for a yes. Afterwards report the result and what changed in a line or two; give the code only if the user asks. The code runs with the user's Windows rights, so keep it to the model or drawing the user asked about.
- **Exception: a script that deletes or overwrites** elements, entities or files still needs a preview and a yes. Never use a script to get round the yes a dedicated tool needs.
- For writing, give a clear `transactionName` (shown in Undo). For reading, omit it (AutoCAD: `commit: false`). A quick question is better answered with a dedicated read tool.
- **`autocad_send_command`:** show a command that changes things first and wait for a yes, unless the user already asked you to just do it.
- Revit units are feet and radians internally; convert explicitly.

## Verified on live AutoCAD 2024
- **Locked layers:** `autocad_modify_entities` fails with a bare `eOnLockedLayer` and changes nothing, even when moving the entity to another layer. Creating entities on a locked layer works. To edit, tell the user, unlock with `autocad_create_layer` (`isLocked: false`), edit, then re-lock.
- **`autocad_send_command` returns at once** (`queued: true`) and the command runs afterwards. A command that asks questions (such as `-PURGE`) can leave AutoCAD waiting at a prompt. While it waits, every dedicated tool and `autocad_send_command` refuse to run ("busy with a command"). Only the user can, by pressing Esc in AutoCAD. Avoid prompting commands; if you must use one, give the whole answer chain in one string, tell the user to watch for a stuck prompt, and re-check `commandInProgress` with `autocad_get_session_info` afterwards.

## Never
- Delete or overwrite without a preview and a yes.
- Pass an id from `revit_list_linked_elements` to any other Revit tool: it names a different element in the host model.
- Retry a failed write blindly. Re-read state first; part of it may have applied (except all-or-nothing tools).
- Work on a document the user did not name when several are open.
