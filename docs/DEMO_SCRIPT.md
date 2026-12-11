# Demo GIF script

For recording `docs/demo.gif`, about 40 seconds. The point to get across: Claude reads and edits a live Revit model, previews first, and one Ctrl+Z undoes the edit.

## Before recording
- Use a **copy** of a model (for example the Snowdon Towers Architectural sample, saved to your own folder). Open it in Revit 2026 (or the year you have).
- Claude Desktop with the 0.8.0 `.mcpb` installed and the skills added. Start a **new chat**, so no earlier tool calls show.
- Revit and Claude Desktop side by side, each about 800 px wide. Close other windows and hide personal names and paths.
- In Revit, open the plan view of one level, with the Quick Access Toolbar's Undo list reachable.

## Beats
1. **Health check (about 10 s).** Ask: *"Give me a quick health check of the open Revit model."* Let the reply finish (`revit_model_health`: warnings, rooms, links, views not on sheets). Do not scroll.
2. **Preview an edit (about 12 s).** Ask: *"Preview adding a level called Demo Level at 3 m above Level 1, but don't change anything yet."* Claude should call `revit_create_levels` with `dryRun: true`. Pause on the reply that says nothing was changed.
3. **Make it for real (about 8 s).** Ask: *"Go ahead."* The level appears in Revit's level list.
4. **One undo (about 8 s).** In Revit press **Ctrl+Z once**; the level and its view disappear together. Open the Undo dropdown for a moment to show the entry was one step.
5. **End on the chat** for two seconds, so the last frame shows the conversation.

Adjust the level name and height to the model. If Claude asks a question, answer it off-camera and cut the pause.

## Recording and file size
- Tool: ScreenToGif (free), or any screen recorder converted to GIF afterwards.
- Capture only the two windows, 10 to 12 frames per second, no wider than 1000 px. Trim idle waits.
- Keep the file under 10 MB (GitHub shows large GIFs slowly). If it is bigger, drop the frame rate or crop.
- Save as `docs/demo.gif`, then add this near the top of the README, under the first paragraph:

  ```markdown
  ![Claude previewing, creating and undoing a level in Revit](docs/demo.gif)
  ```
- Do not show real project names, client data or your account name in the recording.
