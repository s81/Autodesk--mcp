# Autodesk MCP skills glossary

Last updated: 2026-12-30 (version 1.1.1)

Skills are short instruction files that teach Claude how to do common Revit and AutoCAD jobs safely with the Autodesk MCP tools. You do not call a skill by name: ask for the job in plain words and Claude picks the skill. Install them first (see the README "Skills" section or the user manual).

Key: **R** = read-only (never changes the model or drawing). **W** = changes the model or drawing, after a preview and your confirmation (unless you already told it to go ahead; deletes, scripts that change something and the Revit-to-AutoCAD handoff always ask).

## Skills at a glance

| Skill | Program | R/W | Use it when you say something like |
| --- | --- | --- | --- |
| `autodesk-session-check` | Both | R | "Check my Autodesk session", or at the start of any job |
| `autodesk-safe-edit` | Both | W rules | Any request that changes, moves, deletes or bulk-edits |
| `autodesk-troubleshooting` | Both | R | "It's not working", "Claude can't see Revit", a tool timed out |
| `revit-model-audit` | Revit | R | "Audit my model", "any unplaced rooms?", "find missing parameters" |
| `revit-quantity-takeoff` | Revit | R | "Count doors by level", "total wall length and area" |
| `revit-schedule-export` | Revit | R or W | "Show the door schedule", "give it to me as CSV" |
| `revit-parameter-bulk-edit` | Revit | W | "Set Comments to X on the selected elements", "number the doors D-101…" |
| `revit-walls-from-description` | Revit | W | "Draw a 6 m × 4 m room on Level 1" |
| `autocad-layer-standards` | AutoCAD | R or W | "Check my layers against AIA", "move entities to the right layers" |
| `autocad-drawing-cleanup` | AutoCAD | R or W | "Clean up this drawing", "find empty layers and unused blocks" |
| `autocad-block-placement` | AutoCAD | W | "Insert this block at these coordinates, with attributes" |
| `autocad-prefab-panels` | AutoCAD | R or W | "Does this drawing match the quotation?", "make the panel cut list" |
| `revit-to-autocad-handoff` | Both | W (AutoCAD only) | "Put the Revit level names on the drawing" |

## Skill details

### Safety and setup
- **`autodesk-session-check`**: confirms which Revit or AutoCAD session and document is connected (`list_autodesk_instances`, session info), the units, and asks which session if several are open. Other skills run it first.
- **`autodesk-safe-edit`**: the rules for every change: describe, preview, confirm, apply in one undoable step, verify, tell you how to undo. Used by every skill marked W.
- **`autodesk-troubleshooting`**: walks through "no instances", add-in not loading, busy and timeout errors, wrong session and script errors, and points to the manual.

### Revit
- **`revit-model-audit`**: read-only QA of levels, views and sheets, element types and counts, empty parameters and duplicate marks, loaded families and linked models. Reports counts and example ids, and can select the findings in Revit. Fixes are offered, not applied.
- **`revit-quantity-takeoff`**: counts and measures (length, area, volume) by category, type and level, in the project's units, with totals and a list of what was excluded.
- **`revit-schedule-export`**: reads a schedule as displayed and gives a table, CSV text, totals or a check against the model, and on request saves a CSV or XLSX file in the export folder. Warns when a schedule is longer than what was read. Can also create a schedule or material take-off, after your confirmation.
- **`revit-parameter-bulk-edit`**: sets one parameter on many elements (selected, or found by category, level, type). Shows a preview table first; the whole batch is one undo step. Type parameters are set on the type id and affect every instance of the type.
- **`revit-walls-from-description`**: turns a description or coordinates into straight walls on a level, with a chosen wall type and height. Curved walls and openings need a script, which Claude shows first.

### AutoCAD
- **`autocad-layer-standards`**: compares layers and entities with a naming and property standard (AIA/NCS or yours), then reports or fixes. Locked layers must be unlocked first.
- **`autocad-drawing-cleanup`**: finds entities on layer 0, empty layers, unused blocks, stray text and tiny entities, and fixes what you approve.
- **`autocad-block-placement`**: inserts blocks at many points from a list or table, filling attributes, and edits attributes on placed blocks. The block must already exist in the drawing.
- **`autocad-prefab-panels`**: checks a prefab drawing against its price sheet, then sets out wall panels, marks them and makes a cut list, using the factory's rules file. Asks what to do with leftover strips.

### Both programs
- **`revit-to-autocad-handoff`**: reads data from Revit (levels, rooms, schedules) and draws it in AutoCAD as text and layers. Revit is only read. Claude asks where the origin sits, because the two coordinate systems are not linked.

## Terms

| Term | Meaning |
| --- | --- |
| **MCP** | Model Context Protocol: the standard way Claude connects to tools such as Revit and AutoCAD. |
| **Add-in / bundle** | The small program installed inside Revit (add-in) or AutoCAD (bundle) that lets Claude reach the open file. |
| **Tool** | One action Claude can take, for example `revit_set_parameters`. Skills tell Claude which tools to use and in what order. |
| **Toolset** | A named group of tools. Offering fewer toolsets leaves Claude more room for your work. |
| **Paging** | Reading a long list in pieces: each reply gives `nextOffset`, the place to continue from. |
| **Skill** | A `SKILL.md` instruction file for a whole job, made of several tool calls and checks. |
| **Instance** | One running copy of Revit or AutoCAD. `instanceId` tells Claude which copy when several are open. |
| **Read-only** | Looks at the model without changing it. |
| **Transaction / undo step** | One group of changes that Ctrl+Z reverses in one go. Dedicated editing tools make one per call. |
| **Preview** | The list or table of planned changes Claude shows before applying. |
| **Element ID** | Revit's number for an object. **Handle**: AutoCAD's equivalent. |
| **Instance parameter / type parameter** | A value on one placed element, or on its type (shared by every element of that type). |
| **Mark** | Revit's identifier parameter, often a door or window number; should be unique. |
| **Schedule** | A Revit table view of element data (door schedule, room schedule). |
| **Level** | A Revit floor reference with an elevation. |
| **Material take-off** | Quantities (area, volume) of each material inside elements, as a calculation or a Revit schedule. |
| **Dimension style / table style / multileader** | AutoCAD's saved looks for dimensions and tables; a multileader is a note with one or more arrows. |
| **Attribute / explode** | A text field in a block; exploding replaces a block with its separate parts. |
| **Family / type** | A reusable Revit component (a door, a chair) saved as an `.rfa` file, and its sizes or variants. |
| **System family / in-place family** | Walls, floors and the like, built into Revit and not loadable; a one-off component modelled inside the project. |
| **Family folder** | A folder families may be loaded from. |
| **Linked model / link instance** | Another Revit file referenced by the project, and each placement of it. A nested link arrives inside another link. |
| **View / view template** | A plan, section, 3D or other way of looking at the Revit model; a template is a saved set of view settings applied to views. |
| **Sheet / title block** | A Revit drawing sheet, and the border-and-title family on it. |
| **Viewport** | The window on a sheet that shows one view. Deleting it takes the view off the sheet but keeps the view. |
| **Tag** | A label in a view that reads values from the element it points at, such as a door mark or room name. |
| **Export folder** | The one folder export tools write PDF, DWG, IFC, CSV and XLSX files to. |
| **IFC** | Industry Foundation Classes: the open file format for exchanging building models. |
| **Layer** | AutoCAD's way of grouping entities with a colour, linetype and lock state. |
| **Block / attribute** | A reusable AutoCAD symbol, and the text fields inside it (tag, value). |
| **Locked layer** | A layer whose entities cannot be modified until it is unlocked. |
| **AIA / NCS** | Common layer naming standards (AIA CAD Layer Guidelines, US National CAD Standard). |
| **Take-off** | A count or measurement of quantities from the model. |
| **C# script** | A short piece of code Claude runs inside Revit or AutoCAD for jobs the dedicated tools cannot do. A script that changes something is shown first; a read-only one may run straight away and is shown with the answer. IT can turn scripts off. |
| **`.mcpb`** | The Claude Desktop extension file that installs the server and add-ins. |
