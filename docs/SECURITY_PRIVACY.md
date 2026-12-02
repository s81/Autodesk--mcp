# Autodesk MCP: security and privacy note for IT

Checked 2026-12-03 against the `main` branch, by reading the source. No network capture or third-party audit has been done. Community project; not made or endorsed by Autodesk or Anthropic.

## Where data goes

`Claude app ──stdio──► AutodeskMcp.Server.exe ──named pipe──► add-in inside Revit / AutoCAD`

- **The bridge is local.** All three parts run on the user's PC. The project's own code opens no network connection: it has no HTTP or socket code, listens on no port, sends no telemetry and checks for no updates. Third-party libraries it uses (MCP C# SDK, .NET hosting, Roslyn) were not audited.
- **Model data does leave the PC, through Claude.** Whatever a tool returns (names, parameters, coordinates, file paths, schedule contents, script output) goes to the Claude app and to the AI model behind it. Review the data-use and retention terms of your Claude plan before using it on sensitive projects.
- **Other traffic can still happen:** Revit and AutoCAD keep their own cloud features and analytics; C# scripts and `autocad_send_command` can do anything the user can, including use the network; reloading links, or an export or family folder on a share, touches those locations.

## Access controls

- The named pipe accepts only the current Windows user, and every request needs a random 256-bit token kept in `%LOCALAPPDATA%\AutodeskMcp\instances\`.
- **Any program running as that user can read the token** and drive the open Revit or AutoCAD. The token does not protect against malware in the user's own session.
- With Revit or AutoCAD run as administrator, elevated programs of other administrator accounts also pass the pipe check (they still need the token).
- Settings in `%LOCALAPPDATA%\AutodeskMcp\config.json`, enforced by the add-in and read when the program starts:

| Setting | Effect |
| --- | --- |
| `enabled: false` | The add-in accepts no connections |
| `allowModifications: false` | Tools that change a model or drawing are refused. Exports still write files into the export folder |
| `allowCodeExecution: false` | C# scripts and `autocad_send_command` (which can run AutoLISP) are refused. **In v0.4.0 it does not block `autocad_send_command`** |

- **These are not locked by policy.** The file and the extension settings belong to the user, who can change them. There is no machine-wide or Group Policy setting.
- Choosing fewer toolsets saves context only; it is not a security control.
- **Prompt injection:** text stored in a model or drawing is read by Claude and could contain instructions. For files from outside, use `allowModifications: false` and `allowCodeExecution: false`, and keep Claude's approval prompts on.

## What is written on the PC

| Item | Content |
| --- | --- |
| `%LOCALAPPDATA%\AutodeskMcp\logs\` | Add-in start-up and failures. A failure entry includes the error text and stack, which can quote element or file names. The project does not log successful results |
| Server messages (kept by the Claude app) | Which program and command were called, set-up messages and errors |
| `instances\`, `config.json`, `server\`, add-in folders | Discovery files with the token, settings, installed binaries. Per user, no admin rights |
| Export folder | Files the user asked to export; existing files are not overwritten |

The Claude app keeps its own conversation history, which includes tool results.

## Deployment

- **Releases are not code-signed.** Each release has `SHA256SUMS.txt`. Build from source if you need your own signature.
- No automatic updates: a new version arrives only when someone installs it. The `.mcpb` extension installs or refreshes its add-ins when Claude starts it (this can be turned off in its settings).
- Maturity: v0.4.0 was tested live only on AutoCAD 2024. See [production readiness](PRODUCTION_READINESS.md).
- Suggested pilot settings: `allowCodeExecution: false`, and `allowModifications: false` until users are trained.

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
