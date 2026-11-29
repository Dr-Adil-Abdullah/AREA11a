# PT-98 — D-121/A: Found eligibility اور واضح search outcome

> **PT-100 follow-up:** countedFoundکےexisting-batchخطرےکیلئےsharedApplyمیںwhole-setno-batchpreflightسورس میں نافذ؛[نفاذ،28C#casesUNRUNاورباقیحدود](STOCKTAKE-FOUND-APPLY-PREFLIGHT-OUTCOME-URDU.md)۔ نیچےاسguardکاunimplementedہونااپنےپرانےcheckpointکیحالتہے؛scope/active-lifecycleاوراصلWindowsجانچابھیباقی۔

> **PT-99 follow-up — صرف جائزہ:** وعدہ شدہپرانیFound/legacyApplyreviewمکمل؛[40محدودSQLplans،8الگDESIGNcontrolsاوراگلاpreflightمنصوبہ](STOCKTAKE-LEGACY-FOUND-APPLY-REVIEW-URDU.md)۔ پرانیinvalidbaselineکیeligibilityابھیApplyمیںrefuseنہیں؛یہfollow-upfixنہیں۔ PT-98کےsourceنفاذاوراسکےruntimeباقیحدودالگبرقرار۔

**⏳ v0.154.0 Dahlia،2026-11-10؛حصہ5 کے اندر محدود implementation۔** مالک نے پہلے `next` سے اگلے حصے کی اجازت،پھر PT-97 کے واحد سوال کا **a** جواب دیا۔ [D-121/A](OWNER-DECISIONS.md#decision-d-121) درج؛B منتخب نہیں۔ یہ پوری StockTake،حصہ1تا5،Windows/WPF یا installer کی تکمیل نہیں۔ [اصل جائزہ](STOCKTAKE-FOUND-ELIGIBILITY-REVIEW-URDU.md) کے answer-pending جملے اب تاریخی ہیں۔

## سورس میں کیا بدلا

1. **ایک مشترک Core predicate:** `ReadFoundProducts` کو coherent authorized search snapshot اور `AddFound` write transaction دونوں استعمال کرتے ہیں۔ session موجود/open،product active،stored room/category match،product اسی sheet کی **کسی بھی row** میں نہ ہو،اور `batches` میں اس product کا **کوئی record موجود نہ ہو**۔ inactive،zero اور پرانا negative batch بھی ineligible؛اس کے quantity/active/history کو چھیڑا نہیں۔ Filtering نام/order/limit40 سے پہلے؛40 غیر موزوں نام کسی موزوں دوا کو چھپا نہیں سکتے۔
2. **ہر AddFound public route پر:** checked nonnull token اور legacy optional-null route دونوں shared eligibility کو write transaction میں دوبارہ چیک کرتے ہیں،insert/stock_guard capture سے پہلے۔ Original current writer authorization،open/active/duplicate checks،observed transaction outcome،frozen cost اور exact defensive receipt/handoff برقرار۔ sessions-disabled compatibility signature ختم نہیں،مگر اس سے eligibility bypass نہیں۔ sessions-enabled actor proof/null-CAS refusal بھی برقرار۔
3. **Found comparison context:** fingerprint میں product کا room/category بھی،اس کے پہلے سے موجود session/sheet،pack/name/active/cost/revision اورproduct-stock evidence کے ساتھ۔ search کے بعد product scope بدلے تو پرانا token refuse،global session میں بھی explicit نئی search چاہیے۔ **نیا scope-ABA revision نہیں بنایا:** room/category واپس عین پرانے values پر آئیں تو existing predicate/current value comparison کافی سمجھا گیا؛stock/pack ABA کی اصل revisions الگ بدستور موجود۔ نئی migration نہیں۔
4. **Search failure ≠ empty:** نیا `LoadFound` result-bearing public read،authorization اورsession وجود/open check ایک snapshot میں۔ genuine no-match پر `Ok + empty`؛missing/closed،authorization،revision یاDB failure پر `Fail` اورکوئی candidate value نہیں۔ غیرمتوقع read error log اورfriendly English warning؛rawSQL error نہیں۔ پرانی `NotOnSheet` list signature sessions-enabled میں اسی checked search کی fail-empty wrapper ہے۔ **صرف sessions-disabled compatibility catalogue** میں پرانی variant/cost metadata listing برقرار (missing session یاalready-batched product بھی دکھ سکتا ہے)،مگر ہر row کوFoundtokenصرفsharedpredicatepassہونےپردیاجاتاہے۔ غیرموزوںcataloguerowکاکوئیtokenنہیںاورہرAddدوبارہrefuse؛**DesktopصرفLoadFoundاستعمالکرتاہے**۔
5. **Desktop کا read handoff:** پہلے candidate-ready=false اورselection null؛`_postingInProgress` کے تحت list/selection/collection/status callbacks؛closed session پرsearch warning۔ صرف پوری authorized list اورآخری status callback مکمل ہونے پرready=true۔ ناکام/جزوی display پر false،log/warning؛typed search،Count،notes نہیں مٹتے۔ Add کے لیے verified open review،candidate-ready،اسی displayed list کی selected object اوراس کا token لازمی۔ Reentrant posting partial search کو baseline نہیں بنا سکتی۔ یہ local exclusion ہے،durable identity یاglobal transaction lock نہیں۔
6. **English hint:** no-batch میں inactive/zero history بھی شامل،session scope اورApply پرGINTI صاف۔ CostPolicy کی raw-cost masking/known flags اورmargin hiding اصل؛نئے eligibility checks hidden money کو کاروباری zero نہیں بناتے۔

## D-120/A،stock اورحساب کا تحفظ

- session freeze کے بعد مگر **نئی Found search سے پہلے** batch10 آ جائے تو دوا ابcandidate ہی نہیں؛unversioned direct Add بھی refuse۔ نئی zero-book row12 بنا کر موجودہ10 کے اوپرGINTI12 کا PT-97 راستہ **نئی Add کے لیے** بند ہے۔ یہ SQL/source ثبوت ہے،C#runtime PASS نہیں۔
- search کے بعد delivery/stock ABA آئے تو اصل Found token stale؛Add کے بعد delivery آئے تو اصل D-120 **whole Apply** refusal۔ Count/Clear/Refresh سے frozen stock rebase نہیں ہوتا۔
- `ApplyInside`،OpenInside،Count/Clear،Cancel،stock guardcapture/query/preflight،history/receipt accounting SQL،GINTI creation اورunit math اس حصے میں نہیں بدلے۔ NULL ابھی uncounted،counted0 ابھی explicit zero؛multiple sessions allowed،Owner-only/once-onlyApply اورfrozen variance cost اصل۔
- no active stock والے پورے shop کو empty session کھولنے کی نئی اجازت نہیں۔ scope mismatch پر خود stocktransfer/دوسریsession نہیں؛پرانےinactive batches revive/delete/zero نہیں کیے۔

## ✅ محدود جانچ؛⏳ اصل execution الگ

- **38 نئے additive public-path C# cases** `StockTakeFoundEligibilityTests.cs` میں: valid checked/legacy/authenticated count+Apply receipts،active/inactive zero/positive/historical-negative،before-search delivery،storedscope/movement،duplicateordinary/found،missing/closed/empty/readfailure/evidence،hidden cost،limit/filter،enabledproof/null route،revokedgrant،D-120 afterAdd،multipleopen،stockABA،statementretry/deferredCOMMIT۔ **تمام38 اور3943 کی پوری suite UNRUN**؛پرانے175 C# test files اصل bytes میں۔
- نیا source gate lexical/order-only؛**40 deliberate source mutations reject**،source/checker exact restore۔ inactive-only condition،write eligibility removal،read failure mapping،candidate membership/open flag اورready-before-final-status بھی probe ہوئے۔ یہcompiler،service یاWPF callback execution نہیں۔
- نیا `tools/check_stocktake_found_sqlite.py`: **39 اصل migrations،68 synthetic plans (34×WAL/DELETE)**؛shared extracted eligibility/insert/totals/fingerprint/captureSQL،scope/context/ABA،pre-LIMITfilter40،readfaults،two sessions،legacy metadata/no-authority controls،statementrollback/samebaseline retry اورdeferredCOMMIT۔ Python اپنی authorization assumptions،JSONencoding،branches اورTx/fault handling چلاتا ہے؛C#proof/Numbering/receipt،Microsoft.Data.Sqlite classification اورWPF نہیں۔
- تمام **51 source-negative scripts +58 SQLite scripts PASS**؛ہر script کے بعد تمامC# source/checker SHA256 عین بحال۔ یہ C#suite نہیں۔ Repository static/guide/preservation کے آخری نتائج ذیل میں؛live shop،حقیقیmoney/customer،registry/cloud یاinstaller experiment نہیں۔

### ✅ آخری repository/static اور preservation نتیجہ

- **144 static checks PASS**؛486 C# grammar files،5058 calls/11217 member references،0 static issues۔ یہ compilation نہیں؛sandbox میں .NET SDK/Windows موجود نہیں۔
- **3158 native-guide static/data +309 navigation assertions PASS**؛6 sections/96 topics کی source parity برقرار۔ مرکزی authored guide **R4 / 2026-11-10** میں صرف Stock-take کی منتخب policy/احتیاط کا اضافہ؛اسی source سے nativeJSON/offlinebook دوبارہ بنے۔ Legacy Urdu lesson21 کا متعلقہ MD/HTML paragraph بھی یکساں؛browser یا نئیWPF guideUI execution کا دعویٰ نہیں۔
- **تحفظ:** PT-97 کے983 tracked paths میں953 بےتبدیلی،30 متعلقہ existing paths اور4 نئے paths۔ تمام175 پرانےC#testfiles اور39migrations byte-for-byte اصل؛نیا testfile الگ۔ Original OpenInside اورCount/Clear/Apply/Cancel/history/document region،StockGuard/RequireFrozenStock bodies exact؛کسی پرانیfileکوحذف/renameنہیںکیا۔ Shared check_repo میںنیاgateadditive؛پرانےgatesاورپرانےprobe scriptsاصل۔
- v0.154.0،Dahlia `#635070` / dark `#44364F` / soft `#F6F1F8`،sharedbuildprops/theme/icon/launchers/testexpectation3943/release/checklist ایک ہیversionپر۔ Rulesmatrixup-to-date؛57featurestatusوہیpartial،completionmarkنہیںبڑھایا۔ `git diff --check`صاف۔
- اسیbranchپرcommit/pushکےبعدactualremoteref/commit/tree/blobsکیالگجانچلازم؛یہلکھاپیرخودremoteverificationکاثبوتنہیں،chatمیںصرفاصلکامیابنتیجہبتایاجائےگا۔

### اصل Windows پر ابھی مطلوب

1. v0.154.0 build اور3943 cases؛پرانے30 warnings کی اصل حالت الگ report ہو۔
2. scoped sheet،active/inactive/zero history candidates،fresh delivery before/after search،valid no-batch Add→Count→Apply،same-product two sessions کےD-120 controls۔ محفوظ synthetic test copy،live shop نہیں۔
3. closed/missing/read denied/schema failure،search text/count/note preservation؛failed/partialFound callback کےبعدAdd/reentrant Open/Count/Apply block؛successful نئےsearch پرnormal recovery۔
4. hidden cost/roles،exactreceipt/unknownoutcome،guideUI/focus/launch الگ nativeWindows checks۔ مالک کاv0.138.0 **3418PASS** ثابت تاریخی نتیجہ ہے،نئے3943 یااس UI کاثبوت نہیں۔

## اہم باقی حدود: پرانی Found rows خود سے درست نہیں ہوئیں

- **PT-98 سے پہلے بنائی ہوئی غلط-eligible open Found row** (مثلاًAdd کےوقتordinary batch موجود تھا مگرzero-bookbaselinefreeze ہوچکی) نئی Add کیeligibility check سے retroactively validate/repair نہیں ہوتی۔ اگراسکی D-120 evidence اببھیunchanged ہے توunchangedApplyInside اسےصرفاسنئےpredicateکیبنیادپرrefuseنہیںکرتا۔ **پہلےسےکھلیایسی مشتبہsheetکوApplyکرسکتےہیں کہنا محفوظ نہیں؛cancel/new/recount کریں۔** کوئیhistoricaldata rewrite/خاموشrebaseنہیںکیا۔
- Scope کوAdd کےوقتenforceکیاگیا؛اسکےبعدproductroom/categorymoveکیتمامApply/historicalpoliciesکےلیےنیاglobalblockنہیںبنایا۔ checkedFoundtokenکیscopevaluecomparison،durablemembershiphistoryیاہرABAکاثبوتنہیں۔
- Legacy sessions-disabled host میںauthenticationproofنہیںاورoptional-nullCASاببھیcompatible؛یہDesktopsecuritybypassنہیں،نہتمامlegacywritersکیcertification۔ `NotOnSheet` کیdisabled-hostcatalogueصرفdisplaymetadataہے،eligibilitypromiseنہیں؛غیرموزوں/missing-sessionrowsپرتوکنnull۔ پرانےPackagingUnits/StockValuationmetadatacontractsاسیوجہسےبرقرار،انکےtestsنہیںبدلے۔ اسAPIسےerror-vs-emptyنہیںملتااور40نامکیپرانیcataloguelimitہے؛actionableeligibilityکیلئےنیا`LoadFound`استعمالہوگا۔
- no-batch سےمرادموجودہbatchrecordsنہہونا؛maliciousrawSQLسےحذفشدہتاریخکافورنزکثبوتنہیں۔ دکانکیordinaryquantity/financialtransactionsخودکاربندنہیںہوئیں۔
- نئیGINTIbatchکاApply-timecost/retaillookupاورvarianceکافروزنcostپرانارو bound behaviorہے؛اسحصےمیںمالیفارمولانہیںبدلا۔ `IReadOnlyList<Product>` liststructure read-onlyہےمگرProductdisplayobjectsmutableہیں؛token+writevalidationاصلauthorityہیں،listکوimmutablebusinessreceiptنہیںکہا۔

## موجودہ اور گزشتہ تین checkpoints

- **PT-96:** displayedApplyintent/exactstoredreceipt/coherentreview/retainedhandoff کیsourceimplementation؛47C#casesUNRUN۔
- **PT-97:** صرفFound/legacyreview؛36limitedSQLplans،کوڈنہیںبدلا؛ایکA/Bسوال۔
- **PT-98:** مالککاD-121/A،نئیFoundrowsکیلئےsharedeligibility/read/handoffsourcefix؛38C#casesUNRUN،3943suite/Windowsباقی۔

**⏳ اگلی اجازت پر صرف pre-existing Found rows اور legacy Apply کی bounded review**؛موجودہfrozenbaselinesکومعتبرeligibilityسمجھنےکیحد،safevalidation/cancel-newguidanceاورپرانےpubliccallersکاجائزہ؛نئیbusinesspolicyیاخودکارdatarepairنہیں۔ باقیSettings/BackupSync،guideUI/Windowsاورحصہ1تا5کھلے۔ **❌ حصہ6/durableoperationidentity/installer شروع نہیں۔**
