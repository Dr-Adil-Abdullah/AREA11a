# Area11 data and location-lineage handoff — 2026-12-18

> **Urdu summary:** public `Dr-Adil-Abdullah/data` repository was opened and reviewed. It is a redacted/staged delivery snapshot, not an unredacted byte-for-byte copy of the dirty checkout. No real shop database was opened or changed. The selected migration approach leaves the remote SQL files unchanged, preserves the local original `073/074` files in the dirty checkout, and puts only the compatibility logic in a new `077` migration plus guarded runner logic. Fresh, remote-lineage, and local-lineage synthetic SQLite scenarios passed. تازہ Windows code-head run میں 5,040 xUnit tests pass ہوئے اور Windows build/smoke steps مکمل ہوئے؛ manual printer/driver اور real-shop checks باقی ہیں. The original dirty checkout remains preserved.

## 1. Scope and safety

- Current session branch: `arena/b6be4952-area11a`.
- Original dirty checkout: `/home/user/AREA11a`, grafted HEAD `2e1146bc08ee36ca56d60ab1b4114cc7e2934b16`.
- Clean integration baseline: remote arena tip `880e8b5a94a370f62b3b80da8d67f6695b2a9557`.
- Pull request: **#12, draft/open, not merged**, base `main`; see section 9 for validation and PR status.
- The original dirty checkout was not reset, cleaned, checked out, stashed, or wholesale overwritten. Its pre-existing changes remain separate from the clean integration commits.
- No real shop database, `ProgramData`, backup, or customer database was opened or modified. All database tests used newly created synthetic databases under temporary directories.
- No self-merge and no force-push are authorized or performed. The pull request is for review, not an automatic merge.

## 2. Public data repository access and sensitive-data review

`https://github.com/Dr-Adil-Abdullah/data` is publicly accessible. A clean Git clone of its default `main` branch was inspected at commit `9c43373f78d63d0d9f313b0ac4a2355f853a40ca` (595 tracked files). ZIP delivery was therefore not needed to open the clone. The earlier fallback ZIP remains at `handover/AREA11a-handoff-2026-12-18.zip`; its SHA-256 is `90871f8f7c997ebfb766325c478ebbdcde665470e5df2a84435f3832fbe1327a`.

The public clone is a **redacted/staged delivery snapshot**, not an unredacted byte-for-byte copy of the original dirty checkout. The verified accounting is:

- `SOURCE-MANIFEST.json` has **599** status entries: **290 modified, 302 untracked, 7 deleted**. It has 592 present entries and seven deleted entries. The current original status has **601** entries (**290 modified, 304 untracked, 7 deleted**); the only two current paths absent from that manifest are `docs/HANDOFF.md` and `handover/AREA11a-handoff-2026-12-18.zip`.
- All **592 present manifest files** still match the manifest's recorded original SHA-256 values; the seven deleted paths remain absent. This verifies preservation of the inspected snapshot, not approval of its contents.
- The manifest has **589 included payload files**, **3 excluded present preservation artifacts**, and **7 deleted-listed paths**. The public clone has **595 files = 589 included payload files + 6 generated metadata files**.
- Relative to the original snapshot, the 589 public payload files comprise **545 raw byte-identical files**, **6 files differing only by CRLF/LF**, and **38 files with normalized content differences**. The 38 are 37 files carrying **78 recorded redactions** plus `HANDOFF.md` with an appended handoff; some redacted files also have line-ending differences. Thus 551 payload files are identical after line-ending normalization.
- The historical ZIP and public clone have the same **595 paths**. **587** are raw byte-identical and **8** differ only by CRLF/LF; all 595 are identical after line-ending normalization.
- `REDACTIONS.json` intentionally records categories and locations, not the redacted values. The three excluded artifacts and seven deleted entries are not in the public payload.

Earlier heuristic scans of the inspected current clone/ZIP and five historical commits (697 blobs) reported no database-like files, container-magic hits, or high-confidence private-key/AWS/GitHub-token/JWT/URL-userinfo signatures. They also produced assignment/name candidates; those are not proof that a real secret or customer record exists, and the scans are not blanket clearance. The earlier masked historical inventory reported 2,252 personal-data-shaped groups and 43 customer/supplier `INSERT`-shaped candidates with values suppressed; reviewed hits were fixtures, documentation examples, hash false positives, or patch metadata rather than confirmed real customer records. That remains a review lead, not confirmation that no customer data exists. Historical raw patches and preservation archives were not proven free of credentials or customer data. No real customer data or database backup is included in the integration.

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

### Whole-file content accounting for PR #12

The following is a content comparison, **not** a safety, authorship, hunk-level review, or approval decision:

- **97** of the 599 source-manifest paths overlap the current 202-file PR diff. Their PR API statuses are **79 modified and 18 added**.
- For those 97 paths, normalized whole-file hashes against the original worktree and the inspected refs give: **10** original = PR = remote arena; **49** original = remote main while PR uses remote arena content; **1** original = remote arena = remote main but PR contains the test-only FEFO correction; and **37** original matching none of base/arena/main/PR.
- **94** of those 97 PR versions equal the remote arena tip. The three exceptions among this overlap are `dotnet/Area11.Core/Data/MigrationRunner.cs`, `dotnet/Area11.Tests/TestData.cs`, and `dotnet/Area11.Tests/ExtraDiscountTests.cs`, which are changed by the new location/fixture commits.
- `docs/HANDOFF.md` is one additional PR path not present in the source manifest. The other **104** PR paths are outside the dirty-status manifest and belong to the existing branch/baseline history, not automatically to the original mixed local work.
- The 37 and 49 groups remain review items. A whole-file hash match does not establish that a hunk is safe or approved; a mismatch does not by itself establish that content is unsafe.

### Whole-file content accounting for PR #12

The following is a content comparison, **not** a safety, authorship, hunk-level review, or approval decision:

- **97** of the 599 source-manifest paths overlap the current 202-file PR diff. Their PR API statuses are **79 modified and 18 added**.
- For those 97 paths, normalized whole-file hashes against the original worktree and the inspected refs give: **10** original = PR = remote arena; **49** original = remote main while PR uses remote arena content; **1** original = remote arena = remote main but PR contains the test-only FEFO correction; and **37** original matching none of base/arena/main/PR.
- **94** of those 97 PR versions equal the remote arena tip. The three exceptions among this overlap are `dotnet/Area11.Core/Data/MigrationRunner.cs`, `dotnet/Area11.Tests/TestData.cs`, and `dotnet/Area11.Tests/ExtraDiscountTests.cs`, which are changed by the new location/fixture commits.
- `docs/HANDOFF.md` is one additional PR path not present in the source manifest. The other **104** PR paths are outside the dirty-status manifest and belong to the existing branch/baseline history, not automatically to the original mixed local work.
- The 37 and 49 groups remain review items. A whole-file hash match does not establish that a hunk is safe or approved; a mismatch does not by itself establish that content is unsafe.

## 4. Included change and preserved files

The cumulative change on top of remote arena tip `880e8b5a94a370f62b3b80da8d67f6695b2a9557` covers six files:

1. `dotnet/Area11.Core/Data/Migrations/077_location_lineage_compat.sql` — new migration containing only the unique legacy `stock_batch_locations` table and its two indexes.
2. `dotnet/Area11.Core/Data/MigrationRunner.cs` — guarded lineage detection, non-destructive compatibility backfill, and only the two missing local-lineage batch-stock/active safety triggers.
3. `docs/HANDOFF.md` — this record.
4. `dotnet/Area11.Tests/TestData.cs` — the shared default expiry fixture is moved from the time-sensitive `2027-06-30`/`2027-06` pair to `2099-12-31`/`2099-12` so clean-stock tests do not enter the inclusive supplier-return alert window.
5. `dotnet/Area11.Tests/BatchReadVisibilityTests.cs` — the assertion uses `TestData.DefaultExpiryDate` instead of duplicating the old fixed date.
6. `dotnet/Area11.Tests/ExtraDiscountTests.cs` — the FEFO fixture derives the expensive batch's expiry one year after the shared default, preserving the test's intended cheap-default-first/expensive-second ordering.

Commit `74cf8449` contained items 1–3. Commit `4c6f9fcc` contained only items 4–5. Commit `00f343b9` contained only item 6 after the intermediate Windows run exposed that FEFO ordering assumption. The full PR also contains the pre-existing arena-branch history; it is not a three-file, five-file, or six-file PR relative to `main`.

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


The fixture correction does **not** change production `AlertService` code or remove the inclusive supplier-return window.


The fixture correction does **not** change production `AlertService` code or remove the inclusive supplier-return window.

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

Additional static validation passed after the fixture corrections with the real tree-sitter C# grammar: **711 C# files parsed with zero error nodes**, and `tools/check_repo.py` reported **OK — 176 checks, no problems**. This is a static check, not a compile or runtime test.

### Windows CI results

- Historical run `53133668462`, job `164535600526`, belonged to old head `74cf8449`. Restore and Release build succeeded, but xUnit executed **5,040** tests: **5,037 passed and 3 failed**. The failures were `AlertTests.CleanStock_RaisesNothing`, `AlertKindTests.AFullShelf_RaisesNoLowStockLine`, and `ProvisionalTests.ARushReturn_RaisesAnAlert_ThatTurnsAmberWhenTheBillArrives`; WPF smoke was skipped after that failure. The shared fixed expiry was diagnosed as entering the inclusive supplier-return alert window.
- Intermediate run `53135418401`, job `164541060544`, belonged to head `4c6f9fcc`. Restore, Release build, repository checks, launcher, and settings-isolation steps succeeded. xUnit executed **5,040** tests: **5,039 passed and 1 failed**. The remaining failure was `ExtraDiscountTests.ExtraCannotTakeFinalBillBelowActualCostEvenForOwner`: changing the shared default expiry to 2099 reversed the test's assumed FEFO order against its hard-coded 2028 expensive batch. WPF and Physical Audit smoke steps were skipped after the xUnit failure. Commit `00f343b9` corrects only that test fixture's derived later expiry; production sale/cost-guard code was not changed.
- Code-head run `53136538869`, job `164544558160`, belongs to head `00f343b9`: **succeeded — restore, Release build, repository checks, launcher/settings isolation, and xUnit all passed: 5,040 executed, 5,040 passed, 0 failed. WPF renderer smoke and Physical Audit isolated-database smoke also passed. Existing nullable compiler warnings and the Node.js deprecation warning remain; this is not printer/driver, installer, manual small/large-screen, or real-shop acceptance.** A later documentation-only commit does not change these code/test files; the PR checks for the final head remain authoritative.

Local `dotnet`, MSBuild, Mono, and C# compilers are not installed in this environment. That does **not** mean Windows build/tests were unavailable: the GitHub Windows jobs performed restore, Release build, xUnit, and the later smoke steps according to the results above. A renderer smoke test is not a printer/driver, installer, small/large-screen manual, or real-shop acceptance test.

## 6. Exclusions and reasons

- Excluded present preservation artifacts (not copied into the public payload or integration):
  - `dropbox/tracked-changes.patch`
  - `handover/SCOPE-A-ORIGINAL-DIRTY-SNAPSHOT-2026-12-18/dirty-files.tar.gz`
  - `handover/SCOPE-A-ORIGINAL-DIRTY-SNAPSHOT-2026-12-18/tracked.patch`
- The seven deleted status entries remain deleted and are listed in `DELETED-FILES.txt`: `designs/docs-layout-review/01-home-wide.png`, `02-home-small.png`, `03-fields-wide.png`, `04-fields-small.png`, `05-article-wide.png`, `06-article-small-overlay.png`, and `reference.jpg`.
- The data repository's audit/ZIP metadata, redaction files, mockups, Dropbox staging files, handover snapshots, and old review patches are reference material, not fresh application changes. Excluding them does not delete or modify the original files.
- The local location service/UI files listed in the comparison were not wholesale copied. They overlap different remote architectures and require file-by-file and hunk-level decisions.
- No old local file was used to overwrite a newer remote file. No remote migration was renamed, renumbered, or edited. No real customer data or database backup was included in the integration.

## 7. Verified Backup/Delete register

The complete verified register is reproduced below from `docs/handover/PROJECT-ALPHA-DELETE.md`. Both inspected copies are byte-identical with SHA-256 `0a2664b4a1ad1838bce8e5e1a626185375035c340e69f38f821f5f6f3cd0cf00`. It contains **92 numbered owner decisions (1–92)** and **five separate agent rules**. The claimed total of **96** is not verified; no additional four decisions are inferred. If a different 96-decision source was intended, please provide its exact filename.

These are recorded owner requirements/handover text, not proof that backup, restore, or Delete All Data is implemented or approved for execution. The source describes a plan-stage state; this pass did not run backup, restore, delete, or real-shop operations.

### Owner decisions 1–92 (verbatim)

1. Manual، auto، delete سے پہلے اور restore سے پہلے والا backup ایک ہی پورے طریقے سے بنے گا۔
2. Products، stock، batches، expiry، cabinets اور locations شامل ہوں گے۔
3. Customers، suppliers، doctors اور staff شامل ہوں گے۔
4. Sales، purchases، returns، accounts، credit اور advance شامل ہوں گے۔
5. Counts، audit، black box، settings، theme اور colors شامل ہوں گے۔
6. Images، receipts اور drafts شامل ہوں گے۔
7. صرف database یا صرف photos والا backup مکمل نہیں کہلائے گا۔
8. Custom backup location app کے folder سے باہر ہوگی۔
9. نام میں date، shop، owner کا رکھا نام، shop code اور backup ID ہوگی۔
10. ایک جیسا نام ہو تو الگ suffix لگے گا، پرانی فائل کبھی overwrite نہیں ہوگی۔
11. نام بدل جائے تو پہچان فائل کے اندر والی ID سے ہوگی۔
12. Desktop، Documents، Downloads اور default folders کا scan صرف امیدوار دکھائے گا۔
13. USB سے restore میں فائل owner خود چنے گا۔
14. غلط shop یا خراب فائل جانچ کے بغیر restore نہیں ہوگی۔
15. App کی طرف سے backup کے size کی کوئی حد نہیں ہوگی۔
16. فائلوں، products یا photos کی تعداد کی کوئی حد نہیں ہوگی، چھ لاکھ بھی ہوں تو app منع نہیں کرے گی۔
17. جگہ، drive، لکھنے کی اجازت اور FAT32 کی 4 GB حد backup شروع ہونے سے پہلے جانچی جائے گی۔
18. اصل مجبوری آئے تو وجہ صاف لکھی آئے گی اور آدھا backup نہیں بنے گا۔
19. بڑی فائل آہستہ آہستہ پڑھی اور لکھی جائے گی، حفاظت والی جانچیں ختم نہیں ہوں گی۔
20. Backup پہلے ادھوری فائل بنے گا، جانچ پوری ہونے پر ہی مکمل کہلائے گا۔
21. Archive، database، schema، گنتی اور file hashes جانچے جائیں گے۔
22. بنی ہوئی فائل دوبارہ پڑھ کر اور کھول کر جانچی جائے گی۔
23. کامیابی پر tick والا popup آئے گا جس میں نام، جگہ، size اور وقت ہوگا۔
24. ناکامی پر cross والا popup وجہ اور اگلے قدم کے ساتھ آئے گا، چپ چاپ ناکامی نہیں ہوگی۔
25. Settings میں tick سے اجازت والا کوئی بھی manual backup بنا سکے گا، cashier اور manager بھی۔
26. Manual backup بناتے وقت owner کا password نہیں مانگا جائے گا۔
27. Backup کا وقت، بنانے والا، جگہ اور قسم black box میں لکھے جائیں گے۔
28. Password یا چابی کبھی black box میں نہیں لکھی جائے گی۔
29. Shop code لمبا اور الگ ہوگا، اصل پہچان backup کے اندر والی ID سے ہوگی۔
30. جس فائل کے بارے میں شک ہو وہ delete نہیں ہوگی، warning آئے گی۔
31. Restore میں پرانا اور نیا data ملایا نہیں جائے گا، پورا backup ویسے کا ویسا آئے گا، black box سمیت۔
32. Restore سے پہلے password یا recovery code سے فائل کی جانچ ہوگی۔
33. Restore میں آخری تصدیق لازم ہوگی، صرف ایک click پر restore نہیں ہوگا۔
34. Restore اور delete کی warning میں data کی گنتی نظر آئے گی۔
35. App میں data ہو تو restore سے پہلے موجودہ حالت کا جانچا ہوا پورا backup لازم ہوگا۔
36. بالکل خالی app میں یہ لازم نہیں ہوگا۔ خالی کا مطلب ہے کوئی product، customer، sale اور owner کے علاوہ کوئی staff نہ ہو۔ Default settings اس سے نہیں روکیں گی۔
37. Database خراب ہو تو خراب فائلیں الگ محفوظ ہوں گی، warning اور تصدیق کے بعد ہی restore ہوگا۔ وہ نقل بھی نہ بن سکے تو restore نہیں ہوگا۔
38. بجلی جائے یا app بند ہو جائے تو آدھی حالت نہیں رہے گی، دوبارہ کھلنے پر کام مکمل ہوگا یا پرانی حالت واپس آئے گی۔
39. Data الگ الگ drive پر ہو سکتا ہے، سارا data ایک ہی drive پر رکھنے کی مجبوری نہیں ہوگی۔
40. نئی app کے setup میں Restore Backup کا راستہ نظر آئے گا۔
41. Restore کے بعد پرانے owner اور staff accounts واپس آئیں گے اور عارضی default نظام ختم ہو جائے گا۔
42. Black box backup والا آئے گا اور اس کے بعد صرف ایک event لکھا جائے گا کہ restore کب ہوا اور کون سا backup لگا۔
43. Restore کے بعد settings، theme اور colors بھی واپس آئیں گے۔
44. پرانے backups محفوظ رہیں گے، چپ چاپ delete یا کمزور نہیں کیے جائیں گے۔
45. پرانے طریقے کی فائل نئے طریقے میں owner کی اجازت سے آئے گی اور پہلے جانچا ہوا backup ہوگا۔
46. تبدیلی ناکام ہو تو اصل فائل محفوظ رہے گی اور owner کو رپورٹ ملے گی۔
47. پرانا یا جانچا نہ ہوا format چپ چاپ قبول نہیں ہوگا، اس کا الگ صاف راستہ ہوگا۔
48. Main owner صرف ایک ہوگا، اس کا نام نہیں ہوگا، وہ password سے داخل ہوگا اور اس کی پہچان پکی ID سے ہوگی۔
49. Owner والے اصول صرف screen پر نہیں، اندر کے نظام میں بھی لاگو ہوں گے۔
50. جو main owner نہیں، اسے delete سے screen پر بھی روکا جائے گا اور اندر سے بھی۔
51. Backup اسی password سے کھلے گا جو backup بننے کے وقت main owner کا تھا۔
52. Recovery code owner خود بنائے گا۔
53. تین دفعہ غلط password لگے تو recovery code والا خانہ آئے گا۔ Backup اور restore میں کوششوں کی حد نہیں ہوگی۔
54. داخل ہونے یعنی login کی روک الگ رہے گی اور owner کی اجازت کے بغیر کمزور نہیں ہوگی۔
55. Password یا code بدلنے سے پرانے backups بدلے نہیں جائیں گے۔
56. Recovery code ہٹا دیا جائے تو نئے backups میں وہ شامل نہیں ہوگا۔
57. Delete All Data صرف main owner کر سکے گا۔
58. Delete سے پہلے تازہ اور جانچا ہوا backup app کے folder سے باہر لازم ہوگا۔ اندر پڑا backup کافی نہیں ہوگا۔
59. Delete کے لیے Delete ALL Data لکھنا اور owner کا password لگانا لازم ہوگا۔
60. صرف اسی computer اور shop کی پکی جگہیں مٹیں گی، باہر پڑے backups نہیں مٹیں گے۔
61. App کے اندر پرانے backups کی فہرست اور انہیں باہر لے جانے کا راستہ ہوگا۔
62. جس جگہ کے بارے میں پکا پتہ نہ ہو کہ اسی shop کی ہے، وہاں delete سے انکار ہوگا۔
63. خودکار backup کا وقت آ جائے تو app کھلنے کے 5 سے 10 منٹ کے اندر شروع ہوگا، owner موجود ہو یا نہ ہو۔
64. مقررہ وقت سے پہلے app کھلے تو backup مقررہ وقت پر ہوگا۔ وقت گزر چکا ہو اور آج کا backup نہ ہوا ہو تو app کھلنے کے 5 سے 10 منٹ بعد ہوگا۔
65. خودکار backup کا وقت اور default جگہ Settings میں چنی جائے گی۔
66. خودکار backup نہ ہو سکے تو سرخ نشان اور اطلاع آئے گی، چپ چاپ دوسری جگہ نہیں بنے گا۔
67. خودکار backup ایک ہی وقت میں دو دفعہ نہیں چلے گا۔
68. Backup صرف main owner کے password یا recovery code سے کھلے گا۔ Windows account یا DPAPI اکیلا کافی نہیں ہوگا۔
69. خودکار backup owner کی غیر موجودگی میں public key سے بنے گا۔
70. کھولنے والی private key کھلی حالت میں کبھی محفوظ نہیں ہوگی۔
71. ہر backup کے لیے نئی بے ترتیب چابی بنے گی۔
72. Password اور recovery code سے بند لفافے ہر نئے backup کے اندر ہوں گے۔
73. بند لفافوں کا نمونہ بند ہی رہے گا اور DPAPI سے نہیں کھلے گا۔ وہ گم یا خراب ہو تو خودکار backup رکے گا اور cross والا popup آئے گا۔ ایسا backup کبھی نہیں بنے گا جو بعد میں کھلے ہی نہ۔
74. Password بدلے، recovery code بدلے یا ہٹایا جائے تو نئی چابیوں کا جوڑا بنے گا۔
75. پرانا password یا پرانا code صرف پرانے backups کھولے گا، نئے نہیں، چاہے پرانے backup سے پرانی چابی نکل آئے۔
76. چابی بدلنے کا dummy test لازم ہوگا۔
77. تالا لگانے والی public key app کے پاس ہوگی اور کھولنے والی private key بند لفافوں میں ہوگی۔
78. Password اور recovery code دونوں بھول جائیں تو کوئی تیسرا راستہ نہیں ہوگا۔
79. چوری شدہ backup پر بار بار code آزمانا مشکل اور سست بنایا جائے گا۔ اس سے app کتنی سست ہوگی، ناپ کر پہلے بتایا جائے گا۔
80. Default یا recovery password بدلے بغیر shift اور لین دین شروع نہیں ہوگا۔ Setup میں Restore Backup اس سے الگ ہوگا۔
81. Recovery code سے restore کے بعد نیا main owner password رکھنا لازم ہوگا۔
82. Delete کے بعد محفوظ passwords اور چابیاں صاف ہوں گی اور نئے shop code اور چابیاں بنیں گی۔
83. Settings میں Auto Backup اسی tab میں ہوگا۔
84. Backup اور restore میں فیصد، bar اور اندازے کا باقی وقت نظر آئے گا۔
85. Backup کے دوران sale والی screen بند نہیں ہوگی اور آدھی فروخت محفوظ رہے گی۔ Sale، product اور cart کا کام آخر میں آئے گا۔
86. پہلے رفتار ناپی جائے گی۔ App بہت سست ہوتی ہو تو رک کر owner کو بتایا جائے گا۔
87. Recovery code کم از کم 6 حرف یا ہندسوں کا ہوگا اور ان میں کم از کم ایک حرف لازم ہوگا۔ 12 صرف مشورہ ہوگا، مجبوری نہیں۔
88. ہر manual اور خودکار backup کی کامیابی پر tick اور ناکامی پر cross والا popup لازم ہوگا۔
89. ہر shop کی آخری 3 خودکار نقلیں رہیں گی۔ چوتھی تب مٹے گی جب نئی بن کر جانچ میں پوری اتر جائے۔ Manual، delete سے پہلے، restore سے پہلے اور USB والے backups اس اصول میں نہیں مٹیں گے۔
90. Factory recovery word ختم ہوگا اور یہ تبدیلی پرانے نظام سے نئے نظام میں آنے کے ساتھ ہوگی۔
91. صرف پکی پہچان والی خودکار فائل ہی مٹے گی، شک ہو تو فائل رہے گی اور warning آئے گی۔
92. Recovery صرف اسی computer پر ہوگی، Google یا cloud سے recovery نہیں ہوگی۔

### Five separate agent rules (verbatim)

1. رپورٹ اردو رسم الخط میں، آسان لفظوں میں اور نمبروں میں ہو۔
2. اہم فیصلہ خود نہ کرے، وجہ سمیت ساری طرفیں بتائے، فیصلہ owner کرے گا۔
3. Owner کے شروع کریں کہنے سے پہلے code، test، backup، restore یا delete نہ چلائے۔
4. Test صرف dummy data پر ہو۔
5. جو سوال اوپر کے فیصلوں میں طے ہو چکا ہے، وہ دوبارہ نہ پوچھے۔

## 8. Remaining work and exact requests

1. **Actual lineage is still unknown.** The owner selected “no database copy” for this pass. To establish whether local `073/074` ran on a real database, provide an authorized isolated copy's **exact filename**, or a read-only `_migrations` result for `073_stock_batch_locations`, `074_owner_location_naming`, `900_part1_locations`, and `901_product_locations`. Do not send or open the live shop database for this review.
2. The full **202-file existing arena diff** has not had a complete security/runtime/hunk review in this pass. The whole-file accounting above is only a comparison; the 37 local-only and 49 main/arena-difference overlap groups still require explicit review before any integration decision.
3. Run the remaining Windows manual checks on the owner's machine: small/large-screen WPF behavior, printer/driver checks, installer checks, and any authorized real-data rehearsal. A real-data rehearsal must use a proper backup copy in an isolated VM/spare PC, never the live shop folder.
4. The two Purchase behaviours remain **Next-only** and were not implemented by this pass: the old-expiry warning and the supplier-overpayment refund/advance choice. Do not start their code in this branch without a new owner instruction.
5. If the excluded local location implementation is to be reviewed separately, request/review these exact filenames individually: `PhysicalAuditLocationModels.cs`, `ProductCatalogModels.cs`, `PhysicalAuditService.Names.cs`, `ProductService.Catalog.cs`, `ProductService.Close.cs`, `StockLocationService.cs`, `ProductLocationsViewModel.cs`, `ProductLocationsView.xaml`, `ProductLocationsView.xaml.cs`, and `StockProductRequestTests.cs`.
6. Review PR #12 and its existing arena-branch diff before any merge. This agent does not self-merge or force-push.

## 9. Pull-request status

- PR: **#12 — https://github.com/Dr-Adil-Abdullah/AREA11a/pull/12**
- State: **draft/open/not merged**; base `main`; head: the current PR #12 head (documentation commit on top of code head `00f343b9…`).
- Full diff against the `main` merge base: **at code head `00f343b9`: 202 files, 26,348 additions and 379 line-deletions; the documentation refresh changes line totals, so see PR #12 for the current totals**.
- Changes since remote arena tip `880e8b5a`: **at code head `00f343b9`: 6 files, 398 insertions and 8 deletions; the documentation refresh may change line totals**.
- Windows validation for code head `00f343b9` is reported in section 5; any later documentation-only commit leaves those code/test files unchanged.
- The original dirty `/home/user/AREA11a` mixed work remains outside the clean integration commits and is not approved by this handoff.
