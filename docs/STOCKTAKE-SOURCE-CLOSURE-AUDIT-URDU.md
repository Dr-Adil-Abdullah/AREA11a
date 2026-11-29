# PT-105 — StockTake کا مجموعی source audit،اصل runtime closure نہیں

> **PT-106 actual Windows correction:** مالککےv0.157.0buildمیں1CS7036/3warnings/30.07sکیحقیقیfailureملی؛یہ37-source-assertionauditاسprivateReadSheetcallکیarityنہیںپکڑسکا۔ [اصلerror،v0.157.1کاexplicitfalsepatchاورrerunباقی](WINDOWS-V1570-BUILD-FAILURE-URDU.md)۔ نیچے“نیاsourceblockerنہیںملا”اپنےمحدودسابقہsourceauditکابیان ہے،compilerproofنہیں؛نیاWindowsPASSابھیباقی۔

**2026-11-10؛review/documentation-only۔** مالک کے `next` سے PT-104 کے بعد مجوزہ source-level closure audit۔ Source baseline **`9ef8392faaeab6aa1095761bfc78d38d06fb0d46`،v0.157.0 Cosmos**۔ Code/version/color/icon/tests/39 migrations/runners/guide outputs اس حصے میں نہیں بدلے۔

## 1. مختصر فیصلہ

- ✅ **محدود source inventory مکمل:** constructor کےعلاوہ22 public methods،6 اصل observed-transaction writers اورانکے6 checked entry points،Desktop کے12 call sites/11 الگ APIs کو نقشے میں ملایا۔ [قابلِدہرائی source evidence](STOCKTAKE-SOURCE-CLOSURE-EVIDENCE.md) میں37 محدود assertions اورsource hashes ہیں۔
- ✅ D-120/A،D-121/A،D-122/A،checked read failure،exact returned receipts،retained posting guard اورPT-104 print/empty حفاظت موجودہ source میں ملتی ہے؛اس audit میں ان حدود کے اندر کوئی **نیا reproducible source blocker** نہیں ملا۔ یہ “ہر ممکن bug ختم” یاہرrequirement کیcertificationنہیں۔
- ⏳ **StockTake functional closure ابھی نہیں:** پوری4033 C# suite،current Windows/provider/WPF/printer،fault callbacks اوربا قیmanualacceptance UNRUN۔ آخریمالککاثابتv0.138.0/3418 PASS تاریخیہے؛نئی4033suiteکاPASSنہیں۔
- ❌ installer،durable operation identity،حصہ6 اورlive-shop experiments شروع نہیں۔ باقی1تا5/Settings-BackupSync/guideUI عملی تصدیق کےبغیر بند نہیں کیے۔

## 2. تمام public routes کا حساب

| گروہ | public methods | موجودہ حد |
|---|---|---|
| نئیsheet | `Open`, `OpenChecked` | current module/proof؛نیا pinned scope intent،موجودہsheetکاCASنہیں؛Open/stockfreeze/number/auditاورexact session receipt ایکobserved write transaction |
| Found | `AddFound`, `AddFoundChecked` | active product،stored scope،کسی بھی batch record کی عدم موجودگی،اسیsheetپرproductنہیں؛current Tx recheck اورFound CAS؛savedLine/session exact receipt |
| Count/Clear | `Count`, `CountChecked`, `ClearCount`, `ClearCountChecked` | current writer،loaded row/pack/unit evidence/CAS،finite/non-negative/whole policy؛صرفsheet/count،stock نہیں؛exact row receipt،uncounted≠zero |
| Apply | `Apply`, `ApplyChecked` | current Owner/module/proof،displayed sheet/unit CAS،D-120/D-121/D-122 whole counted-set preflights؛ایک transaction میںposting/audit/exactstoredreceipt؛Owner-only/once-only |
| Cancel | `Cancel`, `CancelChecked` | current same-role active Owner/Manager،reason≥3،session CAS،cancel status/audit/exact closed receipt؛stock نہیں؛module سےمحرومManagerکیلئےmanagement-onlycompatibilityاصل |
| checked reads | `LoadReview`, `LoadSessionEdit`, `LoadCancelEdit`, `LoadCountEdit`, `LoadFound` | authorized snapshots،explicit Fail≠verified empty؛pinned missing ID کوnewestسےنہیںبدلتے؛managementcancelreviewالگmaskedexception |
| paper | `BuildSheetDocument` | PT-104 کیsnapshot auth/cost/session/rows؛detached document،printer باہر؛یہ saved Apply receipt کیعینprintیافوریspool-time revoke guarantee نہیں |
| legacy reads | `Current`, `History`, `Sheet`, `NotOnSheet` | null/list compatibility؛failure کوemptyمانناغلط۔ `Sheet` snapshotہونےکےباوجودcatchboundaryخالیlistبناسکتیہے؛NotOnSheetdisabledhostmetadataadapterہے،eligibilitypromiseنہیں |

**کل22 methods**؛constructor business endpoint نہیں۔ اصلwriters6ہیں،wrappersکو6مزیدindependenttransactionsنہیںگنا۔ Domainservices میں `stock_takes` کے direct references موجودہsearch میں صرفStockTakeServiceمیںہیں؛migrations/backup/restore/import/rawSQL کیہرممکن تبدیلی کاuniversalcoverageاسسےثابتنہیں۔

### Desktop کے حقیقی راستے

`LoadReview` ایکبار،`LoadSessionEdit` دوبار،`BuildSheetDocument`،`LoadCountEdit`،`LoadFound` اورچھوںcheckedwriters۔ Desktop composition میں `Database.Sessions.Enable()` موجود؛Desktopfail-emptyCurrent/History/Sheet/NotOnSheetیاغیرversionedwriter استعمال نہیںکرتا۔ باقی public legacy surface کوجانبو جھوٹےطورپر“ختم”نہیںکہا۔

## 3. کاروباری invariants کی reconciliation

| بات | موجودہ source معیار | runtime باقی |
|---|---|---|
| freeze | Open active batches/products اورstoredroom/exactcategory؛Found صفرbook،فروزنcost | actual multi-counter/provider/Windows |
| D-120/A | پوری counted set کیstored stock guard/revision evidence اصل؛changed/unknown پرApplyrefuse،Refresh/Count rebaselineنہیں | provider faults/ABA/transactions |
| D-121/A | نئیAdd/search کاno-batch predicate؛saved counted Found پرAnybatch inactive/zeroبھیpreflightrefuse | historical synthetic fixtures/current suite |
| D-122/A | ہرcountedordinary/Found activeاورstoredscopeمیں؛zeroشامل،NULLdimensionwildcard؛currentstateشرط،دائمیclassificationhistoryنہیں | two-counter/pinnedUI |
| validation | finite/non-negative/whole checks؛D120/121/122پوریsetپہلے،باقیper-rowvalidationfailureTxrollback | late-rowfaultکےبعدactualnoccommit |
| stock/money | Applyabsolutecount،signedadjustmovement،فروزنvariancecost،shortاورextraالگ؛originalmath/rounding | نئےWindows tests،نہصرفSQLcopy |
| uncounted | NULLcountrowskip/warning؛countedzeroordinarycorrectionاورFoundpreflightsمیںلازم | paper/selection/UIlabels |
| receipts | same-Tx exactstoredstate،maskedcost،defensivepubliccopies؛rowreceiptfullApplyreviewنہیں | callback/lifetime/actualtriggerfaults |
| print/read | verifiedread≠failure؛unknown/SAVEDguardRefreshسےنہیںکھلتا؛Printlocalreadguard،postingresetنہیں | WPF property/collection/status/spooler |

Counted-row finite/whole validation اببھیpostingloopمیںہے؛ہم نےاسےنئیwhole-setpreflightہونےکادعویٰنہیںکیا۔ کسیبعدکیrowپرvalidationfailureہوتوصحتمنtransactionکیrollbackاہم ہے،اصلWindows/providerproofابھیباقی۔

## 4. لازماً محفوظ رہنے والی compatibility/غیرمنظورحدود

1. Sessions-disabledhostمیںچارeditguardsکیoptional-nullCAScompatibilityاصل؛اسےDesktopauthenticationنہیںکہہسکتے۔ Enabledhostproof/CASلازم۔ Legacywritersکونیاblanketbanیابریکنگsignatureاسreviewمیںنہیںدیا۔
2. Legacylist/nullreaderverifiedemptyدکانکاثبوتنہیں؛نیاcheckedpublicwrapperبناکرتمامبیرونیclientsmigrateکرنےکادعویٰنہیں۔
3. MultipleopenStockTakesممنوعنہیںبنائے۔ Last-current/pinnedsessionفرقاصل؛Earliercountsgridreadonlysummaryہے،ہرhistoricalsheetکھولنےکیcompleteUIfeatureنہیں۔
4. Productscope/active **Apply-timecurrentstate**ہے؛room/categoryکیہرABAتبدیلیکیdurablehistoryنہیں۔ Categorytags/tree/catalogueactivepolicyاورdeleted-productrawcorruptionکیforensicguaranteeباہر۔
5. Printedpaperکافوریrevoke،physicalprinterreceipt،powercut/networkexactly-onceیاunknowncommitautomaticretryشاملنہیں۔ Displayphotosاورcachedprinterlayoutsecuritybaselineنہیں۔
6. C#/WPF/guidevisualquality،SettingsStartup/FocusactualWindows،Backup/Syncrealexternalendpointsاورپرانےwarningsاسsourceauditسےحلثابتنہیںہوئے۔

## 5. tests اورثبوت کوغلط جمع نہ کریں

**4033 written suite cases UNRUN**؛9 `StockTake*Tests.cs` files میں305 written Fact/InlineData cases ہیں۔ یہ4033کےاندرہیں،علاوہنہیں۔ BulkPrint/StockValuation/ExpenseStock/permissions جیسےدوسرےfilesکیcross-cuttingcoverageبھیہے،مگر305کواسfeatureکیہرrequirementکاثبوتنہیںکہا۔

| StockTake file | written cases | موجودہ run |
|---|---:|---|
| StockTakeTests |20|UNRUN on current source|
| StockTakeStockGuardTests |30|UNRUN|
| StockTakeCountEditTests |40|UNRUN|
| StockTakeSessionMutationTests |40|UNRUN|
| StockTakeApplyIntentTests |47|UNRUN|
| StockTakeFoundEligibilityTests |38|UNRUN|
| StockTakeFoundApplyPreflightTests |28|UNRUN|
| StockTakeScopeApplyTests |36|UNRUN|
| StockTakePrintReadTests |26|UNRUN|
| **کل** |**305**|**4033suiteکاsubset،نہ305PASS**|

Sourcegate/PythonSQL/negative-scriptcountscodeexecutionکیجگہنہیں۔ Python-ownerauthassumptions/JSON/guards/math/transactionsجہاںاستعمالہوئےوہprovider/WPFexecutionنہیں۔ PT-103کے2DESIGNcontrols،PT-101کیسابقہpolicyoutputاورپرانےcheckpointcountsکوv0.157کاexecutionنہیںبنایا۔

### ✅ اس documentation checkpoint کی اصل جانچ

- **147 static checks PASS**؛489 C# grammar files،5076 calls/11341 member references،0 static issues۔ یہ .NET compile/test نہیں۔
- **37 bounded source-audit assertions PASS**؛تمام **54 source-negative scripts اور61 SQLite scripts PASS**۔ ہر script کے بعد تمام C# source اورchecker SHA256 عینبحال۔ SQLite scripts کی تعداد execution plans کی تعداد نہیں،اور نہ یہ4033suiteکیexecutionہے۔
- **3164 native-guide static/data +309 navigation assertions PASS**؛6 sections/96 topics،R7outputsاصل۔ Rulesmatrixup-to-date،checklistgeneratorدوبارہچلا؛57featurestatusesسبpartialاصل،generatedchecklistبدلی نہیں،`git diff --check`صاف۔ WPF/browser/printerexecutionنہیں۔
- **تحفظ:** PT-104 کے1005trackedpathsمیں **995 بےتبدیلی،10existingMarkdownمیںصرفadditions،3نئےMarkdown**۔ تمام179C#testfilesاور39migrationsعیناصل؛code/version/icon/runners/guideoutputs/sourcegatesبےتبدیلی۔ کوئیdelete/renameنہیں۔
- EvidenceMarkdownسےauditfixtureواپسextractکرکےدوبارہچلایا؛outputbyte-identical۔ FixtureSHA256 `9f5487befcce1d85ac77da5cdcf39b93c457d234e8b79310e27f176d3ebe6fcc`؛auditedservice/ViewModelhashesوہیںمحفوظ۔
- اسیbranchپردستاویزیcommit/pushاورactualremoteref/tree/blobsکیآزادجانچکےبعدpublicationکیchatتصدیق؛یہپیراخودremoteproofنہیں۔

## 6. عملی acceptance اور اگلاقدم

[مالک/Windows tester کی الگ acceptance checklist](STOCKTAKE-WINDOWS-ACCEPTANCE-URDU.md) میںversion/sourceidentity،Core/Tests/Desktopbuild،4033summary،خصوصیStockTake305subset،normalUI،concurrency/faultsاورprinterکیشرائطالگہیں۔ ہرخانہdefault **⏳UNRUN** ہے۔ صرفlauncherکا“ALL GREEN”،اچھیstaticreportیا3418کاپراناPASSانکیجگہنہیں۔

**موجودہ blocker Windows/.NET test evidence ہے،نیاbusinessMCQنہیں۔** اگلا ایک محدود حصہ مالککےcurrentWindowsbuild/testlogsملنےپرانہیںtriage/reconcileکرناہے؛اگرنئےlogsنہہوںتوباقیUNRUNہی،نیاجعلیsourcefixیاStockTakeFULLPASSنہیں۔ Compilation/testfailureملےتواصلپہلےblockerپرboundedاصلاحکیالگاجازت،پرانےtestsکوassertionsکمکرکےسبزنہیںکرنا۔

اسauditکےبعدمزیدنئےفرضیStockTakeجائزےنہیںگھڑنے؛دوسرےباقی1تا5کےکامکیطرفمنتقلیصرفاسکیواضحمنظوری/حدکےساتھ،نہStockTakeکیWindowsتصدیقبندکرکے۔ ❌حصہ6/installerابھیبھیشروعنہیں۔
