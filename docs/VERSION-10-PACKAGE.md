# Version 10 POS — White Rose source and Windows build handoff

> Historical release/package record. The current source candidate is [Version 11 — Green Mango POS](VERSION-11-POS-SEARCH-URDU.md); the Dropbox Version 10 archive remains unchanged and does not contain Version 11 Counter-search changes.

## Release identity

- Visible product name: **White Rose POS**
- Version/sign-in/shell label: **Version 10 — White Rose** / `POS Version 10 — White Rose`
- Brand: rich rose-plum `#7A3050`; WCAG relative contrast with white text is **8.88:1** (minimum required: 4.5:1)
- Hover/dark shade: `#5B1E3A`; soft tint: `#F7E9EE`
- Installer output after a successful Windows build: `dist\WhiteRosePOS-Setup-v10.exe`
- Executable, install/data paths remain `Area11.exe`, `C:\Program Files\Area11`, and `C:\ProgramData\Area11` to preserve existing shop data.

## Startup false-positive fix

The screenshot showed the launcher processing a downloaded ZIP (no `.git` folder) and going directly from the “skip update” message to build step 6. Both the no-Git-folder and missing-Git branches used `goto :build`, which skipped step 5—the process-list check that asks before closing a running `Area11.exe`. A running copy opened by Windows autostart or from an installed/other folder could therefore keep the named mutex; the newly built process then correctly refused to open as a duplicate.

Both update-skip paths now converge on `:closeexisting`. The launcher keeps the single-instance mutex protection, asks before closing a running process, checks that `taskkill` actually ended it, and aborts rather than start a second copy if the process remains. `tools/check_repo.py` guards both branch targets and the post-kill verification. `SingleInstanceTests` also covers an existing-but-unowned mutex: a named mutex object existing by itself is not treated as another running application.

## What this package is

The Dropbox file **`Version 10 POS.zip`** is a source/build snapshot for owner testing and Windows validation—not an installer or a Windows-certified release. It contains source, xUnit tests, documentation, build scripts, and installer definitions. It excludes `.git` history, generated `dist` output, shop databases, live photos, shop-specific credentials/access tokens, and local secrets. The app's normal data directory is not bundled.

## Download and archive integrity

The owner-test snapshot is on Dropbox: [Download Version 10 POS.zip](https://www.dropbox.com/scl/fi/38s4svoluxlq86nprt0ao/Version-10-POS.zip?rlkey=ya2roukx5unpsq67s5h9c504z&dl=0).

- The snapshot contains **1,322** source/documentation files. ZIP CRC, member-list, and byte-for-byte per-file SHA-256 checks passed locally.
- Download the companion [Version 10 POS.sha256 checksum](https://www.dropbox.com/scl/fi/oxbw681kh6lqoc4b644ff/Version-10-POS.sha256?rlkey=oiao3k1i3y658bnojny6cce2p&dl=0) to verify the exact ZIP you download.
- `.git`, build outputs, generated logs/test totals, shop databases/photos, and credential-container files are not included. The source retains the application's documented onboarding/default values and blank API/sync placeholders; no live shop account, access token, or API secret is included.

## Build and test on Windows

On a Windows 10 (build 17763 / 1809) or newer x64 PC with the **.NET 10 SDK**:

1. Extract the ZIP into a new folder. Keep any existing shop data where it is; the archive does not include or replace it.
2. Run `python tools\check_repo.py --quiet` and `python tools\build_rules_matrix.py --check`.
3. Run `dotnet build Area11.sln -c Release` and record the exact build result/warnings.
4. Double-click `START-AREA11.bat`. For a downloaded ZIP it skips only the Git update, then runs the existing-process check before building and launching.
5. Run `tools\RUN-TESTS.cmd`; the expected suite is **4,769 tests**. Report the exact final result, including failures/skips.
6. Test the launcher with no prior Area11 process, then—with an existing copy open—verify **Y** asks before closing and **N** exits without starting a second copy. If Windows refuses to close the old process, the launcher should stop before build/run.
7. For an installer, install Inno Setup 6 and run `tools\MAKE-SETUP.cmd`. Then test install/upgrade/uninstall on a separate test PC/account and verify its `C:\ProgramData\Area11` data is preserved. Do not use the live shop database for this test.

## Validation status at package creation

- `PYTHONPATH=/tmp/area11-python-deps python3 tools/check_repo.py`: **176/176**; tree-sitter parsed **611 C# files with 0 error nodes**. `python3 tools/build_rules_matrix.py --check`, `python3 -m compileall -q tools`, and `git diff --check` passed.
- The test inventory and `tools/RUN-TESTS.cmd` agree at **4,769** cases; this is a static count, not a test execution. The launcher gate's self-test rejected deliberate bad `goto :build` mutations in both the no-Git-folder and missing-Git branches.
- The checkout is Linux and has no `dotnet`, PowerShell, or Inno Setup compiler. Consequently **no Version 10 Windows build, xUnit run, WPF smoke/visual acceptance, installer compilation, or install/upgrade/uninstall test is claimed**. Static source checks and ZIP/manifest integrity do not substitute for those Windows checks.
- Owner-PC visual acceptance of White Rose Light/dark appearance and the downloaded-folder startup path remains required.

## Review / publication rule

This ZIP was prepared from the working tree before commit; the owner later requested the current-branch push (`14a4cc7`). Windows tests and owner acceptance are still required before treating it as a validated release. Do not include shop data or credentials in any package or report.
