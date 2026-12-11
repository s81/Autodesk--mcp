# Production readiness (v0.7.0, 2026-12-11)

Honest status for a team rollout. "Verified" means checked; "Open" means not yet checked in a live session.

## Verified
- All 12 add-in variants (Revit and AutoCAD × 2022–2027) build with warnings as errors; server publishes; tests pass on Linux and Windows (CI, every PR).
- Release assets build and publish from a tag (last checked with `v0.6.2`): `.mcpb`, per-year add-in zips, server zip, skills zip, `SHA256SUMS.txt`.
- Revit 2024 and AutoCAD 2024: tools run live by direct calls, row by row in [the results](TEST-results-live-0.5.0.md). Six bugs found in 0.5.0 are fixed in 0.5.1, and smaller findings in 0.6.0; their cases were re-run. Not every row is complete. Annotative objects were handled wrongly up to 0.6.0; fixed in 0.6.1 and checked on AutoCAD 2024.
- Skills: frontmatter valid, every tool and parameter they name exists, behavior matches the add-in code. 12 skills ship in the `.mcpb` and the skills zip.
- Security defaults: same-user pipe only, no network listener, `allowModifications` and `allowCodeExecution` switches (manual, Part 2).

## Open before a wide rollout
1. **Skills on live Revit.** Rows 1–14 were run headless on 0.6.1 with edits denied ([results](TEST-results-live-0.5.0.md#skill-triggering-on-061-2026-12-04)). The write, verify and undo steps of rows 9–14 passed on 0.6.2 ([results](TEST-results-live-0.5.0.md#skill-write-steps-on-062-2026-12-04)). Not run: Claude Desktop. Row 14 failed on 0.6.1 (it tried to create a layer before previewing); the fix in 0.6.2 passed 5/5.
2. **Other years.** Only Revit 2024 and AutoCAD 2024 were run live. Smoke-test each deployed year (README "Status": instance file appears, `reachable: true`, one read, one write plus Undo, one script).
3. **Skill triggering.** Checked in Claude Code only. Three short prompts often missed their skill on 0.6.1; the descriptions in 0.6.2 loaded it 5/5 ([results](TEST-results-live-0.5.0.md#skill-fixes-re-run-released-in-062-2026-12-04)). Answers to "How many windows are on level 2?" still vary with linked models.
4. **Code signing.** The `.mcpb` and add-ins are unsigned; Claude and Windows may show warnings. Decide whether IT needs signed builds.
5. **Skills install is manual.** Claude Desktop does not load skills from an extension. IT must distribute them (or script the copy to `%USERPROFILE%\.claude\skills`).
6. **.NET 8** went out of support on 10 Nov 2026; Revit/AutoCAD 2025–2026 add-ins still target it because those products run on it.
7. **Exports.** Checked from file contents and headers; the XLSX, DWG and IFC files have not been opened in Excel, AutoCAD or a viewer. Unchecked: whether the Claude client waits for an export that takes several minutes (two sheets to PDF took about 3 minutes).
8. **Rows not complete.** Several view, family, link, quantity and annotation rows are partial or not run (for example a family type catalog, non-English Revit, opening an IFC export in a viewer). See the results table. Decide whether the default family folders (Documents plus Revit's library paths) suit your team, or set `familyFolders`.
9. **Paging and toolsets.** Paging and the reply cap ran on Revit. Claude Code picked up the new tools without a restart on 0.6.2. Unknown: whether Claude Desktop does, and whether 48,000 characters stays under the client's own limit (Claude Code: 25,000 tokens, and results over 50,000 characters go to a file) for text such as Arabic.
10. **`autocad_send_command` and `allowCodeExecution`.** In v0.4.0 and earlier the switch does not block it, although the AutoCAD command line runs AutoLISP. Fixed in 0.5.0; row S1 passed by direct calls on 0.6.0 with AutoCAD 2024, and the setting was also checked on Revit 2024. Not tried live on other years. On older builds, use `allowModifications: false` where code execution must be off.
11. **0.6.3 changes not run live.** The server time limit, the unreadable-`config.json` behaviour, the busy refusal of `autocad_send_command`, block insert with multi-line and centred attributes, duplicate Revit parameter names, the instance list with an elevated program, and the changed skills (checklist rows 9, 12, 14, 14b and 15–17) have only builds and automated tests behind them, where a test exists.
12. **0.7 and 0.8 tools: Revit 2026 only.** Added in 0.8.0 and run live on Revit 2026 ([results](TEST-results-live-0.5.0.md)): `dryRun` on 18 editing tools (no Undo entry afterwards, and a real call is one Undo step), `revit_save_document` (declined, confirmed, and with `confirmSaveAndSync: false`), `revit_sync_with_central` (against a real central model, with relinquish and compact) and `revit_export_nwc` (files written, not opened in Navisworks). Not run: other Revit years, a central model used by other people, and Claude Desktop. The 0.7 notes follow. The 12 new Revit tools were run by direct calls on Revit 2026 on 2026-12-11 ([results](TEST-results-live-0.5.0.md#new-tools-on-070-2026-12-11)); the bugs found there are fixed in 0.7.1 and the cases re-run, except the last statistics filter. Not run: Revit 2022–2025 and 2027, the single Undo step of each call, doors and windows in curved walls, and Claude Desktop. The tools are: `revit_list_warnings`, `revit_model_statistics`, `revit_parameter_fill_check`, `revit_model_health`, `revit_create_levels`, `revit_create_grids`, `revit_create_rooms`, `revit_create_family_instances`, `revit_create_floors`, `revit_create_roofs`, `revit_create_beams` and `revit_create_dimensions`. They build for 2022–2027 and their tool listings are tested.

## Suggested rollout
1. Pilot with 2–3 users on one Revit and one AutoCAD year; run the checklist.
2. Fix findings and re-run (fixes so far are in 0.5.1, 0.6.0, 0.6.1, 0.6.2 and 0.6.3; 0.7.0 only adds tools).
3. Roll out with `allowCodeExecution: false` unless the team needs scripts; keep `allowModifications` on only for trained users at first.
4. Give users the manual (`docs/USER_MANUAL.md`) and the glossary (`docs/SKILLS_GLOSSARY.md`).

## Release process
Bump `<Version>` in `Directory.Build.props`, the entries in `deploy/AutoCAD/AutodeskMcp.bundle/PackageContents.xml` and the version/date in the manual (English and Arabic), in the "Last updated" line of `docs/SKILLS_GLOSSARY.md` and in the title of this page; change the version in `tests/AutodeskMcp.Tests/ToolCatalogTests.cs` and regenerate `docs/tools.md` (run the tests with `AUTODESK_MCP_UPDATE_DOCS=1`); add a `CHANGELOG.md` section and update "What's new" in `.github/release-notes-template.md`; merge; `git tag vX.Y.Z && git push origin vX.Y.Z`; check the release assets.
