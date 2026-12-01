# PT-99 — پرانی Found rows اور legacy Apply کا محدود جائزہ

> **PT-100 follow-up:** countedFoundکےexisting-batchخطرےکیلئےsharedApplyمیںwhole-setno-batchpreflightسورس میں نافذ؛[نفاذ،28C#casesUNRUNاورباقیحدود](STOCKTAKE-FOUND-APPLY-PREFLIGHT-OUTCOME-URDU.md)۔ نیچےاسguardکاunimplementedہونااپنےپرانےcheckpointکیحالتہے؛scope/active-lifecycleاوراصلWindowsجانچابھیباقی۔

**⏳ صرف جائزہ؛v0.154.0 Dahlia /3943 written C# cases برقرار۔** مالک کے `next` سے [PT-98 میں وعدہ شدہ اگلا محدود جائزہ](STOCKTAKE-FOUND-ELIGIBILITY-OUTCOME-URDU.md)۔ اس حصے میں production code،tools،tests،39 migrations،version/color،guideR4،runners یا مالی حساب نہیں بدلے۔ **D-120/A اورD-121/A دونوں منتخب اوربرقرار ہیں؛کوئی نیا سوال یاD-122 نہیں۔**

## ✅ جائزہ مکمل؛⏳ خطرہ ابھی حل نہیں

- **40 current-source/historical-row synthetic SQL plans**،WAL+DELETE،39 اصل migrations؛مزید **8 الگ DESIGN ONLY controls** نے ایک مجوزہ preflight کا اثر دکھایا۔ [اصل output،حدود اوردوبارہ چلنے والا fixture](STOCKTAKE-LEGACY-FOUND-APPLY-EVIDENCE.md)۔ یہ C#/authentication/Microsoft.Data.Sqlite/WPF execution یا implemented fix نہیں۔
- **پرانی غلط Found row پر معتبر stock_guard اورتازہ ApplyVersion مل سکتے ہیں۔** دونوں موجودہ/دیکھی ہوئی حالت کوباندھتے ہیں،یہ ثابت نہیں کرتے کہ row اصل میں eligible تھی۔ موجودہ ApplyInside میں Found کے لیے no-batch business check نہیں۔
- **اہم مثال:** product کا10-unit batch **پرانے AddFound سے پہلے** موجود،Found book0/count12،دونوںbaseline guards معتبر؛fresh review کےبعدGINTI12 بنا اورactive total22 ہوا۔ اگر12 پوری shelf count تھی تو10 units زائد اورvariance12units کی قیمت پر،نہکہ موجودہ10 کےمقابلےفرق2۔ یہ conditional counting interpretation ہے؛ہر اضافی الگfoundlot کوخودسےduplicateنہیںکہا۔
- **محفوظ عملی ہدایت ابھی:** ایسی پرانی مشتبہ open sheet کوصرف Refresh/دوبارہCount کی وجہ سے محفوظ نہ سمجھیں؛وجہ کےساتھCancel،نیاsessionاورجسمانیrecount۔ کوئی live-shop experiment،خودکارrepair یاخاموشrebaseline نہیں۔

## 1 — کون سی پرانی row واقعی الگ ہے؟

| row/وقت | موجودہ حقیقت |
|---|---|
| migration038 سےپہلے کھلی row،`stock_guard=NULL` | موجودہ D-120 پہلےہی counted row پرپوراApply refuse کرتاہے؛اسے نیا نامعلوم bypass نہ لکھیں |
| migration038 کےبعد،PT-98 سےپہلے AddFound نےexisting batch کےساتھbook0freezeکی | baseline مکمل اورcurrentہوسکتیہے،مگرbusinesseligibilityغلط؛یہاصلremaininggapہے |
| PT-98 نئیFound row،Addکےوقتکوئیbatchنہیں | نئی مشترکpredicate اسےدرستfilterکرتی؛اسکےبعدbatchآئےتوD-120refuseکرتاہے |
| legitFound کامیابApply کےبعدclosed sheet | GINTI batch موجودہونا درستہے؛sheetکیاصل`batch_id`اببھیNULLرہتیہے۔ اسےhistoricalcorruptionسمجھکرrecordنہبدلیں |
| Found rowکبھیcountہی نہیںہوئی | موجودہApplyrowsetسےخارج؛warningکےساتھاسکیquantityنہیںچھوئیجاتی۔ اسےcountedzeroنہسمجھیں |

**تاریخی رسائی محضrawSQLکیفرضیخرابی نہیں:** PT-97 commit `7054302` کےAddFound میںصرفNULL-batchduplicatecheckتھا۔ sessionfreeze کےبعدbatchآئی،پھرنئیsearchنےاسیproductکوnot-on-sheetکہہکرtokenدیا،اورoldcheckedAddنےاسیbatchکوموجودہbaselineمیںشاملکیا۔ ایسیrowبعدکیupgradeسےغائبیاخودvalidateنہیںہوتی۔ دوسریمثالordinarysheetproduct100پرunversionedoldAdd100کیہے؛یہdisabled-hostlegacyrouteتھا،عامDesktoppickerاسalready-on-sheetproductکوtokenنہیںدیتاتھا۔

## 2 — Apply کےموجودہ دروازے اورحفاظت

1. `ApplyChecked` null token ہرحالت میںrefuse؛nonnull کووہیpublic `Apply` dispatchکرتاہے۔ Desktopصرفیہcheckedراستہاستعمالکرتاہے۔
2. `Apply` suppliedOwner،write-Tx current stored active/same-role/module actor اورenabled-host sessionproofمانگتاہے؛costpermission صرفprojectionکیالگشرط،postingeligibilityکیبجائےcost0نہیں۔ `RequireApplyEdit` sameDB/scope/session/fingerprintچیککرتاہے؛nullصرفsessions-disabledlegacycompatibilityمیںقابلِقبول۔ یہDesktopauthenticationbypassنہیں۔
3. `LoadReview`/`LoadSessionEdit`→`CaptureSessionEdit` تازہopen-sheetApplyVersionدےسکتےہیں؛اسreadمیںlegacyFoundکیno-batcheligibilityنہیںچیکہوتی۔ پرانیineligibleFoundrowکیrefreshنیاintenttokenدیتیہے،نیاstock_guardنہیں۔
4. `ApplyInside` existingopenstatus،countedrows،wholecountedsetD-120baselinepreflight،finite/nonnegative/wholecount،پھرstock/movements/status/audit۔ **مگرNULL-batchFoundrowپرexistingbatchکاوجودrefusalکیشرطنہیں۔** countedpositiveپرنیاGINTI،counted0پرloopcontinue۔
5. post-commitexactreceiptواقعیstoredsession/sheetکیprojectionہے؛اسکیexactnessیہثابتنہیںکرتی کہpostingکابusinesspreconditionدرستتھا۔ RetainedDesktopguardبھیایسیپہلیlogicalpostingکوخودنہیںروکتا؛اسکاکامrepeat/unknownhandoffہے۔

**نتیجہ:** نئیreview،sameDBtoken،currentOwnerاورunchangedstockچاروںدرستہونےکےباوجودbusinesspreflightکیضرورتباقیہے۔ انحفاظتوںکوہٹانےیاپرانیnull-CASsignatureختمکرنےکیضرورتاسجائزےسےثابتنہیںہوئی۔

## 3 — محدود SQL نتائج اورcontrols

| scenario | موجودہ source کےSQL/Python orchestrationکانتیجہ |
|---|---|
| oldactivebatch10 + Found12،ساتھnormalbatch100→90 | دونوںApply؛product2active22،short200000paisa/extra240000paisa؛پورےtransactionمیںunrelatedcountبھیبدلا |
| freshreviewپرانےinvalidrowپر | پھرکل22؛صرفrefreshسےno-batchruleواپسثابتنہیںہوا |
| olddisabled-hostunversionedApply | یہی22؛legacynullintentallowanceہٹائےبغیربھیsharedApplypreflightسےاسےروکاجاسکتاہے |
| oldinactivebatch10 +Found12 | all-batch22،active12؛active22نہیںکہا۔ historyموجودہونےکیوجہسےD-121/Aسےاختلافپھربھیہے |
| oldactive/inactivezerobatch +Found12 | نیاGINTI12؛zeroquantityکاrecordabsenceسےفرقثابت |
| oldordinary100 +Found100،ordinaryrowuncounted | product1total200؛اسمثالکوعامDesktoppickerexploitنہکہیں |
| oldbadFoundcounted0،normalrowcounted90 | FoundGINTIنہیںبنی،مگرپوراApplyclosedاورnormalbatchبدلا؛zeroکےcontinueسےممکنہeligibilitycheckبچنانہیںچاہیے |
| oldbadFounduncounted،normalrowcounted90 | Foundنہیںبدلی،normalApplyاورایکskippedwarning؛partialcountcontractمحفوظ |
| validFoundکےAddکےبعدdelivery | D-120refusal،exactsyntheticDBdumpبےتبدیلی |
| NULL/malformedbaseline،missingstockevidence | refusal،کوئیwriteنہیں؛یہchecksپہلےسےموجودہیں |
| staleCountکےبعدپراناApplytoken | intentrefusal،no-write؛freshreviewکیbusinesseligibilityاسسےالگ |
| دوvalidمختلفFoundproducts | دونوںGINTIبن سکتےہیں؛futureguardfirstGINTIکودوسرےمختلفproductکیغلطconflictنہبنائے |
| cost-onlychange | frozenvarianceاصلcostپر؛GINTIکاoldApply-timecostlookupبرقرار؛نیاfinancialruleنہیں |

**DESIGN ONLY:** موجودہApplyکوبدلےبغیرscratchfixtureمیںcountedNULL-batchrowsکےلیے`EXISTS(any batches for product)`checkلگایا۔ oldpositiveاورoldcounted0دونوںپر**normalrowکیپہلیwriteسےپہلے**refusal/no-write؛validFoundاورuncountedbadrowکیپرانیpartial-countحدبرقرار۔ **یہ8controlsapplicationfixیاC#PASSنہیں**،صرفمجوزہguardکیحدواضحکرتےہیں۔

## 4 — scope/active lifecycle: دریافت الگ،policyخودسےنہیںبنائی

- پرانےAddسےپہلےproductscopeغلطہویاvalidAddکےبعدproductroom/categoryبدلے،`ApplyEditFingerprint`میںcurrentproductroom/categoryنہیں؛sessionکاstoredscopeہے۔ SQLexamplesمیںfreshreviewکےساتھدونوںApplyہوئے۔ stock_guardمیںbatch/productstockrevisionsہیں،membershiphistoryنہیں۔
- productکوcountکےبعدinactiveکیاجائےتواپراناApplytokenpackrevisionکیوجہسےstaleہے۔ **Freshreview**میںinactiveproductکوCountEditنہیںملتا،مگرopen-sessionApplyVersionپھربھیملسکتاہے؛ApplyInsideproductjoinمیں`p.active=1`شرطنہیں۔ integerSQLexampleنےنئیGINTIبنائی۔ یہfreshreadکیactivepolicyکاالگخلا/حدہے،اسیturnمیںfixنہیں۔
- D-121/Aنے**نئیAdd/search**کیeligibilityمتعینکی؛یہاپنےآپvalidfrozenrowکیبعدکیproductreclassificationپرنیاentire-Apply/globalblockکافیصلہنہیں۔ اسبارنیاMCQنہیں،کیونکہسبسےبڑاexisting-batchGINTIخطرہاساضافیpolicyکےبغیربھیبندکیاجاسکتاہے۔ Scope/active-lifecycleکیباقیحدصافدرجرہے،مکملStockTakecertificationنہلکھیں۔
- serializedstock_guardکےnonemptyہونے،timestampیاversionlabelسے“neverhadbatch/validscopeatAdd”نہگھڑیں۔ موجودہcanonicalrowcomparisonاہمہےمگرproof-of-policy،signedauthorityیاdurableprovenanceنہیں۔ rawSQLسےحذفشدہhistoricaleventsکیforensicguaranteeمقصودنہیں۔

## 5 — اس documentation checkpoint کی جانچ اورتحفظ

- **✅144 static checks**؛486 C# grammar files،5058 calls/11217 member references،0 static issues۔ یہ compilation نہیں؛SDK/Windows نہیں،3943 C# cases اسturnمیںنہیںچلے۔ Rulesmatrixup-to-date،کوئیfeaturecompletionstatusنہیںبدلا۔
- **✅3158 native-guide static/data +309 navigation assertions**؛6 sections/96 topics،R4nativeJSON/offlinebookexactsourceparityاصل۔ اسحصےمیںguide/UI/assetsنہیںبدلے؛browserیاWPFexecutionنہیںکہا۔
- **✅40 currentbehavior +8 DESIGNONLY synthetic SQL controls**؛evidenceMarkdownسےfixtureدوبارہنکالکرچلایا،outputعینوہی۔ Pythonfixture/SQLکیحدوداورhashesوہیںمحفوظ۔ کوئینیاC#testcase،source gate یا production checkerنہیںلکھا؛PT-98کے51negative/58SQLiteproberesultsتاریخیہیں،اسturnکانیاglobalrerunنہیں۔
- **✅ تحفظ:** PT-98کے987trackedpathsمیں978بےتبدیلی؛صرف9existingMarkdownمیںadditivenotesاور2نئیMarkdownfiles۔ تمام176C#testfiles،39migrations،production/tools/runners،BuildInfo/theme/icon،guide/checklistsکےfilteredbytesbaselineجیسے؛کوئیdelete/renameنہیں۔ Checklistدوبارہgenerateکیگئیمگردونوںoutputsبےتبدیلی؛v0.154.0/رنگ/3943suiteاصل۔ `git diff --check`صاف۔
- اسیbranchپرdocscommit/pushاورactualremoteref/commit/tree/blobsکیالگجانچکےبعدہیpublicationکیchatتصدیق؛یہپیرابذاتِخودremoteproofنہیں۔

## 6 — اگلی اجازت پرمجوزہایکboundedاصلاح

**موجودہD-121/AکوApplyکےcountedFoundpreconditionتکمحفوظطریقےسےenforceکرنا؛نیاکاروباریA/Bفیصلہنہیں۔**

1. existingopen/owner/currentauthorization/intentchecksبرقرار؛اسیwrite-Txمیں**پورےcountedset**کیpreflight،ہرNULL-batchFoundproductکےلیےکوئیbatchrecordنہہو—active/inactive/zeroسب۔ Positiveاورcounted0دونوں؛ہرbatch/movement/status/auditwriteسےپہلےwholeApplyrefuse،واضحcancel/new/recountپیغام،oldsheet/inputمحفوظ۔ D-120stockbaselineکانہoverwriteنہrebase۔
2. نئیAddکا`ReadFoundProducts`براہِراستreuseنہکریں: اسکیany-sheetexclusionاسہیlegitFoundrowکوخودrejectکردےگی۔ Applyکیلئےپہلےسےموجودrowکیالگassertionدرکار؛businessno-batchmeaningوہی۔ Count/Clear/RefreshکواگلیApplyپرbaselinefixکادروازہنہبنائیں۔
3. صرفcountedFoundrows؛ordinarybatchcount،validno-batchGINTI،uncounted≠zeroاورprice-onlyfrozencostپرنیاglobalblockنہیں۔ Closed/appliedFoundhistoryپرGINTIوجوددرستہے؛وہاںretroactivevalidation،`batch_id`backfillیاhistoricalreceipteditنہیں۔
4. `Apply`اور`ApplyChecked`دونوںایکsharedinnerpreflightسےگزریں؛legacydisabled-hostnullCAScompatibilityاورenabledproof/CASباقی۔ Validationfailureکوobservedknown-no-commitreturn،نامعلومCOMMITکوautomaticretryنہیں۔ Existingreceipt/retainedDesktophandoffنہکمزورہو۔
5. AdditivepublicC#tests: savedpre-fixrowfixture،active/inactive/zeroexistingbatch،zeroCount،wholemixedsetno-write،uncountedcontrol،validnewFound،D-120latechanges、freshreviewcannotblessinvalid،enabled+disabledroutes،oldclosedreceipt،statement/COMMITfaults۔ پرانے176C#testfiles/39migrationsخاموشیسےنہیںبدلنے؛اسexistencecheckکیلئےابھینئیmigrationکیضرورتنظرنہیںآئی۔

**⏳ صرفاگلیاجازتپرجاری؛اسturnمیںکوئیimplementationنہیں۔** Applicationکا3943C#suite/Windows/provider/WPFابھیUNRUN؛مالککاv0.138.0کا3418PASSثابتتاریخیہے،نئےcodeکاPASSنہیں۔ باقیscope/activelegacyreview،Settings/BackupSync،guideUIاورحصہ1تا5کھلے؛**❌ حصہ6/durableidentity/installer/live-shopexperimentsشروعنہیں۔**
