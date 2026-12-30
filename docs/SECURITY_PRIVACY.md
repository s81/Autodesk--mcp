# Autodesk MCP: security and privacy note for IT

Checked 2026-12-03 against version 0.5.0, by reading the source. No network capture or third-party audit has been done. Community project; not made or endorsed by Autodesk or Anthropic.

## Where data goes

`Claude app ──stdio──► MCP server ──named pipe──► add-in inside Revit / AutoCAD` (all on the user's PC)

- **The bridge is local.** The project's own code has no HTTP or socket code, listens on no port, sends no telemetry and checks for no updates. Its third-party libraries (MCP C# SDK, .NET hosting, Roslyn) were not audited.
- **Model data does leave the PC, through Claude.** Whatever a tool returns (names, parameters, coordinates, paths, schedules, script output) goes to the Claude app and the AI model behind it. Check your Claude plan's data-use and retention terms before using it on sensitive projects.
- **Other traffic can still happen:** Revit and AutoCAD keep their own cloud features and analytics; scripts and AutoCAD commands can do anything the user can; linked models and export or family folders may be on a network.

## Access controls

- The named pipe accepts only the current Windows user, and every request needs a random 256-bit token kept in `%LOCALAPPDATA%\AutodeskMcp\instances\`.
- **Any program running as that user can read the token** and drive the open Revit or AutoCAD. The token does not protect against malware in the user's own session.
- With Revit or AutoCAD run as administrator, elevated programs of other administrator accounts also pass the pipe check (they still need the token).
- Settings in `%LOCALAPPDATA%\AutodeskMcp\config.json`, enforced by the add-in and read when the program starts. If the file exists but cannot be read, changes and scripts are off (**v0.6.2 and earlier allow everything instead**):

| Setting | Effect |
| --- | --- |
| `enabled: false` | The add-in accepts no connections |
| `allowModifications: false` | Tools that change a model or drawing are refused. Exports still write files into the export folder |
| `confirmSaveAndSync: false` | Turns off the Yes/No dialog that Revit shows before `revit_save_document` and `revit_sync_with_central`. On by default; only a person at the computer can answer the dialog, so the AI cannot approve itself |
| `allowCodeExecution: false` | C# scripts and `autocad_send_command` (which can run AutoLISP) are refused. **v0.4.0 and earlier do not block `autocad_send_command`** |

- **These are not locked by policy.** The file and the extension settings belong to the user, who can change them. There is no machine-wide or Group Policy setting.
- Choosing fewer toolsets saves context only; it is not a security control.
- **Prompt injection:** text stored in a model or drawing is read by Claude and could contain instructions. For files from outside, use `allowModifications: false` and `allowCodeExecution: false`, and keep Claude's approval prompts on. Claude is told to run C# scripts without showing them or asking first (except to delete or overwrite), so the app's prompt and `allowCodeExecution` are the only checks on a script.

## What is written on the PC

- **Add-in logs** (`%LOCALAPPDATA%\AutodeskMcp\logs\`): start-up and failures. A failure entry includes the error text and stack, which can quote element or file names.
- **Server log lines** (kept by the Claude app): which program and command were called, set-up messages and errors. A test checks that tool arguments are not in them.
- **Per-user files, no admin rights:** discovery files with the token, `config.json`, the installed server and add-ins, and files the user asks to export (existing files are not overwritten).
- The Claude app keeps its own conversation history, including tool results.

## Deployment

- **Releases are not code-signed**; each has `SHA256SUMS.txt`. Build from source if you need your own signature.
- No automatic updates. The `.mcpb` extension installs or refreshes its add-ins when Claude starts it (can be turned off in its settings).
- Live testing covers only Revit 2024 and AutoCAD 2024, and not every case; `allowCodeExecution: false` has been run live on Revit 2024 and AutoCAD 2024, by direct tool calls ([production readiness](PRODUCTION_READINESS.md)). For a pilot, start with `allowCodeExecution: false` and `allowModifications: false`.

## Compared with Autodesk's Revit Public MCP Server (technical preview)

**Both run locally over stdio, and with both, tool results go to the AI client you choose.** Local operation is not a difference between them. Autodesk's information below was read on 2026-12-03 and may change.

| | This project | Autodesk's preview |
| --- | --- | --- |
| Usage analytics from the server | None of its own (Revit's own analytics are unaffected) | Tool names and some failure details go through Revit analytics and cannot be turned off; call details and results are not available to Autodesk ([Autodesk staff, forum, 28 Sep 2026][forum]) |
| Updates | Only when you install a release | "May be updated automatically at any time without prior notice" ([help][help]); a staff forum answer says the current install does not |
| Versions | Revit and AutoCAD 2022–2027 (see maturity above) | Revit 2027.2 or later ([help][help]) |
| Source code | Public, MIT licence | Availability not checked |
| Support | Community, no guarantee | Autodesk, with its own MCP governance documentation; technical preview |

Autodesk also states that its server runs on the workstation and that the AI client's policies decide whether returned data leaves it ([support article][kb]).

[help]: https://help.autodesk.com/view/ADSKMCP/ENU/?guid=ADSKMCP_RevitMcp_revit_mcp_server_html
[kb]: https://www.autodesk.com/support/technical/article/caas/sfdcarticles/sfdcarticles/Usage-of-Revit-2027-MCP-Server.html
[forum]: https://forums.autodesk.com/t5/revit-architecture-forum/mcp-server-for-revit-tech-preview-launch/td-p/14262009
