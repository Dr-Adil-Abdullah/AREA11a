# PT-92 — StockTake Count/Clear کی محدود اصلاح

**⏳ v0.151.0 Campanula،2026-11-10؛حصہ5 میں۔** مالک کے `nextg` سے PT-91 کے بعد Count/Clear کی محدود implementation منظور ہوئی۔ [جائزہ](STOCKTAKE-COUNT-CLEAR-REVIEW-URDU.md) میں پرانی اسکرین سے نئی گنتی یا note مٹنے کا خطرہ تھا۔ اب سورس میں اس کے لیے loaded-baseline compare،نتیجے کی الگ حالت اور مشترکہ UI guard شامل ہیں۔ **یہ پوری StockTake یا Windows تکمیل نہیں۔** کوئی نیا کاروباری فیصلہ نہیں بنایا؛D-120/A،D-118/A اورD-119/C برقرار۔

## ⏳ کیا بدلا

1. **قطار اور اس کا مطلب ایک ساتھ:** `Sheet` اور نیا `LoadCountEdit`،`Database.Snapshot` کے query-only read transaction میں authorized row/session/pack/base-unit/whole-unit policy پڑھتے ہیں۔ immutable `StockTakeCountEditForm` اور local `EditVersion` ملتے ہیں۔ نہ Save کے وقت نئی baseline بنائی جاتی ہے،نہ Refresh کو کامیاب پچھلے write کا ثبوت کہتے ہیں۔ Snapshot read اکیلا بعد کے write کو محفوظ نہیں کرتا؛نیچے write-Tx comparison لازم ہے۔
2. **Count/Clear سے پہلے موازنہ:** `CountChecked`/`ClearCountChecked` میں nonnull baseline؛اسی write transaction کے اندر current account/role/active/grant/session،same DB/scope/line،open session اور raw count/pack/unit-context کا موازنہ۔ conflict ہو تو نیا count یا Clear نہیں لکھا جاتا۔ مختلف row یا DB کا token قبول نہیں۔ permission کا پرانا precheck بھی برقرار،مگر صرف اسی پر اکتفا نہیں۔
3. **اصل قواعد برقرار:** finite/nonnegative/managed-whole-unit،Packs conversion،`counted−frozen book`،frozen cost اور totals اسی transaction میں۔ صفر واقعی گنا ہوا صفر ہے؛Clear کا NULL ابھی نہیں گنا۔ Price-only change frozen valuation نہیں بدلتی۔ Cost-hidden receipt میں valueNULL اور summaryamount0/CostKnownfalse؛اصل cost اندر حساب میں رہتی ہے۔ کسی unit کے fractional/whole کاروباری اصول کو اس migration نے نہیں بدلا۔
4. **اصل محفوظ نتیجہ:** `TransactionOutcome`؛صرف قبلِwrite یا ثابت pre-COMMIT rollback پر `NoCommitConfirmed`۔ COMMIT کے بعد/نامعلوم نتیجے پر safe-retry نہیں۔ successful response میں اصل stored row،trigger کے بعد کے fields،اگلا token اور اسی transaction کے masked session totals کا immutable receipt۔ Reader/form failure کو successful empty receipt نہیں بنایا۔
5. **Desktop کا مشترکہ guard:** Count اور Clear اب Apply والے `RunPosting` سے؛row/session/form،qty/unit/note pin ہوتے ہیں۔ دوسرے row کا انتخاب،Refresh/filter،Open/AddFound/Cancel/Apply پرانے typed count کو خاموش دوسری جگہ نہیں لے جاتے۔ receipt کی تصدیق اور acknowledgement پہلے،پھر backing input صاف،پھر UI callbacks؛کامیاب Count/Clear اب خودکار Sheet/History/cover reads نہیں کرتے۔ نتیجہ نامعلوم یا SAVED-cleanup failure ہو تو shared guard بند رہتا ہے،input/متعلقہنتیجہ چھپانے کے لیے Refresh/Review/Discard استعمال نہیں ہو سکتے۔
6. **واضح review/discard:** `Review this row (keep input)` صرف اسی row کی تازہ حالت پڑھتا،typed input رکھتا اور NEW Save/Clear سے پہلے count/pack دوبارہ دیکھنے کا پیغام دیتا ہے۔ یہ خودکار retry نہیں۔ `Discard typed input only` صرف local input چھوڑتا ہے؛DB count نہیں مٹاتا۔ نامعلوم write کی حالت میں دونوں بند۔ Save/Clear کے بعد وہی row منتخب رہتی ہے؛خودکار اگلی uncounted row پر چھلانگ نہیں۔
7. **Apply کے ساتھ guard کی ضروری ہم آہنگی:** successful Apply اپنے consumed session/row/input/list references صاف کرتا ہے؛guard بند ہونے کے دوران public Refresh کو اندر سے bypass نہیں کرتا۔ اب کامیابی پر خودکار History reload نہیں؛واضح اگلے Refresh سے دیکھا جاتا ہے۔ Apply کا Core stock/movement/frozen-cost/preflight/outcome حصہ نہیں بدلا۔

## ⏳ Migration 039 — edit revision ہے،operation identity نہیں

پہلی **38 migrations اصل**؛نئی `039_stock_take_count_edit.sql`:

- `stock_take_items.count_revision` پرانے rows کے لیے0۔ Count fields/note کے ہر UPDATE پر revision بڑھتی ہے،خواہ Clear پہلے سے خالی row پر ہو یا وقت/مقدار وہی ہو۔ اسی لیے90→80→90 یا ایکsecond میں تبدیلی پر پرانا editor معتبر نہیں بنتا۔ یہ پوری audit history یا ہر user کی شناخت کا متبادل نہیں۔
- product کی pack/base-unit/active تبدیلی،insert/delete پر الگ packrevision؛واپس پہلے pack پر آنے کی evidence رہتی ہے۔ price یا حقیقی pack-no-op اس revision کو نہیں بڑھاتا۔
- unit کے name/active/whole-only یاinsert/delete پر shared policyrevision۔ **جان بوجھ کر محتاط حد:** کسی بھی managed unit کے ایسے بدلنے پر کھلا count editor دوبارہ review مانگ سکتا ہے،چاہے دوسری unit بدلی ہو۔ sort-only change اس میں نہیں۔ یہ shop-wide business lock نہیں۔
- missing pack/policy evidence پر refusal؛default0 سے فرضی verification نہیں۔ old count،stock quantity،frozen cost اورmigration038 stock baseline جوں کے توں؛update سے پرانی StockTake کی نامعلوم stockbaseline کو جائز نہیں بنا دیا۔
- revisions اسی transaction کے ساتھ rollback ہوتی ہیں۔ deleted revision metadata/trigger tampering،malicious raw SQL،restore/cloud merge یاmixed-old-binaries کی مکمل حفاظتی ضمانت نہیں۔ سب counters کا یکساں upgrade،provider/LAN/performance تجربہ باقی ہے۔

Count-edit revision اورD-120stockrevision **دو مختلف چیزیں** ہیں۔ Count/Clear یا Review کبھی `CaptureStockGuard` نہیں چلاتے۔ stock بدلے تو پورا Apply پہلے کی طرح پرانیsheet رکھ کرcancel/new/recount مانگتا ہے۔ countedit سےstockbaselineتازہنہیںہوتی۔

## ⏳ Legacy API کی صاف حد

پرانے public `Count`/`ClearCount` میں optional expected baseline شامل ہے۔ **Sessions-enabled Desktop میں null baseline بند**؛Desktop اب صرف checked methods استعمال کرتا ہے۔ Sessions-disabled پرانے automation/test hosts کی unversioned API مطابقت کے لیے باقی ہے؛اس راستے کو stale-editor protection کی سند نہیں کہتے۔ supplied baseline وہاں بھی compare ہوتی ہے،current writer/observed outcome/receipt وہاں بھی ہیں۔ mixed-old/new app یا دوسرے غیرمنتقل writers سے پوری حفاظت کا دعویٰ نہیں۔ اصل tests نہیں بدلے۔

## ✅ محدود جانچ / ⏳ اصل .NET اور WPF باقی

- ✅ **141 repository/static checks**؛C# grammar اور member-reference checks شامل،اصل compiler نہیں۔ Native guide/offline کتاب کی parity،3156 guide static/data اور309 navigation checks پاس؛صرفstock.count میں وضاحت،چھ roots/96topics برقرار۔
- ✅ نئی lexical gate کی **73 mutation مثالیں** مسترد،اصل bytes بحال؛تمام **48 source-negative scripts** پاس۔ یہ code کی عبارت/ترتیب کی جانچ ہے،runtime test نہیں۔
- ✅ **39 migrations،44 نئے WAL+DELETE extracted-SQL/trigger/upgrade/rollback plans**؛count/note/clear/equal-write،pack/unit/base/activeABA،missing evidence،closedstatus،price/no-op/sort،stock baseline نہ بدلنا اور38→39upgrade۔ Pythonاپنا fingerprintencoding،branching،transactionsاورconversionچلاتاہے؛اصلC#authorization/session/COMMITfault/WPFنہیں۔ تمام **55 SQLite reference scripts** نئیschemaکےساتھپاس؛اسکومالککیC#suiteکانتیجہنہکہیں۔
- ⏳ **40 نئے additive public-service C# cases؛3818 کی پوری متوقع suite UNRUN۔** staleSave/Clear/notes/ABA،packreview،wrongDB/line/null،closed/actor/grant/session،hiddenmoney،invalidcount،D-120نہrebase،rollback/retry،triggerstoredreceipt،deferredCOMMITunknownاورexistingpublicguardکےcasesلکھےہیں،چلائےنہیں۔ Whole-only tests کی اپنی synthetic fixture میں tablet پرwhole-only صراحتاًOn؛production unit semantics نہیں بدلیں۔
- ✅ مالک کا v0.138.0 Windows/.NET10 **3418PASS/0FAIL/0skip،6m50s** پہلے سے ثابت ہے؛pending نہیں۔ اس کے بعد کے400cases اور نئیDesktop اس سے ثابت نہیں۔ پرانے30warnings حل کہے نہیں۔ یہاں .NET SDK/Windows موجود نہیں۔

## ⏳ Windows/provider/WPF قبولیت

صرف isolated synthetic shop میں Debug/Release Core/Tests/Desktop اور3818/0fail/0skip؛39migrationledger؛38سے39upgrade؛دونوںeditorsکیSave/Save،Save/Clear،Clear/Save،Clear/Clear؛note-only/ایکsecondABA؛pack/unitpolicyforward/back؛revoked/inactive/sessionchanged؛same-lineexplicitreviewاورlocaldiscard؛typedinputکےساتھselection/filter/Refresh/Open/Apply/Cancel/AddFound؛double-click/reentry؛callback/collection/statusfailure؛before/aftertrigger/rollback/busy/deferredCOMMITunknown؛SAVED/unknownwarningکیبقا؛receiptکےبعدUItotalsاورcostmask؛legacydisabled/enabledrouteفرق؛بڑےsheetکیreadperformance،LAN/WAL/DELETEاورmixed-versionupgradeاحتیاط۔ Source/static/Python ان کی تکمیل نہیں۔ حقیقی دکان یاlive money پر تجربہ نہیں کیا۔

## ⏳ پچھلے تین checkpoints کا مختصر مجموعہ

- **PT-90:** مالک کاD-120/A؛stockchangeguard کا source اور30tests؛Windowsباقی۔
- **PT-91:** Count/Clearکےخطرےکا12syntheticplansسےصرفreview؛productioncodeنہیںبدلا۔
- **PT-92:** loadedcount/pack/policyrevisionguard،checkedoutcome/receiptاورDesktoppinnedinputکییہمحدودsourceاصلاح،40مزیدtests؛اصل.NET/WPFباقی۔

یہ تین checkpoints،تین مکمل certified business portions نہیں۔ حصہ5،1تا5کےباقیکاماورضروریWindowsتصدیقابھیکھلیہیں۔

## ⏳ اگلا الگ کام

نئی اجازت پر StockTake کے **Open/AddFound/Cancel کے observed outcomes اور موجودہ displayed session/intent** کا محدود جائزہ؛Apply کا displayed-sheet/count-intent guard،read/reset failureکیباقیحد،SettingsBackup/Sync bookkeeping،guideUIاور1تا5کیWindows/providerتصدیق الگباقی۔ **❌ حصہ6/durableoperationidentity/installerشروعنہیں۔** D-120/Aدوبارہنہیںپوچھنا۔

## ✅ پرانا کام محفوظ رکھنے کی جانچ

پچھلے `e98fde1` کے تمام963trackedpaths برقرار؛172پرانےC#testfilesاور38پرانیمigrationsلفظبہلفظاصل۔ Count/ClearکےاصلUPDATE،conversion/frozenvaluationاورRefreshTotalsاصل؛صرفپہلےauthorization/CAS،بعدreceiptاورobservedoutcomeاضافی۔ Open/AddFound/ApplyCore/Cancel/Current/History/document/foundsearchاورD-120stockguardhelpersاصل؛باقیCoreمالیحساب/DB/Tx/Startup/Focusنہیںبدلے۔ Runnerمیںصرفversion/name/3818count؛95guide topics/R3metadata،120numbereddecisionsاورتمامپرانیrelease rowsاصل۔ نئیbrandCampanula/#405F8Eکاwhitecontrast6.47:1؛theme/iconرنگہمآہنگ۔ Checklistکے57partialstatusesاصل؛rulesmatrixمیںdocumentationtraceاضافی،StockTakeکوپورامکملmarkنہیںکیا۔

## ⏳ بعد کا PT-93 جائزہ

[Open/AddFound/Cancel کا محدود جائزہ](STOCKTAKE-SESSION-MUTATORS-REVIEW-URDU.md) درج؛اصلاح نہیں۔ اب اگلا کام نئی اجازت پر انہی کے observed outcomes/current intent/receipt اور UI guard کی bounded implementation ہے؛اوپر اگلاreview والا جملہ PT-92 کے وقت کی حد ہے۔ Count/Clear اورD-120 کیپچھلیمحدودsourceحفاظتاصل،پوریStockTake/Windowsاببھیباقی۔
