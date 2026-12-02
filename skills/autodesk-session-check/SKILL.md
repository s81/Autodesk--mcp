---
name: autodesk-session-check
description: Confirm which Revit or AutoCAD session and document the Autodesk MCP is connected to before doing any work. Use at the start of any Autodesk task, when both programs are open, when several sessions are running, or when a tool reports the host is missing or busy.
---

# Session check

1. Call `list_autodesk_instances`.
   - None listed: the program is closed, the add-in is not loaded, or the user is not on the same Windows account. Point to the Troubleshooting section of the user manual (`docs/USER_MANUAL.md`). Do not guess.
   - One of the needed product: use it.
   - Several of the same product: ask which one (show instanceId, document name, version). Then pass `instanceId` on every later call.
2. Call `revit_get_session_info` or `autocad_get_session_info` for that session. Confirm:
   - **Active document** is the one the user means. If several are open, name them and ask.
   - **Version** (note the year; API behavior differs).
   - **Units**: Revit project length units; AutoCAD INSUNITS/LUNITS. State them back before any coordinate or dimension work, and convert explicitly.
   - Revit: active view and selection count. AutoCAD: current layer and layouts.
3. Report in two lines: product, version, document, units. Then continue with the task.

If a tool a task needs is not offered, call `list_toolsets` and `enable_toolsets`; if it still does not appear, ask the user to add the toolset in the extension settings and restart Claude.

## When a call fails
- **"Busy"/timeout**: a dialog is open (Revit) or a command is running (AutoCAD). Ask the user to close it or press Esc. Requests older than the busy timeout (2 minutes by default) are cancelled, not queued, so re-send after it clears.
- **Host not found after it worked**: re-run `list_autodesk_instances`; the session may have restarted with a new instanceId.
