# Handoff: end-user skills (2026-12-02)

## State
- 12 Claude skills for Revit and AutoCAD work are on `main` in `skills/` (PR #20, merge commit `a6523e0`).
- They ship inside the `.mcpb` under `skills/` and as `AutodeskMcp-Skills-v<version>.zip`. They first shipped in release **v0.4.0** (2026-12-02). See `docs/SKILLS_GLOSSARY.md` and `docs/PRODUCTION_READINESS.md`.
- Claude Desktop does not load skills from an extension (the MCPB manifest has no skills field), so users install them separately. The README "Skills" section explains how. The server does not copy skills anywhere on its own.

| Group | Skills |
| --- | --- |
| Safety and setup | `autodesk-safe-edit`, `autodesk-session-check`, `autodesk-troubleshooting` |
| Revit | `revit-model-audit`, `revit-parameter-bulk-edit`, `revit-schedule-export`, `revit-quantity-takeoff`, `revit-walls-from-description` |
| AutoCAD | `autocad-layer-standards`, `autocad-drawing-cleanup`, `autocad-block-placement` |
| Cross-product | `revit-to-autocad-handoff` |

## What was verified
- Static check: frontmatter valid, and every tool, skill and parameter a skill names exists (24 tools).
- Code check against `src/AutodeskMcp.Revit` and `src/AutodeskMcp.AutoCAD`: 120 s busy timeout (unstarted requests are cancelled), `revit_set_parameters` is all-or-nothing, linetype/layer/block must exist, unknown block attribute tags come back in `unknownAttributeTags`.
- Live on AutoCAD 2024 (add-in 0.3.2), tools called directly: instance listing, session info, layer and entity create/list/modify/delete.
- CI on the PR (16 checks) and a draft release run both passed.

## Findings now written into the skills
- `autocad_modify_entities` on a locked layer fails with a bare `eOnLockedLayer` and changes nothing, even when moving the entity to another layer. Creating on a locked layer works. Fix: unlock with `autocad_create_layer` (`isLocked: false`), edit, re-lock.
- `autocad_send_command` returns at once. A command that asks questions (such as `-PURGE`) can leave AutoCAD waiting at a prompt; every dedicated tool then refuses ("busy with a command") and `^C^C` sent through the tool does not clear it. Only the user can, with Esc.

## Not done
- **Revit skills** were run headless on 2026-12-04 with edits denied ([results](TEST-results-live-0.5.0.md#skill-triggering-on-061-2026-12-04)); their write steps have not been run.
- **Skill triggering**: checked in Claude Code. Three weak prompts and row 14 are fixed in the repo but not released ([results](TEST-results-live-0.5.0.md#skill-fixes-re-run-unreleased-2026-12-04)). Not checked in Claude Desktop.
- **Scratch state in the dev AutoCAD session**: an unsaved `Drawing1.dwg` has an empty layer `SKILLTEST`, and AutoCAD 2024 may still be waiting at a `-PURGE` prompt. Press Esc, then purge the layer or close the drawing without saving.
- **Possible follow-ups**: an opt-in setting for the server to copy skills into `%USERPROFILE%\.claude\skills`; confirm the README's "Settings → Skills" wording for Claude Desktop.

## How to continue
1. With the skills installed, run prompts such as "audit this Revit model" and "clean up this drawing" against live Revit and AutoCAD. Fix wording where the wrong skill is chosen or a step fails.
2. Bump `<Version>` in `Directory.Build.props` and release; confirm the release assets include `AutodeskMcp-Skills-v<version>.zip`.
