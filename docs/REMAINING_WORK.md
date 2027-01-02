# Remaining work (after release 1.1.2, 2026-12-31)

State: 1.1.2 is released (2026-12-31).
Nothing is half-done. Everything below is not started.

## Needs a person at the machine

- [ ] **Record the demo GIF.** Follow `docs/DEMO_SCRIPT.md` (about 40 s, under 10 MB). Save it as `docs/demo.gif` and add the embed line to the README.

## Needs a decision or a go-ahead

- [ ] **Check the ask-first rule in a real chat** (in `autodesk-safe-edit`, `revit-parameter-bulk-edit` and `autocad-block-placement`, released in 0.8.3): "Set Comments to TEST on the selected elements" should end with a preview and a question. It passed headless: 5 of 5 on Revit 2026, and 5 of 5 for block inserts on AutoCAD 2027.
- [ ] **Check the script rule of 1.1.2 in a real chat**, not only headless `claude -p` runs: scripts run without showing the code or asking, except to delete or overwrite something, which needs a yes first (row 13 of `docs/TEST-skills-live.md`).

## Untested

- [ ] The AutoCAD previews (`dryRun`) and the prefab tools of 1.1.0 in AutoCAD years other than 2026, and on a finished real project (step 12): `docs/TEST-prefab-live.md`.
- [ ] A preview flags an unchanged AutoCAD drawing as modified, so AutoCAD may ask to save it. Harmless; decide whether to fix it.
- [ ] Revit years other than 2026 (2022 to 2025 and 2027).
- [ ] Claude Desktop.
- [ ] The `.nwc` files opened in Navisworks, and the effect of `exportLinks` and `divideFileIntoLevels`.
- [ ] The 0.6.3 changes in AutoCAD years other than 2027, and the instance list with Revit or AutoCAD elevated and Claude not. The reverse was seen on 2027-01-02 (Claude Code elevated, Revit 2026 apparently started normally): listed as `reachable: false` with the "not owned by the current user" error, as the user manual says.
- [ ] A central model used by other people (sync was tested on one user's central copy).

## Decided, revisit later

- Code signing: not signing yet (decided 2026-12-11). Revisit if others install it or a company needs signed builds. Not checked: how AutoCAD treats unsigned bundles; Azure Artifact Signing's price.

## Standing rules for this repo

- Merge with `gh pr merge N --merge`; the required check is "CI result". Ignore the Graphify check.
- Ask before merging, tagging, editing release notes, or swapping add-in DLLs.
- Never save the sample files in Program Files.

More detail: `docs/NEXT_STEPS.md`, `docs/PRODUCTION_READINESS.md`, `docs/TEST-results-live-0.5.0.md`.
