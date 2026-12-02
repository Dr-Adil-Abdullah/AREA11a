# حصہ ۹ — دوسرا حصہ: Windows print-to-PDF اردو راستہ + رازداری کی دو حدود + ۱۱ Windows A4 راستے preview-first (PT-135 / D-129، ۲ دسمبر ۲۰۲۶)

**نسخہ ۰٫۱۷۴٫۰ Hibiscus برقرار** (Poppy رہائی رنگ برقرار؛ مالک نے کوئی نیا نمبر/نام نہیں کہا)۔ مالک کے چار جوابات (۲ دسمبر ۲۰۲۶) کے بعد «نیکسٹ» پر: (الف) بیرونی/WhatsApp PDF **Windows A4 print-to-PDF** راستے سے؛ (ب) رازداری کی **دونوں** باقی ماندہ حدود؛ (ج) **سب ۱۱** Windows A4 براہِ ڈرائیور راستے **preview-first**؛ حصہ ۷ کی عملی قبولیت **تاحال کھلی**۔ کوڈ ۲ دسمبر ۲۰۲۶ کو مکمل ہوا؛ **Windows CI نتیجہ اس فائل سمیت پش کے بعد حتمی** (نیچے ثبوت)۔ ** حصہ ۹ کی عملی قبولیت (اصل PC) کھلی ہے۔**

## مالک کے فیصلے (جوں کی توں)

- **(الف):** «بیرونی PDF / برآمد میں اردو کے راستے کے لیے دوسرا والا چنتا ہوں: Windows A4 print-to-PDF route… بیرونی فائل، یعنی WhatsApp attach والا PDF، Windows print-to-PDF طریقے سے بنے گا، تاکہ PDF میں اردو ٹھیک نظر آئے۔ Courier صرف اندرونی لاگ کے لیے رہے گا۔ پرنٹر کا انتخاب اور پیش نظارہ والا پہلے سے طے شدہ راستہ ہی استعمال ہوگا۔ لے آؤٹ، صفحات کا مواد، کاروباری منطق، رسید / PDF کا باقی رویہ، کچھ نہیں چھیڑنا۔»
- **(ب):** «both» — (۱) **Product history** کی کھلی اسکرین پر permission منسوخی **فوراً چھپے** + DataGridColumn binding audit؛ (۲) **جامع لاگ redaction** (CrashLog/AppServices/Sync وغیرہ)۔
- **(ج):** «all_preview» — **سب ۱۱** راستے preview-then-print: Reorder, Recovery, Shift, StockTake, Expenses, Returns, Provisional, Purchases, Customers (۹ صفحے) + WindowsExternalDoor ×۲ (Sales، Product)۔
- **حصہ ۷:** «pending» — قبولیت **تاحال کھلی**؛ اس حصے میں شامل نہیں سمجھیں۔

## کیا بنایا گیا (کوڈ)

### الف — بیرونی/WhatsApp PDF: Windows print-to-PDF راستہ

1. **`WhatsAppFlow.Send` اب Courier نہیں لکھتا۔** `pdfFileName` ختم؛ `document.Lines.Select(...)` کی جگہ **بالکل وہی `ReceiptDocument`** جس کا plain text WhatsApp پیغام میں جاتا ہے؛ `PrintPreviewDoor.Show(...)` کھلتا ہے (وہی pre-decided door: سفید کاغذ، «Print» / «Windows / A4…» / «Pages / صفحہ وار» / «Close»)؛ مالک «Pages» میں اردو صفحہ وار دیکھتی ہے، **«Windows / A4…»** دبا کر Windows کا پرنٹر انتخاب کھولتی ہے (**Microsoft Print to PDF** چننے پر Urdu ٹھیک رینڈر ہو کر A4 فائل بنتی ہے — ISOA4 حوالہ، اصل driver printable area)، اور جو فائل وہ Windows میں محفوظ کرتی ہے وہی attach ہوتی ہے۔
2. **Courier صرف اندرونی/storage رہے گا** — Core کا `WhatsAppService.PreparePdf` / `PdfWriter` / «منفرد فائل نظام» (timestamp+GUID، `.partial`، no-replace publish) **ایک بائٹ بھی نہیں چھیڑا**؛ حصہ ۲ کا محفوظ راستہ جوں کا توں۔ WhatsApp کے راستے سے Courier مکمل ہٹا۔
3. **ترتیب بدلی، متن نہیں:** WhatsApp لنک وہی `BuildAppLink(phone, text)`؛ پیغام کا متن وہی؛ opening ≠ delivery (جوں کا توں)؛ missing app پر نام والا error (جوں کا توں)، اب اس میں یہ بھی شامل ہے کہ A4 PDF وہ فائل ہے جو preview کے «Windows / A4…» سے محفوظ کی گئی — attach خود کرنا ہے۔
4. **کانٹینٹ/لے آؤٹ/بزنس لاجک صفر تبدیلی:** کوئی بٹن، خانہ، قطار، حساب یا فارمولا نہیں ہلا؛ رسید/PDF سفید کاغذ نہیں چھیڑا؛ `ResultMessage` اور Core کے کسی behavior میں تبدیلی نہیں۔
5. **نوٹ (نظر سے چھپی حد):** `whatsapp.exportDirectory` سیٹنگ اب WhatsApp کے راستے پر **بنی نہیں رہتی** (کچھ وہاں نہیں لکھتا) — جان بوجھ کر برقرار رکھی گئی (پرانے layout میں Settings کا خانہ؛ مالک کے حکم «کچھ نہیں چھیڑنا» کے عین مطابق)؛ Internal/storage راستہ ضرورت پڑنے پر موجود ہے۔ اسی طرح preview کا thermal «Print» بٹن external A4 مواد کو خام bytes میں چھاپ سکتا ہے (Urdu «؟» بنے گا) — یہ «خام تھرمل» پہلی ہی سے اختیاری راستہ ہے، چھیڑا نہیں گیا؛ **PDF ہمیشہ «Windows / A4…» سے** بنائی جائے۔

### ب — رازداری کی دونوں حدود

**(۱) Product history فوری masking (audit + سختی):**
- پہلے سے موجود میکانزم (حصہ ۴/۱۳): کھلی اسکرین پر **۱ سیکنڈ کا polling**، `HistoryAccessChanged` ایونٹ (Settings میں کسی بھی پرمیشن/اسٹاف/مین سیو کے بعد فوری `NotifyHistoryAccessChanged`)، ہر گہری جانچ کے لیے «input preview» events، بھروسا نہ ہو تو collections خالی؛ `ProfitColumn` کی detached-column binding `ProfitVisible` پر (OneWay، Collapsed fallback)؛ `Clear()` بند کر کے سارے rows کے نمونے صفر کرتا ہے۔
- **DataGridColumn binding audit (اس حصے کا اصل کام):** دونوںگرڈ کے تمام کالم جانچے گئے — BOUGHT: Date/Supplier/Qty (غیر حساس)، Rate/Total → حساب کردہ `RateLabel`/`TotalLabel` (`CostKnown=false` پر لفظ **"hidden"** — نمبر کبھی نہیں)؛ SOLD: Date/Bill/Buyer/Qty/Before-Extra (Sale money — تاریخ تک انہیں تاریخ رسائی کی اجازت درکار ہے) اور `ProfitColumn` → Collapsed + اب **مدل-سطح پر بند** (نیچے)۔
- **سختی (defence-in-depth، CostKnown کی نقل):** نیا `ProductSaleRow.ProfitKnown` (ڈیفالٹ `true`)؛ `ProfitLabel => ProfitKnown ? … : "hidden"`؛ `ProductHistoryService.Load` deny پر `ProfitKnown=false` + `ProfitPaisa=0`؛ `ProductHistoryLiveState.Clear()` بھی `ProfitKnown=false`؛ reload پر fresh flag۔ CSV/paper paths میں `ProfitLabel` استعمال نہیں ہوتا (وہ explicit `CanSeeProfit` ternary استعمال کرتے ہیں) — صفر تبدیلی ان راستوں میں۔
- **گارنٹی کی حد:** منسوخی فوراً (کامیابی کے راستے میں) → open rows غائب؛ remote SQL تبدیلی صرف اگلے poll (≤۱s) پر — **صفر تاخیر کی ضمانت نہیں** ( حصہ ۴ کی پرانی حد، برقرار)۔

**(۲) جامع لاگ redaction (ہر sink پورا):**
- **`LogService.Write`** (data/logs/app-*.log): سطر اور پوری exception dump `LogRedactor.Redact` سے بن جاتا ہے — پوری ایپ کے **ہر** `Log.Info/Warn/Error` کال (Product/Import/Settings/Draft/Backup/Startup/CustomField/Job/Sync وغیرہ — تقریباً 410 call-sites) اور ان کی exception dump پہلے کبھی redact نہیں ہوتے تھے؛ اب سب ہوتے ہیں۔
- **`BindingWatch.Note/Append`** (%TEMP%\Area11\binding-errors.txt): WPF binding faults کی text بھی redact؛ فائل support کے لیے بھیجی جاتی ہے۔
- **`Program.Main`:** «started by» والی سطر سے `Environment.UserName` ہٹا (`RunTrail.Begin(BuildInfo.Label)`) — last-run.txt میں account name نہیں جاتا؛ مطابق portion 2 کا دعویٰ («Environment.UserName/MachineName ہٹایا») — اصل کوڈ میں باقی رہ گیا تھا؛ اب ہٹا۔
- **پہلے سے محفوظ (بغیر تبدیلی):** `RunTrail` (header `Folder` + ہر step)، `CrashLog.Build` (پوری report)، `CrashReporter` — سب پہلے ہی `LogRedactor` سے گزرتے ہیں۔
- **نہیں چھیڑا:** `LanService` کا SQL audit (`system` actor + machine name — LAN کی خصوصیت کا حصہ، مقامی audit DB؛ support file نہیں) اور `LanViewModel` کا دوسرا PC share راستہ (UI)، `InstallService` کا install-check رپورٹ (installer artifact، runtime log نہیں)۔
- **`LogRedactor` خود انتھائی محدد (بغیر تبدیلی):** صارف-پروفائل راستے (`C:\Users\<نام>`، دُہری-slash variants، `/home|/users/<نام>`) اور `password|pin|secret|recovery word|token|credential` کے `=`/`:` جوڑے — `***`؛ عام نثر کبھی نہیں چھیڑی جاتی («The password is too short.» برقرار)؛ صرف keys کے ساتھ۔

### ج — ۱۱ Windows A4 راستے اب preview-first («عین صفحہ وار پیش نظارہ»)

ہر ایک سب سے پہلے preview کھولتا ہے (display کے لیے ایک fresh build؛ **ہر پرنٹ کلک پر تازہ rebuild**؛ cancel/عدم اجازت پر کچھ نہیں): صفحات دیکھیں → «Windows / A4…» → driver انتخاب → Microsoft Print to PDF یا کاغذ۔ صفہ کا بٹن صرف "Print preview closed." کہتا ہے — اب کبھی "Submitted to…" کا جھوٹا دعویٰ نہیں؛ اصل پرنٹ کی امید صرف preview کے اندر بتائی جاتی ہے (WindowsDocumentPrinter.ResultMessage، یوں کا یوں)۔

| # | راستہ | بدلائو |
|---|------|-------|
| 1 | Expenses (voucher/drawing slip) | `PrintSingle` → build+preview |
| 2 | Provisional (receipt) | وہی |
| 3 | Purchases (invoice) | وہی (`_saveInProgress` guard محفوظ) |
| 4 | Recovery (slip) | وہی (`IsBusy`/`UpdateAccess` محفوظ) |
| 5 | Reorder (order pad) | وہی (`OrderPadPrintService` current-reader محفوظ) |
| 6 | Returns (return receipt) | وہی (`_returnInProgress` محفوظ) |
| 7 | Shift (handover slip) | `BuildFresh()` local fn — current Cash check + slip؛ **ہر پرنٹ علیحدہ اجازت** |
| 8 | StockTake (count sheet) | `_postingInProgress=true/false` + `Input kept.` برقرار |
| 9 | Customers (collection receipt) | `_collectInProgress` + `UpdateAccess` محفوظ |
| 10 | WindowsExternalDoor · Sales | period (ChoosePeriod) اب **preview-open پر** تازہ؛ کلک پر دوبارہ fresh |
| 11 | WindowsExternalDoor · Product | وہی |

- **پرنٹر core:** `WindowsDocumentPrinter` **ایک بائٹ بھی نہیں ہلا**؛ `PrintSingle` اب بھی Core کے پرانے راستوں کے لیے موجود ہے؛ Reports/ProductHistory کے «Windows / A4…» بٹن کا status ٹیکسٹ بدل کر «Print preview closed.» ہوا (پہلے ResultMessage کا جھوٹا «Submitted…» پیغام آتا تھا — اب وفادار)۔
- **جان بوجھ کر براہِ ڈرائیور برقرار:** **SaleHistory کا «Print return to Windows…»** مالک کی ۱۱ ونڈوز فہرست میں **نہیں** — «record reprint audit AFTER actual print» والا معاہدہ (پہلے پرنٹ پھر `RecordReturnReprint`) preview-میں-آڈٹ بن جاتا، جو غلط audit semantics پیدا کرتا؛ اس لیے یوں ہی براہِ ڈرائیور، `ResultMessage` کے ساتھ۔ مالک کہے تو الگ کام۔
- **checker کی طاقت برقرار:** `check_direct_windows_print_source_negative.py` کو نئے preview-first shape پر منتقل کیا — اب **«PrintSingle» کا موجود نہ ہونا، «PrintPreviewDoor.Show» کا موجود ہونا، «Print preview closed.» کا موجود ہونا** پن کیے جاتے ہیں (22→35 جانچیں)؛ `check_pdf_export_source_negative.py` میں WhatsAppFlow پر Courier نہ ہونے کے pins (17→20 جانچیں)؛ `check_product_history_live_source_negative.py` میں `ProfitKnown` pins (28 mutations)؛ `check_repo.py` میں Phase4 raw-profit masking کا pin نئے مضبوط shape پر (ساتھ — کچھ کم نہیں کیا، اصل میں FC-aware سختی)।

## ثبوت

- مقامی static: `python3 tools/check_repo.py` → **156/156**؛ **واقعی grammar pass:** 539 C# فائلیں parse، **کوئی error node نہیں؛ 5,577 static calls + 12,125 member references resolved, 0 problems**؛ external-boundary (22)، windows-page-print (22)، direct-windows (نئی حدود)، pdf-export، product-history-live سب PASS۔
- **Windows CI:** اس commit کا نتیجہ اسی فائل/handoff میں پش کے بعد درج؛ **تاحال اس دستاویز کی تدوین کے وقت pending**۔ پچھلا سبز رن **46768614525** (پہلے حصے کا؛ `413f551`)۔ اگر نیا رن سرخ ہو تو اس کی وجہ درج کی جائے گی؛ smoke assertions بدلنے کی کوئی منصوبہ نہیں۔
- **کوئی نیا public C# assertion نہیں — متوقع کل 4383 برقرار** (WORKSPACE: `RUN-TESTS.cmd EXPECTED=4383`)۔
- **اپنی سمجھ پر، حقیقی گنتی نہیں:** 4383 صرف توقع ہے؛ اصل ونڈوز رن 4383 شمار کرے گی۔

## جو ابھی بھی کھلا ہے (واضح)

- **حصہ ۹ کی عملی قبولیت (اصل PC):** WhatsApp share → preview → «Windows / A4…» → Microsoft Print to PDF → attach؛ اردو پڑھنے کی تصدیق؛ 11 راستوں پر preview-ثم-print کا فلو؛ product-history منسوخی کے بعد open window پر فوری چھپنا؛ لاگ فائلوں میں نام/رشتہ راستے نہ ہونے کی جانچ۔
- **حصہ ۷ کی عملی قبولیت** «تاحال کھلی» (مالک کے الفاظ) — [حصہ ۷ چیک لسٹ](PART-7-ACCEPTANCE-URDU.md)۔
- **تمام کھلی اندرونی windows کی فوری masking کا دعویٰ نہیں** ( حصہ ۳ کی حد برقرار — اب صرف Product history مکمل طور پر مدل-سطح سے بند ہے؛ مثلاً Customers/Doctors/Audit کی کھلی windows کی مکمل شرط الگ)۔
- workbook/backup/cloud mirror — غیر چھیڑ، الگ فیصلے پر۔
- Installer / kiosk / Discord نہیں۔

## فائلیں جو بدلیں

کوڈ: `WhatsAppFlow.cs`, `WindowsExternalDocumentDoor.cs`, `Program.cs`, `LogService.cs`, `BindingWatch.cs`, `ProductHistoryModels.cs` (نیا `ProfitKnown` + doc), `ProductHistoryService.cs`, `ProductHistoryLiveState.cs`, `ReorderViewModel.cs`, `ReportsViewModel.cs`, `ProductHistoryViewModel.cs`, `CustomersViewModel.cs`, `ExpensesViewModel.cs`, `ProvisionalViewModel.cs`, `PurchasesViewModel.cs`, `RecoveryViewModel.cs`, `ReturnsViewModel.cs`, `ShiftViewModel.cs`, `StockTakeViewModel.cs`۔ Checkers: `tools/check_pdf_export_source_negative.py`, `tools/check_direct_windows_print_source_negative.py`, `tools/check_product_history_live_source_negative.py`, `tools/check_repo.py` (صرف Phase4 raw-profit pin کی literal تدوین)۔ کوئی XAML/theme/rail/guide/receipt/PDF سفید کاغذ غیرمتاثر۔

دیکھنے والا: [حصہ ۹ (پہلا حصہ) رپورٹ](PART-9-PAGE-PREVIEW-URDU.md) · [بتدریج کھلی حدود کی فہرست](PART-9-OPEN-LIMITS-URDU.md) · [حصہ ۷](PART-7-COUNTER-PROFILE-URDU.md)۔
