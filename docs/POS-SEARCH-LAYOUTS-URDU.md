# سیل کاؤنٹر: تین POS سرچ لے آؤٹ (side / dropdown / fullscreen) — رپورٹ (PT-137 / D-131)

> **تاریخ:** ۲۰۲۶-۱۲-۰۲ — مالک کا فرمان: «سیل پی او ایس کے تینوں لے آؤٹ بنانے ہیں، ایک نہیں چننا۔ میرے پاس تینوں ہونے چاہئیں، اور میں سیٹنگ میں جا کر جو لے آؤٹ چاہوں وہ چن سکوں۔» جواب اور رپورٹ پاکستانی اردو رسم الخط میں۔ کوئی ورژن/نسخہ نہیں بڑھایا گیا (مالک نے نہیں کہا)؛ **نسخہ۰٫۱۷۴٫۰ Hibiscus برقرار** (Poppy رہائی رنگ برقرار)۔ یہ ۱۶-حصوں کے منصوبے کا حصہ نہیں — مالک کا براہِ راست حکم۔

## کیا بنایا گیا — تینوں لے آؤٹ، ایک ہی کارٹ

| لے آؤٹ | کی ری (`pos.searchLayout`) | لاجک |
|---|---|---|
| **۱ — سائیڈ سرچ (موجودہ ڈیفالٹ)** | `side` | reserved سائیڈ پین؛ موجودہ منظور شدہ رویہ — کوئی تبدیلی نہیں |
| **۲ — فل کارٹ + ٹاپ سرچ (آدھی اسکرین لسٹ)** | `dropdown` | کارٹ پوری چوڑائی؛ سرچ کے نتیجے اوپر سے ۵۰٪ اونچائی والی تفصیلی لسٹ میں؛ کلک/Enter سے ایڈ |
| **۳ — فل کارٹ + ٹاپ سرچ (پورے اسکرین گرڈ)** | `fullscreen` | کارٹ پوری چوڑائی؛ نتیجے بڑے فوٹو کارڈز (300×252) کی گرڈ میں پوری جگہ پر |

- **Settings → App name & icon → «POS layout»** (Appearance کے فوراً نیچے؛ owner-only ComboBox + "Saved: …" سطر)۔ انداز وہی ہے جو appearance picker کا ہے: **چناؤ بدلتے ہی کھلا کاؤنٹر فوراً بدل جاتا ہے** (session preview)، **Save دبانے پر** وہی پرماننٹ سیو ہوتا ہے، اور **بالکل reopen/restart پر محفوظ choice ہی واپس آتی ہے**۔ بغیر Save کے Settings بند کریں تو preview واپس saved پر جھٹک جاتی ہے (appearance کی طرح)۔
- **Owner-gating ہر طریقے سے نافذ:** Settings screen پر picker بغیر owner کے **disabled**؛ SettingsService کی `Validate` `pos.searchLayout` کو صرف `side|dropdown|fullscreen` قبول کرتی ہے (corrupt/missing = `side`)؛ **atomic SaveEditForm کی dictionary owner نہ ہونے پر pos.searchLayout کو چھیڑتی ہی نہیں** (Appearance والی guard کی نقل)؛ owner-only set پر لگی غیر مالک save کوئی معمولی key چھونے سے پورا بچ نہیں جاتا۔
- **Persistence:** `042_pos_search_layout.sql` (INSERT OR IGNORE — موجودہ shops پر کچھ overwrite نہیں) + `SettingsService.EnsureDefaults` میں `Text("pos.searchLayout", "side")`؛ MigrationRunner کے طریقے سے ہمیشہ `side` پر بوت۔
- **Cart کبھی rebuild نہیں ہوتا** — ایک ہی `PosViewModel`، ایک ہی `Cart` ObservableCollection؛ لے آؤٹ بدلنا صرف Grid column کی چوڑائی + Visibility کی تبدیلی ہے؛ in-flight bill ختم نہیں ہوتا۔ پرافٹ میتھڈ، ڈسکاؤنٹ/ریٹ حساب، کارٹ کالمز دائیں-بائیں، رسید/PDF — **کوئی ردّوبدل نہیں**۔
- **Layout counter کے Grid.Row=1 میں search entry پہلے سے full-width تھی** — تینوں لے آؤٹ میں وہ جگہ برقرار؛ سائیڈ پر موجودہ ترتیبی Pan/column 2.4* بھی unchanged۔

## ہر لے آؤٹ میں لازمی نظر آتا ہے

- **فوٹو** (existing `PhotoPath`/`HasNoPhoto` — «No photo» placeholder)، **نام + Generic**، **Strength / Pack** (`StrengthLabel`/`PackSizeLabel`)، **موجودہ اسٹاک** (`StockLabel` کے ساتھ "In stock: …" اور نئی `StockLowConverter` — `ReorderLevel > 0 && StockBase <= ReorderLevel` پر **WarningBrush**؛ سائیڈ والے موجودہ پین میں بھی کم-اسٹاک bold+warning شامل کر دی گئی)، **ریٹ** (`RetailText`)، **فارمولا/یونٹ** (`PackLabel` + Unit picker)، اور **کارٹ** (مکمل بے تبدیل)۔
- کم جگہ / اسٹاک نظر نہ آنے کا مسئلہ کسی لے آؤٹ میں نہیں: dropdown rows ایک سطر میں 66px فوٹو + تفصیل؛ fullscreen کارڈز بڑے؛ سائیڈ پین میں اسٹاک bold ہو جاتی ہے۔

## ٹیکنیکل شکل

- **AppServices:** `SettingsSaved` event (ہینڈلر exceptions catch+log، save کبھی نہیں گراتا)، `PosSearchLayoutOverride` (session preview)، `PreviewPosSearchLayout`/`ClearPosSearchLayoutPreview` — appearance picker کا pattern۔
- **PosViewModel:** ctor میں `SettingsSaved` subscribe؛ `SearchLayout` (override ترجیح، ورنہ DB، corrupt=side)؛ `SearchLayoutChanged` event؛ `DetachSearchLayout` (view unload پر unsubscribe)۔
- **PosView.xaml:** `SearchDropdownPanel` (Grid.Column=2, Top 50%, detal row template `SearchResultRowTemplate`) اور `SearchFullscreenPanel` (Grid.Column=2, پوری جگہ، `WrapPanel` کارڈ گرڈ `SearchResultCardTemplate`) — دونوں `Collapsed` شروع میں، `Products`/`SearchHint`/`IsSearchGuessing`/`CloseSearchResultsCommand` پر bind؛ side panel اور cart untouched۔ `SearchColumn`/`WorkspaceGapColumn` named — code-behind 0-width کرتا ہے (پورا layout XAML میں نہیں ہلایا گیا: خطرہ کم)۔
- **PosView.xaml.cs:** `Attach/DetachSearchLayout` (Loaded/Unloaded)، `ApplySearchLayout()` — side⇒Normal، ورنہ col 0 + gap 0 + side panel collapsed؛ overlay صرف `IsSearchResultsOpen` پر ظاہر/چھپتا ہے؛ `FocusFirstResultButton` (product-bound first button — Close بٹن کو کبھی focus نہیں)، Down-arrow search box سے overlay میں، Enter overlay میں = Add (positioned panel buttons native Activation برقرار)، Esc = close + واپس search box میں۔
- **SettingsViewModel:** `SelectedPosLayout` preview + `PreviewPosSearchLayout`، Save-path پر pos.searchLayout صرف owner-staged اور صرف commit پر `NotifySettingsSaved()` (ناکام save پر preview متاثر نہیں ہوتی — counter re-read صرف اس وقت جب حقیقت میں DB بدل چکا ہو)، `Load()` پر `ClearPosSearchLayoutPreview()` (reopen = saved)؛ `PosLayoutSummary`/`CanChangePosSearchLayout`۔
- **check_repo.py:** نیا additive pin `check_pos_search_layout_options()` — **157/157 OK** (156 baseline + 1؛ کچھ weaken نہیں کیا)۔

## سوالات (جو مالک نے نہیں دیے — اندازے مالک کے روشن حکم سے)

1. default = `side` (پرانا APPROVED رویہ) — مالک نے کہا «موجودہ ڈیفالٹ … یہی ڈیفالٹ رہے گی»۔
2. Layout 2 = half-screen (فزیکل طور پر CounterWorkspace کا 50%؛ «آدھی اسکرین» لفظ سے)۔
3. Layout 3 = WrapPanel کارڈ گرڈ (300×252 کارڈز) — «پوری اسکرین / گرڈ» لفظ سے۔
4. Settings میں جگہ = App name & icon tab (Appearance کا پڑوسی) — مالک نے بالکل جگہ نہیں بتائی؛ Appearance picker کے pattern کی نقل۔
5. Setting save **پہلے** فوراً live preview؛ DB پر commit Save دبانے پر؛ **reopen = saved** (appearance جیسے) — مالک کا «سیٹنگ بدلتے ہی لے آؤٹ بدل جائے بغیر ری اسٹارٹ … ایپ بند کر کے کھولنے پر بھی میرا چنا ہوا لے آؤٹ رہے» انہی دونوں سے پورا ہوتا ہے۔
6. کم اسٹاک حد = موجودہ `ReorderLevel` (نئی کوئی حد متعارف نہیں کرائی)۔
7. بینچ/دکان کے دوسرا کمپیوٹر پر restart کے بعد بھی choice — DB (`settings` table) میں lives۔
8. پرافٹ میتھڈ/ڈسکاؤنٹ/کارٹ کالمز/رسید/PDF کوئی ردّوبدل نہیں — شرط پوری۔
9. designs/ خاکے commit میں شامل نہیں کیے۔
10. کوئی نئی release/ورژن bump نہیں (مالک نے نہیں کہا)؛ v0.174.0 Hibiscus برقرار۔
11. ہر لے آؤٹ میں auto-add (بغیر Enter/click) جان بوجھ کر نہیں (خطرناک) — صرف کلک/Enter/Double تو موجودہ SearchMatchesGrid جیسی deliberate action۔
12. ایک Settings row میں 3 radio/ComboBox؛ multi-select نہیں۔

## جانچ اور نتائج

- `python3 tools/check_repo.py` → **157/157 OK** · Py-grammar حصہ checker کے اندر (539→540 فائلیں error-node پاک) ۔
- Windows CI: **دیکھیں «CI ورڈکٹ» نیچے** — Release build + synthetic suite + WPF page smoke؛ **متوقع کل 4383 برقرار** (کوئی نیا public C# assertion نہیں؛ Desktop/WPF صرف Windows پر test ہوتا ہے)؛ **4383 کو کبھی «چلا / سبز» نہیں کہا جاتا**۔
- کمٹ `26c3081` → branch `arena/5ed934d6-area11a` پر push۔
- **عملی قبولیت (Windows PC) کھلی:** تینوں Settings choices بدلنا فوراً + Save کے بعد reopen؛ restart پر برقرار؛ dropdown میں آدھی اسکرین لسٹ میں stock/rate/photo؛ fullscreen میں گرڈ؛ سائیڈ میں تبدیلی نہیں؛ کم اسٹاک اشیاء Warning color میں؛ کی بورڈ (Down/Enter/Esc)؛ ایک وقت میں ایک overlay۔

## حدود

- WPF ونڈو Linux sandbox میں نہیں چلتی — binding/handler کا ثبوت static جائزہ + Windows CI تک محدود ہے؛ اصل تصدیق مالک کے PC پر باقی۔
- Layout 2 کا «آدھی اسکرین» ایک calibrated percentage ہے (50%)؛ ڈیزائن منظور ہونے پر ایک جگہ سے بدلنا آسان ہے۔
- Preview ایک ہی session میں فوری ہے؛ دوسرا کمپیوٹر/دوسرا ونڈو بھی اسی CPU notification سے چلتا ہے؛ multi-register ایک ہی وقت میں نہیں مانا گیا۔
- نسخہ bump / نئی ریلیز مالک کی اجازت کے بغیر نہیں کی گئی۔

## CI ورڈکٹ

> **Windows CI run [46805982782](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46805982782) — سبز** (`26c3081`): Release build + مکمل synthetic suite + WPF page smoke (Windows 2022, .NET 10)۔ کوئی نیا public C# assertion نہیں؛ **متوقع کل 4383 برقرار** (count log block truncated رہا؛ نقل نہیں کی گئی)۔ `check_repo.py` **157/157**۔
