# مالک کے تمام درج شدہ فیصلے — مکمل index

> **تازہ داخلی مرجع:** پہلے [HANDOFF.md](../HANDOFF.md) پڑھیں؛موجودہ اجازت/برانچ/اگلاکام صرف وہاں سے۔ آئندہ ترتیب [۱۶حصوںکےمنصوبے](REMAINING-16-PORTIONS-URDU.md)،حالت/ثبوت [مخصوص رپورٹ](CURRENT-STATUS-AND-EVIDENCE-URDU.md)،فیصلے [رجسٹر۱۲۴](OWNER-DECISIONS.md#decision-d-124) میں ہیں۔ **نیچےپرانےورژن/دوسریبرانچ/next/UNRUN/ورکفلونہہونےکیعبارتاپنےتاریخیوقتکیہے،موجودہحکمنہیں۔** اصل تاریخ/متن برقرار؛غیرحل شدہ تضاد پر پہلے پوچھیں۔ اس دستاویزی حوالگی سے کوئی نیا حصہ شروع نہیں۔

> **⏳ PT-114 — v0.158.4 Lunaria،Startup recovery source blocker:** «next» پر receipt verification میںReadسےRequireEditکےwrite-Txguardکاتضادملا؛صرفMatchesStartupRecoveryمیںTx،generalguard/اصلreceipt/DB-firstmanual+audit/Windowsbest-effort/replaypolicyاصل۔ [وجہ/محدودثبوت/باقی](STARTUP-RECOVERY-TRANSACTION-URDU.md)؛پرانیغلطstaticReadexpectationدرست،نہbypass۔ تمام182C#testfiles/39SQL/StartupService/Database/Desktopاصل،4079casesبرقرارUNRUN۔ اصلWindowsv0.158.1نتیجہ4038PASS/21FAIL/4059ہی؛نئےfixسے20Startupfailuresحلشدہنہیںکہے،Windowsrerun/fullerrorsدرکار۔ Guidegridروکا،نہ6/installer۔

> **⏳ PT-113 — اصل Windows v0.158.1 Primula:4038PASS/21FAIL/0skip/4059،7m50s:** یہنیاactualنتیجہہے،نہfullgreen؛commit/SDK/Desktopproofنہیں۔ GuideاگلاgridقدمروککرصرفProvisionalMoneytestکیgappedfixtureدرست:001–023پھر024–039،اصل4INSERTs/مالیassertionsبرقرار؛productionSQL/runner/startup/guideاصل۔ [وجہ/ثبوت/باقی](PROVISIONAL-MIGRATION-FIXTURE-URDU.md)؛نیاv0.158.3Nerine/4079casesبرقرار،WindowsrerunUNRUN۔ StartupRecovery19+StartupClose1ابھیکھلے؛اگلےboundedreviewکیلئےاصلErrorMessage/stackیاfulltest.logدرکار،نہاندازےسےpolicyfix،نہ6/installer۔

> **⏳ PT-112 / D-123 — v0.158.2 Scilla،guide Step3:** «next» پر sidebar ہر نئی view میں بند،arrow سے zero-reservation overlay،Pin سے260+16 جگہ؛کم width/height پر temporary overlay،جگہ واپس تو Pin بحال،Unpin overlay۔ Search/tree state اصل؛Step1/2 برقرار۔ Shell کی صرف guide-entry focus call بدلی تاکہ hidden search sidebar نہ کھولے؛Docs Loaded بھی visible entry۔ [نفاذ/ثبوت/Windows باقی](GUIDE-REDESIGN-STEP3-URDU.md)؛20 نئے public tests،4079 متوقع **UNRUN**،181 پرانے testfiles/39 migrations/guide content اصل۔ Measured Auto/2/3 grid/preferences/themes/search/resume بعد کےsteps؛نہ WPF/runtime PASS،نہ پرانےfailuresحل،نہ6/installer۔

> **⏳ PT-111 / D-123 — v0.158.1 Primula،guide Step2:** «next» پر چھ homecards برقرار،الگ compact direct-child directory اور مکمل article کے اوپر clickable heading outline سورس میں؛heading jump نیا Back درجہ نہیں۔ Directory کے تمام authored blocks/tables «اس حصے کی مکمل رہنمائی» سے دستیاب،ایک main scroll؛Step1 Back/Esc/directClose/breadcrumb برقرار۔ [نفاذ/جانچ/Windows باقی](GUIDE-REDESIGN-STEP2-URDU.md)؛14 نئے public tests،4059 متوقع **UNRUN**،180 پرانے testfiles/39 migrations/guide content اصل۔ Sidebar overlay/pin،measured grid،preferences/themes/search/resume بعد کے steps؛نہ full WPF/Windows PASS،نہ پرانے failures حل،نہ6/installer۔

> **⏳ PT-110 / D-123 — v0.158.0 Freesia،guide Step1:** مالکنےپورانقشہاورقدم وارcodeمنظورکیا؛ابصرفstructuralBack/Esc،homeسےclose،بڑاگولdirectCloseاورdisplay-onlybreadcrumbسورس میں؛thirdHomebuttonنہیں۔ [حتمیفیصلے/نفاذ/باقی](GUIDE-REDESIGN-STEP1-URDU.md)؛12نئےpublictests،4045متوقع،نیاWindows/WPFUNRUN۔ تمام179پرانےtestfiles/39migrationsاصل۔ چھبڑےحصے،scrollکمکرنا،فیloginlocalpreferencesاورباقیhybrid/overlay/pin/grid/theme/search/resumeآئندہقدموںمیں؛ابھیمکملنہیں۔ نئیصریحguideاجازتپچھلےProvisionalMoneyاگلےکامکیترجیحبدلتیہے،ناکامیاںحلنہیںہوئیں؛6/installerنہیں۔


> **⏳ PT-109 — v0.157.4 Nigella:** صرفCatalogmigrationtestکیgappedlegacyfixtureدرست:001–025پھر026–039؛پہلے031–039بھیچلنےسے039کوunitsنہیںملتاتھا۔ [اصلوجہ/محدودثبوت/حدود](CATALOG-MIGRATION-FIXTURE-URDU.md)؛اصلcompany/link/unitassertionsبرقرار،exactledger/idempotency/integrityاضافی؛39productionmigrations/servicesاصل،4033casesبرقرار۔ Ownerv157.1اصل4009PASS/24FAIL؛نیاWindowsrerunباقی۔ اگلیاجازتپرفقطProvisionalMoneymigrationfailure؛Startup19+Close1کھلے،6/installerنہیں۔


> **⏳ PT-108 — v0.157.3 Ixia:** صرف GuideLibrary opening test کی staleR3expectation کوreviewedR7کیا؛چھroots/date/samplecontentبرقراراورexactIDs/orderاضافی۔ مرکزیguide/nativeJSON/offlinebookاورservice/migrationsاصل؛4033casesبرقرار۔ [اصلثبوت/محدودجانچ/باقی](GUIDE-R7-TEST-EXPECTATION-URDU.md)؛v157.1مالکنتیجہ4009PASS/24FAILہے،v157.2/v157.3Windowsrerunباقی۔ اگلیاجازتپرفقطCatalogmigrationmissingunitsfailure؛Startup19+Close1اورProvisionalmigrationبھیکھلے،6/installerنہیں۔


> **⏳ PT-107 — اصل Windows v0.157.1 نتیجہ:** Core/Tests build ہوئی؛**4009 PASS/24 FAIL/0 SKIP/4033 total،7m37s**،نہUNRUNنہfullgreen۔ v0.157.2 Salvia میں صرف پہلے CustomDefinition Move test کی early revoked-session expectation درست،owner-denial/state/receipt assertions برقرار اور revoked replay coverage اضافی؛service/policy/migrations اصل۔ [اصل24failures/محدوداصلاح/حدود](WINDOWS-V1571-TEST-FAILURES-URDU.md)؛نیاWindowsrerunباقی۔ اگلی اجازت پر صرف GuideLibrary R3/R7 failure؛Startup19+Close1 اورmigration2 کھلے،6/installerنہیں۔


> **⏳ PT-106 — v0.157.1 Lobelia source patch:** مالککااصلv0.157.0Windowsbuild **FAIL:1CS7036/3Corewarnings/30.07s**؛CaptureCountEditکیReadSheetcallمیںلازمیتیسراargumentغائب،ابexplicit`false`۔ [اصلثبوت/اصلاح/حدود](WINDOWS-V1570-BUILD-FAILURE-URDU.md)؛پچھلاsourceauditcompilerنہیںتھااورarityغلطیچھوٹگئی۔ تمام179C#testfiles/4033cases/39migrationsاصل؛148staticاور7نئیin-memorymutationsصرفمحدودثبوت،نیاWindowsbuild/testsUNRUN۔ 3دکھائیwarningsحلنہیںہوئیں؛3418PASSتاریخیثابت،6/installerنہیں۔ اگلاقدمv0.157.1کااصلrerun،نہنیاpolicyسوال۔

> **⏳ PT-105 — StockTake source audit،runtime closure نہیں:** ✅22 public routes/6 observed writers/12 Desktop call-sites کی inventory،37 محدود source assertions؛کوئی نیا bounded-source blocker نہیں ملا۔ [مجموعی audit/باقی](STOCKTAKE-SOURCE-CLOSURE-AUDIT-URDU.md)؛[Windows acceptance checklist](STOCKTAKE-WINDOWS-ACCEPTANCE-URDU.md)۔ v0.157.0/4033 C#/Windows-WPF-printer UNRUN؛9 StockTake files کے305 cases اسیsuiteکاحصہ،PASSنہیں۔ Code/tests/39 migrations/version/guide اصل؛3418 PASS تاریخی ثابت۔ اگلاblocker مالککےcurrentWindowslogs،نہنیاMCQ/جعلیsourcefix؛D-120/A/D-121/A/D-122/Aبرقرار،باقی1تا5کھلے،6/installerنہیں۔

> **⏳ PT-104 — v0.157.0 Cosmos:** StockTake print auth/cost/sheet کی ایک read snapshot،verified-empty-only hint اور pinned local Print read guard سورس میں؛input/stock posting guard اصل۔ ✅147 static،38 نئی lexical mutations/24 نئے Python SQL plans محدود؛⏳26 نئے public C# cases/4033 suite/Windows-WPF-printer UNRUN،3418 PASS تاریخی ثابت۔ [نفاذ/ثبوت/حدود](STOCKTAKE-PRINT-READ-OUTCOME-URDU.md)؛D-120/A،D-121/A،D-122/A اور39 migrations برقرار۔ اگلی اجازت پر صرف StockTake source closure audit/Windows checklist reconciliation،نیاpolicyسوالیا6/installerنہیں۔ نیچے PT-103 کے unimplemented خلا اب تاریخی review ہیں۔

> **⏳ PT-103 — صرف read/print/reset جائزہ:** checked Desktop failure کو verified empty نہیں بناتا،مگر print auth/cost/data کی shared snapshot اور پہلی read failure کے empty hint میں خلا باقی۔ ✅14 current SQL probes +2 الگ DESIGN-ONLY snapshot controls؛[اصل حد/ثبوت/اگلا محدود منصوبہ](STOCKTAKE-READ-PRINT-RESET-REVIEW-URDU.md)۔ Code/tests/39 migrations/version اصل،v0.156.0/4007 C#/Windows UNRUN،3418 PASS تاریخی ثابت۔ اگلی اجازت پر صرف print-snapshot/verified-empty-hint/local-read-guard اصلاح؛D-120/A،D-121/A،D-122/A برقرار،نیاD-123سوالیا6/installerنہیں۔

> **⏳ PT-102 — v0.156.0 Zinnia / D-122-A:** مالک نے A منتخب کیا؛ہر counted ordinary/Found دوا کے لیے current active/stored scope کی whole-set Apply preflight،zero شامل،uncounted/history/math اصل۔ ✅146 static،23 نئی lexical mutations اور166 نئے Python plans صرف محدود ثبوت؛⏳36 نئے public C# cases/4007 suite/Windows UNRUN،3418 PASS تاریخی ثابت۔ [نفاذ/فیصلہ/ثبوت/باقی](STOCKTAKE-SCOPE-APPLY-OUTCOME-URDU.md)؛D-120/A،D-121/A،39 migrations برقرار؛اگلی اجازت پر باقی StockTake sheet/history read/refusal-reset review،6/installer نہیں۔ نیچے PT-101 کا جوابباقی اور اسguardکاunimplemented ہونا اب تاریخی ہے۔

> **⏳ PT-101 — صرف scope/active lifecycle جائزہ:** ✅96محدودcurrentSQLplans؛room/categoryبدلنےسےoldApplytokenنہیںبدلتا،productinactiveپرoldtokenرکتامگرفریشreviewکےبعدApplyممکن۔ [اصلحد/ثبوت/ایکA-Bسوال](STOCKTAKE-SCOPE-ACTIVE-LIFECYCLE-REVIEW-URDU.md)؛D-122ابھیمنتخبنہیں،Aکیcurrentcountedmembershipشرطصرفتجویز۔ Code/version/tests/39migrationsاصل؛v0.155.0/3971C#/WindowsUNRUN،3418PASSتاریخیثابت۔ اگلاعملجواباورنئیاجازتکےبعد؛D-120/AاورD-121/Aبرقرار،6/installerنہیں۔

> **⏳ PT-100 — v0.155.0 Aster:** savedcountedFoundکیany-batch(inactive/zeroبھی)preflight،اصلD-120کےبعداورپہلیpostingwriteسےپہلےsharedApplyمیں؛zeroشامل،uncounted/history/مالیحساباصل۔ ✅145static،19نئیlexicalmutations/56نئےPythonplansمحدود؛⏳28نئےC#cases/3971suite/WindowsWPFUNRUN،3418PASSتاریخیثابت۔ [نفاذ/ثبوت/حدود](STOCKTAKE-FOUND-APPLY-PREFLIGHT-OUTCOME-URDU.md)۔ D-120/A/D-121/A/39migrationsبرقرار؛اگلیاجازتپرscope/active-lifecyclereview،باقی1تا5کھلے،نیاD-122یا6/installerنہیں۔ نیچےPT-99کاunimplementedguardابصرفتاریخیجائزہہے۔

> **⏳ PT-98 — v0.154.0 Dahlia / D-121-A:** مالک نےAمنتخبکیا؛نئیFoundrowsکیلئےsharedno-batch(inactive/zeroبھیمنع)/storedscope/any-sheetpredicate،currentwrite-Txrecheck،checkedsearchfailure≠emptyاورguardedDesktoplistسورس میں۔ ✅144static،40نئیlexicalmutations/68نئےPythonplansصرفمحدودثبوت؛⏳38نئےC#cases/3943suite/WindowsWPFUNRUN،مالککا3418PASSثابت۔ [تفصیل/گزشتہتینcheckpoints/باقی](STOCKTAKE-FOUND-ELIGIBILITY-OUTCOME-URDU.md)۔ D-120/A/39migrations/مالیحساباصل؛پرانیغلط-eligibleFoundrowsخوددرستنہیںہوئیں،اگلیاجازتپرانکیlegacyApplyreview؛باقی1تا5کھلے،6/installerنہیں۔ نیچےPT-97کاجوابباقیابصرفتاریخیہے۔

> **⏳ موجودہ5 — v0.150.0 Hyacinth/D-120-A:** مالکنےAمنتخبکیا؛متعلقہcountedstockبدلےتوپوراApplyقبلstockwriteروک،پرانیsheetمحفوظ/cancel/new/recount۔ migration038کیstockrevisionevidenceاورOpen/AddFoundbaseline؛legacyunknownبھیrefuse،Count/Refreshسےrebaseنہیں۔ ✅140static/47source-negative scripts/41نئیlexicalmutations/44نئےPythonplansمحدود؛⏳30نئےC#cases/3778suite/WindowsproviderWPFباقی،مالککا3418PASSثابت۔ [PT-90/حدود](STOCKTAKE-STOCK-GUARD-URDU.md)؛staleCount/Clear/باقیStockTakeاورSettingsruntime/guideUIکھلے،6/durableoperationidentity/installerنہیں۔ نیچےPT-89کاجوابباقی/historicalcountsاباسفیصلےسےمتروکہیں۔


> **⏳ موجودہ5.1 — v0.148.0 Harebell:** مالککاD-119/Cفیصلہ:startupmodeکیcurrentreadخرابہوتوعارضیmanual+warning،محفوظmode/الگFocusGuardنہیںبدلتے؛loginownedkioskواپس،currentclose/verifiedShift۔ CompatibilitySetModeمیںcheckeddispatch/exactDBreceipt/retainedguard؛legacybridgeمیںno-guessed-restore،partialWindowsنتیجہاورDB-onlyno-changewording۔ ✅138static/45source-negative scripts/65نئیlexicalmutationsمحدود؛⏳47نئےC#cases/3717suiteاوراصلWindows/provider/WPFباقی۔ مالککا3418PASSثابت،pendingنہیں۔ [PT-87/حدود](STARTUP-RUNTIME-COMPATIBILITY-URDU.md)؛legacyboolexactness/installer/telemetry/StockTake/guideUIعملیجانچکھلی،6شروعنہیں۔ نیچےپرانےcountsتاریخیہیں۔


> **⏳ موجودہ5.1 — v0.146.0 Meadowsweet:** مالککاD-118/Aفیصلہ:FocusGuardکیcurrentDBread؛خرابیپرآخریverifiedOn/Off،ابتدائیunknownپرOnاورvisiblewarning۔ Login/shellevents+تقریباً5schecks/cleanup،savedchromeکاeventقبلproperty/statuscallbacks،Shift/telemetryکیhonestlimits۔ ✅136static/43source-negative scripts/60نئیlexicalmutationsمحدود؛⏳31نئےC#cases/3643suiteاوراصلWindows/provider/nativeWPFباقی۔ مالککا3418PASSثابت،pendingنہیں۔ [PT-85/حدوداورگزشتہتینحصوںکیرپورٹ](FOCUS-GUARD-READ-OUTCOME-URDU.md)؛legacyStartup/telemetry/StockTake/guideUIعملیجانچکھلی،6/installerنہیں۔ نیچےپرانےcountsتاریخیہیں۔


> **⏳ تازہ5.1 — v0.136.0 Comfrey:** CustomFieldOn/OffکاcheckedobservedTx،Owner/entityCASقبلno-op،exactdefensiveentityreceipt؛Update/OnOffکاوہیsharedpersistentguard،pinneddisplayedintent،ackقبلinputconsumption/callbacks،normalblankeditorشامل۔ [PT-78/حدود](CUSTOM-DEFINITION-ACTIVE-OUTCOME-URDU.md)؛[پچھلاUpdate/PT-77](CUSTOM-DEFINITION-UPDATE-OUTCOME-URDU.md)۔24نئےC#cases/3397suiteUNRUN؛128static/37نئیlexical/32PythonSQLplansمحدود،اصلWindows/provider/WPFنہیں۔ CustomAdd/Move،imperativeSettings/registry/StockTakeباقی؛v0.134.0اصلbuildFAIL/CS0411fixکاrerunاور3warningsابھیباقی؛1تا5بندہونےسےپہلے6/installerنہیں۔ نیچےپرانےcheckpointاعداد/pauseاپنےوقتکےتاریخیہیں۔

> **⏳ تازہ اصل build blocker — v0.134.1 Borage source fix:** مالک کےv0.134.0WindowsrunمیںCorecompileFAIL،1CS0411/3warnings،36.79s؛tests/appنہیںچلے۔ Product.UpdateکےobservedTxمیںexplicitobject?اورno-op/finalreturnnullکی3محدوداصلاحات؛[اصلثبوت/وجہ/حدود](WINDOWS-V1340-BUILD-FAILURE-URDU.md)۔126static/3نئیlexicalregressionsمحدود؛3347C#suiteاوراصلWindowsrerunابھیباقی۔ CustomFieldimplementationpaused؛پہلےیہblocker،پھر1تا5باقی؛6/installerنہیں۔ نیچےv0.134.0/docs-onlyاورپرانےنتائجتاریخیہیں۔

**⏳ موجودہ code: v0.136.0 Comfrey؛3397C#suiteUNRUN۔** [مجموعی موجودہ حالت](COMPLETE-STATUS-AND-DECISIONS-URDU.md)؛[اصل تفصیلی رجسٹر](OWNER-DECISIONS.md)۔

## 1.1 — فہرست کی حد اور نسبت

✅ اصل رجسٹر کے D-01 تاD-116 کے116 canonical headings پورے ملے؛آج کی صریح reporting ہدایت D-117،D-118،D-119،D-120،D-121،D-122 اورD-123 کے بعد123 numbered decisions ہیں،اورذیل میں پانچ بنیادی D-00 اصول بھی۔ ہر link اصل محفوظ entry پر کھلتا ہے۔ کوئی ID دوبارہ نہیں،کوئی درمیانی ID غائب نہیں۔ اس میں موجود ہونا code/test/Windows completion کا دعویٰ نہیں۔

⏳ “ڈارک اسٹریم” کے نام سے الگ مستند author mapping یا الگ فراہم کردہ گفتگو دستیاب نہیں؛کسی شخص/ایجنٹ کی نسبت ایجاد نہیں کی۔ یہ تمام **دستیاب درج شدہ** فیصلوں کی فہرست ہے،کسی غیرموصولہ بیرونی chat کا دعویٰ نہیں۔ Unnumbered checkpoint notes اصل فائل میں تاریخی ترتیب سے محفوظ ہیں؛انہیں حذف نہیں کیا۔

## 1.2 — تازہ فیصلہ اور supersession پہلے

- D-123:منظورشدہguidehybridنقشہ؛Back/Escstructural،directCloseالگ،breadcrumbمتن،چھبڑےحصےاورفیloginlocalپسند؛قدم وارcodeاجازت،سبimplementedنہیں۔

- D-122/A: ہر counted ordinary/Found دوا Apply کے وقت active اور stored room/category میں؛صفر گنتی بھی،ورنہ whole-set refusal قبلstockwrite،uncounted skip۔

- D-121/A: Found صرف بالکل no-batch record؛inactive/zero history بھی منع،stored scope/any-sheet exclusion،checked search failure الگ۔

- D-120 StockTakeمیںمتعلقہstockبدلےتوپوراApplyروکیں،cancel/new/recount(A)؛نہخاموشrebaseنہBoverwrite۔
- D-119 Startupmodeکیunknownreadپرmanual+warning(C)؛D-118/AصرفالگFocusGuardکےلیےبرقرار۔
- D-118 FocusGuardکیreadغیرمصدقہہوتوآخریverifiedOn/Off،ابتدائیunknownپرOnاورwarning؛runtimefallback،نہWindowslockسند۔
- D-110 نے D-109 کی management-only پسند بدلی:Profit/Cost الگ ticks اور مشترک main switch۔
- D-114 Supplier accounting exception B کو عمومی Cost rule کے ساتھ پڑھیں؛پرانا unanswered متن تاریخی ہے۔
- D-115 Blackbox صرف منظورشدہ navigation scope؛internals کا نیا redesign نہیں۔
- D-116 credential change پر fresh login،محفوظ records برقرار؛runtime باقی۔
- D-117 تفصیلی رپورٹ/docs/publication اور اگلا محدود5.1 جائزہ؛نیا مالی اصول نہیں۔
- D-100 کی mandatory/staged-photo/shared-draft ہدایت اپنی پرانی پابندیوں پر تازہ authority ہے؛اصل entry کی چھ شرائط ساتھ پڑھیں۔
- دیگر conflicting historical entries کے لیے اصل بعد والی واضح owner instruction ترجیح رکھتی ہے؛اس index نے کوئی نیا فیصلہ منتخب نہیں کیا۔

## 1.3 — بنیادی پانچ اصول

| ID | محفوظ اصول | اصل |
|---|---|---|
|D-00|code/database/software English،مالک سے اردو|[اصل بنیادی جدول](OWNER-DECISIONS.md#owner-foundational-principles)|
|D-00a|رقم integer paisa،مقدار بنیادی unit|[اصل بنیادی جدول](OWNER-DECISIONS.md#owner-foundational-principles)|
|D-00b|اصل records حذف نہیں؛inactive/reversal،اصل بل unchanged|[اصل بنیادی جدول](OWNER-DECISIONS.md#owner-foundational-principles)|
|D-00c|کون/کب/کیا،old→new audit؛لاگ حذف نہیں|[اصل بنیادی جدول](OWNER-DECISIONS.md#owner-foundational-principles)|
|D-00d|feature کے بعد build/test/app/Git/handoff؛نہ ہوا ہو تو صاف pending|[اصل بنیادی جدول](OWNER-DECISIONS.md#owner-foundational-principles)|

## 1.4 — مکمل117 numbered entries

یہ عنوان اصل رجسٹر سے لیے گئے ہیں؛عنوان میں پرانا ورژن/تاریخ/کامیابی اسی وقت کا حوالہ ہے،آج کی certification نہیں۔

| ID | اصل فیصلہ/عنوان | اصل تفصیل |
|---|---|---|
|D-01|ڈیٹابیس: اصل schema ہوبہو|[محفوظ entry](OWNER-DECISIONS.md#decision-d-001)|
|D-02|کیشیئر کی واپسی: قرنطینہ + مستقل الرٹ|[محفوظ entry](OWNER-DECISIONS.md#decision-d-002)|
|D-03|اجازتیں: ہر شخص کے لیے علیحدہ، سیٹنگ سے|[محفوظ entry](OWNER-DECISIONS.md#decision-d-003)|
|D-04|ادھورے فیچر: فیز 2 اور 3 میں|[محفوظ entry](OWNER-DECISIONS.md#decision-d-004)|
|D-05|پرنٹنگ: فوری، بغیر ڈائیلاگ|[محفوظ entry](OWNER-DECISIONS.md#decision-d-005)|
|D-06|کیمرہ: فیز 1 میں نہیں|[محفوظ entry](OWNER-DECISIONS.md#decision-d-006)|
|D-07|رسید کی تحریر: سب سیٹنگ سے|[محفوظ entry](OWNER-DECISIONS.md#decision-d-007)|
|D-08|لائلٹی: سب سے آخر میں|[محفوظ entry](OWNER-DECISIONS.md#decision-d-008)|
|D-09|پروٹوٹائپ کا مطلب|[محفوظ entry](OWNER-DECISIONS.md#decision-d-009)|
|D-10|ڈاٹ نیٹ 10 اور دکان کا کمپیوٹر|[محفوظ entry](OWNER-DECISIONS.md#decision-d-010)|
|D-11|انسٹالر|[محفوظ entry](OWNER-DECISIONS.md#decision-d-011)|
|D-12|دوسرا کاؤنٹر|[محفوظ entry](OWNER-DECISIONS.md#decision-d-012)|
|D-13|ہر فیچر پر نقصان کی اطلاع|[محفوظ entry](OWNER-DECISIONS.md#decision-d-013)|
|D-14|ایک ہی فائل میں سب کچھ|[محفوظ entry](OWNER-DECISIONS.md#decision-d-014)|
|D-15|ٹیسٹنگ ساتھ ساتھ|[محفوظ entry](OWNER-DECISIONS.md#decision-d-015)|
|D-16|ویب ایپ کو نقصان نہیں|[محفوظ entry](OWNER-DECISIONS.md#decision-d-016)|
|D-17|تین پروجیکٹ (منظور)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-017)|
|D-18|ونڈوز 10|[محفوظ entry](OWNER-DECISIONS.md#decision-d-018)|
|D-19|انسٹالر (آخری مرحلے میں)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-019)|
|D-20|چار فیز|[محفوظ entry](OWNER-DECISIONS.md#decision-d-020)|
|D-21|تصاویر (فوٹو)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-021)|
|D-22|قرنطینہ کا فیصلہ مینیجر بھی کر سکتا ہے|[محفوظ entry](OWNER-DECISIONS.md#decision-d-022)|
|D-23|پرنٹ: فوری|[محفوظ entry](OWNER-DECISIONS.md#decision-d-023)|
|D-24|ہر ورژن کا اپنا رنگ|[محفوظ entry](OWNER-DECISIONS.md#decision-d-024)|
|D-25|ہر چیز دستاویز میں|[محفوظ entry](OWNER-DECISIONS.md#decision-d-025)|
|D-26|پرنٹ: دونوں چوڑائیاں، اور آٹو یا مینوئل سیٹنگ سے|[محفوظ entry](OWNER-DECISIONS.md#decision-d-026)|
|D-27|ادھار کبھی گَلے (drawer) میں نہیں گناجائے گا|[محفوظ entry](OWNER-DECISIONS.md#decision-d-027)|
|D-28|واپسی: پہلے کھاتہ، پھر نقد؛ اور ہر واپسی کا اپنا نمبر|[محفوظ entry](OWNER-DECISIONS.md#decision-d-028)|
|D-29|الرٹ صرف مالک ختم کرے گا، وجہ لکھ کر؛ اور مسئلہ دوبارہ ہو تو الرٹ خود لوٹ آئے گا|[محفوظ entry](OWNER-DECISIONS.md#decision-d-029)|
|D-30|بنا بل واپسی `PR-`: پیسے فوراً واپس، مال فوراً شیلف پر، بل بعد میں|[محفوظ entry](OWNER-DECISIONS.md#decision-d-030)|
|D-31|گنتی (اسٹاک ٹیک) `ST-`: کتاب جم جاتی ہے، گنتی جیتتی ہے|[محفوظ entry](OWNER-DECISIONS.md#decision-d-031)|
|D-32|بلڈ کی غلطی CS0509: `ReturnLineOption` سील نہیں رہے گا|[محفوظ entry](OWNER-DECISIONS.md#decision-d-032)|
|D-33|دوسری بلڈ غلطی CS0136، اور نیا چیکر قانون|[محفوظ entry](OWNER-DECISIONS.md#decision-d-033)|
|D-34|تیسری بلڈ غلطی: `ServiceResult<int>.Value` کبھی null نہیں ہوتا|[محفوظ entry](OWNER-DECISIONS.md#decision-d-034)|
|D-35|گاہک کا کھاتہ: رقم صرف بل، وصولی اور واپسی سے بدلے گی|[محفوظ entry](OWNER-DECISIONS.md#decision-d-035)|
|D-36|سپلائر کا کھاتہ اور واپسی `SR-`: payable = اوپننگ + خریداری − ادائیگی − کریڈٹ نوٹ|[محفوظ entry](OWNER-DECISIONS.md#decision-d-036)|
|D-37|میعاد کی تین سطحیں سیٹنگز سے آتی ہیں (F-29)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-037)|
|D-38|گاہک کی درستی: نام اور فون بدل سکتے ہیں، ادھار نہیں|[محفوظ entry](OWNER-DECISIONS.md#decision-d-038)|
|D-39|سپلائر واپسی کی آخری تاریخ: 180 سے 90 دن کے درمیان یاد دہانی|[محفوظ entry](OWNER-DECISIONS.md#decision-d-039)|
|D-40|گلہ (شفٹ): متوقع نقد تاریخ سے بنتا ہے، ہاتھ سے نہیں|[محفوظ entry](OWNER-DECISIONS.md#decision-d-040)|
|D-41|«GitHub نہیں پہنچ رہا» اور «لاک فائل» دو الگ بیماریاں ہیں|[محفوظ entry](OWNER-DECISIONS.md#decision-d-041)|
|D-42|اخراجات اور مالک کی نکاسی: ایک خریداری نہیں، اور نقد/مال دو الگ چیزیں|[محفوظ entry](OWNER-DECISIONS.md#decision-d-042)|
|D-43|پرانا اُدھار: قسط پہلے سب سے پرانے بل پر، اور «SR» نہیں «PAY»|[محفوظ entry](OWNER-DECISIONS.md#decision-d-043)|
|D-44|کوئی خرابی خاموش نہیں رہے گی|[محفوظ entry](OWNER-DECISIONS.md#decision-d-044)|
|D-45|ٹیسٹ دکان کے مالک نہیں، حساب کتاب مالک ہے|[محفوظ entry](OWNER-DECISIONS.md#decision-d-045)|
|D-46|ٹیسٹ تیز ہوں، مگر دکان کا ڈیٹا اُتنا ہی محفوظ رہے|[محفوظ entry](OWNER-DECISIONS.md#decision-d-046)|
|D-47|رپورٹ: منافع وہی ہے جو ڈاکٹر صاحب کا ہے|[محفوظ entry](OWNER-DECISIONS.md#decision-d-047)|
|D-48|جو کالم اپنی جگہ نہ پائے، وہ خاموشی سے صفر نہ بنے|[محفوظ entry](OWNER-DECISIONS.md#decision-d-048)|
|D-49|بلیک باکس کھلتا ہے، مگر صرف پڑھنے کے لیے|[محفوظ entry](OWNER-DECISIONS.md#decision-d-049)|
|D-50|سکرین آسان کرو: ایک گھنٹی، دو قسم کے الرٹ، اور گاہک بنانے کا فارم|[محفوظ entry](OWNER-DECISIONS.md#decision-d-050)|
|D-51|سکرین کی ترتیب دارالحکومت: چھوٹا نام، دکان درمیان میں، شخص بائیں بار میں، اور کھلنے بند ہونے والے گروپ|[محفوظ entry](OWNER-DECISIONS.md#decision-d-051)|
|D-52|بیک اپ: ایک زپ، اور دکان واپس آ سکتی ہے (F-36)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-052)|
|D-53|ایکسل کی جگہ CSV: فائل وہی، مگر بلڈ نہیں ٹوٹے گا|[محفوظ entry](OWNER-DECISIONS.md#decision-d-053)|
|D-54|گاہک کا پرانا ادھار: کھاتے کی پہلی لائن، نوٹ نہیں|[محفوظ entry](OWNER-DECISIONS.md#decision-d-054)|
|D-55|ری آرڈر پیڈ: تین درجے، ایک کم از کم، اور واٹس ایپ پر آرڈر (F-38)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-055)|
|D-56|اسٹاک مائنس رجسٹر: ہر مائنس شیلف، اور مالک کا ماہانہ جائزہ (F-39)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-056)|
|D-57|لائلٹی: روپے → پوائنٹ → اسٹار → خطاب، اور پوائنٹ کاؤنٹر پر خرچ (F-40)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-057)|
|D-58|تصاویر اور کیمرہ: نقل، چھپانا، مٹانا کبھی نہیں (F-41)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-058)|
|D-59|اپنے خانے (کسٹم فیلڈز): مالک خود سوال بناتا ہے (F-42)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-059)|
|D-60|ایک دوا کے کئی بارکوڈ: ایک کوڈ، ایک پیک (F-43)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-060)|
|D-61|میڈیکل ریپ، ڈاکٹر کا نسخہ اور گاہک کا آخری منافع (F-44)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-061)|
|D-62|دوسرا کاؤنٹر: ایک ہی ڈیٹابیس، دکان کے نیٹ ورک پر (F-45)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-062)|
|D-63|ٹیکس رپورٹ، وصولی کی پرچی اور ماہانہ بیان (F-49)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-063)|
|D-64|انسٹالر: ایک ڈبل کلک، پروگرام Program Files میں، ڈیٹا ProgramData میں (F-47)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-064)|
|D-65|پرنٹر اور سکینر کا ٹیسٹ، دکان کے اپنے کاغذ پر (F-46)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-065)|
|D-66|کلاؤڈ سنک: دکان کا ڈیٹا، گھر تک ایک نقل (F-48)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-066)|
|D-67|بلوں کی فہرست: کوئی بل ڈھونڈو، اور وہی پرچی دوبارہ چھاپو (F-52)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-067)|
|D-68|پرنٹر کا انتخاب، اور "code 6" کا اصل راز (F-46 کی مرمت)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-068)|
|D-69|نمونہ دکان: نئی دکان کی ہر سکرین پر کام نظر آئے (F-53)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-069)|
|D-70|غلط ہجے والی دوا بھی مل جائے، مگر اندازہ کبھی بل نہ بنے (F-50)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-070)|
|D-71|خریداری، گاہک/سپلائر اور نمبروں کی جانچ: ٹیسٹ ہی ثبوت ہے (F-18)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-071)|
|D-72|کلاؤڈ سنک: قطار ٹیبل کے کالم سے بنتی ہے، اور سیٹنگز میں اپنا صفحہ (F-48 کی مرمت)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-072)|
|D-73|بلا بل واپسی: گاہک کے پاس پرچی نہ ہو تو بل ڈھونڈا جائے، اندازہ نہ لگایا جائے (F-20)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-073)|
|D-74|نمونہ دکان: ایک دن کا ڈیمو نہیں، ایک چھوٹی دکان کے **ڈھائی ماہ** (F-53)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-074)|
|D-75|ہوم اسکرین وہی نمبر دکھائے جو باقی صفحے دکھاتے ہیں (F-12، F-11)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-075)|
|D-76|ڈیمو دکان **الگ** رہے، اور آخر میں مالک کے کہنے پر مٹا دی جائے|[محفوظ entry](OWNER-DECISIONS.md#decision-d-076)|
|D-77|ڈیمو ڈیٹا **مکمل مٹا دو**، اب صرف اصل دکان (F-53 کا اختتام)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-077)|
|D-78|جب کچھ خراب ہو تو **ایک فائل** بھیجیں، بیس اسکرین شاٹ نہیں (v0.30.3)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-078)|
|D-79|دکان کے پیسے **خود جانچے** جائیں: «کتابیں ملتی ہیں؟» (F-54، v0.30.4)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-079)|
|D-80|کوڈ کو **اصل C# گرامر** سے پڑھا جائے، اور «کتابیں» کی فہرست فائل میں جائے (v0.30.5)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-080)|
|D-81|دراز **ایک ہاتھ سے دوسرے ہاتھ** میں جائے، اور ایک روپیہ دو بار نہ گنے (v0.30.6)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-081)|
|D-82|آپ کے کمپیوٹر پر **پہلی اصل دوڑ**: 6 لال سطریں، اور اُن میں سے 3 پروگرام کی تھیں (v0.30.7)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-082)|
|D-83|«BUILD FAILED» جس میں کوڈ کا کوئی نقص نہیں تھا — پروگرام کھلا ہوا تھا (v0.30.8)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-083)|
|D-84|**686 میں سے 686 پاس** — اور ٹول جھوٹ بول رہا تھا (v0.30.9)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-084)|
|D-85|**کون کم رہا**: ہر شخص کے دراز کا حساب، اور «کم» و «زیادہ» کبھی نہ ملائیں (v0.31.0)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-085)|
|D-86|**ونڈو پہلی بار چلی**: 171 ایسی بائنڈنگز جو صرف کراش ہو سکتی تھیں، اور وہ سکرین جو کل کا رپورٹ دکھا رہی تھی (v0.31.1)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-086)|
|D-87|**697 میں سے 697 پاس**، اور وہ ٹول جو ثبوت جمع کرتے ہوئے خود ٹوٹ گیا (v0.31.2)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-087)|
|D-88|**ایک خراب صفحہ پورے کاؤنٹر کو نہیں گرا سکتا** (v0.32.0)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-088)|
|D-89|**خالی صفحہ خود بتاتا ہے کہ کیوں خالی ہے** (v0.33.0)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-089)|
|D-90|**دل کی دھڑکن، اور ایک بٹن جو پورے کاؤنٹر کو نہیں گرا سکتا** (v0.34.0)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-090)|
|D-91|**ایک پرنٹ شدہ ٹک لسٹ، جو خود بورڈ سے بنتی ہے** (v0.34.0 کے ساتھ — پروگرام کا کوڈ نہیں بدلا)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-091)|
|D-92|**ایک وقت پوری دکان کا، ایک سیشن جو خود بند ہو، اور گلا بند ہو تو بل نہیں** (v0.35.0)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-092)|
|D-93|**Negative stock کا خاتمہ: نیا کام صفر سے نیچے نہیں** (completion plan)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-093)|
|D-94|**حقیقی Excel workbook، مگر کوئی نیا package نہیں** (T-10 / D-53 کی تکمیل)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-094)|
|D-95|**Physical-testing میں catalog، units، navigation، photos اور counter کے فیصلے** (27 اکتوبر 2026)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-095)|
|D-96|**Global shell اور navigation: صرف Phase 1 کی اجازت** (29 اکتوبر 2026)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-096)|
|D-97|**Zircon automated verification اور Phase 2 field governance/schema کی اجازت** (29 اکتوبر 2026)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-097)|
|D-98|**Phase 3 packaging/variants/search کی اجازت اور پہلا محدود slice** (29 اکتوبر 2026)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-098)|
|D-99|**نئے master checklist کے چار فیصلے اور صرف Phase 1 کی اجازت** (1 نومبر 2026)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-099)|
|D-100|**ہر خانے کا لازمی/اختیاری مالک کا اختیار + staged تصویر + مشترکہ drafts** (10 نومبر 2026)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-100)|
|D-101|Counter unavailable: آخری واضح جواب (v0.72.0 Heather)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-101)|
|D-102|next پر آخری اردو ٹیوٹوریل (دستاویزی حصہ 4)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-102)|
|D-103|چھوٹی سکرین پر بل بٹن اور الگ کامیابی popup (v0.73.0 Laurel)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-103)|
|D-104|پہلے POS کے دونوں انداز آزماؤ؛ ڈسکاؤنٹ کا نیا حکم الگ زیرِ انتظار|[محفوظ entry](OWNER-DECISIONS.md#decision-d-104)|
|D-105|مالک نے Trial B کہا؛ حتمی پسند ابھی نہیں دی (v0.75.0 Kestrel)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-105)|
|D-106|یکجا منصوبہ منظور؛ next سے صرف فیز 1 (v0.76.0 Osprey)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-106)|
|D-107|next سے فیز2؛ per-person limits، item editor اور اصل حساب (v0.77.0 Sandpiper)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-107)|
|D-108|next سے فیز3، پھر واضح جواب b سے جزوی واپسی طریقہ B|[محفوظ entry](OWNER-DECISIONS.md#decision-d-108)|
|D-109|تاریخی فیصلہ؛ D-110 سے superseded — History/Reorder management-only|[محفوظ entry](OWNER-DECISIONS.md#decision-d-109)|
|D-110|View Profit اور View Purchase Cost الگ؛ مشترک main switch، ہر شخص کی اپنی اجازت|[محفوظ entry](OWNER-DECISIONS.md#decision-d-110)|
|D-111|Staff permissions میں الگ حساس مالی حصہ، hover، double-click scope اور live assignment list|[محفوظ entry](OWNER-DECISIONS.md#decision-d-111)|
|D-112|continuous source publication and test-installer request (2026-11-10)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-112)|
|D-113|bulk editable files Owner-default؛Audit metadata؛encrypted backup کے لیے A password (2026-11-10)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-113)|
|D-114|Supplier accounting exception B (2026-11-10)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-114)|
|D-115|صرف Black box کی menu visibility (2026-11-10)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-115)|
|D-116|password/PIN بدلنے پر لازمی تازہ لاگ اِن (حصہ4/14)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-116)|
|D-117|مکمل1.1 طرز اردو تفصیل،دستیاب فیصلوں کی یکجا فہرست اور GitHub اپڈیٹ|[محفوظ entry](OWNER-DECISIONS.md#decision-d-117)|
|D-118|Focus Guard کی غیر مصدقہ read پر آخری تصدیق شدہ حالت (A)،ابتدائیunknownپرعارضیOnاورwarning|[محفوظ entry](OWNER-DECISIONS.md#decision-d-118)|
|D-119|Startup mode کی غیر مصدقہ read پر عارضی manual اور warning (C)،الگFocusGuardبرقرار|[محفوظ entry](OWNER-DECISIONS.md#decision-d-119)|
|D-120|StockTakeمیںمتعلقہstockchangeپرApplyروکیں،پرانیsheetمحفوظ،cancel/new/recount(A)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-120)|
|D-121|StockTake Found میں بالکل کوئی batch record نہ ہو،inactive/zero بھی منع (A)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-121)|
|D-122|ہر counted دوا Apply کے وقت active اور محفوظ room/category میں ہو،ورنہ پوری Apply روکیں (A)|[محفوظ entry](OWNER-DECISIONS.md#decision-d-122)|
|D-123|گائیڈ:دوواپسیcontrols،چھحصے،hybridlayout/localpreferencesاورقدم وارcodeاجازت|[محفوظ entry](OWNER-DECISIONS.md#decision-d-123)|

|D-124|تازہ واحد ہینڈ آف،حتمی مدت/بیرونی حدود،۱۶ حصوں کا طریقہ اور صرف دستاویزی موجودہ اجازت|[محفوظ اندراج](OWNER-DECISIONS.md#decision-d-124)|
