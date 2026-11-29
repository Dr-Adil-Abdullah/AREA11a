# PT-104 — StockTake print snapshot،verified empty اور مقامی read guard

**⏳ v0.157.0 Cosmos — 2026-11-10۔** مالک کے `next` سے PT-103 کے محدود منصوبے کا source نفاذ۔ کوئی نیا کاروباری فیصلہ،D-123،history navigation،print preview،migration یا حصہ6 نہیں۔ پوری StockTake/Settings/Windows کی تکمیل کا دعویٰ نہیں۔

## 1. Print document اب ایک read snapshot سے

`BuildSheetDocument` کے موجودہ document builder کو `_db.Snapshot` میں رکھا ہے۔ current actor/module authorization،`CostPolicy.CanSee`،session،sheet اور مالی projection ایک ہی query-only snapshot لیتے ہیں؛nested permission/settings readers اسی Database کا caller connection borrow کرتے ہیں۔ Raw `_db.Open` نہیں۔ تمام موجودہ formatting،width/autoCut/copies،book/count labels،differences filter اور lines کا Value sum اصل ہیں۔

- Snapshot مکمل ہونے کے بعد **detached `ReceiptDocument`** واپس؛printer I/O Desktop سے بعد میں ہے،transaction کے اندر spooler نہیں۔ Missing/denied/read fault پر friendly Fail اور null document،نہ successful empty paper۔
- یہ current prepared snapshot ہے،عین پہلے displayed screen یا saved Apply receipt کی print guarantee نہیں۔ Snapshot شروع ہونے کے بعد revoke ہونے والی permission/visibility کے لیے **spool-time فوری revocation** کا دعویٰ نہیں؛اگلی نئی preparation current policy دیکھتی ہے۔
- Cached presentation settings جیسے printer width/shop text کو سب current persistent DB fields نہیں کہا۔ Cost visibility کا security switch current DB پڑھتا ہے؛stock baseline،stock/money لکھائی یا audit reprint شامل نہیں۔
- پہلے سے active caller transaction ہو تو public `Database.Snapshot` کی اصل borrowing semantics برقرار؛یہ نیا commit/dispose نہیں کرتا،caller کی query-only snapshot یا write transaction کی حد برقرار رہتی ہے۔

## 2. Empty guidance اب verified empty تک محدود

StockTake کا computed `EmptyHint` اب `_emptyReviewVerified && History.Count==0` سے بنتا ہے۔ یہ flag صرف **کامیاب مکمل full review کے Current=null branch** میں،empty status کے بعد true ہوتا ہے۔

- Load شروع یا callback failure پر false؛پہلی read failure/partial handoff پر غلط generic “no sessions” card نہیں۔ Session null اور verified empty نہ ہو تو caption **“Stock-take review not verified. Refresh to check.”** ہے،نہ “No stock-take yet.”۔
- پرانی displayed History/Lines اور typed input failure پر نہیں مٹائے۔ Invalidate/adopt-nonempty اور posting attempt میں empty proof ختم؛unknown/SAVED outcome کے ساتھ پہلے کی empty guidance نئی تصدیق نہیں بنتی۔
- `RaiseSession`،Load failure handling اور status updates سے `EmptyHint`/caption notifications ملتی ہیں؛Shell کی existing computed card boundary وہی ہے۔ دوسری pages کے empty hints یا ان کا عمومی معیار نہیں بدلا۔ Native WPF callback execution ابھی مطلوب ہے۔

## 3. Print command کی مقامی حفاظت

Print پہلے اصل `CountPageBlocked` اور `RequireReviewedSession` لیتا ہے،پھر session reference/ID/code اور differences setting pin کرکے `_postingInProgress` کے **try/catch/finally** میں preparation،printer call اور status callbacks چلاتا ہے۔ Finally میں صرف local in-progress ختم؛`PostingAttemptGuard` کو TryBegin/Acknowledge/CompleteReset نہیں دیا۔

- Print qty/note/cancel reason/found selection/Count intent یا session review receipt consume/reset نہیں کرتا۔ Unknown/SAVED posting guard اس read سے نہیں کھلتا۔
- Printer failure/exception پر input kept،check printer before printing again؛نہ fake SAVED/stock correction،نہ کاغذ ضرور نکلا/نہیں نکلا کی ناقابلِثبوت guarantee۔ Success wording **“Prepared stock-take snapshot sent to the printer”** ہے۔
- پہلے سے reentrant WPF/spooler failure reproduce ہونے کا دعویٰ نہیں؛یہ defensive local lifecycle protection ہے،اصل Windows test الگ ہے۔

## 4. ⏳ نئے public C# tests

`StockTakePrintReadTests.cs` میں **26 additive cases؛پوری4033 suite اور نئے26 UNRUN**۔ Existing178 C# test files اور39 migrations اصل۔ Tests صرف public service/Database APIs؛کسی internal helper/reflection یا Windows printer کو نہیں چلاتے۔

Cases: چار schema faults؛missing pinned session؛null/current inactive/changed-role/denied-module actor؛enabled host proof؛warm-cache کے باوجود current hidden/malformed financial switch؛explicit cost deny؛original shown sum/format؛cancelled/applied paper؛differences equal exclusion،zero اورuncounted labels؛verified empty differences document؛exact no-write state؛detached old document؛nested caller transaction میں pending product name/current actor،caller read snapshot،nested fault کے باوجود caller usable/rollback،اورfailed preparation کےبعد normal Count۔

خاص regression: public outer `Database.Tx` میں pending product name بدل کر document بنائیں؛document کو اسی connection کی pending name نظر آنی چاہیے،پرانے committed raw connection کی نہیں۔ Outer rollback کےبعد state عین اصل۔ یہ public service test لکھا ہے،یہاں چلایا نہیں؛concurrent WAL/DELETE controls ذیل میں صرف Python ہیں۔ UI empty flag/local guard کے لیے source-order checks ہیں،انہیں native ViewModel execution نہ کہیں۔

## 5. محدود executable ثبوت

- نیا source gate صرف snapshot/authorization/order،verified empty-only setter،invalidations،pinned local Print اور26 case shapes دیکھتا ہے؛compiler نہیں۔
- `check_stocktake_print_read_source_negative.py`: source contract mutations reject اورexact restoration؛مکمل تعداد آخری جانچ میں نیچے۔ UI source checks،نہ حقیقی WPF callbacks۔
- `check_stocktake_print_read_sqlite.py`: **39 اصل migrations،24 synthetic SQL plans،12 فی WAL/DELETE**۔ Python-owned snapshots میںconcurrent visibility+count commit coherent؛WAL writer commit ہو سکتا ہے،DELETE میں reader ختم ہونے تک writer commit locked؛next snapshot نئی hidden state دیکھتی ہے۔ Query-only rejection،missing/inactive actor SQL evidence،missing session،closed rows،zero/NULL،read fault cleanup،caller pending name rollback،detached rows controls۔
- SQL اصل source سے extract؛Python اپنے auth assumptions،boolean decoding،connections/transactions اور fault orchestration چلاتا ہے۔ **C#/Dapper/Database.Snapshot implementation/CostPolicy/rendering/printer/WPF execution نہیں۔** PT-103 کی14 current+2 DESIGN-only پرانی evidence اپنی source hash کے ساتھ تاریخی ہے،اسے نئے service کا execution نہیں کہا۔

### ✅ آخری محدود جانچ اور تحفظ

- **147 static checks PASS**؛489 C# grammar files،5076 calls/11341 member references،0 static issues۔ یہ compiler/Windows run نہیں۔
- **38 نئی lexical mutations reject**؛تمام **54 source-negative scripts اور61 SQLite scripts PASS**۔ ہر script کےبعد تمامC#sourceاورchecker SHA256 عین بحال؛نئے24 SQL plans اسی گنتی میں شامل ہیں،C# cases کی execution نہیں۔
- **3164 native-guide static/data +309 navigation assertions PASS**؛6 sections/96 topics اصل۔ Authored guide **R7/2026-11-10** سےnativeJSON/offlinebook بنے؛legacy Urdu MD/HTML بھی اسی print/read حد پر۔ Browser/WPF/layout/printer run نہیں۔
- **تحفظ:** PT-103 کے1001 tracked paths میں **972 بےتبدیلی،29 متعلقہ existing paths،4 نئے paths**؛کوئی delete/rename نہیں۔ تمام178پرانےC#testfiles/39migrations عیناصل،نئے26 tests الگfileمیں۔
- پوری Core service میں `BuildSheetDocument` کےباہر **byte-exact اصل متن**؛builder کا اندرونی code صرف ایک indentation نکالنے پر عیناصل،یعنیformatting/sum/layout/masking/filtermath دوبارہ نہیںلکھی۔ Desktop کےOpen/Add/Count/Clear/Apply/Cancel/SearchFound/ReviewCount/Discard کی اصلmutation bodies بھیعیناصل؛RunPosting میںصرفempty-proofinvalidationاورstatus/refreshمیںhintnotifications۔ تمامپرانےsourcegatesاصل،صرفنیاgateadditive؛عمومیEmptyPagegateکوبھیڈھیلانھیںکیا۔
- BuildInfo/sharedprops/theme/icon/launchers/expected suite/release row **v0.157.0 Cosmos/4033**؛brand `#605773`،dark `#443E53`،soft `#F4F1F8`۔ Featureboardکے57statusesسبpartialاصل؛checklist regenerated،rulesmatrixup-to-date،`git diff --check` صاف۔
- اسیbranchپرcommit/pushاورactualremoteref/commit/tree/blobsکیآزادجانچکےبعدpublicationکیchatتصدیق؛یہپیراخودremoteproofنہیں۔

### گزشتہ checkpoints کا فرق

PT-102 میں D-122/A current counted membership کا source guard؛PT-103 صرف باقیread/print/resetreview اور14current+2DESIGNONLYSQLcontrols؛PT-104 اب انہی محدود print/empty/local-read خلا کی source اصلاح۔ ان سےنہ4033suiteچلی،نہWPF/printerیاپوریStockTakeخودمکملہوئی۔

## 6. اصل Windows پر مطلوب

1. v0.157.0 Core/Tests/Desktop build،4033 suite،نئے26 cases؛پرانے30 warnings الگ unresolved۔ مالک کا3418 PASS تاریخی ثابت ہے،نئی suite کا PASS نہیں۔
2. پہلیLoad failure اورlast-verified-empty کےبعد نئیread failure پر generic empty card نہ ہو؛status/caption درست،input/oldrows محفوظ؛valid recovery پر empty/nonempty guidance درست۔ Empty branch کےstatus/property/collection callback failure پر دوبارہ false؛native WPF follow-up۔
3. Print کے document/printer/status callback exceptions اور attempted reentry میں local read guard؛normal typed qty/note/selection محفوظ،pinned count/unknown/SAVED guard bypass نہ ہو؛actual printer/spooler الگ۔
4. موجودہ D-120/A،D-121/A،D-122/A Apply refusals،Count/Clear/full review/retained receipt دوبارہ verify؛اس حصے نے ان کی production posting logic نہیں بدلی۔

## 7. اگلا ایک محدود حصہ

اگلی اجازت پر **StockTake source-level closure audit**: باقی public mutation/read call sites،permissions/outcome/receipt invariants اورowner-run Windows checklist کو ایک جگہ reconcile کریں؛مکمل/UNRUN/باقی الگ۔ نیاکاروباریفیصلہیاcodeخودسےنہیں،نہپرانےAفیصلےدوبارہ۔ Settings/BackupSync/guideUI/1تا5 کی practical verification کھلی؛❌حصہ6/durable identity/installer/live-shop experiments شروع نہیں۔
