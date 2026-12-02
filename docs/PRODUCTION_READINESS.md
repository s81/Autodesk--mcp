# Production readiness (v0.5.0, 2026-12-03)

Honest status for a team rollout. "Verified" means checked; "Open" means not yet checked in a live session.

## Verified
- All 12 add-in variants (Revit and AutoCAD × 2022–2027) build with warnings as errors; server publishes; tests pass on Linux and Windows (CI, every PR).
- Release assets build and publish from a tag (last checked with `v0.4.0`): `.mcpb`, per-year add-in zips, server zip, skills zip, `SHA256SUMS.txt`.
- AutoCAD 2024: instance listing, session info, layer and entity create/list/modify/delete exercised live.
- Skills: frontmatter valid, every tool and parameter they name exists, behavior matches the add-in code. 12 skills ship in the `.mcpb` and the skills zip.
- Security defaults: same-user pipe only, no network listener, `allowModifications` and `allowCodeExecution` switches (manual, Part 2).

## Open before a wide rollout
1. **Live Revit.** No Revit session has run the add-in or the Revit skills. Run `docs/TEST-skills-live.md` on each Revit year you deploy.
2. **Other years.** Only AutoCAD 2024 was tested live. Smoke-test each deployed year (README "Status": instance file appears, `reachable: true`, one read, one write plus Undo, one script).
3. **Skill triggering.** Not yet checked that Claude picks the right skill from plain prompts (trigger table in `docs/TEST-skills-live.md`).
4. **Code signing.** The `.mcpb` and add-ins are unsigned; Claude and Windows may show warnings. Decide whether IT needs signed builds.
5. **Skills install is manual.** Claude Desktop does not load skills from an extension. IT must distribute them (or script the copy to `%USERPROFILE%\.claude\skills`).
6. **.NET 8** went out of support on 10 Nov 2026; Revit/AutoCAD 2025–2026 add-ins still target it because those products run on it.
7. **Scratch state** from the AutoCAD test (unsaved `Drawing1.dwg` with layer `SKILLTEST`; AutoCAD may be waiting at a `-PURGE` prompt): press Esc, then close without saving.
8. **Export tools** (new in 0.5.0) compile on all years but have never run in a live Revit or AutoCAD. Run rows E1–E10 in `docs/TEST-skills-live.md`. Also unchecked: whether the Claude client waits for an export that takes several minutes.
9. **Views, sheets, viewports and tags** (new in 0.5.0) compile on all Revit years but have never run in a live Revit. Run rows V1–V14 in `docs/TEST-skills-live.md`.
10. **Families and linked models** (new in 0.5.0) compile on all Revit years but have never run in a live Revit. Run rows F1–F8 and L1–L4. Decide whether the default family folders (Documents plus Revit's library paths) suit your team, or set `familyFolders`.
11. **Quantity take-off, schedule creation and AutoCAD annotation tools** (new in 0.5.0) compile on all years but have never run in a live program. Run rows Q1–Q5 and A1–A8.
12. **Paging, the reply size cap and toolsets** (new in 0.5.0) are tested against a fake host only. Run rows P1–P5 and T1–T3. Unknown until then: whether each Claude client refreshes its tool list after `enable_toolsets`, and whether 48,000 characters stays under the client's own limit (Claude Code: 25,000 tokens, and results over 50,000 characters go to a file) for text such as Arabic.
13. **`autocad_send_command` and `allowCodeExecution`.** In v0.4.0 and earlier the switch does not block it, although the AutoCAD command line runs AutoLISP. Fixed in 0.5.0 (row S1, not yet run live). On older builds, use `allowModifications: false` where code execution must be off.

## Suggested rollout
1. Pilot with 2–3 users on one Revit and one AutoCAD year; run the checklist.
2. Fix findings in 0.5.1; re-run.
3. Roll out with `allowCodeExecution: false` unless the team needs scripts; keep `allowModifications` on only for trained users at first.
4. Give users the manual (`docs/USER_MANUAL.md`) and the glossary (`docs/SKILLS_GLOSSARY.md`).

## Release process
Bump `<Version>` in `Directory.Build.props`, the entries in `deploy/AutoCAD/AutodeskMcp.bundle/PackageContents.xml` and the version/date in the manual (English and Arabic); add a `CHANGELOG.md` section and update "What's new" in `.github/release-notes-template.md`; merge; `git tag vX.Y.Z && git push origin vX.Y.Z`; check the release assets.
