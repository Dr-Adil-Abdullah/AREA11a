# حصہ ۷ — کاؤنٹر، پروفائل کارڈ، خرید سپلائر ترتیب اور کاروباری تاریخ (v0.173.0 Lantana — Poppy رہائی رنگ)

**فیصلہ:** [D-127](OWNER-DECISIONS.md#decision-d-127) (مالک کے رولنگ 2026-12-01 اور 2026-12-01 کے سوال-جواب) · **مسئلہ/سیریز:** PT-133 · **رنگ:** Poppy `#8A3324` (مالک کا رہائی رنگ بدستور برقرار — D-126) · **Dark:** `#57200F` · **Soft:** `#F6EFEC`

## کیا بدلا — صرف وہی جو منظور ہوا

### ۱) کاروباری تاریخ: ہمیشہ مقامی موجودہ تاریخ (کوئی تبدیلی نہیں، تصدیق کی گئی)

- کوئی owner-settable "کاروباری تاریخ" موجود نہیں اور نہیں بنائی گئی؛ حالیہ کلید کلید `Clock.Today()`/`Clock.Now()` (Spec 5.1.3) میں ہے جو `TimeSource.Now` پر مبنی ہے — انٹرنیٹ ملے تو وقت سرور سے درست ہو کر (D-92 کی حدود: زیادہ سے زیادہ ۳۰ دن؛ غلط جواب رد) اور نہ ملے تو کمپیوٹر کی اپنی گھڑی۔
- Settings/دیتابیس میں کسی `business.date` جیسی کلید کی تلاش: کوئی نہیں ملی۔ کاروباری تاریخ کا کوئی override راستہ موجود نہیں — یہی مالک کا فیصلہ ("local_only") لاگو رہا۔
- `TimeSource` / `Clock` / بل کی مہر — کچھ بدلا نہیں؛ رسید/پی ڈی ایف کی سفید کاغذ شکل اور تمام تاریخیں بعینہٖ۔

### ۲) نیا الگ «Full screen» ٹک (Focus Guard سے بالکل الگ)

- نئی کلید `lockdown.fullscreen` ("lockdown.focusGuard" کے بعد) — **ڈیفالٹ آف**؛ صرف **مالک** بدل سکتا ہے (audited `SaveEditForm` path؛ cashier/manager کے لیے refusal)؛ `SetUiOnly` سے بچاتا ہے؛ RequiresOwner رجسٹر میں درج — سب Focus Guard والے انہی راستوں سے۔
- کیا کرتا ہے: شاپ ونڈو **maximized** رہتی ہے + **minimize بکس غائب** + Windows کو taskbar چھپانے کی درخواست۔ **اور کچھ نہیں**: کوئی away detection نہیں، کوئی prompt نہیں، کوئی telemetry/up-episode نہیں، Screen lock (Focus Guard) پر کوئی اثر نہیں — اور نہ الٹا۔ دونوں ساتھ ٹک = locked kiosk؛ دونوں الگ الگ بھی چل سکتے ہیں۔
- لاگو ہونا: shell window کھلتے وقت (`ApplyLockdownChrome` / `OnShellStateChanged`)، اور **Settings Save کرتے ہی فوراً** (`LockdownChromeChanged`)؛ ری اسٹارٹ کا انتظار نہیں۔
- صرف Full screen on ہو (Focus Guard off) اور ونڈو minimize ہو جائے تو ونڈو فوراً Maximized پر واپس — لیکن **کوئی episode نہیں بنتا، کوئی box نہیں** (Win+Min راستہ ہے تو صرف فریم واپس آتا ہے)۔
- read خرابی پر: **full screen OFF** مانا جاتا ہے (taskbar خاموشی سے کبھی نہیں چھپتی)؛ Settings صفحے پر CheckBox کے نیچے ہی واضح ہدایت موجود ہے کہ یہ Screen lock نہیں ہے۔
- Save کے تمام مراحل بالکل Focus Guard والے contract پر: pinned form، receipt-verified write، failure پر پورا Save sequence رک جاتا ہے، audit لائن، status لائن میں «Full screen: on/off»۔
- Windows taskbar hide خود بخود نہیں کھلتا — shell بند/Logout یا دونوں سوئچ off ہونے پر `_chromeHidden` کے موجودہ edge-trigger کے مطابق واپس۔

### ۳) کاؤنٹر (POS): منظور شدہ کارٹ کالم + تلاش کا clear (×)

- **منظوری کا حصہ: کارٹ گرڈ کے کالم — Item / Unit / Qty / Rate Rs / Pricing — پہلے سے بعینہٖ موجود تھے**؛ کوئی تبدیلی نہیں کی گئی (مالک نے یہی منظور کیا تھا)۔
- تلاش خانے (MedicineSearchBox) پر اب **×** بٹن: صرف اس وقت دکھائی دیتا ہے جب خانے میں کچھ لکھا ہو؛ دبانے پر `SearchText` خالی ہوتا ہے اور فوری طور پر وہی `FilterProducts()` چلتا ہے جو ٹائپ کر کے مٹانے پر چلتا ہے — کرسر خانے میں ہی رہتا ہے (scan کے لیے تیار)۔
- کمانڈ `ClearSearchCommand` (English UI، POS کے باقی بٹنوں کی طرح)۔

### ۴) خرید (Purchases): سپلائر فہرست میں ترتیب — **کوئی سپلائر چھپتا نہیں**

- پرانا رویہ: تمام active سپلائر الف-ب (`name COLLATE NOCASE`)۔
- نیا رویہ (صرف ترتیب؛ **کوئی سپلائر چھپا یا رد نہیں ہوتا**):
  1. متعلقہ سپلائر اوپر — **پہلے وہ جن کے لیے `product_supplier_directory` میں `is_preferred = 1`** ہے (تازہ خرید تاریخ سب سے اوپر)؛
  2. پھر **genuine purchase history** والے (صرف ترتیب، `last_purchased_at` تازہ ترین اوپر)؛
  3. پھر باقی سب سپلائر — الف-ب ترتیب جیسی پہلے تھی۔
- نیا Core projection `GetSupplierDirectoryRanks()` (`ProductService`) + نئی model `SupplierDirectoryRank` — ایک query، ہر ری-لوڈ پر۔ read خرابی پر: معمول کی الف-ب فہرست غیر بدلی ہوئی رہتی ہے (کوئی error نہیں چلتا)۔
- **نئے سپلائر بنانے کا راستہ وہی پرانی جگہ ہے** (نام/فون/«Add supplier» بٹن بالکل وہیں) — جس سپلائر سے کبھی خرید نہیں ہوئی، اس سے فوراً نیا سپلائر بنا کر خریدنا ہمیشہ ممکن ہے۔
- Picker کے نیچے نئی hint لائن: "Related suppliers first - preferred, then your purchase history (freshest first). Every supplier stays in the list."
- **Hard filter نہیں** — مالک کی تصریح: تیسرا سپلائر (جسے کبھی پہلا نہیں خریدا) بھی فہرست میں نظر آتا رہے گا۔

### ۵) یکساں person card — گاہکوں، سپلائرز اور ڈاکٹرز پر

- نیا مشترک کنٹرول **`PersonCardView`** (`dotnet/Area11.Desktop/Views/PersonCardView.xaml`): تصویر (نہ ہو تو initials کا گول آئینہ، BrandSoft/Emphasis)، نام، **زیادہ سے زیادہ ۳ ہلکی لائنیں** (سب `FieldHint` — muted)، **دائیں طرف ایک بڑا metric** (`MetricValue`) + label (`MetricLabel`) + اختیاری hint۔ تمام رنگ shared theme brushes سے — palette/Light/Dark کے ساتھ خود بدلتی ہے۔
- **Customers:** پرانی head (نام/فون/زمرہ·ستارے·نقاط + udhaar رقم) اب Person Card ہے۔ **Edit / Photos… بٹن بالکل پرانی جگہوں پر ہی** (کارڈ کے اوپر، دائیں سیدھ) — کارڈ کے اندر نہیں (مالک کی ترمیم-درخواست)۔
- **Suppliers:** پرانی head (نام/agency·فون/سرگرمی/آخری خرید + قابلِ پرداخت) اب وہی Person Card۔ Photos بٹن پہلے بھی بنا ہی غیرہ جگہ تھی — غیر بدلی۔
- **Doctors:** صفحے پر پہلے سے کوئی person-detail موجود نہیں تھی؛ اب "Doctors and prescriptions" ٹیب میں گرڈ کی **منتخب قطار** کے لیے وہی Person Card دکھائی دیتا ہے (نام، فون، بلوں کی تعداد، آخری بل، metric = فروخت)۔ قطار منتخب نہ ہو تو کارڈ مکمل hidden — پرانا صفحہ بالکل ویسا ہی رہتا ہے۔ **یہ اضافہ نوٹ رہے: Doctors پر card صرف منتخب قطار کے ساتھ ظاہر ہوتا ہے۔**
- F-42 "extra fields" (مالک کے اپنے سوالات) — ہر جگہ بعینہٖ پرانی طرح، کارڈ کے بالکل نیچے (رکمنگ)۔
- صفحات کا مواد (پرانی صفحات پر جو لائنیں/labels تھے) وہی رکھا گیا — صرف پیراگراف بندی/صورت یکساں ہوئی؛ ترتیب، سائز، فونٹ اصل۔ رسید/پی ڈی ایف، کاروباری منطق، رقم کے فارمولے — صفر چھیڑ۔
- ہر page کی cover تصویر `Photos.CoversFor(user, entity, [id])` سے — صفحہ کی permission gate برقرار؛ خرابی ⇒ initials۔
- **card میں کوئی action button نہیں** (owner's word: actions باہر رہیں)۔

### ۶) بٹن کا ردِ عمل: پورے ایپ میں shared button styles سے

- چاروں shared styles (`PrimaryButton`, `GhostButton`, `SidebarBrandButton`, `HeaderNavButton`) میں `IsPressed` trigger شامل: **0.96 scale + ہلکا opacity dip** — کوئی glow/flash/tick/shake نہیں؛ بنا کسی منطق کے فوری نظر آنے والا "دبا ہوا" احساس۔
- کامیابی/ناکامی کا الگ track/glow نہیں — پہلے سے موجود status text ہی کامیابی/ناکامی کا ذریعہ ہے (مالک کا حکم)۔
- تمام existing بٹن (جو ان styles پر ہیں) خودبخود شامل؛ ان کے behaviour/commands میں کوئی تبدیلی نہیں۔

## ٹیسٹ اور ثابت شدہ حدیں

- ۲ اضافی assertions: `QuietSettingsTests.TheFullScreen_IsTheOwnerOnlyAuditedSwitch` (SetUiOnly/staff refusal + owner audited write)، `MainSettingsSaveOutcomeTests` میں `FullscreenKey` InlineData (followup receipt conflict contract — Focus Guard جیسا)۔
- **متوقع کل 4383** (4381 + 2)؛ `tools/RUN-TESTS.cmd` میں `EXPECTED=4383`۔
- `tools/check_repo.py` **156/156 PASS** (check_bindings کو VM-less کنٹرول کے لیے DependencyProperty-aware کیا گیا؛ ITEM_PROPERTIES کوئی چھوا نہیں)؛ `check_focus_guard_source_negative.py` (60) اور `check_main_settings_source_negative.py` (53) PASS۔
- **یہ حالات Compile/Windows ثبوت نہیں ہیں** — Linux sandbox میں dotnet نہیں؛ اصل build/tests/WPF ظاہری بلکہ Windows CI اور مالک کے اصل PC پر عملی قبولیت سے طے ہوں گے۔
- **حدود:** مالی فارمولے، quote/posting راستہ، رسید/پی ڈی ایف (white paper)، گائیڈ کی تھیم و مواد، fixed dark rail، لی آؤٹ/ترتیب — سب غیر متاثر؛ installer Phase 6 غیر مجاز؛ خاص طور پر Doctors کا card نیا UI اضافہ ہے — مالک چاہے تو اسی حصہ میں الگ سے ہٹ سکتا ہے؛ physical قبولیت ہمیشہ مالک کی ہے۔

## Build / release

| | |
|---|---|
| Version | v0.173.0 |
| CodeName | Lantana |
| Colour | Poppy `#8A3324` (برقرار — D-126) |
| Static | `tools/check_repo.py` 156/156 (اس ہی کمٹ پر) |
| Windows CI | **46711014159 سبز** (commit `cba0bb1`) — Release build + synthetic tests قدم کامیاب؛ حقیقی کل تعداد لوگ EOF کی وجہ سے ظاہر نہیں (4383 صرف متوقع) |
| Physical acceptance | کھلی (مالک کا اصل PC) |

- **Windows CI 46711014159 (commit `cba0bb1`) — سبز؛ Release build + synthetic tests ✓؛ `Test synthetic databases only` قدم سبز؛ Artifact `windows-validation-results` (id 15522931867) محفوظ۔ لوگس کا بلاک EOF پر ناکام رہا اس لیے کل تعداد **ظاہر نہیں** — صرف **4383 متوقع** (2 نئے assertions: `QuietSettingsTests` fullscreen gate + `FullscreenSaveOutcomeTests` FullscreenKey) ہی لکھی جا سکتی ہے، نقل نہیں۔ چھیڑی گئی غلطیاں جو سبز ہونے سے پہلے درست ہوئیں: `PersonCardView` میں نیا `x:Name=` / duplicate `Style=` (MC3079/StaticResource) اور `DisplayName` rename۔ حصہ ۷ کی مالی حدود برقرار۔
