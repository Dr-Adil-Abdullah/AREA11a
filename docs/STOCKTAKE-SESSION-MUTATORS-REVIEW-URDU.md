# PT-93 — StockTake Open/AddFound/Cancel کا محدود جائزہ

> **تازہ PT-94:** مالک کی اگلی اجازت پر انہی تین writers کی محدود اصلاح v0.152.0 میں؛[اصل تبدیلی،جانچ اور باقی حد](STOCKTAKE-SESSION-MUTATION-OUTCOME-URDU.md)۔ نیچے PT-93 کی تشخیص تاریخی ہے؛نئے3858 C# suite/Windows ابھی UNRUN۔

**⏳ 2026-11-10؛ایپ v0.151.0 Campanula،سورس `6dcde4f`۔** مالک کے تازہ `next` سے پچھلے خلاصے کے مطابق صرف Open/AddFound/Cancel کے نتائج اور displayed session/intent کا جائزہ لیا۔ **اس حصے میں code،tests،migrations،version،رنگ،icon،runner یا guide نہیں بدلے۔** نیچے اصلاح کا منصوبہ ہے،نافذ شدہ حفاظت نہیں۔ [PT-92 کی Count/Clear اصلاح](STOCKTAKE-COUNT-EDIT-OUTCOME-URDU.md) اور D-120/A برقرار ہیں۔

## ⏳ سادہ مسئلہ

درخواست DB میں محفوظ ہو جائے،مگر جواب یا اس کے بعد اسکرین کی صفائی ناکام ہو تو دوبارہ دبانا ہمیشہ محفوظ نہیں۔ **Open** دوبارہ الگ StockTake بنا سکتا ہے۔ **AddFound** کی پہلے سے موجود row یا **Cancel** کے بند session کی روک کچھ تکرار روکتی ہے،لیکن یہ نہیں بتاتی کہ پہلے والے شخص کی کون سی درخواست محفوظ ہوئی تھی۔

یہ تین کام اسی وقت stock یا پیسے نہیں بدلتے؛Open سیشن/book بناتا،AddFound گنتی کی row شامل کرتا اور Cancel سیشن بند کرتا ہے۔ پھر بھی غلط سیشن پر گنتی،نئی گنتی کے بعد پرانے ارادے سے Cancel،یا بعد کے Apply کی غلط sheet کا خطرہ اہم ہے۔ Cancel میں count rows رہتی ہیں،مگر session مزید count/Apply کے لیے بند ہو جاتا ہے؛اسے گنتی delete ہونا نہیں کہیں گے۔ Cancel اصل طریقے کے مطابق session.note کو `Cancelled: reason` سے بدلتا ہے؛پرانا opening note محفوظ رہنے کا دعویٰ نہیں۔

## ⏳ موجودہ source میں کیا ملا

| راستہ | پہلے سے موجود حفاظت | باقی حد |
|---|---|---|
| `Open`/`OpenInside` | precheck کے علاوہ **write-Tx میں current authorized reader**؛numbering،session،frozen book،D-120 baseline،totals اور audit ایک Tx؛cost projection | `TransactionOutcome` نہیں دیا جاتا؛ہر failure میں default `NoCommitConfirmed=false`،known rollback اور unknown میں الگ ثبوت نہیں۔ Open ہر جائز call پر نیا session بنا سکتا ہے؛یہ document-number collision نہیں |
| `AddFound` | precheck،writeTx میں session موجود/open،product active؛اسی session/product کی `batch_id IS NULL` row پہلے ہو تو refusal؛insert،D-120 capture اور items_count ایک Tx | writeTx کے اندر Open جیسا current stored actor/grant/session resolver نہیں؛loaded displayed session/product form یا exact saved-line receipt نہیں؛observed outcome بھی نہیں |
| `Cancel` | supplied actor Owner/manager اور وجہ کم ازکم3حروف؛Tx میں session موجود/open؛status/note اور audit ایک ساتھ | supplied `CanManage` کو current stored role/active/session سے اسی Tx میں نہیں ملاتا؛اس نے دوسری تازہ count/addition کے بعد بھی وہی session open پایا تو Cancel کر سکتا ہے؛loaded-sheet intent baseline یا exact receipt/outcome نہیں |
| Desktop تینوں | ابتدا میں `CountPageBlocked`؛پہلے سے blocked Count/Clear/Apply یا pinned count ہو تو روک | ان کی **اپنی** کوشش `RunPosting/TryBegin/ObserveFailure/AcknowledgeCommit` سے نہیں گزرتی۔ پچھلے guard کو دیکھ لینا خود اس action کے نتیجے کا guard نہیں |
| Open کامیابی | returned session سے code/count کے message کی تیاری | پہلے Room/OpenNote صاف،پھر عمومی `Load()`؛یہ `Current()` کا newest open session اٹھاتا ہے،لازماً returned session نہیں |
| AddFound کامیابی | product selection/search صاف،`ReloadSheet()` اور product-name سے found row منتخب | returned line ID/receipt نہیں؛نام منفرد identity نہیں۔ الگ Sheet/covers/History reads یا callback ناکام ہوں تو success handoff کی واضح حالت نہیں |
| Cancel کامیابی | reason صاف،پھر`Load()` | reason صاف ہونے کے بعد callback/read failure کی حفاظت اور SAVED/unknown کی الگ باقی رہنے والی حالت نہیں |

Cancel کا service-entry خلا صرف stale-read نہیں: اس method میں الگ authenticated-session check بھی نہیں۔ UI کی visibility کو Core authorization کا متبادل نہیں کہیں گے؛اس جائزے میں اصلی C# سے authorization-bypass تجربہ نہیں کیا۔

`Database.Tx` پہلے سے immediate transaction اور rollback رکھتا ہے؛اسے بے حفاظت نہیں کہتے۔ **خلا نتیجے کی قابلِاعتماد رپورٹ اور UI handoff میں ہے،ہر SQL failure پر جزوی DB commit فرض نہیں کیا گیا۔** `ServiceResult.Fail` کا default false خود safe retry نہیں ہے؛نئے guard میں لاتے وقت observed outcome بھی ساتھ شامل کرنا ہوگا،ورنہ معلوم validation refusal بھی غیر ضروری طور پر بند رہ سکتی ہے۔

`Current` پہلے newest open،ورنہ newest historical session پڑھتا ہے۔ متعدد open sessions source میں ممکن ہیں۔ صرف reviewed code سے انہیں ناجائز یا ایک-session policy منتخب نہیں کہتے۔ نئے سیشن کے returned ID کو دکھانا اور متعدد سیشن منع کرنا دو الگ باتیں ہیں۔

## ✅ محدود SQL evidence — 39 migrations،16 plans

الگ temporary synthetic SQLite files؛foreign keys On،WAL اور DELETE دونوں۔ اصل Open session/book/totals،AddFound insert/duplicate/totals،Cancel update،Current newest-open اورAudit INSERT SQL source سے نکالے۔ **Python نے actors،branch checks،immediate transactions،مصنوعی document codes اور stock-guard کے placeholder markers چلائے۔** اصل NumberingService،StockGuard fingerprint/capture،C#permissions یا WPF نہیں چلائے۔

ہر mode کے8 plans،کل16:

| # | reproduction/control | محدود مشاہدہ |
|---|---|---|
| 1 | Open جیسا ایک ہی scope دو مرتبہ commit | دو مختلف open sessions؛عام multiple-open صلاحیت،request replay شناخت نہیں |
| 2 | پہلی Open کے returned ID کے بعد دوسری Open،پھر اصل Current SQL | Current دوسری ID دیتا ہے؛عمومیreload کو پہلیreceipt کا handoff نہیں سمجھ سکتے۔ UI timing Python کا منتخب interleaving ہے،WPF execution نہیں |
| 3 | AddFound row commit،پھر اسی session/product پر دوبارہ duplicate check | **control:** دوسری کوشش رکی؛پہلیrow/marker نہ بدلا۔ refusal کو پہلی درخواست کی کامیاب receipt نہیں مانا |
| 4 | پرانی screen کے بعد نئی synthetic count90،پھر اصل Cancel SQL/open-check | session cancelled،count90 برقرار؛تازہ count-set کا displayed-intent compare نہیں |
| 5 | پہلے سے cancelled session پر دوسری Cancel | **control:** open-check رکا؛دوسریaudit نہیں۔ یہ Python branch ہے،اصل service call نہیں |
| 6 | Open کےsessionINSERTپرAFTERtrigger ABORT،Python rollback | session/book/audit/sequence سمیت منتخب state بحال |
| 7 | AddFound کےitems_countUPDATEپرAFTERtrigger ABORT،Python rollback | نئیfoundrow/marker/totals/sequence بحال |
| 8 | CancelکےAuditINSERTپرAFTERtrigger ABORT،Python rollback | status/note/audit/sequence بحال |

آخر batchquantity100؛sales/purchases/payments/stock_movements صفر،foreign-key check صاف۔ یہ **16 نئے tests یا16 fixes نہیں**؛خطرات،controls اور SQL rollback کی محدود جانچ ہے۔ COMMIT lost-response،process crash یا اصل provider uncertainty کا مصنوعی دعویٰ نہیں۔

### دہرائی کی حد اور source شناخت

تمام39migrationSQLترتیب سے لگائیں؛syntheticowner1،stockedproduct1(cost20000)،foundproduct2(cost10000)،batch1qty100 بنائیں۔ `OpenInside` کے INSERTstock_takes،INSERTstock_take_items…SELECT اور items_countUPDATE؛`AddFound` کے duplicate SELECT/INSERT/items_countUPDATE؛`Cancel` کے statusUPDATE؛`Current` کے newest-openSELECT؛`AuditService.Record` کے INSERT کو نکال کر اوپر steps چلائیں۔ مصنوعیST-SYN-1/2 codes اور stock_guardmarker **اصلی numbering یاD-120verification نہیں**۔ ہر operation کے لیے Python BEGIN IMMEDIATE/commit/rollback؛fault triggers الگ بناکر اٹھائیں۔ state میںstock_takes/items/batches/audit،چارrevisiontablesاورsqlite_sequenceشامل تھے۔ UI اور C# branches اس سے reproduce نہیں ہوتیں۔

StockTakeService SHA-256: `593fcdc9bbc9c302b7770d4078aeca11784787fd3f716e42e7d134633b9c2440`۔ اہم extracted SQL SHA-256:

- Open session INSERT: `8f01b8c18052acccf4e3df301139b8dbc592600be3c607a4a267782cb7aeb50f`
- AddFound INSERT: `22944e638527d36e5614cd989460e01d946967e258b6ad9d1bd676998fd1ed63`
- Cancel UPDATE: `ef0a43b39241916748dc5e8b3baedd944c6df3c3f8b223ab3b4932c3d9715312`
- Current SELECT: `ad468fdfe0ca531d2536ba6127f7cb851bec5a24cf5b7d487bdf9585b76c27e8`

## ⏳ اگلی اجازت پر محدود اصلاح — ابھی نافذ نہیں

1. **Observed results تینوں پر:** `TransactionOutcome`؛known prewrite/rollback اور unknownCOMMIT الگ۔ Open کا authorized write-Tx resolver برقرار؛AddFound میں current stored actor/module/session،Cancel میں current stored management-role/active/session اسی transaction میں دوبارہ check۔ Cancel پر خاموش نیا module-policy قاعدہ نہ لگائیں؛موجودہ management-only دائرہ واضح رکھیں۔
2. **Pinned displayed intent:** Open کی room/category/note اور واپس ملنے والی sessionID محفوظ؛عام `Current()` سے اس کی جگہ دوسرے session کو کامیابی نہ دکھائیں۔ AddFound کی displayed sessionID/productID/context اور Cancel کی displayed session/count-set/reason baseline؛وہی compare writeTx میں پہلے۔ غلط DB/scope/ID یا changed reviewed sheet پر refusal،خودکار تازہ baseline نہیں۔ کون سی dependency/ABA evidence واقعی لازم ہے،implementation review میں صاف کریں؛یہ request/run identity نہیں۔
3. **Exact immutable receipts:** Open کا نیا session/book،AddFound کا actual saved lineID/count editor/session،Cancel کا actual closed session/note؛اسی transaction میں capture اورcost projection،صرفcopies۔ Already-on-sheet یاalready-cancelled کو اندازے سےsuccess نہ بنائیں۔ D-120کیbaselineصرفاصلOpen/AddFoundسے،دوبارہreview/retryسےخاموشrebaseنہیں۔
4. **ایک retained UI guard:** تینوں اپنی کوشش سے پہلے sharedguard شروع کریں؛reentry اوردیگرmutators روکے جائیں۔ acknowledgement اورexactreceiptپہلے،پھرصرفاسیpinnedinputکومصرف،پھرcallbacks۔ UnknownیاSAVEDhandofffailureپرRefresh/Review/Discard/دوسرےwriterسےguardنہیںکھلے۔ پرانیtypingیاresultکومعمولیreloadسےنہچھپائیں۔
5. **Coherent handoff،نہ blind reload:** OpenreturnedIDاورAddFoundsavedlineIDسےاصلstateدکھائیں؛nameیاnewestCurrentکوidentityنہمانیں۔ Counted≠uncounted≠readfailure؛History/coverloadکونیابزنسSaveکیجزونہبنائیں۔ CancelکےبعدDBمیںواقعیclosedreceiptمعتبر،کسیotheropensessionکیخودکارمنتقلیصافاورالگreviewہو۔
6. **Compatibility اور حد:** پرانے public callers/tests قائم،checkedDesktopدروازےصاف؛legacyrouteکودیکھےبغیرپوراخطرہبندنہیںکہنا۔ Multiple-opensessionbehavior،foundeligibility،scope/valuation/GINTI،stock/writenegativepolicyاورCancelreasonقواعدبغیرنئےکاروباریفیصلےنہیںبدلنے۔ Foundpickerکافیٹراورserviceeligibilityکیالگreviewبھیضروریہے؛صرفoutcomesسےپوریStockTakeنہیںبندہوگی۔

یہ منصوبہ implementation engineering کی حد ہے؛کوئی D-121 یا نئی single-open-session policy فرض نہیں۔ اگر واقعی نیا کاروباری انتخاب لازم ہوا تو ایک بار سادہ MCQ؛D-120/A دوبارہ نہیں۔

## ⏳ مطلوب اصل جانچ اور باقی کام

- Additive public-service tests: current/revoked/inactive/forged/sessionchanged actors؛Open کی empty scope/no-number-consumption اور exact ID؛دوسرا Opencurrentبدلےتوبھیpinnedreceipt؛AddFound duplicate/active/changedsession/actualrow/knownrollback؛Cancel changed count/addition/role/status/reason اورaudit؛costhiddenreceipt؛sameDB/scope/ID/legacyحد۔ اصلtestsنہیںبدلنے۔
- BEFORE/AFTER statementfaults،rollback/retry،deferredCOMMIT/unknown،trigger-storedreceipt؛UIcallback/status/list/cover/historyfailure،reentry،successfulackقبلinputconsume،typedworkمحفوظاورunknown/SAVEDguardکیبقا۔ یہtestsابھیاسdocs-onlyحصےمیںلکھےیاچلائےنہیں۔
- Windows/provider/WPF/LANکیالگsyntheticshopمیںجانچ؛کوئیlive-shop،حقیقیregistry،اصلرقمیاcloudexperimentنہیں۔

ایپ **v0.151.0/3818suite UNRUN** برقرار؛مالک کا v0.138.0 Windows **3418PASS/0FAIL/0skip،6m50s** ثابت،pending نہیں۔ نئیDesktopاوربعدکے400casesاسسےثابتنہیں؛پرانے30warningsحلکہےنہیں۔

اگلیاجازتپرصرفOpen/AddFound/Cancelکییہboundedimplementation؛Applydisplayed-sheet/count-intent،broaderread/reset،foundeligibility/legacyحد،SettingsBackup/Syncbookkeeping،guideUIاور1تا5کیضروریWindows/providerتصدیقابھیکھلی۔ **❌ حصہ6/durableoperationidentity/installerشروعنہیں۔**

## ✅ اس documentation checkpoint کی محدود جانچ

141 repository/static checks پاس؛rulesmatrix up-to-date؛Progressکےبعدchecklistدوبارہبنائی،دونوںoutputsبےتبدیلی۔ تمام 969 پچھلے tracked paths برقرار؛719 dotnet/tools/runner files کا Git مواد اصل (21 پرانے Windows scripts میں checkout کے CRLF کو LF سے ملا کر)؛173 پرانی C# test files،39 migrations،BuildInfo/theme/icon/3818count/guide/120decisions/checklist/matrix اصل۔ یہ C# compilation نہیں۔ اس docs-onlyحصےمیںپوری3818suite،تمامsource-negativeیا55SQLitereference scripts دوبارہچلنےکادعویٰنہیں؛PT-92کےپچھلےنتائجاسیحدمیںہیں۔
