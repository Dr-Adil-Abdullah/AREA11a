# موجودہ حالت اور اصل ثبوت — ۰٫۱۷۴٫۰ Hibiscus

## حصہ ۹ — دوسرا حصہ: print-to-PDF اردو + دونوں رازداری حدود + ۱۱ راستے preview-first (۲ دسمبر ۲۰۲۶ / PT-135؛ CI 46793372823 سبز)

مالک کے فیصلے (۲ دسمبر): **الف** = Windows A4 print-to-PDF (Courier صرف اندرونی؛ WhatsApp PDF اسی راستے سے؛ layout/pages/business logic/receipt-PDF رویہ چھینا نہیں)، **ب** = both (Product history audit + مدل-سطح `ProfitKnown` «hidden» فوری masking؛ جامع لاگ redaction — `LogService.Write`/`BindingWatch`/`Program.Main` account-name)، **ج** = all_preview (۹ صفحے + WindowsExternalDoor ×2؛ SaleHistory return-reprint استثنیٰ)، **حصہ ۷** = «pending»۔ کوڈ ۲ دسمبر کو مکمل؛ مقامی: `check_repo.py` **156/156**، grammar pass 539 فائلیں بلا error (5,577 calls + 12,125 references resolved)؛ **کوئی نیا public C# assertion نہیں — متوقع کل 4383 برقرار**؛ **Windows CI رن 46793372823 سبز** (`3074afc`: Release build + synthetic tests + WPF page smoke)۔ [دوسرا حصہ رپورٹ](PART-9-SECOND-HALF-URDU.md)؛[فیصلہ۱۲۹](OWNER-DECISIONS.md#decision-d-129)۔ عملی قبولیت (حصہ ۷ + حصہ ۹) کھلی۔

## حصہ ۹ — پہلا حصہ: «عین صفحہ وار پیش نظارہ» (۱ دسمبر ۲۰۲۶ / PT-134)

**نسخہ ۰٫۱۷۴٫۰ Hibiscus** (Poppy رہائی رنگ برقرار)۔ فیصلہ-آزاد حصہ — مالک کے «نیکسٹ» پر بنایا گیا؛ **حصہ ۹ مکمل نہیں۔** نیا shared `PagePreviewWindow` (FlowDocumentReader/Page) — وہی FlowDocument جو `WindowsDocumentPrinter.Build` ڈرائیور کو تیار کرتا ہے (ISOA4 حوالہ 740×1040)؛ print-preview ونڈو میں «Pages / صفحہ وار» بٹن (History single/bulk + external statements)؛ ہر کلک rebuild — cancel/عدم اجازت پر کچھ نہیں؛ thermal stale-copy بگ درست (freshSingle)؛ WindowsPrintSmoke ۱۱→۱۶ (طویل اردو statement: 120 قطار، مخلوط زبان سطر، white paper، bold «کل Rs 1,234.50» intact، کوئی قطار گم نہیں)۔ مالی فارمولے/quote/posting/رسید/PDF(white paper)/guide theme/fixed rail/تاریخی بل غیر متاثر۔ **کوئی نیا public C# assertion نہیں — متوقع کل 4383 برقرار** (Desktop WPF-only؛ Core اصل)۔ `check_repo.py` 156/156؛ دونوں قدیمی negative probes PASS؛ external-boundary (22) + windows-page-print (22) PASS۔ **Windows CI 46768614525 سبز** (`413f551`: Release build + synthetic tests + 16-check smoke)۔ پہلا CI رن 46767444420 سرخ تھا — میرے smoke assertion کی وجہ (page count ≥3؛ درحقیقت 2 بنتا ہے)؛ اب درست ہو کر سبز۔ **PDF/برآمد اردو (Courier-limit) اور رازداری کی باقی حدود (Product history فوری masking، جامع لاگ redaction، workbook/backup boundaries) اسی حصے میں شامل نہیں — مالک کے فیصلوں الف/ب پر کھلی** — [حد فہرست](PART-9-OPEN-LIMITS-URDU.md)، [حصہ ۹ رپورٹ](PART-9-PAGE-PREVIEW-URDU.md)۔ عملی قبولیت کھلی۔

## مرجع اور ثبوت کی حد

واحد داخلی دروازہ [ہینڈ آف](../HANDOFF.md)، فیصلے [رجسٹر، فیصلہ۱۲۴](OWNER-DECISIONS.md#decision-d-124)، آئندہ ترتیب [۱۶ حصوں کا منصوبہ](REMAINING-16-PORTIONS-URDU.md) ہے۔ یہ حالت کا واحد تازہ خلاصہ ہے، فیصلوں کا متوازی رجسٹر نہیں۔ تمام نیچے کی قطاریں موجودہ **۰٫۱۶۶٫۰** کی ہیں، خصوصیت کی ابتدائی اجرا تاریخ نہیں۔ ✅ محدود بیان شدہ نفاذ/جانچ، ⏳ جزوی یا غیرمصدقہ، ❌ مطلوبہ نفاذ/قابلِ فراہمی نتیجہ نہیں۔ نامکمل عملی ثبوت کو کامیاب خودکار ٹیسٹ سے مکمل نہ کہیں۔

جانچا کوڈ `3ca46eba2a46c25f5f660d7c85190545b22ddde5`؛ اس کے بعد سابق آخری `3e55cd362483ae3583752542cfda676b7d701276` صرف دستاویز تھا۔ موجودہ حوالگی بھی صرف دستاویزی ہے۔ [اصل ونڈوز رن](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46454344106)، جاب `141973088186`: **۴۲۹۳ کامیاب،صفر ناکام،صفر چھوڑے گئے؛صفر بلڈ خرابیاں،۳۲ انتباہات**۔ الگ ۱۱ جانچوں والا صفحہ ساز کامیاب؛ اصل بٹن/ڈرائیور/کاغذ نہیں۔ سابق الگ نقل پر۱۴۱پائتھن،انہی میں۱۵۶سورس جانچیں؛اعداد کو جمع کر کے سی شارپ تعداد نہ بنائیں۔ [تفصیلی نتیجہ سطور۵۷–۶۶](WINDOWS-DIRECT-PRINT-PART5-CONTINUATION-URDU.md#L57)، [عملی حدود سطور۷۲–۸۰](WINDOWS-DIRECT-PRINT-PART5-CONTINUATION-URDU.md#L72)۔

اصل رن کی پہلے حاصل کردہ مشینی معلومات اور annotations اب [مستقل ثبوت فولڈر](evidence/README-URDU.md) میں بھی ہیں؛ یہ نئی رن نہیں۔ عارضی `/tmp/pt126-*` فائلوں کا نئی جگہ ملنا لازم نہیں۔ خودکار رن کے نتائج کی موجودہ retention چودہ دن ہے؛ اصل رن یا منسلکہ بعد میں دستیاب نہ رہے تو محفوظ خلاصے/خام ثبوت کا ماخذ اور حد بیان کریں، نئی کامیابی نہ گھڑیں۔

## حصہ ۷ کا تازہ نتیجہ (۱ دسمبر ۲۰۲۶ / v0.173.0 Lantana)

مالک کے «نیکسٹ» پر چار رولنگ (D-127): (۱) **کاروباری تاریخ = ہمیشہ مقامی موجودہ تاریخ** — کوئی owner-settable override نہیں، تصدیق شدہ کہ ایسی کوئی key موجود نہیں (`Clock.Today()` → `TimeSource.Now`؛ D-92 حدود برقرار)؛ (۲) **نیا الگ «Full screen» ٹک** — `lockdown.fullscreen`، ڈیفالٹ off، صرف مالک، audited path (`SetUiOnly` بند)؛ **maximized + taskbar hide صرف**، Focus Guard سے بالکل الگ؛ کوئی away/prompts/telemetry نہیں؛ کھلنے پر اور Settings Save پر فوراً لاگو؛ صرف full-screen minimize پر فریم واپس (کوئی episode نہیں)؛ read خرابی ⇒ full screen OFF (taskbar خاموش نہیں چھپتی)؛ (۳) **POS**: کارٹ کے منظور شدہ کالم (Item/Unit/Qty/Rate Rs/Pricing) **پہلے سے موجود — تبدیل نہیں ہوئے**؛ تلاش خانے پر clear (×) (صرف متن ہو تو)؛ (۴) **خرید سپلائر**: ترتیب — متعلقہ اوپر (پہلے ترجیحی پھر تازہ genuine purchase)، باقی سب نیچے؛ **کوئی سپلائر چھپتا نہیں**؛ «Add supplier» راستہ وہی؛ hint لائن؛ نیا Core `GetSupplierDirectoryRanks()`؛ (۵) **یکساں person card** Customers/Suppliers/Doctors پر (`PersonCardView` — تصویر/initials، نام، ۳ ہلکی لائنیں، دائیں metric)؛ **Edit/Photos بٹن پرانی جگہوں پر — کارڈ سے باہر**؛ Doctors پر صرف قطار منتخب ہونے پر (نئی grid row — نیا UI اضافہ، مالک کو نوٹ کرایا)؛ F-42 panel اصل؛ (۶) **ہر button style میں IsPressed reaction** (0.96 scale + opacity dip؛ کوئی glow/tick/shake نہیں)۔ ۲ نئے public assertions (QuietSettings fullscreen gate؛ FullscreenSaveOutcomeTests case)؛ **متوقع کل 4383** (RUN-TESTS EXPECTED=4383)؛ `tools/check_repo.py` **156/156**؛ focus-guard (60) اور main-settings (53) negative probes PASS۔ **Windows CI 46711014159 سبز** — لوگوں کا EOF؛ حقیقی تعداد ظاہر نہیں (4383 متوقع)؛ **مالک کا اصل PC قبولیت کھلی** مالی فارمولے/quote/posting/رسید (white paper)/پی ڈی ایف/لی آؤٹ/گائیڈ theme/fixed rail/تاریخی بل/migration 040۔041 سب غیر متاثر؛ Poppy رہائی رنگ برقرار — [حصہ ۷ رپورٹ](PART-7-COUNTER-PROFILE-URDU.md)، [فیصلہ۱۲۷](OWNER-DECISIONS.md#decision-d-127)۔

## حصہ ۶ کا تازہ نتیجہ (۱ دسمبر ۲۰۲۶ / v0.172.0 Poppy)

مالک کے «نیکسٹ» پر پوری ایپ تھیم (D-126): Settings → **Appearance** (نام اور آئیکن تب میں) — چار palette: **Poppy `#8A3324` (رہائی کا رنگ/ڈیفالٹ — مالک کا 2026-12-01 حکم)**، **Marigold `#B45309`**، **Neem `#047857`**، **Neel `#1D4ED8`**؛ ہر ایک Light + Dark (۸ انتخاب)؛ صرف مالک بدل سکتا ہے؛ کھلنے پر محفوظ انتخاب واپس لاگو؛ Save پر وہی atomic، audited `appearance.theme` (owner-only، canonical-8 guard، SetUiOnly منع)؛ corrupt/گم row ⇒ خاموش Poppy Light (row rewrite نہیں)؛ رسید/PDF (white paper)، گائیڈ تھیم اور fixed dark rail غیر متاثر؛ تمام page hexes → theme tokens؛ ہر Windows میں ایک ہی مشترک brushes بدلنا؛ WCAG AA (≥4.5) پر har pair test-pinned۔ [اصل Windows رن](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46694795608): **۴۳۸۱ کامیاب، صفر ناکام/چھوڑے گئے؛ 0 errors/32 warnings؛ ۱ m ۴۹ s۔** راستے: ابتدائی push 46690549211 دو failed cases سے سرخ (ٹیسٹ کی ordinal-Distinct توقع؛ emphasis-vs-soft contrast) — `BrandEmphasis` الگ token کر کے حل؛ 46692235527 سبز؛ رہائی رنگ Poppy پر رولنگ build 46694795608 بھی سبز (4381/4381)۔ نوٹ: ابتدائی Marigold-default پیش کش کو مالک کی ہدایت (2026-12-01) کے مطابق Poppy پر مرتب کیا گیا۔ physical Windows قبولیت (تمام ۸ swatches، live flip، restart restore، dark صفحے/گرڈ/ڈائیلاگ) کھلی — [حصہ ۶ رپورٹ](THEME-APPEARANCE-URDU.md)، [فیصلہ۱۲۶](OWNER-DECISIONS.md#decision-d-126)۔

## حصہ ۱ کا تازہ نتیجہ (۳۰ نومبر ۲۰۲۶)

مالک کے «نیکسٹ» پر صرف حصہ ۱ کیا گیا (کوئی کوڈ/ورژن تبدیلی نہیں):محفوظ کوڈ تقابل `3ca46eb…a914549` تمام ۲۸ فائلیں دستاویزی ثابت؛۹۴ فائل/سطر حوالے ۰ غلط؛۱۲ محفوظ/حساس فائلوں کے SHA-256 ریکارڈ؛۱۴ compiler warnings مقام وار محفوظ نقل میں موجود،تازہ رن 46480810277 کے ساتھ اتحاد ۱۶ (≈۱۶ محفوظ نقل میں موجود نہیں — نہیں گھڑے گئے)؛بندش راستوں کی سطری فہرست؛[وینڈوز رن 46480810277](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46480810277):0 errors/32 warnings،4293 PASS/0 FAIL/0 SKIP،11/11 WPF صفحہ ساز PASS؛چار ہدف والے حصوں (منتخب قطار،بیرونی دستاویز،مالی ہسٹری،بارہ پرنٹ اعمال) کی عملی قبولیت کھلی برقرار؛دو کاؤنٹر تجربہ نہیں ہو سکا۔ مکمل تفصیل [حصہ ۱ رپورٹ](PORTION-1-SAFE-FOUNDATION-URDU.md)۔ **حصہ ۲ (لازمی ابتدائی پاس ورڈ) مالک کے «نیکسٹ» پر،اس سے پہلے نہیں۔**

## دس فیصلوں کا موجودہ حساب

> **۳۰ نومبر ۲۰۲۶ کا تازہ ترین ایڈجسٹمنٹ (v0.170.0 / v0.171.0):** فیصلہ ۳ (کارٹ مقدار، حصہ ۵) اور فیصلے ۶ و ۷ (گائیڈ) کا کوڈ بدل گیا۔ یہ دستاویز بذاتِ خود v0.166.0 دور کی ہے؛ قطاریں صرف دس فیصلوں کے حساب کے لیے بدلی ہیں، ورژن ثبوت کے لیے نہیں۔ یہ تینوں اب ⏳ ہیں — کوڈ/سورس جانچ موجود، **ونڈوز قبولیت کھلی**۔ بقیہ قطاریں ویسے کی ویسے v0.166.0 دور کی ہیں۔

|نمبر|حالت اور مطلب|نفاذ/جانچ کا اصل حوالہ|
|---|---|---|
|۱|✅ مدت/رازداری/تین حسابی حصے،صرف مواد اور حساب کی ثابت حد|[تین حصے سطر۶۴](../dotnet/Area11.Tests/ExternalDocumentTests.cs#L64)،[دن۹۴](../dotnet/Area11.Tests/ExternalDocumentTests.cs#L94)،[بعد کی signed تبدیلی۱۰۷](../dotnet/Area11.Tests/ExternalDocumentTests.cs#L107)،[مدت لازم۲۷۱](../dotnet/Area11.Tests/ExternalDocumentTests.cs#L271)؛[حتمی قواعد](EXTERNAL-DOCUMENTS-PART3-URDU.md#L7)|
|۲|⏳ منتخب قطار کا کوڈ مکمل؛اصل ونڈوز row-click قبولیت باقی،مالک کا نہ چھیڑنے کا حکم اصل|[بٹن۸۱](../dotnet/Area11.Desktop/Views/PosView.xaml#L81)،[طریقہ۱۱۴۱](../dotnet/Area11.Desktop/ViewModels/PosViewModel.cs#L1141)،[سورس جانچ۱۳](../tools/check_cart_selection_source_negative.py#L13)؛یہ WPF clicks نہیں|
|۳|⏳ کارٹ مقدار ایڈیٹر +/− (managed یونٹ قدم)، ٹائپ اعشاری، صفر تصدیق، اسٹاک حد — حصہ ۵ done؛ CI 46683906821 سبز (4368/4368)؛ Windows (physical) قبولیت کھلی|[XAML qty cell](../dotnet/Area11.Desktop/Views/PosView.xaml#L93)،[Step منطق/ھینڈلرز](../dotnet/Area11.Desktop/ViewModels/PosViewModel.cs#L2247)،[QuantityStep](../dotnet/Area11.Core/Utils/QuantityStep.cs)،[ٹیسٹس](../dotnet/Area11.Tests/QuantityStepTests.cs)؛WPF قبولیت نہیں|
|۴|⏳ حصہ ۶ / v0.172.0 (۱ دسمبر ۲۰۲۶): پوری ایپ تھیم موجود (چار palette × Light/Dark؛ مالک-صرف، atomic `appearance.theme`)؛ Windows acceptance کھلی|[Theme tokens](../dotnet/Area11.Core/Utils/AppTheme.cs)،[Painter](../dotnet/Area11.Desktop/AppThemePainter.cs)،[۱۳ نئے cases](../dotnet/Area11.Tests/AppThemeTests.cs)،[CI 46694795608](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46694795608)؛WPF قبولیت نہیں|

|۵|⏳ مالی ہسٹری کی تازہ بندش/صفائی ثابت؛دوسرے کاؤنٹر کی عملی قبولیت باقی|[بندش۲۴/وقفہ۳۵](../dotnet/Area11.Desktop/Views/ProductHistoryWindow.xaml.cs#L24)،[اجازت ٹیسٹ۶۱](../dotnet/Area11.Tests/ProductHistoryLiveStateTests.cs#L61)،[صاف حوالہ۷۹](../dotnet/Area11.Tests/ProductHistoryLiveStateTests.cs#L79)،[اصل projection۲۶۴](../dotnet/Area11.Tests/ProductHistoryLiveStateTests.cs#L264)|
|۶|⏳ گائیڈ کے نچلے اگلا/پچھلا بن چکے — مقررہ پڑھنے کی ترتیب (DFS authored order) پر؛ پہلے موضوع پر «پچھلا» غیر فعال، آخری پر «اگلا» غیر فعال؛ structural Back اصل برقرار؛ Windows قبولیت کھلی|[نچلا پڑھائی بار](../dotnet/Area11.Desktop/Views/GuideView.xaml#L255)،[ہینڈلرز/اپڈیٹ](../dotnet/Area11.Desktop/Views/GuideView.xaml.cs#L375)،[Core projection](../dotnet/Area11.Core/Utils/GuideReadingOrder.cs)،[8 نئے cases](../dotnet/Area11.Tests/GuideReadingOrderTests.cs)؛سورس/static پڑتال موجود، WPF کلک قبولیت نہیں|
|۷|⏳ ہر breadcrumb chip پر الگ دایاں کلک ContextMenu — «یہاں جائیں»/«عنوان کاپی کریں»/«راستہ (path) کاپی کریں»؛ Shift+F10/Application key؛ بائیں کلک کا راستہ برقرار؛ Windows قبولیت کھلی|[مینو بناؤ سیکشن](../dotnet/Area11.Desktop/Views/GuideView.xaml.cs#L499)،[کاپی ہیڈلر۴۱۹](../dotnet/Area11.Desktop/Views/GuideView.xaml.cs#L419)،[چپ بناؤ](../dotnet/Area11.Desktop/Views/GuideView.xaml.cs#L472)؛سورس/static پڑتال موجود، WPF کلک قبولیت نہیں|
|۸|⏳ ونڈوز راستہ/بارہ اعمال موجود؛اصل پرنٹر اور عین صفحہ پیش نظارہ باقی|[RAW کا A4 انکار۱۴۷](../dotnet/Area11.Tests/DocumentPrintTests.cs#L147)،[اصل منسوخی۱۹۸](../dotnet/Area11.Tests/DirectWindowsPrintTests.cs#L198)،[قبولیت کی حد](WINDOWS-DIRECT-PRINT-PART5-CONTINUATION-URDU.md#L72)|
|۹|⏳ کاؤنٹر کے موجودہ اجزا ہیں؛مکمل مطلوبہ پیکیج نہیں|[فوکس گارڈ۲۶۰](../dotnet/Area11.Desktop/Views/ShellWindow.xaml.cs#L260)،[کالم۹۱](../dotnet/Area11.Desktop/Views/PosView.xaml#L91)،[کلید۱۶۷](../dotnet/Area11.Desktop/Views/PosView.xaml.cs#L167)؛مکمل نئے مجموعے کا قبولیتی ٹیسٹ نہیں|
|۱۰|⏳ منفرد PDF مکمل؛لازمی پاس ورڈ اور الگ آزمائشی تنصیب نہیں|[PDF نفاذ۱۴۲](../dotnet/Area11.Core/Services/WhatsAppService.cs#L142)،[پرانی فائل۱۳۶](../dotnet/Area11.Tests/PdfExportSafetyTests.cs#L136)،[exclusive۳۳۲](../dotnet/Area11.Tests/PdfExportSafetyTests.cs#L332)،[لاگ اِن۷۶](../dotnet/Area11.Desktop/ViewModels/LoginViewModel.cs#L76)|

**دس فیصلے:۱مکمل،۹جزوی،۰غیرنافذ۔** یہ مکمل ایپ یا کام کے گھنٹوں کا فیصد نہیں۔

## سابق موضوعات کے مرتب کردہ ۳۱ عنوان

**اصل پرانی ۳۱ والی فہرست بعینہٖ نہیں ملی۔** یہ چیٹ میں واضح کیے موضوعات سے مرتب عنوانات ہیں،اصل تاریخی نمبر نہیں۔ مستقل۳۶والا پرانا tracker الگ ہے۔ ہر قطار کی ✅ صرف درج محدود کام تک ہے۔

|نمبر|موضوع/حالت|اصل نفاذ یا جانچ اور باقی حد|
|---|---|---|
|۱|✅ مالی حساب|[SaleService۹۷](../dotnet/Area11.Core/Services/SaleService.cs#L97)،[پرچون رعایت۱۰۲/لاگت۱۱۶](../dotnet/Area11.Tests/SaleTests.cs#L102)|
|۲|✅ خاص نرخ/اضافی رعایت|[خاص نرخ۱۲۹](../dotnet/Area11.Tests/SaleTests.cs#L129)،[ایک پیسہ زائد انکار۹۳](../dotnet/Area11.Tests/ExtraDiscountTests.cs#L93)|
|۳|✅ واپسی اور اصل بل|[واپسی۲۷۲](../dotnet/Area11.Core/Services/ReturnService.cs#L272)،[جزوی۴۸/اصل بل۱۳۱](../dotnet/Area11.Tests/ReturnTests.cs#L48)|
|۴|✅ اسٹاک/ناکام پوسٹنگ تحفظ|[StockPolicy۲۰](../dotnet/Area11.Core/Services/StockPolicy.cs#L20)،[مجموعی طلب۱۲۹](../dotnet/Area11.Tests/NegativeStockPolicyTests.cs#L129)،[rollback۱۰۳](../dotnet/Area11.Tests/CounterPostingIntegrityTests.cs#L103)|
|۵|⏳ مستقل کاروباری تاریخ|[موجودہ stamp۲۶۲](../dotnet/Area11.Core/Services/SaleService.cs#L262)،[وقت اصلاح۱۵۲](../dotnet/Area11.Tests/TimeCorrectionTests.cs#L152)؛یہ الگ مستقل منتخب business date کا مکمل ثبوت نہیں|
|۶|✅ سالٹ/برانڈ فہرست|[سالٹ۱۵۱۰](../dotnet/Area11.Core/Services/ProductService.cs#L1510)،[فہرست۴۳/نقل نام۶۰](../dotnet/Area11.Tests/SaltBrandTests.cs#L43)|
|۷|✅ اکائی/اعشاری قواعد|[اکائیاں۲۰۲۱](../dotnet/Area11.Core/Services/ProductService.cs#L2021)،[rename۲۳۸](../dotnet/Area11.Tests/CatalogUnitTests.cs#L238)،[اعشاری۱۶۱/پوری اکائی۱۸۲](../dotnet/Area11.Tests/PackagingUnitsTests.cs#L161)|
|۸|✅ بنیادی زمرہ+ٹیگ|[زمرے۹۸۰](../dotnet/Area11.Core/Services/ProductService.cs#L980)،[مالی مجموعہ بنیادی۹۱](../dotnet/Area11.Tests/CatalogUnitTests.cs#L91)|
|۹|✅ ترجیحی/تاریخی سپلائر|[directory۱۹۷۲](../dotnet/Area11.Core/Services/ProductService.cs#L1972)،[خرید ترجیح نہیں۱۸۹](../dotnet/Area11.Tests/SupplierLinkTests.cs#L189)|
|۱۰|✅ محفوظ بل/ڈرافٹ کے ثابت راستے|[بحالی۱۷۶](../dotnet/Area11.Tests/DraftRecoveryFaultTests.cs#L176)،[متصادم فارم۷۵](../dotnet/Area11.Tests/DraftEditConcurrencyTests.cs#L75)؛عالمی durable identity نہیں|
|۱۱|✅ اصل منظور شدہ گائیڈ|[مالک قبولیت](GUIDE-ACCEPTED-INSTALLER-READINESS-URDU.md)،[چھ جڑ۴۲](../dotnet/Area11.Tests/GuideLibraryTests.cs#L42)،[ساختی واپسی۳۰](../dotnet/Area11.Tests/GuideNavigationTests.cs#L30)|
|۱۲|⏳ شفٹ/حوالگی|[حوالگی۲۸۱](../dotnet/Area11.Core/Services/ShiftService.cs#L281)،[رقم۵۱](../dotnet/Area11.Tests/ShiftHandoverTests.cs#L51)؛اصل مشترک تجربہ باقی|
|۱۳|⏳ سپلائر چھانٹی|[مصنوعات فلٹر۵۴۱](../dotnet/Area11.Desktop/ViewModels/ProductsViewModel.cs#L541)،[preferred۲۴۲/history۲۵۶](../dotnet/Area11.Tests/SupplierLinkTests.cs#L242)؛خرید picker کی مکمل محدودیت نہیں|
|۱۴|⏳ خفیہ/خودکار بیک اپ|[بنائیں۱۶۶](../dotnet/Area11.Core/Services/BackupService.cs#L166)،[credential failure۱۴](../dotnet/Area11.Tests/EncryptedBackupTests.cs#L14)؛حقیقی ذخیرہ/بڑے ڈیٹا قبولیت باقی|
|۱۵|⏳ نیا PC/حقیقی بحالی|[Restore۵۰۴](../dotnet/Area11.Core/Services/BackupService.cs#L504)،[اصل profile کے بغیر۹۱](../dotnet/Area11.Tests/EncryptedBackupTests.cs#L91)؛اصل نئے PC کی مکمل قبولیت نہیں|
|۱۶|⏳ محدود کلاؤڈ|[Build۲۶۱/Apply۷۸۶](../dotnet/Area11.Core/Services/SyncService.cs#L261)،[نوے دن۲۱/تصویرنہیں۳۹](../dotnet/Area11.Tests/SyncTests.cs#L21)؛الگ remote/network قبولیت باقی|
|۱۷|❌ نیا محفوظ آزمائشی reset|[ہٹائی مشینری کی حد](TEN-DECISIONS-PLAN-AND-CART-REMOVE-URDU.md)؛پرانا demo خاموشی سے واپس نہیں،نیا ٹیسٹ نہیں|
|۱۸|✅ واٹس ایپ کی دیانت دار حد|[اصل بہاؤ۱۸–۶۰](../dotnet/Area11.Desktop/WhatsAppFlow.cs#L18)،[لنک۴۱/PDF۱۶۰](../dotnet/Area11.Tests/WhatsAppTests.cs#L41)؛manual attach/Send،delivery proof نہیں|
|۱۹|⏳ یکساں پروفائل کارڈ|[PhotoService۲۲۷](../dotnet/Area11.Core/Services/PhotoService.cs#L227)،[تصویر۲۶](../dotnet/Area11.Tests/PhotoTests.cs#L26)؛یہ یکساں cards کا ٹیسٹ نہیں|
|۲۰|⏳ مکمل کی بورڈ معاہدہ|[اصل handlers۱۸۵–۲۳۵](../dotnet/Area11.Desktop/Views/PosView.xaml.cs#L185)؛اصل تمام focus/input قبولیت باقی|
|۲۱|⏳ اصل اسکینر|[چھ غیرتصدیق شدہ خانے۱۱۱](../dotnet/Area11.Tests/HardwareTests.cs#L111)؛حقیقی آلہ کامیابی نہیں|
|۲۲|⏳ اصل کیمرا|[فائل خرابی۵۱/حد۷۵](../dotnet/Area11.Tests/PhotoTests.cs#L51)؛حقیقی camera/driver نہیں|
|۲۳|⏳ اصل پرنٹر/PDF|[چوڑائی۱۹/۳۵](../dotnet/Area11.Tests/HardwareTests.cs#L19)،[باقی قبولیت۷۵](WINDOWS-DIRECT-PRINT-PART5-CONTINUATION-URDU.md#L75)|
|۲۴|⏳ آغاز/لاگ اِن/فوکس گارڈ|[chrome۲۶۰](../dotnet/Area11.Desktop/Views/ShellWindow.xaml.cs#L260)،[آخری verified۶۳](../dotnet/Area11.Tests/FocusGuardReadOutcomeTests.cs#L63)؛اصل reboot/registry قبولیت باقی|
|۲۵|⏳ انسٹالر ضمنی اثرات|[spooler/autostart۱۰۸](../tools/install/Area11.iss#L108)،[initialization۲۴۸](../dotnet/Area11.Desktop/AppServices.cs#L248)؛اصل ڈیٹا سے علیحدگی ثابت نہیں|
|۲۶|⏳ ۳۲ انتباہ اور بندش جائزہ|[اصل build۵۹](WINDOWS-DIRECT-PRINT-PART5-CONTINUATION-URDU.md#L59)؛خام annotations محفوظ مگرہر compiler warning کی حتمی الگ درجہ بندی نہیں|
|۲۷|⏳ جامع دوبارہ کوشش|[مقامی guard کی حد۳](../dotnet/Area11.Core/Utils/PostingAttemptGuard.cs#L3)،[postack۱۶۴](../dotnet/Area11.Tests/RecordSaveOutcomeTests.cs#L164)،[unknown۱۴۸](../dotnet/Area11.Tests/LedgerOutcomeFaultTests.cs#L148)؛restart/cross-page/global identity نہیں|
|۲۸|⏳ مکمل لاگ رازداری|[computer/folder۱۱۹](../dotnet/Area11.Core/Utils/CrashLog.cs#L119)،[user۲۴۶](../dotnet/Area11.Desktop/AppServices.cs#L246)،[کلید نہ جائے۶۰۸](../dotnet/Area11.Tests/SyncTests.cs#L608)؛جامع redaction نہیں|
|۲۹|❌ گائیڈ خودکار پیش قدمی|[واضح الگ حد](TEN-DECISIONS-PLAN-AND-CART-REMOVE-URDU.md)؛ابھی منظور شدہ آئندہ دائرے میں بھی نہیں|
|۳۰|❌ مکمل الگ آزمائشی تنصیب|[صرف مقامات کا ٹیسٹ۲۹](../dotnet/Area11.Tests/InstallTests.cs#L29)؛اصل علیحدگی کا ٹیسٹ/پیکیج نہیں|
|۳۱|❌ قابلِ ارسال منظور شدہ انسٹالر|[ترکیب](../tools/install/Area11.iss)،[منصوبہ ٹیسٹ۴۳](../dotnet/Area11.Tests/InstallTests.cs#L43)؛تیار پیکیج/upgrade/uninstall قبولیت نہیں|

**مرتب۳۱:۱۱مکمل،۱۶جزوی،۴غیرموجود۔** دونوں فہرستوں کی کل۴۱قطاروں میں۱۲مکمل/۲۱جزوی/۸غیرموجود،لیکن موضوع دہرائے گئے ہیں؛یہ۴۱منفرد فیچر یا completion percentage نہیں۔

## کھلے خطرات، نامعلوم اور تاریخی تضادات

- دور کے PC کی مالی تبدیلی **ایک سیکنڈ کے وقفے + DB/UI وقت** سے معلوم ہو سکتی ہے؛صفر تاخیر نہیں۔ مطبوعہ/برآمد شدہ چیز بعد کی منسوخی سے واپس نہیں آتی۔
- اصل پرنٹر،اسکینر،کیمرا،کی بورڈ،DPI،startup اور دو کاؤنٹر قبولیت باقی۔ موجودہ preview متن کا ہے۔ OS queue میں submit ہونا کاغذ/PDF محفوظ ہونے کی ضمانت نہیں۔
- کلاؤڈ محدود نقل ہے،مکمل multi-master نہیں؛الگ test remote لازم۔ بیک اپ کا service test اصل نئے PC کی مکمل قبولیت نہیں۔
- دوسری exe جگہ الگ دکان نہیں؛installer startup سے migrations/seed ہو سکتے ہیں۔ محفوظ آزمائشی ماحول اور پہلے backup،اصل دکان پر خودکار عمل ممنوع۔
- حساس لاگ کے بعض مخصوص guards ہیں،جامع privacy audit باقی۔ خام لاگ میں راستہ/کمپیوٹر آ سکتا ہے؛اصل راز/اکاؤنٹ/دکان ڈیٹا Git میں نہ ڈالیں۔
- اصل۳۱مرجع نامعلوم؛مستقل کاروباری تاریخ کی مکمل policy غیرمصدقہ؛durable retry کے غیرطے ڈیزائن پر پہلے سوال۔
- موجودہ فراہم کردہ تاریخ۱۰نومبر۲۰۲۶،اصل محفوظ Git/API timestamps۳۰نومبر تک،BuildInfo اجرا۱۰نومبر؛وجہ نامعلوم۔ اصل timestamps نہ بدلیں،شناخت commit سے؛یہ فرق موجودہ اجازت یا runtime نتیجہ ایجاد کرنے کا جواز نہیں۔
- اس سے پہلے چیٹ میں تازہ۱۶حصے/مرتب۳۱/نیا کام کا طریقہ ریپو میں نہ تھا؛اب منصوبہ/یہ حالت/فیصلہ۱۲۴میں محفوظ ہے۔ مکمل لفظ بہ لفظ پرانی چیٹ دستیاب نہیں،اس کی کامل بازیافت کا دعویٰ نہیں۔
- پرانے تاریخی unanswered:external scope،باہرprofit،quantity step اب فیصلہ۱۲۴/حصہ۳سے حل؛ان کے لیے دوبارہ سوال نہیں۔ گائیڈ کی سابق breadcrumb-only نسبت بعد کے منظور شدہ نفاذ/قبولیت سے بدل چکی؛محفوظ guide کو پرانے خاکے پر واپس نہ لے جائیں۔

## تاریخی فائلوں کو کیسے پڑھیں

[ہینڈ آف](../HANDOFF.md) سے ہی موجودہ حالت لیں۔ `TAKEOVER.md`،`INCOMPLETE-WORK-HANDOFF.md`،`HANDOVER-FOR-OWNER-URDU.md`،`HANDOFF-CHECKLIST.md`،`COMPLETE-STATUS-AND-DECISIONS-URDU.md`،`NUMBERED-WORK-STATUS-URDU.md`،`REMAINING-14-PORTIONS-URDU.md`،`MASTER-CHECKLIST-ROADMAP.md`،`POS-NEXT-REVIEW-PLAN-URDU.md`،`PRODUCTION-PLAN.md` اور دیگر پرانی phase/part reports اپنے کمٹ/نسخے کا ثبوت ہیں؛پرانا next،main پر push،لاجواب سوال،UNRUN یا ورک فلو نہ ہونے کا جملہ موجودہ حکم نہیں۔ کسی اور غیرحل شدہ تضاد پر متعلقہ کام روک کر مالک سے پوچھیں۔

اصل کوڈ/ٹیسٹ دیکھنے کے بعد ہی تبدیلی کا دعویٰ؛صرف فائل کی modification date نہیں۔ نئی چیٹ کی یاد پر انحصار نہیں۔ ڈیٹا/لاگ/بیک اپ کی موجودہ تعریف `AppPaths.cs` میں ہے،آپ کی مشین کا حقیقی مقام الگ تصدیق طلب۔ گٹ میں shop database/photos/secrets/ignored logs/chat نہیں۔

فیچر بورڈ اور اس سے بنی چیک لسٹ کے۵۷بڑےفیچر،دسفیصلوںکےمحدود۱/۵/۴اورمرتب۳۱کےدائرےالگہیں؛اعدادکااختلافچھپائیںنہیں،انہیںایکفیصدنہبنائیں۔ منتخبقطارمالکنےقبولکرکےمحفوظکی،مگرمتعلقہحقیقیrow-clickکاالگثبوتکھلاہے؛اسےدوبارہکوڈبدلنےکیوجہنہبنائیں۔

- **Windows CI 46711014159 (commit `cba0bb1`) — سبز؛ Release build + synthetic tests ✓؛ `Test synthetic databases only` قدم سبز؛ Artifact `windows-validation-results` (id 15522931867) محفوظ۔ لوگس کا بلاک EOF پر ناکام رہا اس لیے کل تعداد **ظاہر نہیں** — صرف **4383 متوقع** (2 نئے assertions: `QuietSettingsTests` fullscreen gate + `FullscreenSaveOutcomeTests` FullscreenKey) ہی لکھی جا سکتی ہے، نقل نہیں۔ چھیڑی گئی غلطیاں جو سبز ہونے سے پہلے درست ہوئیں: `PersonCardView` میں نیا `x:Name=` / duplicate `Style=` (MC3079/StaticResource) اور `DisplayName` rename۔ حصہ ۷ کی مالی حدود برقرار۔
