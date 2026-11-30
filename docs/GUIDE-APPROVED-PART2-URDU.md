# PT-116 — منظور شدہ گائیڈ، دوسرا حصہ

> **✅ PT-119 — مالک نے گائیڈ مکمل آزما کر منظور کر دی؛ مزید گائیڈ تبدیلی نہیں چاہیے۔** v0.160.1 کے 4131/4131 Windows tests بھی PASS ہیں۔ [قبولیت اور ٹیسٹ انسٹالر کی حیثیت](GUIDE-ACCEPTED-INSTALLER-READINESS-URDU.md)۔ ⏳ یہاں Windows/.NET/Inno دستیاب نہیں اور کوئی فعال build workflow نہیں؛ Setup.exe نہیں بنی۔ باقی ایپ کی جانچ اور production launch الگ ہیں۔ صرف documentation بدلی ہے۔


> **✅ PT-118 — مالک کا اصل Windows v0.160.1 Calathea:4131 PASS/0 FAIL/0 SKIP/4131،7m35s؛ALL GREEN۔** [اصل نتیجہ اور باقی حدود](GUIDE-CALATHEA-WINDOWS-VERIFIED-URDU.md)؛چھ پرانی GuidePreference failures اب اس suite میں باقی نہیں،4131 کو UNRUN نہ کہیں۔ ⏳ نئی Desktop/UI theme-switch crash/DPI قبولیت،34 سابق warnings اور binding review الگ باقی؛یہ پورے app/installer کی منظوری نہیں۔ صرف docs؛code/tests/version اصل،نیا feature یاportion6/installer نہیں۔


> **⏳ PT-117 — اصل Windows v0.160.0:4125PASS/6FAIL/4131،7m30s؛Core/Tests/Desktop build کامیاب،34 warnings/0 errors:** چھ failures صرفGuidePreferenceTests،الگ اصلtheme-switch frozen-brush crash؛v0.160.1 Calathea میںIsValid پرJsonIgnore،Read میںexplicit InvalidDataException catch اورguide-local brush replacement/live DynamicResource consumers۔ [وجہ،اصل نتیجہ،محدود اصلاح،rerun](GUIDE-PREFERENCES-WINDOWS-FIX-URDU.md)؛تمام185 testfiles/4131cases/39SQL/81 business services/layout اصل۔ نیاWindows rerun UNRUN،warnings/UI-DPI قبولیت باقی؛نہ نئےfeatures/portion6/installer۔


**v0.160.0 Maranta · 2026-11-10 · سورس نفاذ؛ اصل Windows/WPF جانچ باقی۔**

مالک کے «next» پر پہلے حصے کے بعد دوسرا منظور شدہ حصہ کیا: clickable path،بائیں sidebar،مضمون اور مقامی پسند۔ نیا سوال،کاروباری/مالی تبدیلی،installer یا portion6 کی durable identity شامل نہیں۔ [پہلے حصے کی تفصیل](GUIDE-APPROVED-PART1-URDU.md) اب تاریخی checkpoint ہے؛اس کا «sidebar پرانی سمت میں ہے» والا عبوری فرق اس حصے میں درست ہوا۔

## کیا بدلا

### راستہ

- اصل parent graph سے ہر درجے کا الگ Button بنتا ہے؛بٹن یا «مزید راستہ…» کا ancestor منتخب کرنا براہِ راست اسی topic ID کو کھولتا ہے۔ اگلا Back اس کا اصل parent ہے،پچھلی click history نہیں۔
- Fields کی مثال میں System،Settings،Fields،Built-in Fields کی الگ English/اردو سطریں اور current topic کی نمایاں سطح ہے۔ جہاں الگ ترجمہ دستیاب نہیں،اصل مکمل title دکھتا ہے؛مصنوعی ترجمہ یا نیا topic نہیں بنایا۔
- Actual available width اور native desired widths سے دو قطاریں؛chip کی زیادہ سے زیادہ چوڑائی نصف جگہ سے margin نکال کر،متن wrap ہوتا ہے،چھوٹا فونٹ یا clipping نہیں۔ لمبے راستے کے درمیانی ancestors «مزید راستہ…» کے keyboard-accessible menu میں؛current اور قریبی parent برقرار۔
- Resize پر کوئی topic نہیں کھلتا؛focused chip دستیاب ہو تو focus وہیں،ورنہ overflow/current پر۔ Menu کے click کے بعد نظر آنے والا Back focus لیتا ہے۔ Heading jump پہلے جیسا صرف مضمون میں حرکت ہے،نیا navigation درجہ نہیں۔

### بائیں sidebar

- GuideBody واضح LTR grid ہے؛sidebar اور main reading کے اندر الگ RTL حصے۔ اس سے column0 واقعی بائیں ہے۔
- ہر نئی GuideView میں sidebar بند؛پچھلی پسند اسے خود نہیں کھولتی۔ `>>` اور نئی مختصر سرچ سے صارف خود کھولتا ہے۔
- Overlay میں column/gap صفر رہتے ہیں؛نیچے مضمون کی چوڑائی نہیں بدلتی،فہرست اسے ڈھانپتی ہے۔ Back/Home/X باہر موجود رہتے ہیں۔
- Pin جگہ لیتا ہے،effective pin میں home max2 کالم۔ کم جگہ میں temporary overlay،جگہ واپس تو اسی opening کی Pin intent بحال۔ بند کرنے یا نئی opening پر Pin restore نہیں کیا جاتا۔
- سرچ کا header نشان اور **Ctrl+K،صرف کھلے گائیڈ کے اندر**،اسی پرانے SearchBox کو کھول کر focus کرتے ہیں؛نئی query یا دوسرا results engine نہیں۔ Text editing،Copy/Paste،native tree/search selection اور اصل فارم کے controls نہیں بدلے۔

### مضمون

- Title اور اس کا دستیاب bilingual عنوان اب article کے اپنے FlowDocument میں ہیں؛باہر مستقل اونچائی نہیں کھاتے۔ عنوان،wrap ہونے والے heading links،تمام authored blocks/tables،steps اورrelated links ایک reading scroll میں ہیں۔
- بہت بڑی جگہ پر article کی ابتدائی maximum reading width1040 DIPs ہے؛چھوٹی جگہ میں دستیاب چوڑائی استعمال ہوتی ہے۔ کوئی paragraph/table حذف نہیں۔ اصل JSON/offline manual نہیں بدلے۔
- Outline کے links compact wrap ہوتے ہیں۔ Heading targets اب بھی اصل block indexes سے بنتے ہیں؛duplicate titles الگ targets رکھتے ہیں۔

### صرف گائیڈ کی پسند

Header کے «پسند» menu میں:

- ہوم کے کالم **Auto /2 /3**؛یہ preferred حالت ہے۔ Actual width،چھوٹی جگہ اورPin کی محفوظ حد کم کالم لگا سکتی ہے،saved3 کو2 نہیں لکھتی۔
- مضمون کا متن **معمول /بڑا**؛native reader zoom سے،دستاویز دوبارہ بنا کر scroll کو صفر نہیں کرتے۔
- صرف گائیڈ کا رنگ **System /Light /Dark**؛System سے مراد موجودہ application palette ہے،Windows کی خودکار dark-mode نگرانی نہیں۔ High Contrast apply/load کے وقت ترجیح لیتا ہے؛live accessibility certification ابھی نہیں۔
- **صرف گائیڈ کی پسند اصل کریں**؛business settings،اصل فارم یا database reset نہیں ہوتے۔

مقامی جگہ: `%LocalAppData%\Area11\GuidePreferences\<hashed-scope>.json`۔ یہ ہر PC/Windows account پر الگ ہے؛cloud،LAN database،shop.ini یا business settings میں نہیں جاتی۔

موجودہ login کے لیے database کا canonical path + موجودہ `users.id` استعمال ہوتا ہے؛`name` نہیں۔ `users.id` اصل schema میں AUTOINCREMENT ہے۔ Rename سے پسند نہیں بدلتی؛الگ database path یا login ID الگ scope ہے۔ File name میں raw نام/path/id نہیں،SHA256 scope ہے؛کوئی password/token محفوظ نہیں۔

**حد:** یہ صرف cosmetic per-login scope ہے،نئی durable account identity نہیں۔ اسی database path پر restore/replacement میں وہی ID دوبارہ آ جائے تو پچھلی cosmetic پسند مل سکتی ہے؛یہ authorization یا data-access کی شناخت نہیں۔ نئی DB identity/migration اس کام میں ایجاد نہیں کی۔ قابلِ اعتماد login نہ ملے تو واضح اطلاع کے ساتھ اسی PC/Windows account کی fallback پسند؛local folder بھی نامعلوم ہو تو عارضی defaults اورخبر،کوئی relative/program-folder write نہیں۔ Save سے پہلے captured login object اب بھی current ہونا لازم ہے۔

Read failure،خراب/نامکمل JSON،غلط schema/value یا oversized file پر defaults اورخبر؛اصل فائل read کے دوران نہیں بدلی جاتی۔ Explicit انتخاب/Reset ہی write کرتا ہے۔ Write ایک الگ عارضی فائل پھر replacement سے ہوتا ہے؛ناکامی پر «ابھی لاگو مگر محفوظ نہیں» دکھتا ہے،اگلی opening آخری readable saved file/default پڑھے گی۔ اسے crash-durable filesystem transaction یا runtime-proven atomicity نہیں کہا۔ Failed temporary file cleanup outcome کو success میں نہیں بدلتا۔

## اصل 1020×740 اور اندازوں کی حد

- Docs window کی اصل1020×740 اورminimum760×500،native chrome،close host اوراصل-form focus restoration نہیں بدلے۔ X/label،فاصلہ،Home اورBack پہلے حصے کی ترتیب میں ہیں؛بائیںflexibleحصے میں صرفsearchاورپسند شامل ہوئے۔
- Header اب بھی Auto height ہے۔ **52–60 کی height،260 کی sidebar،16gap،544/240Pin budgets،1100three-column budget اور1040article cap Windows پر حتمی ناپے ہوئے اعداد نہیں۔** پرانے sidebar budgets برقرار رکھے؛اسے حقیقی WPF measurement کا نتیجہ نہیں کہا۔
- Footer کی metadata پر mouse رکھنے سے tooltip **اسی وقت کے actual WPF DIP measurements** دکھاتا ہے:header/body width-height،sidebar actual/reserved width،home width/columns اورBack/Close کی الگ X positions۔ یہ instrumentation سورس میں ہے؛یہاں اس tooltip کی runtime values حاصل نہیں ہوئیں۔
- اصل-fit قبولیت میں1020×740،760×500،بڑیscreen،100/125/150%DPI اوراردو font fallback ضروری ہیں۔ Desktop یا screenshot دیکھے بغیر «الگ نظر آنا،دو قطاریں،بے کٹاؤ table،صحیح contrast/focus» کو ثابت نہیں کہا۔

## محدود جانچ اور حفاظت

- ✅ **150 repository static checks**؛C# grammar اورmember-source checks میں کوئی مسئلہ نہیں۔ یہ compiler،xUnit یاWPF نہیں۔
- ✅ Native guide3165،navigation312،sidebar43 source/data assertions؛اصل source/native/offline content parity برقرار۔
- ✅ دوسرے حصے کے30 نئے source/XML negative mutations؛پہلے حصے کے24،Back23،hybrid31،sidebar42 بھی رد۔ پرانا display-only breadcrumb اور RTL-edge sidebar expectation صرف تازہ منظوری کے مطابق بدلا؛parent/keyboard/no-reflow/content guards برقرار اورمضبوط کیے۔
- ✅ **183 پرانے C# test files،39 SQL migrations،81 business-service files byte-for-byte اصل**۔ GuideWindow،Shell،GuideContext،App/AppServices،GuideNavigation،GuideSidebar،GuideHomeCards اورguide content بھی اصل۔ Version/colour/icon/runner labels نئی build کے مطابق بدلے۔
- ⏳ **32 نئے public C# cases**:12 breadcrumb اور20 preferences؛مجموعی **4131 متوقع UNRUN**۔ Preferences tests صرف isolated temporary folders میں ہیں؛اصل local preferences یاshopDB نہیں چھوتے۔ نئے tests میں JSON/future schema/oversize refusal،failed write/replace،scope isolation،guide-only reset،fallback اورsaved settings سے sidebar نہ کھلنا شامل ہیں۔
- ⏳ .NET SDK/Windows/WPF یہاں موجود نہیں؛Desktop build،اصل input/focus،فائل replacement کا Windows execution،DPI/اردو screenshot اورنئی4131 suite **UNRUN**۔ پچھلاactualWindows v0.158.1 کا4038PASS/21FAIL ہی ہے؛ان UI تبدیلیوں سے پرانے failures حل یانئیbuildgreen ثابت نہیں ہوئی۔

## اب مختصر Windows قبولیت

1. درستbranch/commit اور**v0.160.0 Maranta** دیکھ کر `tools\RUN-TESTS.cmd` چلائیں؛4131 expected count ہے،نتیجہ نہیں۔ الگ Desktop build: `dotnet build dotnet\Area11.Desktop\Area11.Desktop.csproj`۔
2. اصل1020×740 Docs میں X/label،گھر والا Home،Back الگ؛Back/Esc parent،home پرclose،X براہِ راستclose۔ پہلے سے لکھا ہوا اصل فارم/focus محفوظ۔
3. Fields کا راستہ: ہر ancestor کھلے،current نمایاں؛چھوٹی جگہ میں دو قطاریں۔ زیادہ لمبے/synthetic path اور بڑے فونٹ پر «مزید راستہ» کے درجے keyboard سے دستیاب؛heading jump سے Back level نہ بنے۔
4. بائیں overlay کھولیں: اصل article کی bounds نہ بدلیں۔ Pin،resize اور واپس width/height؛Pin intent محفوظ،max2 home columns،نئی opening پر بند۔
5. اسی login پر پسند بدل کر guide بند/کھولیں؛دوسرے login پر الگ۔ Display name بدلنے سے scope وہی،الگ DB path پر الگ۔ Reset صرف guide۔ Theme سے اصل business screen نہ بدلے؛Ctrl+K صرف guide سرچ،Backspace متن ایڈٹ کرے۔
6. Footer tooltip کی اصل width/height اور positions کے ساتھ1020×740 اور760×500 کے screenshots لیں؛100/125/150% DPI پر تصدیق۔ Failed-write اور malformed-file جانچ صرف isolated test profile/temp folder میں،اصل shop یا live Windows settings سے چھیڑ چھاڑ نہیں۔

**دونوں منظور شدہ code حصے یہیں ختم؛اب حقیقی Windows قبولیت درکار ہے،تیسرا نیا feature حصہ یاportion6/installer نہیں۔**
