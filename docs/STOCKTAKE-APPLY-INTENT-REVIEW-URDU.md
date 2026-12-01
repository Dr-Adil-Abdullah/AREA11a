# PT-95 — Apply کے دیکھی ہوئی sheet سے تعلق اور read/reset کا جائزہ

> **تازہ PT-96:** اگلے `next` پر [bounded Apply intent/receipt/read-reset کی source اصلاح](STOCKTAKE-APPLY-INTENT-OUTCOME-URDU.md) v0.153.0 میں؛47 نئے C# cases/3905 suite اور Windows UNRUN۔ نیچے PT-95 کی تشخیص/30 Python plans اپنے پرانے source کا تاریخی جائزہ ہیں،نئی implementation کا runtime ثبوت نہیں۔

**⏳ 2026-11-10؛v0.152.0 Periwinkle،base `c99a95048c123450f28152d36513b94d9783e73e`۔** مالک کے `next` سے [PT-94 کے بعد](STOCKTAKE-SESSION-MUTATION-OUTCOME-URDU.md) صرف اگلا محدود جائزہ کیا۔ **Production code،C# tests،migrations،version،theme،icon،runners اور guide نہیں بدلے؛یہ اصلاح نہیں۔** D-120/A طے ہے: متعلقہ stock بدلنے پر پورا Apply refuse،پرانی sheet محفوظ،cancel/new/recount؛نئی baseline یا B والا live correction نہیں۔

## ⏳ آسان الفاظ میں خطرہ

مالک نے اسکرین پر90 دیکھا۔ کسی دوسرے مجاز شخص نے اسی sheet میں80 گنا،مگر stock ابھی100 ہی ہے۔ موجودہ Apply تازہ DB کی80 پڑھ کر stock80 کر سکتا ہے؛**stock نہ بدلنے کی D-120 حفاظت اپنی جگہ درست ہے،لیکن یہ مالک کی دیکھی ہوئی90 کی منظوری کا ثبوت نہیں۔** اسی طرح نئی counted row،Clear یا نیا found count اس سیٹ کو بدل سکتا ہے جسے Apply کرے گا۔

یہ خراب جمع تفریق یا جزوی transaction کا دعویٰ نہیں۔ SQL transaction موجودہ rows کو ایک ساتھ لاگو کرتا ہے؛خلا یہ ہے کہ درخواست میں reviewed sheet/token نہیں آتا۔ نمبر یا note واپس پہلے جیسے ہونے سے بھی count revision بدل سکتی ہے۔

## ⏳ source میں موجود حفاظت اور باقی خلا

مراجع اسی base کی line numbers ہیں؛اصل C#/WPF چلانے کا دعویٰ نہیں۔

|جگہ|پہلے سے درست/موجود|باقی حد|
|---|---|---|
|`StockTakeService.cs:347–380`،`SnapshotReadAccess.cs`|Owner precheck،write-Tx میں current active stored role/session/module،current cost projection،observed outcome اور friendly known/unknown failure|`Apply(user, sessionId, note)` میں displayed-version argument نہیں؛current authorized owner ہونا reviewed count-set کی منظوری نہیں|
|`StockTakeService.cs:384–412`|موجود/open session،کم ازکم ایک counted row؛پورے منتخب counted set کا D-120 stock preflight پہلے|تازہ `counted_qty_base IS NOT NULL` query چلتی ہے؛پرانی screen کی count،Clear،نئی row،count ABA یا session-note سے موازنہ نہیں|
|`StockTakeService.cs:421–540`|finite/nonnegative/whole-unit checks،frozen-cost variance،uncounted≠zero،GINTI،stock/movement/status/audit ایک Tx؛once-only|بیس unit موجودہ product سے آتی ہے۔ نئی displayed-intent baseline کی dependencies واضح کرنا باقی؛pack change سے لازماً غلط stock conversion ثابت نہیں،Apply دوبارہ entered boxes convert نہیں کرتا|
|`StockTakeModels.cs:139–157` اور service:532–540|computed result میںcode،diff/totals،new batches/warnings؛money policy سے mask|mutable result؛session ID/immutable exact stored-session receipt نہیں۔ normal code حساب لوٹاتا ہے،UPDATE کے بعد stored session دوبارہ capture نہیں کرتا۔ اس سے کسی موجود trigger کی خرابی فرض نہیں کی گئی|
|`StockTakeViewModel.cs:560–586`|shared `RunPosting`،pinned typed count پر روک،failure observation،success acknowledgement|صرف `_session.Id` اور`OpenNote` call میں جاتے ہیں؛`_sessionEdit`/version یا reviewed count-set لازم نہیں؛read-handoff ناکام ہونے کے بعد بھی session بچا ہو تو Apply کا اپنا check صرف null ہے|
|VM:587–610 اور`PostingAttemptGuard.cs:41–49`|ack کے بعد reset،reset کے دوران پہلے exception پر عموماً CommittedNeedsReset برقرار|result صرف local variable،field میں محفوظ receipt نہیں۔ **CompleteReset آخری SetStatus سے پہلے ہے۔** بعد کا status/property callback throw کرے تو ObserveException صرف InFlight بدلتا ہے،Ready نہیں؛SAVED warning مل سکتی ہے مگر guard خود sticky نہیں رہتا۔ یہ source-order خطرہ ہے،observed WPF failure نہیں|

ایک applied session دوبارہ Apply کرنے پر service کا open-check اب بھی روکتا ہے؛اس جائزے نے ایک ہی session کا stock دوبارہ post ہونا ثابت نہیں کیا۔ آخری callback کے بعد guard کھلنے کا مسئلہ receipt/warning برقرار رہنے اور دوسرے actions کے بارے میں ہے،once-only کو غیر موجود کہنا غلط ہوگا۔

## ⏳ read،navigation اور input کی حد

- **Load کا معنی:** VM:264–280 میں `Current()` پہلے newest open،ورنہ newest historical session ڈھونڈتا ہے۔ صرف cancellation reason کا الگ pinned session ID اسے بدلتا ہے۔ عام Refresh ایک الگ نئے open session کی طرف جا سکتا ہے؛یہ خودکار write نہیں،مگر پرانی Apply-note/intent خاموش اس کے ساتھ نہیں جانا چاہیے۔ Multiple open sessions اب بھی جائز compatibility ہیں؛انہیں منع نہیں کیا۔
- **ناکام read ≠ خالی shop:** service:594–617 میں Current validation/read failure پر null،اور empty DB پر بھی null دیتا ہے۔ VM:267 پھر Invalidate کرکے لوٹ جاتا ہے؛اس branch میں واضح failure status نہیں بنتا۔ History الگ read ہے؛اس کے failure پر empty list مل سکتی ہے۔ `LoadSessionEdit` خود ایک coherent authorized session/sheet snapshot ہے؛اس کی موجودہ حفاظت کو غیر coherent نہیں کہا گیا۔ پوری page کے الگ reads کا failure/result protocol پھر بھی ادھورا ہے۔
- **ناکام handoff:** VM:330–350 میں Adopt پہلے `_session`/`_sessionEdit` بدلتا ہے،پھر photos،Lines callbacks،History/selection۔ Load/ReloadSheet catches:283–312 صرف `_sessionEdit=null` کرتے ہیں؛session یا پرانی/جزوی visible lines رہ سکتی ہیں۔ Cancel nonnull form مانگتا ہے،مگر Apply نہیں۔ مستقبل کی اصلاح کو failed/partial review کے بعد posting روکنی ہوگی،typed input مٹانا اس کا حل نہیں۔ Photos صرف display enrichment ہیں،write کا ثبوت نہیں۔
- **note کا دو جگہ استعمال:** XAML میں OpenNote کا textbox **Open a new stock-take** کے تحت ہے؛Apply اسی property کو note مان کر موجودہ session.note overwrite کر سکتا ہے،اور success اسے consume کرتا ہے۔ یہ پہلے سے موجود dataflow ہے،اس review نے اسے ختم یا نئے مالی اصول سے نہیں بدلا۔ Apply intent میں note کی نسبت صاف اور pinned رکھنا،اور اگلے Open کی الگ typing محفوظ رکھنا ضروری ہے؛اگر واقعی semantics کا انتخاب بدلنا لازم ہوا تو الگ سادہ سوال ہوگا۔
- **reset کی بقایا state:** Apply Lines/Found/History اور session/form صاف کرتا ہے،مگر `_foundProduct` کی backing value نہیں؛in-flight setter collection-binding callbacks کو ignore کرتا ہے۔ CancelReason/اس کا session pin بھی باقی رہتا ہے۔ ہر باقی value خطرناک write ثابت نہیں: Add میں null session check ہے،Open/Load selection صاف کرتے ہیں،اور reason کا پرانا session pin غلط session Cancel سے بچاتا ہے۔ پھر بھی successful receipt دکھانے،صرف متعلقہ inputs consume کرنے اور واضح نئی review/navigation کی ترتیب مکمل کرنا باقی ہے۔
- **موجودہ shared حفاظت کو برقرار رکھیں:** unknown outcome اور CompleteReset سے پہلے SAVED callback failure پر CountPageBlocked/RunPosting ابھی review/discard/refresh/دوسرے writers روکتے ہیں۔ PT-94 کے تین session mutators آخری SetStatus کے **بعد** CompleteReset کرتے ہیں؛Apply والا order ان سب کا عمومی نقص نہیں۔

## ✅ محدود SQL evidence —39 migrations،30 plans

الگ temporary synthetic SQLite files،foreign keys On،WAL اورDELETE دونوں؛ہر mode میں درج15 plans۔ اصل Apply rows/batch INSERT+UPDATE/movement/status/skipped SQL،Count/Clear UPDATE،Current SELECT،StockGuard اورSessionEditFingerprint SELECT source سے نکالے۔ **Python نے branch checks،integer-only arithmetic،guard encoding،scope selection،savepoints اورsynthetic audit text چلایا؛C# service،authorization،UnitPolicy،Numbering یا WPF نہیں چلائے۔** یہ مکمل provider/COMMIT failure experiment بھی نہیں۔

seed: owner1؛product1/batch1 book100،count90؛product2/batch2 book50،count40؛product3/batch3 book30،uncounted؛product4 no batch۔ سب synthetic،cost20000؛session1 `ST-SYN-1`،note `reviewed note`۔ اصل revision triggers اور extracted stock_guard capture سے baselines؛تمام count stamps جان بوجھ کر برابر `2026-11-10 12:00:00`۔ ہر case کے بعد savepoint rollback؛sales/purchases/payments صفر اورforeign keys صاف۔

|#|دیکھی sheet کے بعد منتخب interleaving/control|اصل منتخب SQL + Python branch کا محدود نتیجہ|
|---|---|---|
|1|کچھ نہیں بدلا|rows1,2؛batch1=90،ایک skipped؛control|
|2|row1 کو80 count|review fingerprint بدلا،D-120 گزرا؛batch1=80،پرانی90 نہیں|
|3|row1 کاClear|اب صرفrow2 منتخب؛batch1=100 untouched،دو skipped؛Clear کو counted zero نہیں بنایا|
|4|uncounted row3 کو0 count|rows1,2,3؛batch3=0؛یہ دوسرے synthetic count کاصفر ہے،NULL کاخودکارصفرنہیں|
|5|row1 count80 پھر90|query کے displayed value fields واپس برابر،count revision/whole-sheet fingerprint مختلف؛D-120 پھر بھی گزرا|
|6|row1 count90 کے ساتھ نیا note|stock unchanged،sheet revision بدلی؛Apply کی موجودہ query پھر وہی quantity لاگو کرتی ہے|
|7|نئی found row4،count5،اس کی نئی اصل stock baseline|rows1,2,4؛نیاGINTI batchqty5؛پہلی screen پر یہ counted row نہیں تھی|
|8|session.note بدل گیا|session fingerprint بدلا؛stock guard بدلے بغیرApply ممکن|
|9|product1 box_strips2→3|existing session fingerprint **نہیں** بدلا؛D-120 بھی گزرا،batch1=90 base units۔ صرف موجودہ session token دوبارہ استعمال کرکے product semantic context خود محفوظ نہیں ہو جاتا؛اسے غلط arithmetic کا ثبوت نہ سمجھیں|
|10|counted batch1 stock100→99|**control:** پورا preflight refuse،کسی counted stock/movement/status/audit پر write نہیں|
|11|دونوں counted rowsClear|**control:** nothing counted؛کوئی Apply write نہیں|
|12|نیا open session2،اپنی counted row5=70؛Current سےID2|queryID2 منتخب،batch1=70؛reviewedID1 الگ۔ یہ Python کا navigation interleaving ہے،WPF میں بےخبری ثابت نہیں|
|13|session پہلے applied|**control:** open-check refuse؛کوئی دوسریmovement نہیں|
|14|صرف uncounted product3 کاstock30→29|counted set گزرا؛batch1=90؛غیرمتعلق/uncounted stock پر نیا global lock نہیں|
|15|product1 کی current cost/retail بدل دی|frozen line cost20000 برقرار؛دو shortages کاکل400000،نئی current cost سےvaluation نہیں؛control|

یہ30 نئی C# tests یا30 fixes نہیں؛پرانےD-120 کےstock guard اورنئےdisplayed-intent خطرے کی الگ تشخیص ہے۔ برابر fingerprint کا مطلب اجازت یا request identity نہیں،اور یہ Python fingerprint encoding اصل C# encoding کا execution نہیں۔

### دہرائی/شناخت

تمام39 migration SQL لگائیں۔ اوپر والی seed کے بعد Count/Clear کے اصل UPDATE اور StockGuard کے اصل SELECT/Capture SQL استعمال کریں۔ ہر case میں reviewed session+ordered items کی JSON tuple encoding محفوظ کریں،پھر جدول والا interleaving اور Apply کی current-counted query چلائیں۔ ہر منتخب row کی stored stock_guard کو current stock fingerprint سے ملائیں؛پہلے تمام rows کا preflight،پھر actual UPDATE/INSERT SQL۔ صرف integer probes ہیں؛finite/whole validation یہاں Python assertion ہے۔ Session status/applied note/audit مصنوعی owner/stamp کے ساتھ؛skip count اصل SELECT ہے۔ Guard/no-count/closed refusal پر منتخب DB state پہلے اور بعد میں برابر؛ہر scenario کی rollback اور foreign-key check۔ **Count/Clear کے باقی validation/RefreshTotals،AddFound کا پورا public راستہ اور اصل UI callbacks نہیں چلائے۔** یہ description اور hashes اصل service/provider/WPF run کی جگہ نہیں۔

SHA-256:

- StockTakeService: `5ed730f244aec7f195b65bb69dd49ee655d13688682adcc95f874ab8940b0b93`
- StockTakeViewModel: `ce8a707a5228fe188bfeaa975a3a666681ac400a54f7030b87a45661d7479104`
- Apply rows SQL: `3adaa81ef5e20c224172b557eba9d445ed0d1384883d5f8f7c30666f720d460b`
- Count UPDATE: `d5adc56a91aeb066ae16b3f1853400069d60adf8852904e1dd25dde0867068d5`
- Clear UPDATE: `9600e750db21699ede8d60404dc6736e39f724f66d2189e176c1b10b78d7da6b`
- Apply session UPDATE: `ba2bef8b1e4eb9f7e0e52a2dfd16582896d0f3450829e0aecb07b20384cf8d9a`
- Current SELECT: `ad468fdfe0ca531d2536ba6127f7cb851bec5a24cf5b7d487bdf9585b76c27e8`

## ⏳ اگلی اجازت پر bounded implementation کا منصوبہ — ابھی نہیں کیا

1. **الگ checked Apply entry:** displayed session ID/scope اور ایک coherent reviewed sheet/count-set کا nonnull local token۔ Same DB/scope/ID،current open state،count revisions اور متعلقہ displayed semantics کا write-Tx compare،**stock/movement/status/audit سے پہلے**۔ Token خود authorization نہیں؛موجودہ current owner/session/module اور cost projection برقرار رہیں۔ Save کے وقت خود fresh baseline نہ بنائیں؛غلط/بدلے review پر input محفوظ اور واضح نئی review ہو۔
2. **دو الگ baseline:** displayed-intent token اور Open/AddFound کا D-120 frozen stock guard الگ ہیں۔ موجودہ session token اکیلا pack/unit context نہیں باندھتا؛implementation میں dependency واضح کریں،محض اسی token کا نام بدل کر دعویٰ نہ کریں۔ Count/Clear کے local receipt سے visible count تازہ ہو تو Apply review کی حیثیت بھی سچی ہو؛بغیر دیکھے نئی DB baseline خود نہ اپنائیں۔ کسی review/refresh سے stock guard rebase نہیں ہوگا۔ Current price-only edits سے frozen valuation نہیں بدلے گی۔
3. **اصل immutable receipt:** session ID/code،actual stored closed-session/totals،warnings اور affected line identity کی defensive cost-projected receipt اسی write Tx میں۔ پہلے ack اور field میں receipt retain،پھر صرف pinned Apply inputs consume،پھر callbacks،سب سے آخر CompleteReset۔ بعد کے History/cover/print read کو پچھلے commit کا ثبوت نہ بنائیں۔ Existing result/public callers کی compatibility صاف رہے؛legacy unversioned route کو Desktop guarantee نہ کہیں۔
4. **محدود read/reset اصلاح:** empty اور failed current review الگ ہوں۔ Partial collection/cover/history failure کے بعد verified review کے بغیر Apply نہ ہو؛typed intent کو خاموش newest session پر نہ لے جائیں۔ Typed Count،Cancel reason اور آئندہ Open کی typing محفوظ؛صرف متعلقہ derived selection صاف۔ Unknown/SAVED handoff failure پر Refresh/Review/Discard یا دوسرے writer سے guard نہ کھلے،SAVED receipt نہ کھوئے۔ Note کا موجودہ مطلب خاموش نہ بدلیں۔
5. **اصل قواعد اصل:** D-120/A،متعدد sessions،partial-count warning/uncounted≠zero،once-only،GINTI،frozen cost،stock decrements/financial math اور public tests بلاوجہ نہیں بدلنے۔ نیا global stock lock،policy decision،migration یا durable request identity فرض نہ کریں۔ Code بدلے تو AGENTS کے مطابق نیا version/color/icon/runners/docs؛tests صرف additive public path۔
6. **اگلی جانچ کا لازم دائرہ:** fresh/stale/wrong DB/scope/ID،Count/Clear/ABA/new found/set change،current actor/role/grant،stock-change whole-set refusal،failed review اور empty کا فرق،hidden money/defensive receipt/trigger-stored state،statement rollback/deferred-COMMIT unknown۔ الگ actual WPF callback failure،خصوصاً آخری status،reentry،typing اور session navigation۔ Source/Python کو Windows نتیجہ نہ کہیں۔

D-120/A دوبارہ نہیں پوچھا؛کوئی D-121 یا نئی کاروباری policy نہیں بنائی۔ واقعی رکاوٹ والا کاروباری انتخاب نکلا تو ایک بار سادہ MCQ ہوگا۔ Found eligibility/legacy کی پوری حد،Settings/Backup/Sync runtime،guide UI اور حصہ1تا5 کی باقی Windows/provider جانچ ابھی کھلی۔ **❌ حصہ6،durable identity اورinstaller شروع نہیں۔**

## ⏳ اس documentation checkpoint کی جانچ

v0.152.0/3858 suite اور40 تازہ C# cases **UNRUN** برقرار؛یہاں .NET SDK/Windows نہیں۔ مالک کا اصل v0.138.0 **3418PASS/0FAIL/0skip،6m50s** ثابت،pending نہیں؛نئی Desktop یا440 بعد کے cases کا ثبوت نہیں،پرانے30 warnings بھی ختم نہیں کہے۔

- ✅142 repository/static checks؛483 C# grammar parses،5040 static calls اور11085 member references،0 resolution issues۔ یہ compiler نہیں۔
- ✅39 migrations کے ساتھ صرف اوپر کے30 نئے Python review plans؛اسی turn میں پوری3858 suite،تمام49 source-negative یا56 SQLite reference scripts دوبارہ چلنے کا دعویٰ نہیں۔ PT-94 کی سابق جانچ اپنے checkpoint کا الگ ثبوت ہے۔
- ✅Guide/offline parity،3156 native-guide اور309 navigation source/data assertions؛actual WPF نہیں۔ Rules matrix up-to-date؛Progress note کے بعد `make_checklist.py --date 2026-11-10` چلایا،دونوں generated outputs بےتبدیلی۔
- ✅Base `c99a950` کے975 tracked paths موجود؛966 checkout-filtered byte-equivalent برقرار،صرف9 منظورشدہ existing docs بدلیں،ایک نئی review report شامل۔ تمام723 dotnet/tools/runner files،174 پرانی C# test files،39 migrations،version/color/icon/runner count/guide/checklist/rules matrix اصل۔ `.gitattributes` کے CRLF filters لحاظ میں رکھے۔ `git diff --check` صاف۔
- اسی branch `arena/b4b7bf7b-area11a` پر docs-only checkpoint commit/push اور الگ actual remote ref/commit/tree/blob/content verification کے بعد ہی publication کا final دعویٰ ہوگا۔ یہ30 Python plans app certification نہیں۔
