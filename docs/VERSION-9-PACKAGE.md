# Version 9 POS — source and Windows build handoff

> Historical handoff retained for reference. The Version 9 / Black Rose archive was superseded by Version 10, and the later Version 11 source handoff is documented in [Version 11 — Green Mango POS](VERSION-11-POS-SEARCH-URDU.md). This file is not a current package or release handoff; do not distribute Version 9 as the fix for the downloaded-folder startup issue.

## What this package is

This is the **Black Rose POS, Version 9** source snapshot for engineering review and Windows build/testing. It contains the complete project source, tests, documentation, installer scripts and build tools; it does **not** contain a ready-to-run setup executable yet.

- Visible product name: **Black Rose POS**
- Release label on sign-in and in the app shell: **POS Version 9 — Black Rose**
- Brand colour: `#32101B` (Black Rose Light)
- Normal Windows installer output, after a successful Windows build: `dist\BlackRosePOS-Setup-v9.exe`
- Program and shop-data paths remain `C:\Program Files\Area11` and `C:\ProgramData\Area11`.

## Build and test on Windows

Use a Windows 10 (build 17763 / 1809) or newer, x64 build PC with the **.NET 10 SDK** and **Inno Setup 6** installed. From the extracted project root:

1. Read `HANDOFF.md` and `docs/INSTALL-URDU.md` for the current evidence and user-facing install notes.
2. Run the repository checks:
   - `python tools\check_repo.py --quiet`
   - `python tools\build_rules_matrix.py --check`
3. Run `tools\RUN-TESTS.cmd` and confirm its final verdict reports **4768 total, 0 failed**. This tests Core and the test project; it is not a WPF visual/runtime check.
4. Build the WPF solution with `dotnet build Area11.sln -c Release`.
5. Double-click `tools\MAKE-SETUP.cmd`. It publishes a self-contained win-x64 desktop app and invokes Inno Setup 6 to create `dist\BlackRosePOS-Setup-v9.exe`.
6. Before sharing an installer, test the executable on a separate Windows test PC/account: setup, desktop and Start-menu shortcuts, first opening/sign-in label, upgrade, and uninstall. Verify the test PC's `C:\ProgramData\Area11` data is preserved. Do not use a live shop database for this test.

## Evidence at package creation

- Passed locally: `python3 tools/check_repo.py --quiet` (**176 checks**), `python3 tools/build_rules_matrix.py --check`, and `git diff --check`.
- The repository checker completed its real C# tree-sitter grammar pass (**611 C# files, 0 error nodes**).
- **Not run for this snapshot:** Windows/.NET compilation, xUnit, WPF smoke/visual acceptance, Inno Setup compilation, or install/upgrade/uninstall testing. The packaging sandbox is Linux and has no `dotnet`, PowerShell, or Inno Setup compiler.
- The last Windows run before the Black Rose changes, [49085034522](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/49085034522), built successfully but failed two supplier cash fixtures for a missing synthetic open drawer; the current local fixture edits add the drawer without changing production guards. Those edits still need the Windows rerun.

## Snapshot boundaries and source identity

- Branch: `arena/5ed934d6-area11a`
- Workspace `HEAD` at snapshot time: `edb63702a07e2558eb901a796c6d7d96a9a6421a`; the Version 9 changes and latest fixture corrections are uncommitted worktree changes in this ZIP.
- This source archive does not include `.git` history, `dist` build output, a setup `.exe`, the live shop database, live shop photos, or live credentials. Repository design/mockup assets are source materials; they are not shop records. The application creates/uses its normal per-PC ProgramData folder when installed; no shop data has been copied into this package.
- Per the owner's requested review workflow, do not push the new Version 9 changes to Git until the Dropbox package has been tested and approved.
