# Alerts: کام اور جانچ کا ریکارڈ

**مقصد:** مالک کی ہدایت کے مطابق دونوں notification bells میں live notification/count کی منطق درست کرنا۔ Alerts کے دوسرے مسائل خود سے حل نہیں کرنے؛ پہلے مالک کو رپورٹ کرنا ہے۔

## موجودہ حصہ — bell counts کی تازہ کاری

- **تشخیص:** `ShellWindow.xaml` میں دونوں بٹن پہلے ہی موجود تھے: `InformationBell` → `InformationCount` اور سرخ `Bell` → `UrgentCount`۔ `AlertReport` live rows سے دونوں گنتیاں نکالتا ہے، اور `ShellViewModel.RefreshAlerts()` ان کی property notifications بھیجتا ہے۔
- **اصل خرابی:** shell کا 30-second session timer پہلے صرف تب `RefreshAlerts()` چلاتا تھا جب کوئی snooze ختم ہو رہا ہو۔ اس لیے Counter/stock/shift کی تبدیلی کے بعد، اگر صارف اسی صفحے پر رہتا، تو bell badge پچھلا عدد دکھاتا رہتا—کسی navigation یا اگلے متعلقہ event تک۔
- **تبدیلی:** `dotnet/Area11.Desktop/ViewModels/ShellViewModel.cs` میں اب ہر session tick پر `RefreshAlerts()` چلتا ہے۔ snooze ختم ہونے پر Alerts board دوبارہ load کرنے کی پرانی شرط برقرار ہے۔ اس طرح badge اگلی 30-second refresh میں نئے live counts لے سکتا ہے؛ یہ فوری/real-time notification ہونے کا دعویٰ نہیں۔
- **موجودہ alert data/count logic میں تبدیلی نہیں کی:** `AlertReport`، classification، database schema، bell bindings اور Alerts board کے دوسرے اعمال نہیں بدلے۔

## اضافی مشاہدات — فیصلہ مالک کا

1. منصوبہ فائل `ROMAN-2-PLAN-ANALYSIS-URDU.md` میں دو bells کو “پیسہ/پرمیشن” اور “اسٹاک/ایکسپائری” کے لحاظ سے تقسیم کرنے کا ذکر ہے؛ موجودہ UI/model انہیں “Urgent” اور “Information” کے مطابق تقسیم کرتے ہیں۔ مثال کے طور پر `expired` alert سرخ severity رکھنے کے باوجود Information count میں جاتا ہے۔ یہ موجودہ scope میں تبدیل نہیں کیا گیا؛ اگر منصوبے والا مطلب حتمی ہے تو اگلے portion میں مالک سے تصدیق درکار ہے۔
2. `AlertService.Report()` exception پر log لکھ کر خالی report لوٹاتا ہے۔ اگر refresh کے بعد بھی PC پر دونوں counts صفر رہیں تو application log میں `The alert board could not be built.` دیکھنا مفید ہوگا؛ اس fallback/DB مسئلے کو اس حصہ میں تبدیل نہیں کیا گیا۔

## ہلکی جانچ

- `python3 tools/check_repo.py` — **PASS**: 175 static checks؛ XML/XAML bindings اور C# brace-balance checks درست۔ اس نے 4,695 xUnit cases کی متوقع تعداد کی تصدیق کی، انہیں چلایا نہیں۔
- Focused Python source assertions — **PASS**: دو الگ bell buttons، ان کے command/count bindings، model count formulas، ہر session tick پر refresh، اور موجودہ count regression fact کی موجودگی verify کی۔ یہ source-level جانچ ہے، runtime نہیں۔
- `.NET` CLI / `msbuild` / `csc` دستیاب نہیں ملے؛ اس لیے build اور xUnit runtime tests **نہیں چلائے گئے**۔ Windows/WPF پر عملی bell refresh کی تصدیق باقی ہے۔
- `RomanVAlertTests.BadgeCountsAreLiveLinesNotFoldedQuantitiesOrDismissalRights` موجودہ urgent/information count classification کو کور کرتا ہے؛ یہ timer/UI refresh کا runtime test نہیں ہے۔

## پہلا local alert review checkpoint — 2026-11-30 (تاریخی snapshot؛ تازہ حالت نیچے)

- موجودہ worktree میں alert identity/local-state تبدیلیوں کے source review میں دو display/safety خلا ملے۔ مخلوط expiry-family میں (کم از کم ایک expired batch اور ایک near batch) cashier near-batch key سے light reminder door چلا کر پورا product family snooze کر سکتا تھا۔ `AlertService.SnoozeExpiryBatch` اب light reminder door سے `expiry_soon` انتخاب کو تب رد کرتا ہے جب اسی product کا کوئی فعال expired batch ہو؛ مجاز reason-required path پھر بھی منتخب batch کے ذریعے family snooze کر سکتا ہے۔ `ExpirySnoozeTests` میں bypass کی ممانعت اور مجاز route دونوں pinned ہیں۔ مزید، `shift_left_open` کا raw type key عنوان میں دکھ رہا تھا؛ `AlertItem.TypeLabel` اور موجودہ kind-label test اب اسے "Drawer left unattended" کہتے ہیں۔ اس checkpoint میں `supplier_cutoff` کی batch-level key برقرار تھی؛ موجودہ product-scoped تبدیلی اس تاریخی فیصلے کو supersede کرتی ہے اور نیچے درج ہے۔ Review میں ایک access leak بھی ملا: live `Report(viewer)` نے `shift_left_open` کو cashier سے چھپایا، مگر الگ `Ended()` reader اسے واپس دکھاتا تھا۔ `Ended(viewer)` اب اسی owner/manager حد کو نافذ کرتا ہے، Desktop viewer بھیجتا ہے، اور ختم شدہ row کا title/label نام دار ہے؛ موجودہ permission test یہی حد pin کرتا ہے۔ یہ source fixes ہیں، ابھی runtime-validated نہیں۔
- اس checkpoint پر `git diff --check` اور `PYTHONPATH=/tmp/area11-tree-sitter python3 tools/check_repo.py` کامیاب ہوئے: **175 static checks، 597 C# files پر brace-balance check، runner expectation 4708 اور counted cases 4708**۔ یہ build/xUnit یا حقیقی C# grammar proof نہیں۔
- پرانی **4695** گنتی اصل v0.175.0 publication/CI کا historical نتیجہ ہے؛ اس پہلے local checkpoint پر runner کا expected count **4708** تھا۔ موجودہ worktree count اب نیچے کے تازہ checkpoint میں درج **4717** ہے؛ `docs/VERSIONS.md` کی original publication row نہیں بدلی۔
- اس پہلے checkpoint پر `dotnet`/Windows toolchain دستیاب نہیں تھا، اس لیے C# compilation، xUnit runtime اور WPF/Windows قبولیت باقی تھی؛ historical-key review بھی اس وقت pending تھی۔ تازہ migration/supplier-collision assessment اور موجودہ باقی validation نیچے دی گئی ہے۔

## محفوظ رکھے گئے غیر متعلقہ کام اور push کی حالت

- شروع میں مقامی branch `arena/5ed934d6-area11a`، `HEAD=a9145490af02631d1d296124ea6aad1f377f4dea` تھی؛ fetched `origin/arena/5ed934d6-area11a` (`81fa240b12bd754f94c325463aeb40474fe18ab1`) اس سے 216 commits آگے تھی۔ تقابل سے تصدیق ہوئی کہ باقی remote فائلیں worktree میں موجودہ remote مواد سے ملتی تھیں، سوائے ذیل کے محفوظ مقامی فرقوں کے۔
- اسی موجودہ branch کو remote tip تک **fast-forward** کیا؛ worktree files تبدیل نہیں کی گئیں۔ fast-forward کے بعد baseline `81fa240b12bd754f94c325463aeb40474fe18ab1` تھا۔
- تین غیر متعلقہ docs میں مقامی فرق اور ایک غائب wheel file کو محفوظ رکھا؛ انہیں stage/restore نہیں کیا۔ fix commit میں صرف `ShellViewModel.cs` اور یہ worklog شامل تھے۔
- fix اور worklog کی پہلی نقل commit `8126af2` (`fix alerts bell counts refresh on session tick`) میں اسی branch پر commit اور push ہوئے؛ `git push origin arena/5ed934d6-area11a` کامیاب ہوا۔
- اس push نتیجے کو worklog میں محفوظ کرنے والی docs-only follow-up تبدیلی بھی branch history میں درج ہے؛ کوئی غیر متعلقہ فائل اس کے لیے شامل نہیں کی گئی۔

## تازہ alert continuation اور handoff — 2026-11-30

- موجودہ branch `arena/5ed934d6-area11a`، `HEAD=a9145490af02631d1d296124ea6aad1f377f4dea` ہے۔ worktree پہلے سے وسیع پیمانے پر dirty ہے؛ اسی branch پر رہیں، کوئی unrelated تبدیلی discard/reset نہ کریں۔ اس checkpoint میں stage، commit، push یا release/version تبدیلی نہیں کی گئی۔
- Expired اور near-expiry الگ `type:productId` items ہیں؛ اسی قسم کے batches detail/action choices میں رہتے ہیں، نئی local snooze صرف منتخب type+product پر لکھی جاتی ہے، اور unexpired legacy `expiry:<productId>` snooze expiry تک دونوں split types کو چھپاتی ہے۔ `ExpirySnoozeTests.cs` اب near-snooze سے expired visible اور الگ clean counter پر expired-snooze سے near visible دونوں سمتیں verify کرتا ہے؛ پرانی family compatibility برقرار ہے۔ یہ tests ابھی .NET/xUnit میں run نہیں ہوئے۔
- Stock Take mismatch query صرف counted open Stock Take lines پڑھتی ہے، `ABS(diff_qty_base) > 0.0005` لگاتی ہے، اور ہر product کے qualifying details ایک item میں جوڑتی ہے۔ Alert exact session اور `stock_take_items.id` رکھتا ہے؛ Desktop اسی line کا محفوظ `DiffQtyBase` پڑھ کر threshold دوبارہ verify کرتا ہے، count اور book کو گھٹا کر نہیں۔ Regression coverage میں multi-batch/multi-session navigation، stored diff کی عین boundary، Count کے ذریعے matched recount، Cancel اور Apply شامل ہیں؛ clear count پر بھی alert نہیں رہتا۔ source checker PASS ہے، مگر Windows/UI اور xUnit runtime ابھی باقی ہیں۔
- Supplier cutoff اب product-level item ہے جس کی نئی key `supplier_cutoff:product:<productId>` ہے؛ cutoff میں آنے والے ہر batch کی آخری واپسی تاریخ اور تفصیل item کے اندر رہتی ہے۔ پرانی `supplier_cutoff:<batchId>` dismissal/history key تبدیل نہیں ہوتی۔ Migration 058 کے `supplier_cutoff_batch` markers اصل batch title (یا batch غائب ہونے پر numbered fallback) اور پرانی history محفوظ رکھتے ہیں؛ نئی product row product title لیتی ہے۔ `SplitKey` نئی تین حصوں والی product key پہچانتا ہے اور پرانی دو حصوں والی key بھی سمجھتا ہے۔ SupplierCutoffTests numeric IDs برابر ہونے پر بھی الگ keys، نئی product dismissal، دونوں history titles اور `DismissalId` سے صرف legacy row restore چیک کرتا ہے؛ MigrationTests legacy row preservation کو برقرار رکھتا ہے۔ یہ source changes ہیں، .NET/xUnit run نہیں۔
- پہلے سے درج SQLite smoke نے migrations 001–058 اور legacy-marker/history SQL کی جانچ کی تھی؛ اسے C# test یا application runtime ثبوت نہ سمجھیں۔
- حتمی دستیاب checks: `git diff --check`، `python3 -m py_compile tools/check_repo.py`، `PYTHONPATH=/tmp/area11-tree-sitter python3 tools/check_repo.py` اور `python3 tools/build_rules_matrix.py --check` سب **PASS**؛ static checker کے 175 checks، 598 C# فائلوں کی tree-sitter parse (0 errors)، 58 SQLite migrations اور 4,717 source test cases بمقابلہ `EXPECTED=4717`۔ یہ C# build/xUnit runtime نہیں۔ میزبان Linux ہے اور `dotnet`، `msbuild`، `csc`، `cmd.exe` اور PowerShell دستیاب نہیں؛ اس لیے Core/Desktop build، xUnit، `tools/RUN-TESTS.cmd` اور Windows/WPF/owner-PC قبولیت نہیں چل سکے۔
- `HANDOFF.md`، `AGENTS.md`، `tools/RUN-TESTS.cmd`، `docs/CLOUD-SYNC.md` اور اس worklog کے current references اس checkpoint پر 4,717 expectation اور alert identity contract سے reconciled تھے؛ پرانی 4,708 checkpoint گنتی historical نشان زد تھی۔ `git status` میں 403 entries تھیں۔ یہ سابقہ snapshot تھا؛ اس کے بعد کی کارروائی نیچے درج ہے۔

## بعد کا branch push — 2026-11-30

- سابقہ `a914549` baseline سے مقامی کام `c934cdd` پر commit ہوا؛ fetched remote tip `4d0c261` کو اسی branch میں merge کرکے `4879c5b` بنایا اور کامیابی سے `origin/arena/5ed934d6-area11a` پر push کیا۔ کسی دوسری branch پر switch یا force-push نہیں کیا۔
- اسی pushed state میں partner contacts، migration 059، پانچ active supplier starter places کے portable External IDs، CSV/native XLSX flows اور encrypted backup restore regressions شامل ہیں۔
- تازہ source checks: **175** static checks، **598** C# files tree-sitter سے parse (0 errors)، **4729** counted cases اور `RUN-TESTS.cmd` expectation کا match؛ migration SQL کی SQLite simulation اور `git diff --check` بھی پاس ہوئے۔ .NET build/xUnit اور Windows/WPF runtime validation نہیں چلی، کیونکہ toolchain دستیاب نہیں تھا۔ Release identity v0.175.0 تبدیل نہیں کی۔
- اس نوٹ کے بعد کا بالکل تازہ commit `git rev-parse HEAD` سے اور remote verification `git ls-remote origin refs/heads/arena/5ed934d6-area11a` سے لیں۔
