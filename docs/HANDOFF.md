# Area11 data and location-lineage handoff — 2026-12-18

> **Urdu summary:** public `Dr-Adil-Abdullah/data` repository was opened and reviewed. No real shop database was opened or changed. The selected migration approach leaves the remote SQL files unchanged, preserves the local original `073/074` files in the dirty checkout, and puts only the compatibility logic in a new `077` migration plus guarded runner logic. Fresh, remote-lineage, and local-lineage synthetic SQLite scenarios passed. Real database lineage remains unconfirmed because no database copy was supplied. .NET/WPF build and runtime tests remain unavailable here.

## 1. Scope and safety

- Current session branch: `arena/b6be4952-area11a`.
- Original dirty checkout: `/home/user/AREA11a`, grafted HEAD `2e1146bc08ee36ca56d60ab1b4114cc7e2934b16`.
- Clean integration baseline: remote arena tip `880e8b5a94a370f62b3b80da8d67f6695b2a9557`.
- The original dirty checkout was not reset, cleaned, checked out, stashed, or wholesale overwritten. Its pre-existing changes remain separate from the clean integration commit.
- No real shop database, `ProgramData`, backup, or customer database was opened or modified. All database tests used newly created synthetic databases under temporary directories.
- No self-merge and no force-push are authorized or performed. The pull request is for review, not an automatic merge.

## 2. Public data repository access and sensitive-data review

`https://github.com/Dr-Adil-Abdullah/data` is publicly accessible. A Git clone of its default `main` branch succeeded at commit `9c43373f78d63d0d9f313b0ac4a2355f853a40ca` (595 files). ZIP delivery was therefore not needed to open it. The earlier fallback ZIP remains at `handover/AREA11a-handoff-2026-12-18.zip`; its previously created public Dropbox viewer link was `https://www.dropbox.com/scl/fi/hl9dq42wt0u1ez6ojrn74/AREA11a-handoff-2026-12-18.zip?rlkey=4ydsqe1xzvd9eh691ecyvkgog&dl=0`.

The current clone/ZIP automated scans found no database-like files, container-magic hits, or high-confidence private-key/AWS/GitHub-token/JWT/URL-userinfo signatures. The ZIP audit also found no unresolved credential assignments; one non-secret factory-context HTML `id` candidate remained for review.

**This is not blanket clearance.** Historical raw patches and snapshots were not proven free of credentials or customer data. Masked historical inventories contained 2,252 personal-data-shaped groups and 43 customer/supplier `INSERT`-shaped candidates; values were suppressed. Reviewed hits were fixtures, documentation examples, hash false positives, or patch metadata rather than confirmed real customer records. No claim is made that every historical blob is safe or that no customer data exists anywhere.

## 3. Comparison with local, remote arena, and main

| Source | Inspected ref / state |
|---|---|
| Local dirty checkout | `2e1146bc08ee36ca56d60ab1b4114cc7e2934b16` |
| Remote arena branch | `880e8b5a94a370f62b3b80da8d67f6695b2a9557` |
| Remote `main` | `bfd55dabd810cee1d077cfd4282b5f59012b3979` |
| Public data repository | `9c43373f78d63d0d9f313b0ac4a2355f853a40ca` |

The local base is an ancestor of the remote arena tip. The `main` and arena tips are not ancestors of one another; the full-clone merge base is `379025b33bcf14b5051272373abaa3f4f725811e`.

File counts and path-only comparisons (`.git` excluded from the data clone):

| Comparison | Count |
|---|---:|
| Data repository files | 595 |
| Remote arena files | 1,447 |
| Remote main files | 1,345 |
| Data paths absent from remote arena | 46 |
| Arena paths absent from data | 898 |
| Data paths absent from remote main | 64 |
| Main paths absent from data | 814 |

The 46 data-only paths relative to arena are listed below. They are **not** an instruction to copy all of them:

```text
DELETED-FILES.txt
EXCLUSIONS.md
GIT-HISTORY.txt
REDACTIONS.json
SOURCE-MANIFEST.json
VERIFICATION.txt
audit-mockups/large-store-overview-dummy.png
audit-mockups/layout-after-dummy.png
audit-mockups/layout-before-dummy.png
audit-mockups/my-bin-detail-dummy.png
audit-mockups/my-cabinet-grid-dummy.png
audit-mockups/my-overview-dummy.png
audit-mockups/small-cabinet-bin-dummy.png
audit-mockups/small-overview-dummy.png
dotnet/Area11.Core/Data/Migrations/073_stock_batch_locations.sql
dotnet/Area11.Core/Data/Migrations/074_owner_location_naming.sql
dotnet/Area11.Core/Models/PhysicalAuditLocationModels.cs
dotnet/Area11.Core/Models/ProductCatalogModels.cs
dotnet/Area11.Core/Services/PhysicalAuditService.Names.cs
dotnet/Area11.Core/Services/ProductService.Catalog.cs
dotnet/Area11.Core/Services/ProductService.Close.cs
dotnet/Area11.Core/Services/StockLocationService.cs
dotnet/Area11.Desktop/ViewModels/ProductLocationsViewModel.cs
dotnet/Area11.Desktop/Views/ProductLocationsView.xaml
dotnet/Area11.Desktop/Views/ProductLocationsView.xaml.cs
dotnet/Area11.Tests/StockProductRequestTests.cs
dropbox/BASE-HEAD.txt
dropbox/README-BUNDLE.md
dropbox/STAGE-FILE-LISTS-PRE-A-2e1146bc.md
dropbox/full-status.txt
handover/OWNER-LOCAL-REMOTE-REVIEW-URDU-2026-12-18.md
handover/PART2-OWNER-LOCATION-GUIDE-URDU.md
handover/PRODUCTS-EMPTY-DAPER-FIX.patch
handover/PRODUCTS-LIST-FIX-URDU-2026-12-18.md
handover/SCOPE-A-BASE-TO-REMOTE-DIFF-2026-12-18.txt
handover/SCOPE-A-FILE-CLASSIFICATION-2026-12-18.tsv
handover/SCOPE-A-HUNK-REVIEW-2026-12-18.tsv
handover/SCOPE-A-LOCAL-WORK-NOT-IN-REMOTE-2026-12-18.tsv
handover/SCOPE-A-LOCAL-WORK-NOT-IN-REMOTE-ONLY-2026-12-18.tsv
handover/SCOPE-A-ORIGINAL-DIRTY-SNAPSHOT-2026-12-18/README.txt
handover/SCOPE-A-ORIGINAL-DIRTY-SNAPSHOT-2026-12-18/SHA256SUMS.txt
handover/SCOPE-A-ORIGINAL-DIRTY-SNAPSHOT-2026-12-18/index.json
handover/SCOPE-A-ORIGINAL-DIRTY-SNAPSHOT-2026-12-18/pre-change-status.txt
handover/SCOPE-A-OVERLAP-REPORT-2026-12-18.md
handover/SCOPE-A-POST-SNAPSHOT-PATHS-2026-12-18.tsv
handover/SCOPE-A-PREEXISTING-DIRTY-FILES-2026-12-18.txt
```

Relative to `main`, the 64 data-only paths are the 46 above plus these 18:

```text
docs/COMPLETE-STEP-BY-STEP-GUIDELINE.html
docs/OWNER-REQUEST-AND-HANDOVER-2026-12-18.md
docs/handover/PROJECT-ALPHA-DELETE.md
dotnet/Area11.Core/Data/Migrations/072_physical_audit.sql
dotnet/Area11.Core/Models/PhysicalAuditLayoutRules.cs
dotnet/Area11.Core/Models/PhysicalAuditLocationLabels.cs
dotnet/Area11.Core/Models/PhysicalAuditModels.cs
dotnet/Area11.Core/Services/PhysicalAuditService.Read.cs
dotnet/Area11.Core/Services/PhysicalAuditService.Write.cs
dotnet/Area11.Core/Services/PhysicalAuditService.cs
dotnet/Area11.Desktop/ViewModels/PhysicalAuditViewModel.Counting.cs
dotnet/Area11.Desktop/ViewModels/PhysicalAuditViewModel.Navigation.cs
dotnet/Area11.Desktop/ViewModels/PhysicalAuditViewModel.cs
dotnet/Area11.Desktop/Views/PhysicalAuditView.xaml
dotnet/Area11.Desktop/Views/PhysicalAuditView.xaml.cs
dotnet/Area11.Tests/PhysicalAuditTests.cs
handover/OWNER-REQUEST-AND-HANDOVER-2026-12-18.md
tools/WindowsPrintSmoke/PhysicalAuditSmoke.cs
```

The earlier ZIP and data clone had the same 595 paths; 587 were byte-identical and eight differed only by CRLF/LF line endings. That comparison does not establish that the dirty local implementation is approved for integration.

## 4. Included change and preserved files

The clean integration change is limited to:

1. `dotnet/Area11.Core/Data/Migrations/077_location_lineage_compat.sql` — new migration containing only the unique legacy `stock_batch_locations` table and its two indexes.
2. `dotnet/Area11.Core/Data/MigrationRunner.cs` — guarded lineage detection, non-destructive compatibility backfill, and only the two missing local-lineage batch-stock/active safety triggers.
3. `docs/HANDOFF.md` — this record.

The runner retains the existing narrow `067_held_cart_doctor_attribution` repair and the remote Part 5 open-run baseline backfill. It also rechecks the lineage under each pending migration's write transaction so a concurrent lineage change is refused rather than guessed.

Behavior by lineage:

- **Fresh install:** remote `900/901` provide the canonical location schema. `077` creates only the legacy compatibility table; no local `073/074` schema is replayed.
- **Remote-lineage database:** existing remote rows and objects are preserved. Only pending additive work, including `077`, is applied.
- **Local-lineage database:** a complete local `074` ledger/schema is required. Local original migration IDs and overlapping remote `900/901` are not replayed. Missing legacy pairs are inserted without updating an existing current assignment. Local owner-named history/assignment triggers are retained; overlapping remote-named copies are not recreated. Only the missing batch-stock and batch-active guards are added, with `trg_local_lineage_*` names so an existing remote-named trigger is treated as mixed schema rather than silently reused.
- Partial local ledgers, mixed local/remote ledgers, incomplete local schemas, and remote-specific objects coexisting with a local `074` ledger are refused for isolated review instead of being guessed about.

The original local files remain preserved, byte-for-byte, in the dirty checkout:

- `dotnet/Area11.Core/Data/Migrations/073_stock_batch_locations.sql` — SHA-256 `2274434a38c6ba3d0a49e22de7bae5da6f8002ab2ee7ef3788072a81c3247c19`.
- `dotnet/Area11.Core/Data/Migrations/074_owner_location_naming.sql` — SHA-256 `60d24547bc2d8cb73bdddb2fc2dacb79e3295c845360445becabaed1e3723deb`.

They are deliberately not copied into the clean active migration folder as duplicate migrations. Their unique compatibility behavior is represented by `077` and the guarded runner instead.

The following remote files were verified unchanged by SHA-256 before and after the candidate work:

- `073_audit_layout_popup.sql` — `a676aacb21dc127b4fb91112310a6884eb047cfdd25b8ab78b4f212442b89cea`
- `074_part4_stock_operations.sql` — `adc2f652bf98582c1a1b6f38d667415dd2803d91863d0c1c95a07f06bab2ec63`
- `075_part5_stock_locations.sql` — `846fe199b30362b39a63fe7932beef482380396df262eeeb7a11630fe22f1b98`
- `900_part1_locations.sql` — `ae2247efbc2a0d83def44542811be0afcfad48bde2a7f9f63cbf6c43edbdd0d2`
- `901_product_locations.sql` — `7dda2b48bcb527f560cb7f0028ba515b78055d19e1252b6ffd2cea93bfb1b514`

## 5. Synthetic tests and available checks

A temporary Python SQLite 3.40.1 harness created only dummy data. For the local compatibility path it extracted and executed the actual verbatim SQL strings from the candidate `MigrationRunner.cs`, rather than a second hand-written copy.

| Scenario | Result |
|---|---|
| New install | 79 migrations applied; immediate rerun applied 0; `PRAGMA integrity_check=ok`. |
| Remote-lineage upgrade | Only `077` was pending; rerun applied 0; existing location rows and non-legacy remote objects were unchanged; integrity `ok`. |
| Local-lineage upgrade | Remote `073/074/075/076` plus `077` applied (5); `900/901` skipped; rerun applied 0. Existing assignment `2` was not overwritten by legacy value `3`; a missing legacy pair was inserted; batch guards were present; overlapping remote history/assignment triggers were not recreated; integrity `ok`. |
| Mixed ledger refusal | Refused before pending migrations; no `077` ledger row or layout `sort_order` was added. |
| Mixed remote-object refusal | A remote-named checkpoint trigger without a matching remote ledger was refused before pending migrations. |
| Partial local ledger refusal | `073` without `074` was refused before pending migrations. |
| Protected-file checks | Local original and five remote migration hashes remained unchanged. |

Additional static validation passed with the real tree-sitter C# grammar: 711 C# files parsed with zero error nodes, and `tools/check_repo.py` reported `OK - 176 checks, no problems`. This is a static check, not a compile or runtime test.

`dotnet`, MSBuild, Mono, and C# compilers are not installed in this environment. `dotnet build` and `dotnet test` therefore could not run; no xUnit, WPF, installer, Windows, or real-shop acceptance result is claimed.

## 6. Exclusions and reasons

- The data repository's audit/ZIP metadata, redaction files, mockups, Dropbox staging files, handover snapshots, and old review patches were excluded; they are review artifacts, not fresh application changes.
- The local location service/UI files listed in the comparison were not wholesale copied. They overlap different remote architectures and were already identified in the preserved mixed-work review as requiring file-by-file decisions.
- No old local file was used to overwrite a newer remote file. No remote migration was renamed, renumbered, or edited.
- No real customer data or database backup was included in the integration.

## 7. Remaining work and exact requests

1. **Actual lineage is still unknown.** The owner selected “no database copy” for this pass. To establish whether local `073/074` ran on a real database, provide an authorized isolated copy's **exact filename**, or a read-only `_migrations` result for `073_stock_batch_locations`, `074_owner_location_naming`, `900_part1_locations`, and `901_product_locations`. Do not send or open the live shop database for this review.
2. Run `dotnet build` and `dotnet test` on a Windows machine with the .NET SDK, followed by the WPF small/large-screen and printer checks. Any real-data rehearsal must use a proper backup copy in an isolated VM/spare PC, never the live shop folder.
3. If the excluded local location implementation is to be reviewed separately, request/review these exact filenames individually: `PhysicalAuditLocationModels.cs`, `ProductCatalogModels.cs`, `PhysicalAuditService.Names.cs`, `ProductService.Catalog.cs`, `ProductService.Close.cs`, `StockLocationService.cs`, `ProductLocationsViewModel.cs`, `ProductLocationsView.xaml`, `ProductLocationsView.xaml.cs`, and `StockProductRequestTests.cs`.
4. Review the pull request and its existing arena-branch diff before any merge. This agent does not self-merge or force-push.

## 8. Pull-request status

At the initial read-only check, GitHub had no open PR for this head; PRs `#6`–`#11` were merged, despite the platform's `pr_open` note. The pull request for this clean integration is for owner review only; no merge is performed by this handoff.
