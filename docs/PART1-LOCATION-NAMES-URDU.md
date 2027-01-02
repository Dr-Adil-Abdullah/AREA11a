# Part 1 — physical-audit location identity, quantities and names

## Current implementation checkpoint

Implementation code is validated at commit `8bba55b` on `arena/b6be4952-area11a`. This note is a documentation-only handover update; it does not authorize another part.

Owner کے column/row/bin نام بدلنے کے اردو steps اور safe isolated-PC checklist: [PART2-OWNER-LOCATION-GUIDE-URDU.md](PART2-OWNER-LOCATION-GUIDE-URDU.md)۔

- Migration `900_part1_locations.sql` adds stable cabinet/row/column/bin naming, current assigned quantities, snapshot labels and append-only location history. It preserves existing audit book/count values and old run labels.
- Automatic labels default to column-first (`A-3`, `CA-11`); owner Settings can select row-first through `audit.locationNameOrder`. Custom bin names replace the display token only; **Clear to Auto** restores the generated label without changing the bin ID or old run snapshots.
- Current location variance uses assigned quantity. Assignment fallback uses unassigned quantity. Database triggers and service checks reject negative/over-assignment and prevent a positively assigned batch from being reduced below its assigned total, while preserving historical negative batches for the existing D-93 reconciliation workflow.
- Row/column naming is owner-only. `locations.manage` is documented and available for the separately guarded assignment/transfer path; it does not grant owner-only naming/layout changes.

## Evidence actually obtained

- Local `tools/check_repo.py`: **176 checks, no problems**; real tree-sitter C# grammar: **661 files, 0 error nodes**; static members: **0 problems**; migrations executed on synthetic SQLite: **73 files / 89 tables**; written inventory: **4,972 cases**.
- Windows GitHub Actions run [52218028170](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/52218028170), for code commit `8bba55b`: **success**. Repository checks, restore and Release build passed; xUnit reported **4,972 passed / 0 failed / 0 skipped**; general WPF page-renderer smoke and Physical Audit WPF smoke passed.
- The suite includes synthetic old/new encrypted `.a11bak` backup/restore coverage with pending migration 900 and assigned-quantity divergence. This is synthetic evidence, not a shop-database recovery.
- The Physical Audit smoke includes naming save, Clear to Auto and history checks plus `06-location-names.png` and `07-clear-auto.png` capture steps. CI uploaded artifact `physical-audit-wpf-screenshots` and `physical-audit-smoke-log`. The sandbox could not download the blob artifact for local visual inspection; no visual screenshot claim is made here.

## Boundaries / next authorization

No accessible real `area11.db` or `.a11bak` was available. **Real-shop migration, real-data backup/restore rehearsal, owner-PC acceptance and visual review of the uploaded screenshots remain open.** No real shop data was read or changed, and no production write was performed.

Parts 2–6 remain unauthorized. Do not start them from this handover. The next action requires the owner’s explicit instruction and, for real data, an approved isolated backup/restore procedure.
