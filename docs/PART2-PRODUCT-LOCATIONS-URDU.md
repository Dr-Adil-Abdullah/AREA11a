# Part 2 — product location integration

> **Owner naming and safe-test instructions (Urdu):** [PART2-OWNER-LOCATION-GUIDE-URDU.md](PART2-OWNER-LOCATION-GUIDE-URDU.md) میں column/row/bin rename steps، screen improvements، migration 901 warning، real-data count boundaries اور isolated PC test checklist شامل ہیں۔ اس guide میں screenshots نہیں ہیں۔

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
- The test inventory gate in `tools/RUN-TESTS.cmd` is deliberately **4,979** after the seven new Facts.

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

## Acceptance still separate

The CI run uses disposable synthetic databases only. It is not a physical owner-PC interaction test, a real-shop database migration, a real-data backup/restore rehearsal, or owner sign-off.

Before calling Part 2 operationally accepted, separately complete:

1. Physical Windows/WPF editor, Products, POS and detail interaction review using the Urdu checklist in [PART2-OWNER-LOCATION-GUIDE-URDU.md](PART2-OWNER-LOCATION-GUIDE-URDU.md); no screenshot deliverable is required for this handoff.
2. Explicitly authorized real `area11.db`/backup migration rehearsal and real-data verification in an isolated environment.
3. Owner acceptance/sign-off.

No real shop data read/write or production write was performed for this checkpoint. **Parts 3–6 remain unauthorized; do not start them from this handoff.**
