# گائیڈ میں پڑھنے کا راستہ اور breadcrumb مینو — فیصلے ۶ اور ۷ (v0.170.0 Gardenia)

**مالک کی اجازت:** «گائیڈ کے دو اضافے (فیصلہ ۶+۷)» — نیکسٹ پر دو محدود گائیڈ اضافے؛ کوئی بڑی تبدیلی نہیں۔
**تاریخ:** ۳۰ نومبر ۲۰۲۶ · برانچ `arena/5ed934d6-area11a` · نسخہ **۰٫۱۷۰٫۰ — Gardenia** (`#215967`)

## کیا بنایا گیا؟

**فیصلہ ۶ — پڑھنے کا راستہ (پچھلا/اگلا):**

- نئی read-only Core projection: `dotnet/Area11.Core/Utils/GuideReadingOrder.cs` (`Flatten` / `Neighbours`) — گائیڈ کی موجودہ ترتیب (depth-first، جیسے موضوعات لکھے گئے ہیں) کو چپٹا کرتی ہے اور صرف پڑھنے کے لیے استعمال ہوتی ہے۔ مالی ہسٹری سے کچھ تعلق نہیں۔
- گائیڈ کے نیچے نیا horizontal بار (footer Grid.Row = 2 کے اندر `ReadingNavigationPanel`): دو بٹن — **«پچھلا»** اور **«اگلا»**۔
- پہلے موضوع پر «پچھلا» غیر فعال؛ آخری پر «اگلا» غیر فعال؛ ہوم (کوئی موضوع منتخب نہیں) پر دونوں غیر فعال۔
- Structural **Back اصل اور علیحدہ رہتا ہے** — یہ اضافہ «Back» کا بدل نہیں؛ موجودہ Back بٹن، Esc/Backspace ہینڈلنگ اور Back کا فوکس برقرار۔
- موضوع بدلنے پر فوکس اُسی بٹن پر رہتا ہے جس سے چلے؛ آخری سرے پر (غیر فعال ہونے پر) فوکس دوسرے بٹن یا Reader پر۔
- 8 نئے public test cases (`dotnet/Area11.Tests/GuideReadingOrderTests.cs`): مقررہ ترتیب، nested children، ایک موضوع صرف ایک بار، پہلے/درمیانی/آخری موضوع کی حدود، نامعلوم id، null id/library۔

**فیصلہ ۷ — راستے کا مینو (راست کلک):**

- ہر breadcrumb chip پر الگ RTL `ContextMenu`: **«یہاں جائیں»** (بعینہٖ وہی راستہ جو بائیں کلک پر ہے)، **«عنوان کاپی کریں»**، **«راستہ (path) کاپی کریں»**۔
- کلید سے رسائی: chip منتخب ہو تو **Shift+F10** یا **Application key (Apps)** مینو کھولتی ہے۔
- بائیں کلک کا موجودہ behaviour **بعینہٖ برقرار** (ShowTopic + BackButton focus)۔
- `Clipboard.SetText` کی ناکامی پر گائیڈ نہیں گرتی — صرف status پیغام: «کاپی نہیں ہو سکی؛ دوبارہ کوشش کریں۔»
- مضمون (Reader/FlowDocument) کا انتخابی کاپی/پیسٹ بالکل متاثر نہیں؛ نیا `PreviewKeyDown` صرف breadcrumb chip تک محدود ہے۔
- یہ مینو «مزید راستہ» والے پرانے overflow مینو سے علیحدہ ہے۔

## کیا Windows/WPF پر ثابت ہونا باقی ہے (یہاں ثابت نہیں ہوا)

- WPF/Windows پر عملی دیکھنا: DPI، لے آؤٹ، لمبے عنوانات، رنگ، راست کلک، Shift+F10/Apps، اور keyboard focus۔
- 96 موضوعات پر «پچھلا/اگلا» کا مکمل سلسلہ اور حدود (first/last) کی عملی درستگی۔
- Windows CI — push (bb38aaa) کے بعد **رن 46676105222 کامیاب** (conclusion: success)۔ اس Linux sandbox میں خود **نہیں چلا**؛ compile/ٹیسٹ کا ثبوت صرف CI/Windows پر ہے۔ متوقع کل cases **4351** (4343 + 8)؛ exact شمار کی تصدیق CI رن کے ریکارڈ اور مالک کی عملی نگرانی سے ہوتی ہے۔
- `dotnet` CLI اس Linux sandbox میں موجود نہیں؛ یہاں کوئی compile/test نہیں ہوا۔

## قواعد برقرار اور static پڑتال

- مالی فارمولے، صفحات، پرانے tests اور گائیڈ کی منظور شدہ content حالت — سب اسی حالت میں؛ کوئی SQL migration یا business rule نہیں بدلی۔
- `tools/check_repo.py`: **156/156 checks PASS** (static؛ runtime کا بدل نہیں)۔ Command .cmd فائلوں میں EXPECTED=4351 اور BUILD label v0.170.0 (Gardenia) sync کیا گیا۔
- Guide source-negative contracts سب پاس: `check_guide_toolbar_source_negative.py` (24 mutations)، `check_guide_part2_source_negative.py` (40)، `check_guide_back_source_negative.py` (23)، `check_guide_hybrid_source_negative.py` (31)، `check_guide_sidebar_source_negative.py` (42)، اور `check_guide_navigation.py` (312 assertions) — سب source/XML سطح کی جانچیں ہیں، WPF interaction نہیں۔
- Version/brand/icon/release docs ہم آہنگ: `BuildInfo.cs`، `Theme.xaml`، `Directory.Build.props`، `RUN-TESTS.cmd`، `SEND-REPORT.cmd`، `START-AREA11.bat`، `docs/VERSIONS.md` (0.170.0 Gardenia row)، `tools/make_icon.py` سے icon دوبارہ بنایا گیا (brand `#215967`)۔
- نہ حصہ 5، نہ عالمی تھیم، نہ کارٹ مقدار ایڈیٹر، نہ counter package، نہ installer، نہ کلاؤڈ/sync تبدیلی — سب پچھلے مواقف کے مطابق باہر۔
