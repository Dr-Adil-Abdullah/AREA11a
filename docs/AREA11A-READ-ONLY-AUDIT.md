# AREA11a read-only audit

> **Historical audit snapshot.** The release identities and branch comparisons below are old history, not the current identity. Current identity: **v13 (Black Window)**.

**Scope.** Compare current `main` (`2e1146bc08ee36ca56d60ab1b4114cc7e2934b16`, PR #5 merge) with the later `arena/5ed934d6-area11a` head (`73c31cf1712444d18b107a32f46f65c5a35377a3`) and inspect the intervening branch/merge history for possible loss or incomplete integration.

**Bottom line.** This later line contains substantial, mostly additive work, but it is **not a clean drop-in replacement for main**. Two priority areas deserve correction or an explicit decision before reuse:

1. **Held-cart Doctor attribution is disconnected and the same-numbered migration is inconsistent.** Final `73c31cf1` removes `held_carts.doctor_id` usage and omits its column from `065_doctor_points_and_bonuses.sql`; a database that applied the earlier `7fe` version of `065` and later `066` can retain the column, while a fresh final build does not. Restore doctor persistence in `HoldCartService` and use a new append-only repair migration rather than silently changing an already-applied migration ID.
2. **The no-bill-return API changed without preserving legacy callers.** `RatePaisa` became mandatory per line and `ProvisionalInput.RefundPaisa` is now ignored. The WPF caller was converted, but many direct/test callers still use the old contract, and some expected-positive-refund fixtures do not open a required cash shift. This needs a compatibility decision and fixture/API reconciliation, not merely a larger test count.

**Review caveat.** This was static source/history review plus Python SQLite migration rehearsal. No .NET, Windows, WPF, real printer, installer, upgrade, or live-shop acceptance was run. Historical CI and symbol/path differences are evidence, not proof that every feature survived or failed.

## Repository and branch evidence

| Item | Result |
|---|---|
| Current checkout | At audit start, the tracked checkout was clean on `arena/b6be4952-area11a` at `2e1146bc…`; no tracked source edits, commits, pushes, merges, or checkouts were made. This report is the only new workspace deliverable. |
| Full comparison mirror | `/tmp/area11-audit/AREA11a.git` (the working checkout is shallow/grafted). |
| Inventory | 656 commits, seven heads, five merged PRs; 389 reachable from main and 267 outside main at inventory time. |
| Current main vs later 5ed head | 265 commits outside main; four merges on that line; final tree has 237 paths only on 5ed, 264 modified paths, and no paths missing solely by name. |
| Main tree fact | `main` and its PR #5 second parent `2d0f3950…` have the same tree (`e92285c7…`): the merge tree equals the PR branch tree. |
| 5ed tree fact | `73c31cf1` differs from main in 501 paths: +59,233 / −2,667 changed lines. Additions do not prove preservation. |
| Other heads | `b4b7bf7b` (`a914549`), `efb1b3cc` (`3a24b20`), and older `092`, `603`, `a8a` lines are much older/incomplete relative to main; they are not substitutes for the 5ed line. |
| Release identities | main: `0.167.0 Verbena`; 5ed: previous release (see old-history list); `b4`: `0.166.0 Begonia`; `efb`: unmerged previous release (see old-history list); older heads: `0.47.0 Moss`, `0.42.0 Kyanite`, `0.35.2 Tarragon`. |

Important topology: the later 5ed line and main diverge from `2d0f3950…`; `73c31cf1` is **265 commits ahead and one behind** main by commit reachability. Its PR was merged before its later work. PR #4 was an empty merge. Later merges include `0a021460`, `b9d2ba71`, and `43f853e9`.

### Head metrics

| Head | Reachable commits | Outside main | Files | Migrations | Test `.cs` files |
|---|---:|---:|---:|---:|---:|
| main `2e1146b` | 389 | 0 | 1,109 | 39 | 192 |
| 5ed `73c31cf1` | 653 | 265 | 1,346 | 66 | 235 |
| b4 `a914549` | 383 | 0 | 1,098 | 39 | 191 |
| efb `3a24b20` | 384 | 1 | 1,098 | 39 | 191 |
| 092 `27a2e72` | 201 | 1 | 517 | 30 | 77 |
| 603 `7cba652` | 193 | 0 | 510 | 30 | 75 |
| a8a `5425a09` | 127 | 0 | 451 | 23 | 64 |

Raw path reconciliation across the 265 post-PR5 commits is not a semantic loss measurement: 197 commits touched at least one path missing from another parent and 220 touched at least one differing path. The corrected mechanical classification is in `/tmp/area11-audit/area11a-post-pr5-category-classification.txt`; design, tooling, fixture, and production changes must be distinguished.

## Findings requiring action

### 1. Held-cart Doctor identity: confirmed inconsistency and upgrade risk

Evidence:

- Earlier `7fe0536f` migration `065_doctor_points_and_bonuses.sql` added `held_carts.doctor_id` and its comment explicitly required preserving Doctor attribution on resumed carts.
- Earlier `HoldCartService` wrote, read, and restored `DoctorId`.
- Final `73c31cf1` migration `065` no longer adds that column, while `HoldCartService` no longer writes/selects/restores it. `SaleInput.DoctorId` still exists.
- Fresh Python SQLite rehearsal: final 66 migrations succeed but `held_carts.doctor_id` is absent. Applying `7fe` through `065`, then final `066`, succeeds but retains the column because the runner skips an already-applied migration filename.
- This is not merely a missing feature: two databases produced from supposedly related source states can have different schemas under the same migration ledger ID.

**Required correction:** restore Doctor persistence/resume mapping and add a new forward migration that reconciles `held_carts.doctor_id` without relying on editing `065` in place. Test both a fresh final database and an upgrade from the earlier `065` schema, including a held cart containing a Doctor.

### 2. Provisional/no-bill return input contract: confirmed static breakage candidates

Evidence:

- `ProvisionalLineInput.RatePaisa` is now a required positive value; `ProvisionalInput.RefundPaisa` is documented as ignored and the saved refund is derived from line quantity × rate.
- The WPF view model was converted to per-line rates and hard rate ceilings.
- Static caller scanning found several old-style `ProvisionalInput` uses. Examples in `ProvisionalTests` include an empty input with only `RefundPaisa = 5000`, a zero-rate line, and direct positive-refund inputs without visible shift setup.
- `TestData.RushReturn` defaults to one box at `60000` paisa. The default `TestDatabase` does not open a shift, while positive-cash provisional returns call `CashShiftGuard.RequireOpenShift`.
- `ReportTests.ProvisionalRefund_AndRestockedCost_AgreeAcrossEveryReport`, `RefundOnlyRows_DoNotReviveAnInactiveCategory`, and `CancelledProvisional_DisappearsFromReports_WithoutCashIn` create positive refunds without a visible shift opening. With default limits and rates these are strong static failure candidates; actual xUnit outcomes were not available.
- `ConfiguredNoBillCapsAreEnforcedPerReturnAndPerCashierDay` explicitly opens a shift, and `ZeroDailyNoBillCashLimit_AllowsOnlyAZeroPaisaStockReturn` intentionally uses a zero-paisa return without one. Those are useful counterexamples showing the fixtures were only partially reconciled.

**Required correction:** choose and document the intended API contract. Either retain a supported legacy total/header-refund path with explicit migration semantics or update every caller to positive line rates and valid financial preconditions. Add/open synthetic shifts only where positive cash is intended; do not weaken the cash guard to make fixtures pass. Re-run the real suite afterward.

A separate concrete rate-cap candidate is `ProvisionalCurrentAccessTests.CurrentPrFixture.Write("create")`: it calls `RushReturn(Product, qty: 1, unit: "base")` with the default `60000`-paisa rate, while the fixture's default product retail/batch MRP is `30000` paisa per base unit. The earlier `TestData.Sales` call in that fixture opens a shift, so this is specifically a rate-cap issue, not a missing-shift issue. The general default per-return limit is `5000` rupees (`500000` paisa), not `30000` paisa; do not confuse that limit with the per-unit retail/MRP ceiling.

### 3. POS dedicated auto-print read action removed

Evidence:

- Main has a dedicated **Read print choice** command/button and `RefreshAutoPrintCommand`.
- Final `73c31cf1` removes that dedicated command/button. General Refresh still reloads AutoPrint, and automatic printing/reprinting remain.
- The removal occurred in the large `f8245f25` change and survived later merges.

**Disposition:** review item, not proven accidental feature loss. Confirm whether simplifying to general Refresh is intentional. If the dedicated action was owner-required, restore it; otherwise document the UX replacement.

## Changes that appear to be deliberate replacements or tightened rules

These should not be reported as regressions merely because declarations or tests disappeared:

- **Card tender:** `TenderPolicy` now rejects card payment/refund paths. Existing card rows can remain readable; new writes are refused. This is a behavior replacement, not silent loss.
- **Customer/supplier advances:** overpayment is constrained by independent advance settings and per-transaction caps. Supplier overpayment is no longer simply unrestricted.
- **Customer credit limits:** final `SaleService` applies a hard ceiling for every role; zero means a hard zero. Main's owner/manager bypass and `credit.blockOverLimit` setting are gone. This is a deliberate tightening visible in source and tests, but it changes business policy and needs owner confirmation if not intended.
- **Unshifted cash expenses/drawings:** migration `063` and `ExpenseService` explicitly permit these with a warning and `shift_excluded`, preventing them from leaking into a later drawer. Other positive-cash routes generally still require a shift. This exception is intentional and should not be generalized to provisional returns.
- **Alerts:** profile-local read/snooze state is separated from shop shared state; expiry snoozes and stable alert identities were expanded, and dismissal history now supports multiple occurrences/restoration. PC-local snooze is not shared LAN state by design.
- **Shell/navigation:** bell state and header sections were split/replaced; customer/supplier inline controls were replaced by person/account components. XAML binding differences mostly have replacements.
- **Privacy:** startup logging no longer uses the old `SafeUserName` account-name path. This removes a privacy exposure rather than removing a business feature.

## Validation evidence and limits

- Static C# parsing and repository rule checks were run for main and all seven heads; selected comparisons reported zero parse errors. These are not compilation checks.
- A heuristic declaration comparison produced 27 paths and 55 main-only declaration candidates across merge comparisons. Most were signature extensions, renames, replacements, or private helpers. Examples include `Handover` gaining receiver authentication, expense drawing helpers gaining operation identity, and POS split-payment properties being replaced.
- XAML comparison covered 44 changed paths; seven had candidate-only binding/name/event differences and both refs parsed as XML. Review found replacements except the POS auto-print action noted above.
- Static test inventory scanned 231 test files and counted 3,071 facts plus 1,756 inline cases = **4,827 cases**, including 320 theories, for the later 5ed state. This is a count, not execution.
- `tools/RUN-TESTS.cmd` at `73c31cf1` expects `4827`. Root `test-total.txt` contains `4729` and is generated runner output, not the authoritative expected count. Main expects `4314`.
- Historical GitHub Actions inventory contained 211 runs (197 at `5ed`, 14 at `b4`). Run `49805980758` reached a successful Release build but synthetic tests failed and WPF was skipped. The jobs API succeeded; failed-log download returned EOF/zero bytes and annotations returned 404. No current green result is claimed.
- Earlier `b9d2ba71` run `49569481456` failed, but cause was unavailable.
- Python SQLite rehearsal applied all 66 final migrations without SQL errors on a fresh database, and separately exercised the earlier/final `065` upgrade shapes. It bypasses C# `SeedService`, xUnit fixtures, and the real `MigrationRunner`; zero seeded shifts is not itself an executed test failure.
- No exhaustive fixture clearance is claimed; some scanner output was truncated.

## Recommended next order

1. Repair Doctor held-cart persistence and add a forward schema repair/migration test for both fresh and upgraded databases.
2. Resolve the provisional-return API compatibility policy, then reconcile direct callers and cash-shift fixtures without weakening production guards.
3. Confirm the intended POS auto-print read-action UX and the hard credit-limit policy with the owner.
4. On Windows/.NET, build and run the complete suite, WPF smoke/visual checks, migration upgrade tests, and installer/install/upgrade/uninstall acceptance. Obtain readable CI failure logs before attributing any remaining failure.

## Evidence files

All are under `/tmp/area11-audit/`:

- `area11a-final-branch-matrix.json/.txt` — per-head reachability/tree/migration/test metrics.
- `area11a-inventory-full.json`, `area11a-commit-ledger.json/.csv` — full inventory and commit ledger.
- `area11a-doctor-holdcart-diff.txt`, `area11a-snapshot-migration-matrix.txt`, `migration-065-rehearsal.json` — Doctor and migration evidence.
- `current-ProvisionalReturnService.cs`, `area11a-provisional-static-review.json`, `area11a-provisional-input-scan.json/.txt`, `area11a-pr-shift-fixture-scan.json/.txt` — provisional API/rate/shift review.
- `area11a-fresh-shift-state.json`, `check_fresh_shift_state.py` — fresh SQLite shift-state rehearsal.
- `area11a-xaml-static-review.json`, `scan_xaml_differences.py` — corrected XAML review.
- `area11a-main-5ed-cs-symbol-comparison.json/.txt`, `area11a-main-only-symbol-attribution.txt`, `area11a-pr5-symbol-loss-attribution.json/.txt` — heuristic declaration/attribution evidence.
- `area11a-post-pr5-reconciliation.json/.txt`, `area11a-post-pr5-category-classification.json/.txt` — post-PR5 path/subject classification.
- `area11a-test-count-snapshots.json`, `area11a-static-all-heads.json/.txt` — static counts/checks, not execution.
- `area11a-run-49805980758-jobs-api.json` and associated error/log files — historical CI evidence and retrieval limitations.
