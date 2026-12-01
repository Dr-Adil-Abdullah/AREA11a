# PT-103 — StockTake کے باقی read/print/refusal/reset راستوں کا جائزہ

> **PT-104 follow-up:** منصوبے کی bounded source implementation اب v0.157.0 میں:document snapshot،verified-empty hint،local Print read guard؛[26 نئے C# cases UNRUN/حدود](STOCKTAKE-PRINT-READ-OUTCOME-URDU.md)۔ نیچے raw-print/empty-hint gaps اپنے PT-103 checkpoint کی تاریخی حالت ہیں؛اصل evidence کی source SHA برقرار،Windows/WPF/printer تصدیق ابھی باقی۔

**⏳ 2026-11-10؛review-only۔** مالک کے `next` سے صرف PT-102 کے بعد والا bounded review۔ **Code،tests،39 migrations،version،theme/icon،runners یا guide outputs نہیں بدلے۔** موجودہ build v0.156.0 Zinnia/4007 C# cases اور Windows/WPF UNRUN؛مالک کا v0.138.0/3418 PASS تاریخی ثابت نتیجہ ہے۔ D-120/A،D-121/A،D-122/A دوبارہ نہیں پوچھے گئے۔

## 1. اصل Desktop کس read کو استعمال کرتا ہے؟

| راستہ | اصل source behavior | نتیجے کی حد |
|---|---|---|
| `LoadReview(user,pinnedId?)` | ایک `_db.Snapshot` میں authorization،current/pinned sheet،history اور cost projection؛explicit pinned ID غائب ہو تو Fail،newest substitution نہیں | authorized واقعی empty DB پر Success/Current=null/history empty؛failure الگ |
| `LoadSessionEdit` / `LoadCountEdit` | checked snapshot اور friendly Fail؛inactive/closed row کو غلط live editor نہیں | نئی review stock baseline تازہ نہیں کرتی |
| `LoadFound` | checked open-session/scope/no-batch search؛failed search اور verified no-match الگ | D-121/A برقرار |
| legacy `Current` / `History` / `Sheet` | validation/schema/read failure پر null یا خالی list؛`Sheet` خود snapshot ہے،مگرboundary failure کو empty بنا دیتی ہے | Compatibility APIs،verified empty کا ثبوت نہیں؛StockTake Desktop انہیں استعمال نہیں کرتا |
| `NotOnSheet` | enabled host پر checked search کا legacy list adapter؛disabled host metadata compatibility میں غیرeligible rows بھی بغیر token آسکتی ہیں | Desktop `LoadFound` استعمال کرتا ہے؛Add پھر eligibility چیک کرتا ہے |
| `BuildSheetDocument` | friendly result،authorization اورcost read،پھرsession/sheet؛لیکن **raw `_db.Open()`،کوئی shared read snapshot نہیں** | checked print failure≠empty درست،مگرmultiple reads کی coherence ابھی باقی |

صرف اسیrepositoryکےDesktopcall-sitesدیکھےگئے؛کسیبیرونیlegacyclientکےنہہونےیااسکےصحیحاستعمالکادعویٰنہیں۔ Legacylist/nullsignaturesکوreviewمیںbreakingchangeنہیںدیا۔

## 2. موجودہ refusal/reset حفاظت — کیا پہلے ہی موجود ہے

- Desktop `Load` پہلے `_reviewReady=false` اور `_sessionEdit=null` کرتا ہے؛failed `LoadReview` پر **History/Lines صاف کرنے سے پہلے return**۔ پرانی displayed rows رہ سکتی ہیں مگر نئی full-session Apply/Cancel baseline نہیں بنتی۔ پہلی load failure پر الگ مسئلہ ذیل میں ہے۔
- `ReloadSheet` بھی checked pinned session read ہے؛failure پر invalidated review،input نہ خود clear نہ دوسرے session پر منتقل۔ `AdoptSessionEdit` property/collection callback میں throw کرے یا آخری Load status fail ہو تو catch review readiness بند کرتا ہے۔ یہ source finding ہے،WPF execution نہیں۔
- Typed count `_countIntent` کے ساتھ **اسی row/session پر pinned** ہے۔ عام Refresh،differences toggle،Apply/Cancel/Add/Open اسے خاموش دوسری row پر نہیں لے جاتے۔ Explicit Review this row baseline کو بدل سکتا ہے مگر typing رکھتا ہے؛Discard صرف مقامی qty/note صاف کرتا ہے،محفوظ count نہیں۔
- Count/Clear کی کامیابی صرف row receipt دیتی ہے؛`_sessionEdit=null` کرکے full Refresh سے پہلے Cancel/Apply نہیں۔ یہ پوری sheet کی receipt ہونے کا غلط دعویٰ نہیں۔
- معلوم no-commit refusal پر original typed input consume نہیں ہوتا۔ Unknown commit یا SAVED کے بعد handoff/reset callback failure پر `PostingAttemptGuard` block رکھتا ہے؛Refresh اس guard کو خود Ready نہیں کرتا۔ Apply کی exact receipt پہلے retain،پھر اسی pinned note کا consumption،اورآخری status callback کے **بعد** `CompleteReset`۔ D-120/D-121/D-122 کی failure branches یہی path لیتی ہیں۔
- `CountPageBlocked` unknown/SAVED-incomplete حالت میں اسی page کی Refresh/Print بھی روکتا ہے۔ “history verify” کا مطلب اس blocked page پر guard bypass یا خودکار re-open نہیں؛قابلِاعتماد الگ history/review اور موجودہ safe recovery procedure لازم۔ Durable exactly-once/automatic replay اس سے ثابت نہیں۔
- Earlier counts grid صرف readonly summary ہے؛`SelectedHistory`/double-click historical-sheet navigation binding نہیں۔ اسے پرانی closed sheet کھولنے کا مکمل UI feature نہ کہیں۔ Service explicit pinned review/history موجود ہے؛نیا navigation feature اس حصے میں نہیں بنایا۔

## 3. باقی اصل خلا

### 3.1 Print document میں ایک مشترک read snapshot نہیں

`BuildSheetDocument` پہلے current actor/permissions،پھر `CostPolicy.CanSee`،پھر `LoadSession` اور `ReadSheet` کو raw connection پر الگ queries میں چلاتا ہے۔ `CurrentFinancialVisibility` اپنا `_db.Read` استعمال کرتی ہے؛باہر کی snapshot نہ ہو تو وہ بھی الگ connection/read ہو سکتا ہے۔ اسی Database instance کی دوسری API call کی بات ہی نہیں؛دوسرا shop process/connection ان reads کے درمیان commit کر سکتا ہے۔

محدود actual SQLite مثال: پہلے visibility true پڑھی؛دوسرا writer اسی transaction میں switch false اور saved count90→80 کرتا ہے؛پھر اگلی sheet query نیا count80/value لاتی ہے۔ **یہ current visibility اور new data کے لیے مشترک point-in-time authorization/projection نہیں**۔ یہ C# CostPolicy exploit execution یا ہر stale document کو چھپانے کا دعویٰ نہیں؛ایک مکمل read snapshot اپنے شروع پر جائز پرانی حالت دکھا سکتی ہے،یہ spool-time فوری revocation guarantee نہیں ہوگی۔

دوسرا control: header object کا short200000 اور بعد کی sheet value-400000 ایک call میں مختلف states سے آسکتے ہیں۔ **اہم حد:** paper کا Value total خود lines سے جمع ہوتا ہے،header کےshort/extraسےنہیں؛اس لیےاسمثالکو“پرنٹ کا arithmetic total غلط ثابت ہوگیا”نہیںکہا۔ اصل خلاreadcoherenceہے،مالیحساببدلنےکیضرورتنہیں۔

Printer width/autoCut/shop text جیسے بعض presentation settings cached ہیں؛صرف Snapshot لگانے سے ان سب کوcurrent persistent settings نہ کہیں۔ Raw printer/spooler الگ I/O ہے،stock/ledger write نہیں۔ Print command source comment کا “whatever screen shows prints” بھی حد سےزیادہہے: document موجودہ DB sheet دوبارہ پڑھتا ہے،بالکل وہی سابقہ displayed immutable receipt نہیں۔

### 3.2 پہلی read failure پر عمومی empty hint

`StockTakeViewModel.EmptyHint` صرف `History.Count==0` پر بنتا ہے،verified-read flag پر نہیں۔ پہلی constructor `Load` fail ہو تو History اب بھی خالی،`SessionCaption` “No stock-take yet” اور Shell کے “Why this page is empty” card کو non-null hint مل سکتا ہے؛ساتھ اصل status error بھی موجود ہوتا ہے۔ **یہ misleading empty guidance ہے،stock write bypass نہیں۔**

Shell `CurrentViewModel` adoption پر اور page property notifications پر EmptyHint پڑھتا ہے؛nativeWPF visual execution یہاں نہیں ہوئی۔ Last verified empty state کےبعد نئی failed read پر بھی اسhintکونیاverifiedemptyنہسمجھیں۔ حلصرفHistorylistکودوبارہclearکرنانہیں؛verifiedsuccessfulreadاورunknown/failureکیواضحreadinessدرکارہے۔

### 3.3 Print command کی مقامی lifecycle حد

Print پہلے `CountPageBlocked` اور `RequireReviewedSession` check کرتا ہے،مگر خود پورے document-build/printer/status حصے کے لیے `_postingInProgress` acquire/try/finally نہیں کرتا۔ یہ پہلے سے blocked write کی چاپ روکتا ہے،لیکن خودprintکوایکcoherentlocalreadoperationنہیںبناتا۔ **Reentrant WPF callback/دوہری printing یہاں reproduce نہیں کی**؛raw synchronous spooler کی لازماً nested dispatcher pumping فرض نہیں کی۔ اگلی bounded اصلاح میں defensive local read guard مناسب ہے،نہ posting commit guard کوجعلیSAVEDکرنا۔

## 4. محدود ثبوت،اصل suite نہیں

[Reproducible fixture اور عین output](STOCKTAKE-READ-PRINT-RESET-EVIDENCE.md): **39 اصل migrations؛14 current SQL probes +2 الگ DESIGN-ONLY snapshot controls**،WAL اور DELETE دونوں پر۔ Python خودconnections/transactions،switch bool decoding اور interleaving چلاتا ہے؛source سے اصل session/sheet/history/current-selection/Count/RefreshTotals SQL extract ہوتا ہے۔ No C#/Dapper/CostPolicy/authentication/number-formatting/receipt rendering/printer/WPF execution۔

- actual empty DB اورmissingpinnedIDکےSQLحقائق؛C#Success/Fail/null/listmappingصرفsource-reviewed۔
- دونوںjournalsمیںautocommitheader/sheetاورvisibility/dataگپ؛صرفnextdesignکےexplicitBEGINcontrolمیںcoherentoldstate۔ WAL میںwritercommitہوجاتا؛DELETEمیںreaderکےدورانwriterCOMMITlocked،readerختمہونےکےبعدretryکرتاہے۔ یہگلوبلدکانلاککیمنظورشدہpolicyنہیں،SQLiteکاcontrolہے۔
- closedhistoryrowsمحفوظ/read-only؛اصلsheetqueryپرmissing-tablefaultواقعیthrow؛knownzeroاورNULLuncountedالگ،nonzero-bookuncountedدوسریpassمیںقابلِدکھائی۔
- Source-order assertions نےcheckedDesktopfailureاورretainedreceipt/guardplacementدیکھی؛انہیںcallbackfaultinjectionیا.NETtestPASSنہیںکہا۔

### ✅ آخری محدود جانچ اور تحفظ

- **146 static checks PASS**؛488 C# grammar files،5068 calls/11292 member references،0 static issues۔ یہ .NET compile/test نہیں۔
- **3162 native-guide static/data +309 navigation assertions PASS**؛6 sections/96 topics،R6 guide outputs اصل؛rules matrix up-to-date،`git diff --check` صاف۔ Browser/WPF/Windows/printer execution نہیں۔
- PT-102 کے **999 tracked paths میں989 بےتبدیلی،10 existing Markdown میں صرف additions،2 نئے Markdown**۔ تمام178 پرانے C# test files اور39 migrations عین اصل؛production code،version/color/icon،launchers،4007 expectation،guide outputs اورgenerated checklist بےتبدیلی۔ Featureboard کے57 features سب partial اصل؛checklist generator دوبارہ چلایا۔
- Evidence Markdown سے fixture واپس نکال کر دوبارہ چلایا؛output byte-identical۔ Fixture SHA256 `31fc613d7bcc7d92f4b27cca677bd7bde40e1c4c64278120038e526ee6e7924b`؛service/ViewModel source hashes evidence میں محفوظ۔
- اسی branch پر documentation commit/push اورactual remote ref/tree/blobs کی آزاد جانچ کے بعد publication کی chat تصدیق؛یہ پیرا بذات خود remote proof نہیں۔

## 5. اگلی اجازت پر صرف محدود اصلاح

1. `BuildSheetDocument` کی auth/cost/session/lines/document construction کو **ایک `_db.Snapshot`** میں لائیں؛printer I/O اسکےباہر ہی،موجودہ friendly failure،money masking،differences filtering اورlayout/mathبےتبدیلی۔ Query-onlyread،نہwriteTxیاstockbaselinecapture۔
2. StockTake کا general empty card صرف کامیاب verified full review کی empty حالت پر؛failed/partial first read پر غلط no-sessions guidanceنہیں۔ Oldrows/typedinputمحفوظ،failurestatusواضح،Shellکوcomputedhintchangeکیnotification۔ دوسریpagesکیemptyhintpolicyخودسےنہیںبدلنی۔
3. Print کا explicit pinned session/differences read intent اور local in-progress try/finally؛Print success/failure سے stock posting guard reset/ackنہیں،input clear نہیں،unknown/SAVED guard bypassنہیں۔ Comment/statusمیںcurrentpreparedsnapshotاورسابقہscreen/receiptکافرقواضح،نئیprint-preview/historynavigationنہیں۔
4. صرفadditivepublicC#regressions: missing/denied/fault≠empty،closedprintread،zero/uncounted/differences،costhide،unchangedDB،currentauth/visibility،snapshot/guardsourcecontractsاورWindowscallbackfollow-up۔ Existing178C#testfiles/39migrationsاصل۔ Codechangeہوتوcoordinatedversion/color/icon/docs/runners۔

**نیاMCQ/D-123درکارنہیں:** یہread/failurehonestyکیboundedاصلاحہے،نہD-120/A،D-121/AیاD-122/Aکادوبارہانتخاب۔ اسreviewمیںنفاذنہیںکیا۔ باقیStockTake/Settings-BackupSync/guideUI/1تا5اورWindowsتصدیقکھلی؛❌حصہ6/durableidentity/installer/live-shopexperimentsشروعنہیں۔
