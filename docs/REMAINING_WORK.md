# Remaining work (after release 0.8.2, 2026-12-11)

State: `main` is at 0.8.2, tagged and published (17 assets, checksums verified).
Nothing is half-done. Everything below is not started.

## Needs a person at the machine

- [ ] **Record the demo GIF.** Follow `docs/DEMO_SCRIPT.md` (about 40 s, under 10 MB). Save it as `docs/demo.gif` and add the embed line to the README.
- [ ] **Close the Architectural sample in Revit without saving.** It is open and unmodified (the original in Program Files). Do not save it.

## Needs a decision or a go-ahead

- [ ] **Re-run a writing script request** (for example "Add a curved wall", row 13 of `docs/TEST-skills-live.md`). It must confirm Claude still shows the code first and waits for a yes. It changes the open Revit model, so use a throwaway copy or give a go-ahead. Not tested in the 0.8.2 round.
- [ ] **Check both script rules in a real chat**, not only headless `claude -p` runs: read-only code runs first and the code is shown in the answer; writing code is shown first and needs a yes.

## Untested

- [ ] Revit years other than 2026 (2022 to 2025 and 2027).
- [ ] Claude Desktop.
- [ ] The two-undos note for the Revit-to-AutoCAD handoff (AutoCAD was not open).
- [ ] The `.nwc` files opened in Navisworks, and the effect of `exportLinks` and `divideFileIntoLevels`.
- [ ] The 0.6.3 AutoCAD and Revit live checks.
- [ ] A central model used by other people (sync was tested on one user's central copy).

## Decided, revisit later

- Code signing: not signing yet (decided 2026-12-11). Revisit if others install it or a company needs signed builds. Not checked: how AutoCAD treats unsigned bundles; Azure Artifact Signing's price.

## Standing rules for this repo

- Merge with `gh pr merge N --merge`; the required check is "CI result". Ignore the Graphify check.
- Ask before merging, tagging, editing release notes, or swapping add-in DLLs.
- Never save the sample files in Program Files.

More detail: `docs/NEXT_STEPS.md`, `docs/PRODUCTION_READINESS.md`, `docs/TEST-results-live-0.5.0.md`.
