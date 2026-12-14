# Version 11 POS — Green Mango / Counter search handoff

## Current source identity

- Branch: `arena/5ed934d6-area11a` (the active branch for this work).
- Release candidate: **Version 11 — Green Mango POS**, visible label `POS Version 11 — Green Mango`.
- Brand: `#0B5D3B` (white-text contrast **7.95:1**); dark `#073F29`; soft `#E7F2EB`.
- The icon, Light-theme default, assembly product/version, installer metadata, launch/test/report banners and generated checklist follow this identity. Area11 executable/install/data paths remain stable. The prior White Rose appearance and app-name defaults resolve to Green Mango in memory; saved settings are not rewritten, and an owner's custom app alias is preserved.

## Counter search behavior

On the POS Counter search box:

1. A truly empty box keeps the results panel closed.
2. Entering one space or `.` opens the full active product catalog in the same order already loaded from the product service.
3. Keep the initial dot and type after it: the dot is treated as the marker, and the rest is searched normally. Both names and numeric/pack terms work without first deleting the dot. A leading space is already trimmed by normal query handling, so typing after it also filters normally.
4. Enter continues to use the exact-barcode action; it receives the normalized query so the marker does not become part of the barcode lookup.
5. The clear button remains visible for a space marker. The catalog is not sorted or re-ranked by the marker path.

Implementation is shared through `PackagingPolicy.ParseCounterSearch`, which returns both whether search is active and the normalized term. `PosViewModel.FilterProducts` distinguishes a truly empty box from an active marker, then walks the existing `_catalog` in order. Normal matching, fuzzy-suggestion labeling, product selection and add-to-cart behavior otherwise remain as before.

## Validation and limits

- `PYTHONPATH=/tmp/area11-python-deps python3 tools/check_repo.py --quiet`: **176 checks passed, no problems**; tree-sitter parsed **612 C# files with 0 errors** and verified the Version 11 identity, generated icon, launch/test/report banners, installer names, XAML and Counter search contract.
- Static test inventory: **4,781 cases**, matching `tools/RUN-TESTS.cmd`; this is a count, **not an executed xUnit result**. No `dotnet` CLI is available.
- `python3 tools/build_rules_matrix.py --check`, `python3 -m compileall -q tools`, and `git diff --check` passed; these are source checks only.
- GitHub Actions Windows validation ran on commit `a2d4ba3` twice: [push run 49202686463](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/49202686463) and [manual run 49202714001](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/49202714001). In both, repository checks, restore and Release build passed; build reported **0 errors / 49 warnings**. The xUnit step **failed** on unrelated existing tests whose cash fixtures had no open shift (the push run reported `PurchaseCreditLimitTests.AFullPaymentByCashOnlineOrCardCanProceedWhenTheSupplierLimitIsAlreadyFull` and `ADeliveryThatCrossesTheSupplierLimitIsBlockedForEveryRole`; the manual run reported `RecoveryReportAccessTests.CustomersOnlyCanReadRecoveryAndSlipButNotReports` and `LaterCollectionDoesNotRewriteOldSlipBalance`). The WPF page-renderer smoke was skipped after xUnit failed. These runs are not a green test-suite result.
- Tracked `test-total.txt` still contains **4,729**, its last value recorded by the double-click runner. It is a generated run result, not the current expected count; it is intentionally not overwritten with a static estimate, and GitHub Actions does not run that local `.cmd` runner. The next Windows `RUN-TESTS.cmd` run will delete and regenerate it.
- This Linux workspace has no local `dotnet`, PowerShell or Inno Setup compiler. No WPF visual/manual acceptance, installer compilation/build, install/upgrade/uninstall test, or shop-PC acceptance is claimed.
- The Dropbox `Version 10 POS.zip` and checksum remain the previously verified Version 10 artifacts; they do not include this work. No Version 11 package or installer has been built or uploaded.

This source branch push is not a release approval or Windows validation.
