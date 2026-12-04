---
name: autodesk-troubleshooting
description: Diagnose Autodesk MCP problems such as Revit or AutoCAD not found, add-in not loading, tool timeouts or busy errors, wrong session, script errors, or Claude not seeing the tools. Use when a tool call fails, returns no instances, or the user says it is not working.
---

# Autodesk MCP troubleshooting

Work from the symptom; ask the user to do only what is needed. The full steps are in the Troubleshooting and IT sections of `docs/USER_MANUAL.md`.

| Symptom | Check, in order |
| --- | --- |
| `list_autodesk_instances` is empty | Is Revit/AutoCAD running and a document open? Is the add-in loaded (Revit: add-in tab/Add-In Manager; AutoCAD: the bundle loaded, `NETLOAD` state)? Same Windows account as Claude? Wrong year installed for this Autodesk version? |
| Tools missing in Claude | Restart Claude Desktop. Check the extension or config is installed and enabled. |
| "Busy" or timeout | A dialog is open (Revit) or a command is running (AutoCAD). Close the dialog or press Esc. Requests older than the busy timeout (2 min default) were cancelled; re-send. |
| Wrong document or session | Run `autodesk-session-check`. Pass `instanceId` on every call. |
| Revit: "document is read-only" or "already has an open transaction" | Read-only file (central model, linked or opened read-only): save a local copy or reopen with edit rights. Open transaction: finish the active edit or command in Revit (Esc), then retry. Writes are rolled back on any error, so nothing partial is left. |
| AutoCAD: "busy with a command" | A command is running or stuck at a prompt (check `commandInProgress` in `autocad_get_session_info`). Only the user can clear it: press Esc in AutoCAD, then retry. `autocad_send_command` is refused too, so it cannot clear it. |
| AutoCAD: `eOnLockedLayer` | The entity is on a locked layer. Unlock it with `autocad_create_layer` (`isLocked: false`), retry, then re-lock. Nothing was changed. |
| Script compile error | Read the error lines; fix and retry. Revit scripts must not start their own Transaction when `transactionName` is set. AutoCAD `commit:false` for read-only. |
| Script or command tools unavailable | IT may have turned scripts off in settings (manual, Part 2). Use the dedicated tools instead. |
| Parameter or layer change rejected | Read-only parameter, missing layer or unloaded linetype, locked layer. Read the error text, fix the cause, re-read state before retrying. |
| Edit looked wrong | Ctrl+Z in the program (one step for dedicated tools; several for scripts or commands). |

Rules:
- Quote the actual error text back to the user; do not paraphrase it away.
- Re-read state before retrying a write; part of it may have applied.
- If it still fails, collect: product and year, add-in version, the failing tool and message, and send that to IT.
