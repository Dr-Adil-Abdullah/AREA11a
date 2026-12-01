# حصہ ۱ — محفوظ بنیاد اور سابق کھلے ثبوت — نتیجہ اور حدود

## اجازت اور دائرہ

مالک کے «نیکسٹ» پر **صرف حصہ ۱** شروع کیا؛حصہ ۲ یا اس کے بعد کا کوئی حصہ نہیں۔ نسخہ **۰٫۱۶۶٫۰ — بیگونیا** برقرار ہے؛کوئی کوڈ/ورژن/ٹیسٹ/مائیگریشن/گائیڈ فائل نہیں بدلی گئی۔ یہ حصہ جانچ/فہرست/دستاویز ہے؛جانچ کو دوبارہ ڈیزائن سمجھنے کی اجازت نہیں لی گئی۔ مرجع:[۱۶ حصے](REMAINING-16-PORTIONS-URDU.md)،[ہینڈ آف](../HANDOFF.md)،[حالت اور ثبوت](CURRENT-STATUS-AND-EVIDENCE-URDU.md)،[فیصلہ ۱۲۴](OWNER-DECISIONS.md#decision-d-124)۔

## اس ماحول کی حدیں (پردہ پوشی نہیں)

- اس مشین پر نہ ونڈوز ہے نہ مقامی .NET SDK؛ونڈوز ثبوت[اصل گٹ ہب Windows مشین/VM](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46454344106)کےہیں۔ مقامی کلون اتھلی ہے (صرف ایک کمٹ `a914549`)؛جانچا کمٹ `3ca46eb…` مقامی طور پر موجود نہیں،اس لیے «کوڈ بعینہٖ پہلے جیسا ہے» کا دعویٰ نچلے compare سے کیا گیا ہے،مقامی diff سے نہیں۔
- [حالت رپورٹ](CURRENT-STATUS-AND-EVIDENCE-URDU.md#L6) کے فراہم کردہ «آج» ۱۰ نومبر اور گٹ/API ٹائم اسٹمپس ۳۰ نومبر کا فرق بدستور غیرحل شدہ ہے؛تاریخ مٹائی/گھڑی نہیں گئی۔

## محفوظ کوڈ تقابل — جانچا کمٹ بمقابلہ موجودہ

`gh api compare/3ca46eb…a914549` کا نتیجہ:**۲۸ فائلیں،سب `.md`/docs/`.github`/evidence JSON؛`dotnet/**`،`tools/**` اور ورک فلو میں صفر تبدیلی**؛`status: ahead 2 / behind 0`۔ یعنی ۰٫۱۶۶٫۰ جو کوڈ Windows پر جانچا گیا تھا اور جو آپ کے سامنے ہے — ایک ہی کوڈ ہے؛اس کے بعد صرف دستاویز بدلے۔

ذیل کی ۱۲ محفوظ/حساس فائلوں کے مقامی SHA-256 اس دستاویز میں محفوظ کیے (مستقبل کی تقابل جانچ اسی میز سے کر سکتی ہے؛کسی کو نہ بدلیں):

|فائل|SHA-256|
|---|---|
|`dotnet/Area11.Desktop/Views/PosView.xaml`|`630ae0404ecc3ecf062fe8f2b0beba7a88d32e51e1567368ba7b7c3c794f793e`|
|`dotnet/Area11.Desktop/Views/PosView.xaml.cs`|`c9a48197445c572a03d3d558074b0b97badcfb33a74cc7eb40a3f877f978b361`|
|`dotnet/Area11.Desktop/ViewModels/PosViewModel.cs`|`98c091ce8617f20d4de00fee90056c7d0ecf54673987a3993141ef68b4512f41`|
|`dotnet/Area11.Core/Services/WhatsAppService.cs`|`dea41d9022766e37dadbb730709aa90a3f6a70715874bb6b59b13aabb1384960`|
|`dotnet/Area11.Core/Services/SaleService.cs`|`97c371f3fc38cbc7a811e2210ee6b6f8aa3245df78146ee037b711f014080c22`|
|`dotnet/Area11.Core/Services/ReturnService.cs`|`5a2dcb71c4dba8ae67363cdf45b0429d431afe8e8b86987a3b5232ea115933a5`|
|`dotnet/Area11.Core/Services/StockPolicy.cs`|`fa011241dc3b57af972ba3d2a2ecb9e13423b854d53aa993d249ad17961a9992`|
|`dotnet/Area11.Desktop/Views/GuideView.xaml`|`6280b07557df75fe7a20aef23378bbdee67244268b8e5d4cfbde0654f59372cd`|
|`dotnet/Area11.Desktop/Views/GuideView.xaml.cs`|`638f912c01cfb738e5eb21360b63511fd69f280b4f5ec8886f660463ae032abc`|
|`dotnet/Area11.Core/Services/BackupService.cs`|`9ea9be3e56bbca32b4072aa173d300536cb9ef9f60975709af895efde8a2bd7d`|
|`dotnet/Area11.Core/Services/SyncService.cs`|`f097ec59213592683909d280b9d5d84fb9ed5aebd663f2e4459858d7838fc9db`|
|`dotnet/Area11.Core/Services/ShiftService.cs`|`121e0d40efd6cc1f883f64765510a365822c887dd86eb1a03d71ff69114ba142`|

## چار ہدف والے حصوں کی موجودہ حالت

|ہدف|کوڈ/جانچ (خودکار)|عملی قبولیت (انسانی/آلہ)|ثبوت|
|---|---|---|---|
|منتخب قطار Remove|✅ کوڈ مکمل + ۱۸۵ فائل/۴۱۳۱ کیس پھر 4293 کی مرکزی دوڑ؛SelectedItem ہی ہٹتا|⏳ اصل Windows row-click/پوزیشن بٹن کا الگ ثبوت باقی|[PosView.xaml](../dotnet/Area11.Desktop/Views/PosView.xaml#L81)،[طریقہ](../dotnet/Area11.Desktop/ViewModels/PosViewModel.cs#L1141)،[حالت فیصلہ ۲](CURRENT-STATUS-AND-EVIDENCE-URDU.md#L13)|
|بیرونی دستاویز (مدت/انتباہ)|✅ ExternalDocumentTests (حصہ/دن/تبدیلی/مدت لازم)؛۴۲۹۳ PASS میں شامل|⏳ اصل Windows UI/پرنٹ کی عملی قبولیت باقی (منتقلی، انکار کے راستے، اصل کاغذ پر وارننگ)|[تین حصے سطر ۶۴](../dotnet/Area11.Tests/ExternalDocumentTests.cs#L64)،[قواعد](EXTERNAL-DOCUMENTS-PART3-URDU.md#L7)|
|مالی ہسٹری (اجازت بدلتے ہی پرافٹ چھپا)|✅ بندش/وقفہ/بائنڈنگ خودکار ثابت؛ProductHistoryLiveStateTests|⏳ **دوسرے کاؤنٹر** کی عملی قبولیت باقی؛دور کے کمپیوٹر کی خبر ایک سیکنڈ کے وقفے+DB/UI وقت سے آ سکتی ہے — صفر تاخیر نہیں|[بندش/وقفہ](../dotnet/Area11.Desktop/Views/ProductHistoryWindow.xaml.cs#L24)،[وقفہ سطر ۳۵](../dotnet/Area11.Desktop/Views/ProductHistoryWindow.xaml.cs#L35)،[اجازت ٹیسٹ](../dotnet/Area11.Tests/ProductHistoryLiveStateTests.cs#L61)|
|بارہ ونڈوز پرنٹ اعمال|✅ وائرنگ مکمل؛رن 46454344106 میں 4293 PASS؛الگ ۱۱ WPF صفحہ ساز جانچیں کامیاب (صفحہ بندی/متن کا محدود ثبوت)|⏳ اصل تھرمل/A4/PDF ڈرائیور، منسوخی، طویل صفحات، اردو نام، دو کاؤنٹر، اصل کاغذ — سب کھلے|[بارہ اعمال کی فہرست](WINDOWS-DIRECT-PRINT-PART5-CONTINUATION-URDU.md#L14)،[باقی قبولیت](WINDOWS-DIRECT-PRINT-PART5-CONTINUATION-URDU.md#L72)|

**دو کاؤنٹر تجربہ اس رپورٹ میں نہیں ہو سکا** (ایک ہی دستیاب ماحول؛نقل/آلات نہیں) — کھلا ہے،خودکار جانچ اس کا بدل نہیں۔

## ۳۲ انتباہات — مقام وار فہرست (جو محفوظ نقل میں موجود ہے)

[اصل annotations نقل](evidence/print-part5-windows-annotations.json) میں کل ۳۲ اندراجات ہیں:**۱۱ warning + ۲۱ notice**۔ ان میں **CI کی Node.js 20 انتباہ** ہے جو مالک کی ہدایت کے مطابق compiler warnings میں **شامل نہیں** کی جاتی۔

**بلڈ خلاصہ (notices):** `0 Error(s)`،`32 Warning(s)`،`Time Elapsed 00:00:31.91` — یعنی بلڈ نے ۳۲ انتباہات بتائیں۔

**بلڈ کے آخری ۸ سطروں کے tail notices میں ۴ compiler warnings نظر آتی ہیں:**

|مقام|کوڈ|انتباہ|
|---|---|---|
|`dotnet/Area11.Desktop/ViewModels/PurchasesViewModel.cs(837,31)`|CS8601|Possible null reference assignment|
|`dotnet/Area11.Desktop/ViewModels/PurchasesViewModel.cs(838,30)`|CS8601|Possible null reference assignment|
|`dotnet/Area11.Desktop/Views/SaleHistoryView.xaml.cs(26,18)`|CS0108|`CheckAccess()` hides inherited `DispatcherObject.CheckAccess()`|
|`dotnet/Area11.Desktop/Views/ReturnsView.xaml.cs(19,18)`|CS0108|وہی CheckAccess انتباہ|

**Warning سطح کے ۱۰ کوڈ انتباہات (مقام سمیت):**

|مقام|انتباہ|
|---|---|
|`dotnet/Area11.Tests/TransactionPermissionTests.cs:145`|xUnit1031 — بلاکنگ task آپریشن؛async ٹیسٹ میں تبدیل کریں|
|`dotnet/Area11.Tests/TransactionPermissionTests.cs:171`|xUnit1031 — وہی|
|`dotnet/Area11.Tests/TimeCorrectionTests.cs:130`|ممکن null کا dereference|
|`dotnet/Area11.Tests/TimeCorrectionTests.cs:279`|ممکن null کا dereference|
|`dotnet/Area11.Tests/SessionTelemetryOutcomeTests.cs:12`|ممکن null return|
|`dotnet/Area11.Tests/PhotoTests.cs:435`|`Single` کا ممکن null ذریعہ؛`PhotoItem`|
|`dotnet/Area11.Tests/CatalogUnitTests.cs:105`|`Count` کا ممکن null ذریعہ؛`Product`|
|`dotnet/Area11.Core/Services/ImportService.cs:585`|ممکن null کا dereference|
|`dotnet/Area11.Core/Services/TimeCorrectionService.cs:169`|ممکن null assignment|
|`dotnet/Area11.Core/Utils/SingleInstanceGuard.cs:68`|ممکن null کا dereference|

**گنتی صاف:** ۴ (tail notices) + ۱۰ (warning annotations) = **۱۴ compiler warnings مقامی طور پر موجود ہیں**؛۱ CI Node انتباہ (شمار میں نہیں)؛**≈۱۸ compiler warnings کی مقام وار تفصیل محفوظ نقل میں موجود نہیں** — ورک فلو صرف بلڈ کے آخری ۸ سطریں notice کے طور پر echo کرتا ہے اور TRX/مکمل خام آؤٹ پٹ ان API نقلوں میں نہیں؛[اصل رن](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46454344106) کی artifact retention ۱۴ دن تھی۔ باقی ۱۸ اندازے سے پُر **نہیں** کیے گئے۔ اگر مالک چاہے تو اصل لاگ کھول کر ایک بار الگ «وارننگ سنچری» بنائی جا سکتی ہے — اجازت درکار۔

### تازہ رن 46480810277 سے اضافی مقامات (۳۰ نومبر ۲۰۲۶)

اسی (نامکمل) دستاویزی کوڈ پر [دوبارہ dispatched Windows رن 46480810277](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46480810277) (head `be00e72`) میں یہی pattern دہرایا گیا:بلڈ `0 Error(s)`/`32 Warning(s)`/`Time Elapsed 00:00:22.35`؛مرکزی ٹیسٹ `4293 PASS/0 FAIL/0 SKIP (1m42s)`؛۱۱/۱۱ WPF صفحہ ساز جانچیں PASS۔ اس رن کی [محفوظ annotations نقل](evidence/portion-1-windows-annotations.json) (۱۱ warning + ۲۱ notice) میں ۱۰ code warnings میں سے **۸ وہی** ہیں جو اوپر درج ہیں (`SessionTelemetryOutcomeTests:12`, `PhotoTests:435`, `TimeCorrectionTests:130/279`, `CatalogUnitTests:105`, `ImportService:585`, `TimeCorrectionService:169`, `SingleInstanceGuard:68`)؛بلڈ tail notices پھر وہی ۴ دکھاتی ہیں (`PurchasesViewModel:837/838` CS8601،`SaleHistoryView.xaml.cs:26` CS0108،`ReturnsView.xaml.cs:19` CS0108)۔ **بقیہ ۲ analyzer انتباہات رن کے مختصر tail میں الگ آئے:`CatalogUnitTests.cs:185` اور `BookCheckTests.cs:372` — دونوں xUnit2031 (`Where` کے بعد `Assert.Single`؛فلٹرنگ والا اوورلوڈ استعمال کریں)**۔ پچھلے رن کے tail میں اس کے بجائے `TransactionPermissionTests:145/171` (xUnit1031) نظر آئے تھے۔ **کوڈ ایک ہی تھا (صرف دستاویز بدلی)**؛دونوں محفوظ نقلوں کا اتحاد **۱۶ compiler-warning مقامات** دیتا ہے (۸ مشترک + ۲ + ۲ analyzer متبادل + ۴ tail)؛یعنی **≈۱۶ کی تفصیل اب بھی کسی محفوظ نقل میں موجود نہیں**۔ یہ فرق اس بات کا ثبوت ہے کہ محفوظ نقلیں جزوی اور tail-انتخاب والی ہیں؛دونوں رنز میں `32 Warning(s)` کی کل گنتی یکساں ہے — مکمل ۳۲ کی مقام وار فهرست ہمیشہ Windows مشین کے مکمل لاگ میں ہی موجود ہوگی۔

## بندشوں (shutdown/close) کے راستے — مقام وار فہرست

کوئی کوڈ نہیں بدلا؛یہ موجودہ ۰٫۱۶۶٫۰ میں موجود بندش/بندش-بحالی کے سطری راستے ہیں:

|مقام|کام|
|---|---|
|`dotnet/Area11.Desktop/App.xaml.cs:62`|`Shutdown()` — ایپ بند (ابتدائی راستہ)|
|`dotnet/Area11.Desktop/App.xaml.cs:74–76`|`DispatcherUnhandledException`/`AppDomain.UnhandledException`/`SessionEnding` → `IsSystemShutdown = true`|
|`dotnet/Area11.Desktop/App.xaml.cs:151`|`Shutdown(1)` — مہلک داخلہ/سٹارٹ اپ ناکامی (exit code 1)|
|`dotnet/Area11.Desktop/App.xaml.cs:155`|`OnExit` — حتمی صفائی (exit paths کے بعد)|
|`dotnet/Area11.Desktop/App.xaml.cs:186 / :212`|Unhandled exceptions کے ہینڈلر؛کِریش لاگ رجسٹریشن|
|`dotnet/Area11.Desktop/App.xaml.cs:245`|exception path سے `Shutdown()`|
|`dotnet/Area11.Desktop/AppRestart.cs:38`|ایپ دوبارہ شروع کرنے کا `Application.Current?.Shutdown()`|
|`dotnet/Area11.Desktop/Views/LoginWindow.xaml.cs:63–64 / :102`|بندش سے پہلے kiosk/focus-guard؛سسٹم بندش یا AllowClose ہو تو ہی راستہ آزاد|
|`dotnet/Area11.Desktop/Views/ShellWindow.xaml.cs:60 / :110 / :147 / :167 / :228 / :325`|وہی فوکس گارڈ/لاک ڈاؤن پابندی؛چھوٹا ہوا/کم کیا ہوا کھڑکی کا دوبارہ فوکس|
|`dotnet/Area11.Core/Utils/CrashLog.cs` + `dotnet/Area11.Desktop/CrashReporter.cs`|کِریش/بندش کی لاگنگ (CrashLog/CrashReporter)|

**حد:** یہ سطری فہرست ہے،اصل reboot/کنڈ/دکان کی بندش کی قبولیت نہیں — وہ اصل Windows مشین کی قبولیت کے ساتھ (حصہ ۱۳/۱۴) کھلی ہے۔

## اصل 31 بمقابلہ مرتب — مطابقت کا ثبوت جہاں ممکن ہو

اصل پرانی ۳۱ والی فہرست بعینہٖ نہیں ملی (یہ حقیقت برقرار)۔[مرتب ۳۱](CURRENT-STATUS-AND-EVIDENCE-URDU.md#L31) کے ہر ریفرنس کی **مکینیکل جانچ آج کی گئی:۹۴ فائل/سطر حوالہ جات میں سے ۰ غائب اور ۰ غلط سطر نمبر** — یعنی ثبوت جہاں دیا گیا ہے،وہاں فائل اور سطر موجود ہیں؛یہ مرتب فہرست کو «اصل» ثابت نہیں کرتی،صرف یہ ثبوت ہے کہ دیے گئے حوالے درست ہیں۔

## جانچ اور نتائج (اس حصے میں چلائی گئی)

|جانچ|طریقہ|نتیجہ|
|---|---|---|
|کوڈ بعینہٖ پہلے جیسا|`gh api compare 3ca46eb…a914549`|✅ ۲۸ فائلیں،سب دستاویزی؛صفر کوڈ|
|۹۴ سطری حوالے|python اسکرپٹ،`os.path` + سطر گنتی|✅ سب موجود؛۰ غائب/غلط|
|۱۲ فائل SHA-256|`sha256sum` پر Local tree|✅ اوپر جدول؛مستقبل کی جانچ کے لیے معیار|
|اصل ونڈوز سوئٹ اور ریلیز بلڈ|`windows-validation.yml` (workflow_dispatch)|✅ پہلے کاوش ناکام:ریموٹ پر `arena/5ed934d6-area11a` کا ref موجود نہیں تھا (HTTP 422)؛کمٹ `be00e72` پش کے بعد dispatch ہوا → **رن 46480810277 کامیاب** (حوالہ: نیچے «نتیجہ (بعد از رن)»)|

## عملی قبولیت جو کھلی رہی (وعدہ نہیں)

اصل تھرمل کٹ/پرچی،A4 ڈرائیورز،Microsoft Print to PDF،اردو نام،کاپیاں،ڈائیلاگ منسوخی،دوسرا کاؤنٹر (ہسٹری/پرنٹ/فوکس گارڈ)،اصل row-click،اسکینر/کیمرا،reboot/Shutdown — سب کھلے؛خودکار ٹیسٹ ان کا بدل نہیں۔

## اس حصے میں تبدیلی کی حد

اس حصے میں **کوئی کوڈ،ٹیسٹ،ورژن،مائگریشن یاگائیڈ فائل نہیں بدلی**؛صرف دستاویزات (یہ فائل،HANDOFF.md،REMAINING-16-PORTIONS-URDU.md،CURRENT-STATUS-AND-EVIDENCE-URDU.md،AGENTS.md) اور`docs/evidence/` میں دو نئی محفوظ نقلیں (`portion-1-windows-run.json`،`portion-1-windows-annotations.json`) شامل ہوئیں۔

## نتیجہ (بعد از رن — ۳۰ نومبر ۲۰۲۶)

[وینڈوز رن 46480810277](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46480810277)،جاب `142067302085`،head `be00e72` (صرف دستاویزی کمٹ؛کوڈ وہی `3ca46eb` کی طرح — صفر کوڈ تبدیلی):

- بلڈ:**صفر خرابیاں،۳۲ انتباہات**،`Time Elapsed 00:00:22.35`؛صفر خرابیوں والی Release بلڈ کور/ٹیسٹ/ڈیسک ٹاپ تینوں۔
- مرکزی سی شارپ سوئٹ:**4293 PASS / 0 FAIL / 0 SKIP** (`Area11.Tests.dll` net10.0،1m42s)۔
- الگ **۱۱ جانچوں والا WPF صفحہ ساز قدم:سب PASS** (صفحہ بندی/متن کا محدود ثبوت؛نئے بٹن یاپرنٹر کا ثبوت نہیں)۔
- Repository checks:**کامیاب**۔
- کل دورانیہ ۳m22s؛artifact retention ۱۴ دن؛[رن/جاب JSON نقل](evidence/portion-1-windows-run.json) اور[annotations نقل](evidence/portion-1-windows-annotations.json) (دونوں SHA-256 نیچے README میں)۔
- **یہ جانچا کوڈ اس دستاویزی حصے میں بدلا نہیں گیا**؛رن صرف یہ ثابت کرتا ہے کہ موجودہ tree صاف بلڈ/ٹیسٹ کرتی ہے — عملی قبولیت (اصل پرنٹر/دوسرا کاؤنٹر/row-click/آلات) پھر بھی کھلی ہے۔

**رک جاؤ:حصہ ۱ کے بعد حصہ ۲ فقط مالک کے «نیکسٹ» پر — اس رپورٹ میں کوئی خودکار پیش قدمی نہیں۔**
