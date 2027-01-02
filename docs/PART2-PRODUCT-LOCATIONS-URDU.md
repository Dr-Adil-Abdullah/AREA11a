# Part 2 — product location integration

> **Consolidated owner guide (Urdu):** [PART2-OWNER-LOCATION-GUIDE-URDU.md](PART2-OWNER-LOCATION-GUIDE-URDU.md) میں Part 2/Part 3 column/row/bin rename، bin details/relocation، Part 4 Transfer/Adjustment، safe stop/verification، migration warnings، real-data count boundaries اور isolated PC test checklist ایک ہی guide میں شامل ہیں۔ اس report میں screenshots نہیں ہیں۔

## Scope and compatibility

This checkpoint implements only the authorized Part 2 product-location integration:

- Product Edit → Locations uses existing **Cabinet → Bin → Batch IDs**, never display text as an identifier.
- Current cabinet/bin/batch projections are used by Products, product detail and POS. Legacy Rack/Room remains a fallback, not a second current location.
- Catalog and tokenized search retain their existing name/rack/room predicates and add active cabinet/bin/batch predicates. Inactive cabinets, rows, columns, batches and products do not produce current location hits.
- Product and location changes share one transaction. Replacement rows are soft-deactivated; append-only location history and Part 1 run snapshots are retained.
- Counter/ProvisionalReturn batch reads mask cost and value rather than exposing or inventing a zero cost.
- Migration `901_product_locations.sql` is appended. Applied migrations were not edited.

The implementation is in `ProductService.Locations.cs`, `ProductLocationModels.cs`, the Product/POS/detail view models and views, and the current physical-audit read/write queries. `ProductLocationPart2Tests.cs` contains seven dedicated synthetic Facts covering editor IDs/search, soft-delete/reactivation, transactional rollback, active-only/legacy display, counter cost masking, open-run reactivation, and the real `900`→`901` migration path.

## Evidence actually obtained

### Local static and disposable-schema checks

- `tools/check_repo.py`: **176 checks, no problems**; **666 C# files** parsed with no grammar error nodes; **69 XAML files** parsed; **7,559 calls / 16,628 member references**, 0 static problems.
- `git diff --check`, Python compilation and XAML XML parsing passed.
- `tools/build_rules_matrix.py --check`: **rules matrix is up to date**.
- Disposable SQLite rehearsal applied **74/74 migration files** and created **91 tables**. The separate pre-`901` upgrade preserved `book_qty_base=4`, `assigned_qty_base=4`, and `counted_qty_base=3`; aggregate over-assignment was rejected; the historical negative-stock correction remained possible after the evidence row was deactivated.
- Historical checkpoint `ef48cd0`: the test inventory gate was **4,979** after the seven new Facts. The current popup/layout and TEST DATA checkpoint gate is **4,989**.

These local checks are not a substitute for a Windows build/test run. No local `dotnet` executable was available.

### Windows CI

Windows validation run **[52227703505](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/52227703505)** at commit **`ef48cd0222f00125438df29911e4b687372608a3`** succeeded:

- Release build: **0 errors / 69 warnings**.
- Synthetic xUnit: **4,979 passed / 0 failed / 0 skipped**.
- General WPF page renderer smoke: **passed**.
- Physical Audit WPF renderer and isolated-database screenshots: **passed**.
- Repository checks and rules matrix: **passed**.

Retained artifacts: `windows-validation-results` (**18023147611**), `physical-audit-wpf-screenshots` (**18022703632**), and `physical-audit-smoke-log` (**18022668752**). The sandbox could not download/visually inspect the screenshot artifact; artifact presence is not visual acceptance.

## Owner naming/usability addition

Commit `340bd7e` added the Urdu owner guide and the focused WPF usability changes. Windows CI [52231519534](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/52231519534) succeeded at that code commit: Release build **0 errors / 69 warnings**, **4,979 passed / 0 failed / 0 skipped**, and both WPF smoke suites passed. The Physical Audit smoke included assertions for the row/column editor, cabinet picker, preview, Rename Bin panel and custom bin input. Local static validation remained **176 checks OK**; the read-only location-count SQL was also syntax-rehearsed on disposable SQLite data. This is still synthetic CI evidence, not physical owner-PC acceptance.

## Latest popup/layout and TEST DATA checkpoint

Commit **`9c29fa4c`** was validated by Windows CI run **[52254089403](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/52254089403)**:

- Release build: **0 errors / 73 warnings**; repository checks: **176 checks OK**.
- Synthetic xUnit: **4,989 passed / 0 failed / 0 skipped**.
- General WPF page renderer smoke and Physical Audit WPF renderer/screenshot smoke: **passed**. The Physical Audit assertions also cover independent cabinet selection/search, reload, Show All and Back restoration.
- The launcher created only its two synthetic sentinels and refused a missing executable before creating a folder. A separate process verified TEST DATA path redirection, no `shop.ini`, atomic refusal of startup/screen-lock/fullscreen/session writes, unchanged values, and no refusal audits.
- The new `Migration073Through901_UpgradesPreLayoutDatabaseAndPreservesEvidence` case passed on a disposable database: apply through `072`, then pending `073`/`900`/`901`, with stable bin/dimension identity, coordinates, quantities and historical labels preserved. Existing fresh, pre-900 and 900→901 `MigrationRunner` cases also passed.

These are synthetic Windows results, not physical popup interaction, real Windows startup/registry verification, a real-shop migration, or owner sign-off. The owner checklist and acceptance limits in [PART2-OWNER-LOCATION-GUIDE-URDU.md](PART2-OWNER-LOCATION-GUIDE-URDU.md) remain in force.

## Part 3 bin details and relocation checkpoint

Commit **`d8a4ab76`** was validated by Windows CI run **[52265608044](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/52265608044)**: Release build passed, **4,993 passed / 0 failed / 0 skipped**, TEST DATA settings isolation, general WPF smoke, and Physical Audit WPF renderer/screenshot smoke all passed. The Part 3 smoke covers bin selection/details, popup XAML, Cancel without a write, instant product/batch search, multiple batch draft rows, transactional Save, same-bin refresh, and Total Stock/Unassigned behavior. Local static validation remains **176 checks OK**.

The implementation keeps `batches.qty_base` unchanged, requires explicit confirmation for expired increases, blocks quantity assignment during an open audit, and keeps historical/unauthorized details read-only. This is synthetic CI evidence, not physical owner-PC acceptance or a real-shop migration.

## Part 4 Transfer and Adjustment checkpoint

Part 4 is implemented on this branch with bin-details popup entry points, dropdown-only active destinations, multi-batch preview/send, owner-only recount and atomic Adjustment, append-only adjustment evidence, synthetic regression tests and Urdu steps in [PART4-TRANSFER-ADJUSTMENT-URDU.md](PART4-TRANSFER-ADJUSTMENT-URDU.md). Transfer preserves Total Stock and Unassigned; Adjustment changes bin quantity and Total Stock together. Both are blocked during an open cabinet audit.

Commit **`3e59ce73`** was validated by Windows CI run **[52303109956](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/52303109956)**: repository checks and Release build passed, **4,999 passed / 0 failed / 0 skipped**, TEST DATA settings isolation, general WPF smoke, and Physical Audit WPF renderer/screenshot smoke all passed. This is synthetic CI evidence only; it is not an owner-PC interaction test, a real-shop migration, or owner sign-off.

## Acceptance still separate

The CI run uses disposable synthetic databases only. It is not a physical owner-PC interaction test, a real-shop database migration, a real-data backup/restore rehearsal, or owner sign-off.

Before calling Part 2 operationally accepted, separately complete:

1. Physical Windows/WPF editor, Products, POS and detail interaction review using the Urdu checklist in [PART2-OWNER-LOCATION-GUIDE-URDU.md](PART2-OWNER-LOCATION-GUIDE-URDU.md); no screenshot deliverable is required for this handoff.
2. Explicitly authorized real `area11.db`/backup migration rehearsal and real-data verification in an isolated environment.
3. Owner acceptance/sign-off.

No real shop data read/write or production write was performed for this checkpoint. Part 3 and Part 4 have separate synthetic Windows CI checkpoints on this branch; their owner-PC interaction, real-data migration/rehearsal, and owner acceptance remain separate. Part 5 remains outside this scope.
