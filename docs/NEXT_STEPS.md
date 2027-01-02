# Next steps (after 1.1.3, 2027-01-02)

Status and history: [production readiness](PRODUCTION_READINESS.md), [test results](TEST-results-live-0.5.0.md).

## Tests to run
- [x] Skill checklist rows 9–14: write, verify and undo, passed on 0.6.2 ([results](TEST-results-live-0.5.0.md#skill-write-steps-on-062-2026-12-04)).
- [x] Two Revit sessions: Claude asked which one and passed `instanceId`.
- [x] T2 in Claude Code: Claude called `enable_toolsets` and the sheet tool worked without a restart.
- [ ] Claude Desktop: install the 1.1.3 `.mcpb`, add the skills in Settings → Skills, then repeat the trigger prompts and T1/T2.
- [x] AutoCAD previews and the prefab tools (1.1.0): the [live test](TEST-prefab-live.md) passed on AutoCAD 2026. [ ] Repeat on other years, and run step 12 on a finished project.
- [ ] Other Revit and AutoCAD years: the smoke test in the README.
- [x] `revit_export_nwc` wrote real files on Revit 2026 (whole model, a 3D view, coordinates, levels). [ ] Open them in Navisworks and check that links and levels come through.
- [x] `revit_sync_with_central` against a real central model, and `confirmSaveAndSync: false`, passed on Revit 2026.
- [ ] Run the new Revit tools (0.7 and 0.8) on another Revit year (2024 and one .NET 8 year are the likeliest to differ). Each call being one Undo step passed on Revit 2026 (item 12 in [production readiness](PRODUCTION_READINESS.md)).
- [x] The Revit half of 0.6.3 passed on Revit 2026, and skill row 12 passed ([results](TEST-results-live-0.5.0.md#063-live-checks-revit-half-2026-12-11)).
- [x] Skill row 9 failed 4 of 4 (Claude set Comments without asking); after tightening the rule it asked 5 of 5 (see the results). Released in 0.8.3. [ ] Check it in a real chat.
- [x] The AutoCAD half of 0.6.3 and skill rows 14, 14b, 15 and 16 passed on AutoCAD 2027; row 17 failed 2 of 4, then passed 5 of 5 after the block skill got the same rule ([results](TEST-results-live-0.5.0.md#063-live-checks-autocad-half-2026-12-11)). Released in 0.8.3.

## Fixes to consider
- [x] Window counts ranged from 6 to 22; the quantity skill now says what to count. Re-run 3 of 3 consistent (6 real windows, 15 with opening cuts), see [results](TEST-results-live-0.5.0.md#skill-re-runs-after-the-skill-fixes-2026-12-11).
- [x] Read-only `revit_execute_csharp` now runs straight away and Claude shows the code in its answer (rule changed after "show first" failed in 5 of 6 re-runs; the new rule held in 5 of 5). [x] A **writing** script request (a curved wall, row 13) still showed the code and waited for a yes, see [results](TEST-results-live-0.5.0.md#writing-script-re-run-row-13-2026-12-11). Both rules were then replaced: scripts run without showing the code or asking, except to delete or overwrite. [ ] Check the new rule live (row 13).
- [x] Row 14 takes two undos in AutoCAD; the handoff skill says so. Confirmed on AutoCAD 2027.
- [x] "I'm checking…" with no answer: the audit skill now ends with the answer. Re-run 3 of 3 answered in the same reply.

## Other
- [ ] Record the demo GIF (`docs/demo.gif`). The script is in [DEMO_SCRIPT.md](DEMO_SCRIPT.md); the recording itself needs a person at the screen.
- [x] Code signing: **decided not to sign yet** (2026-12-11). Revit asks once per user about an unsigned add-in and stops asking after **Always Load**; signing would not remove that first prompt, and it mainly helps with Windows SmartScreen warnings on the downloaded files. Every release has `SHA256SUMS.txt`. Revisit if people besides you install it, or if a company needs signed builds. Not checked: how AutoCAD treats unsigned bundles in `ApplicationPlugins`. Option to look at then: Microsoft's Azure Artifact Signing (public trust for individuals in the USA and Canada, and for organisations in the USA, Canada, the EU and the UK, as of December 2026; price not checked).
