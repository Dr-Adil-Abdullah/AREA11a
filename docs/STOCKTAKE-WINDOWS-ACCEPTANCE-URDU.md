# StockTake — مالک/Windows tester کی acceptance checklist

> **PT-114:** موجودہv0.158.4Lunaria/4079متوقع؛صرفStartuprecoveryverificationRead→Tx،StockTake305cases/39SQLاصل۔ نیاWindowsrerunUNRUN؛[ثبوت/حدود](STARTUP-RECOVERY-TRANSACTION-URDU.md)۔

> **PT-113:** actualv0.158.1Windows4038PASS/21FAIL/4059،7m50s؛StockTake305کےکسیcaseکانامfailedlistمیںنہیں،مگرWPF/printer/liveacceptanceثابتنہیں۔ موجودہv0.158.3/4079متوقعrerunUNRUN؛صرفProvisionalMoneytestfixtureاصلاح،StockTake/39SQLاصل۔ [ثبوت/حدود](PROVISIONAL-MIGRATION-FIXTURE-URDU.md)۔

> **PT-112:** موجودہ v0.158.2 Scilla/4079 متوقع؛20guide-sidebarcasesاضافی،StockTake305cases/39migrationsاصل۔ GuideStep3 sourceمیں،Windows/WPF/testsUNRUN؛[حدود](GUIDE-REDESIGN-STEP3-URDU.md)۔

> **PT-111:** موجودہ v0.158.1 Primula/4059 متوقع؛14 guide-page cases اضافی،StockTake305 cases/39 migrations اصل۔ GuideStep2 source میں،Windows/WPF/tests UNRUN؛[حدود](GUIDE-REDESIGN-STEP2-URDU.md)۔

> **PT-110:** موجودہreleasev0.158.0Freesia/4045متوقع(12guide-navigationcasesاضافی)؛StockTake305casesاور39migrationsاصل۔ GuideStep1Windows/WPFباقی؛پچھلےWindows23failuresکانسخہغیرمصدقہ،نہfullgreen۔ [حدود](GUIDE-REDESIGN-STEP1-URDU.md)

> **PT-109:** موجودہreleasev0.157.4Nigella،4033cases؛صرفCatalogmigrationtestfixtureکیاصلاح،39migrations/servicesاصل۔ موجودہWindowsrerunباقی۔ [ثبوت](CATALOG-MIGRATION-FIXTURE-URDU.md)

> **PT-108:** موجودہreleasev0.157.3Ixia،4033cases؛صرفGuideLibrarytestexpectationاصلاح،guide/serviceاصل۔ CurrentWindowsrerunباقی؛v157.1کے24failuresکوgreenنہسمجھیں۔ [ثبوت](GUIDE-R7-TEST-EXPECTATION-URDU.md)

> **PT-107 تازہ ثبوت:** مالک کا v0.157.1 Core/Tests run مکمل4033:4009PASS/24FAIL،0skip،7m37s۔ StockTake-specific aggregate الگ نہیں دیا؛fullsuitegreenنہیں۔ v0.157.2 rerun اورDesktop/WPF/printeracceptanceباقی۔ [تفصیل](WINDOWS-V1571-TEST-FAILURES-URDU.md)

**PT-106 rerun / 2026-11-10؛v0.157.1 Lobelia،4033 written suite cases۔** مالک کا پچھلاv0.157.0build **FAIL:1CS7036/3warnings/30.07s** ثابت ہے؛[اصل ثبوت اور محدود source اصلاح](WINDOWS-V1570-BUILD-FAILURE-URDU.md)۔ نیچے خانے اب نئےpatchکیجانچکیلئے **⏳ UNRUN** ہیں،پرانےFAILکوUNRUNنہیںبنایا۔ ActualtestedHEADضرورلکھیں؛صرفپراناPT-104sourcebaselineابکافینہیں۔

## 0. پہلے محفوظ ماحول اور صحیح source

- ☐ **⏳** الگ Windows test VM/user اور disposable synthetic Area11 data/config۔ اصلی دکان کے DB،LAN share،sync account،printer jobs یا real customer/money پر fault experiment نہیں۔ حقیقی shop کی config کو test سمجھ کر نہ کھولیں؛محفوظ isolation واضح نہ ہو تو رکیں۔ کوئی نیا فرضی environment flag اس checklist نے نہیں بنایا۔
- ☐ **⏳** `.NET 10 SDK` موجود؛source branch `arena/b4b7bf7b-area11a`،current build label **v0.157.1 Lobelia** اور`tools/RUN-TESTS.cmd` کیexpected4033 کو ملائیں۔ کسی اورbranchپرswitchکرنےکیہدایتنہیں۔
- ☐ **⏳** repo root سے نیچے identity output محفوظ کریں:

```bat
git branch --show-current
git rev-parse HEAD
git status --short
dotnet --info
```

Working tree میں local changes ہوں تو انہیں درج کریں؛خاموش clean-source PASS نہ لکھیں۔ نامعلوم extra tests یا مختلف total کوخودبخودنئےbuildکاPASSنہسمجھیں۔

## 1. Build اور C# tests — UI سے الگ

Repository root سے،ایکوقتایکcommand؛failureآئےتواصلerror/outputمحفوظکرکےاگلیgreenclaimروکیں:

```bat
dotnet build dotnet\Area11.Core\Area11.Core.csproj -c Debug -v minimal
dotnet build dotnet\Area11.Tests\Area11.Tests.csproj -c Debug -v minimal
dotnet build dotnet\Area11.Desktop\Area11.Desktop.csproj -c Debug -v minimal
tools\RUN-TESTS.cmd
```

| acceptance | ابھی |
|---|---|
| Core Debug build:0 errors،warnings کی اصل تعداد/متن |⏳ UNRUN|
| Tests Debug build:0 errors،اصلwarnings |⏳ UNRUN|
| Desktop/WPF Debug build:0 errors،اصلwarnings |⏳ UNRUN|
| مکمل current suite: **Total4033،Passed4033،Failed0،Skipped0** |⏳ UNRUN|
| test.log کیsummaryاورfailednames اصلsourceidentityکےساتھ |⏳ UNRUN|

**اہم:** runner Core/Tests چلاتا ہے،Desktop/WPF build یاlaunch کا ثبوت نہیں۔ Runner کم total کو stale مانتا ہے،مگرhigher total کوخودرفضنہیںکرتا؛صرف `ALL GREEN` banner کافی نہیں۔ Total مختلف ہو تو testedversion/tests reconcile کریں۔ پرانے3418 PASS ثابت تاریخی ہیں،نئے4033کاPASSنہیں۔ پرانے30 warnings کواپنےآپحلشدہیاcurrentcountنہکہیں۔

مکملsuiteکےبعدضرورتہوتوخاصStockTakesubsetتشخیصکےلیے:

```bat
dotnet test dotnet\Area11.Tests\Area11.Tests.csproj --no-build --filter "FullyQualifiedName~Area11.Tests.StockTake" -v minimal
```

- ☐ **⏳** موجودہ9StockTake-namedtestclassesکے305casesکیsummary؛یہfull4033کےاندرsubsetہے،اسکامتبادل یااضافی305PASSنہیں۔ Failed/Skippedاصلreportکریں۔
- ☐ **⏳** نئیPrintRead26،ScopeApply36 اورFoundApplyPreflight28 سمیتcurrentfixturesواقعیچلیں؛صرفپرانےStockTakeTests20کاPASSکافینہیں۔

## 2. Normal native UI — synthetic data only

- ☐ **⏳** اسیDebugbuiltappکیsign-in/windowlabelv0.157.1؛محفوظtestconfig/DBکیidentityواضح۔ Built`Area11.exe`چلاناصرفapp-launchtestہے،launcherکامتبادلثبوتنہیں۔
- ☐ **⏳** اگر`START-AREA11.bat`بھیtestکریںتویادہےکہوہ`git pull --ff-only`کرتاہے؛HEAD/labelپہلےاوربعددرجکریں۔ غیرمتعلقہsourceupdateکونظراندازکرکےپرانےHEADکیreportنہیں۔ Installerنہیںبنانا۔
- ☐ **⏳** RoomscopeکےساتھOpen،ordinarybook100/count90؛Countپرstockنہیںبدلتا،fullreviewکےبعدایکApplyسےstock90اورایکadjustmovement۔ category-specificscopeکےلیےموجودہautomatedfixturesہیں؛Desktopمیںنیاcategorypickerفرضنہیںکیا۔
- ☐ **⏳** Typedqty/line note/selectionpin؛rowreviewtypingرکھے،عامRefreshپنکیہوئیگنتیکودوسریrowپرنہلےجائے؛Discardصرفlocaltyping،محفوظcountنہیں۔
- ☐ **⏳** Count/ClearکےبعدfullsheetreviewکےبغیرApply/Cancelنہیں؛uncountedاورcountedzeroالگlabels/behavior۔
- ☐ **⏳** EligibleFoundAdd→Count→ApplyپرصرفدرستGINTI؛عامbatchedproductFoundنہیں۔ CurrentAddpredicateمیںinactive/zero/batchedhistoryکیچھوٹنہیں۔
- ☐ **⏳** Cancelreason،currentOwner/Manager،closedreadonlysheet؛cancelstockنہیںبدلتا۔ Existingmanagement-onlycompatibilityکوغلطmodulebypassنہسمجھیں؛automatedpermissionfixturesالگ۔
- ☐ **⏳** Appliedreceipt/paper/currenthistoryvalueاورmasking؛نہautomaticsecondApply،نہhistoricalNULLFoundbatch_idکوجعلیrepair۔ Earliercountsgridصرفsummaryہے،نئیhistoricalnavigationfeatureفرضنہیں۔

## 3. Concurrency اورpolicy controls

دو counters صرف ایکisolatedsynthetictestDBپر،معلومactionsکےساتھ؛C#testfixturesکےاندرکیrawSQLکنٹرولزکوliveDBپرcopyنہیںکرنا:

- ☐ **⏳** Count/Clearکےstaleeditorاورpack/unitABAپرrefusal،typedinputمحفوظ؛explicitreviewاورنیاارادہ۔
- ☐ **⏳** **D-120/A:** Countکےبعدstockchange؛تازہreviewسےبھیپوراApplyrefuse،کوئیpartialstock/movement/statuscommitنہیں۔ پرانیsheetمحفوظ،Cancel/new/physicalrecount۔
- ☐ **⏳** **D-121/A:** pre-fixsavedcountedFoundکےmatchedbaselineکےباوجودکوئیbatchrecordموجودہوتوwholeApplyrefuse،zeroبھی؛موجودہpublicC#fixtureسےثبوت،خودlivelegacyrowنہیںبنانی۔
- ☐ **⏳** **D-122/A:** countedordinary/Foundinactiveیاسessionroom/categoryسےباہر؛freshreview/legacyrouteبھیrefuse،zeroشامل۔ Uncountedinvalidrowابھیskip؛membershipواپسدرستہوتوبھیD-120بدلیstockکومعافنہیںکرتا۔
- ☐ **⏳** actualstatementrollback/deferredCOMMITclassificationtests؛unknownپرreceipt/successفرضنہیں،automaticretryنہیں۔ Pythonplansانکیجگہنہیں۔

## 4. Read/empty/Print/WPF fault acceptance

- ☐ **⏳** Verifiedemptypageپرہیno-sessionscard؛پہلیreadfailureیالاسٹverifiedemptyکےبعدنئیfailedreadپرunknown/error،نہجعلیخالیshop۔ صحیحreadبحالہوتورہنمائیٹھیک،typedinput/oldrowsمحفوظ۔
- ☐ **⏳** Missingpinnedsession/readfailureپرnewestsessionکاخاموشبدلاؤنہیں؛permissionrevocation/currentproofrefusalsاورcosthidecurrentDBسے۔
- ☐ **⏳** Printfull/differences،zero/uncounted،hiddenValue؛Printنہstock/count/audit/numberingبدلےنہtypedinputصافکرے۔ Documentcurrentpreparedsnapshotہے،earlierscreenکیعینکاپیضرورینہیں۔
- ☐ **⏳** Printeroffline/failure/successکوواضحstatus؛spoolacceptancephysicalpaperکاثبوتنہیں۔ OutputمبہمہوتودوبارہPrintسےپہلےprintercheck۔
- ☐ **⏳** LocalPrintin-progressمیںattemptedinput/reentryاورdocument/printer/statuscallbackfaults؛آخرمیںصرفreadguardrelease،نہpostingguardack/reset۔
- ☐ **⏳** SAVEDکےبعدproperty/collection/statuscallbackfaultاورunknownoutcomeمیںretainedguard،پہلےسےمحفوظreceipt،noautomaticretry؛Refresh/Printاسیblockedpageسےverificationbypassنہیں۔

**Fault harness کی حد:** اگرsafeWPFcallback/read-faultinjectionharnessدستیابنہیںتومتعلقہخانہUNRUNرکھیں۔ محضعامmanualhappy-pathیاSourcegateکوانfaultsکاPASSنہیںکہنا؛livefile/credentials/DBخرابکرکےfaultپیدانہیںکرنا۔ CoretestsاورWPFcallbacktestsالگثبوتہیں۔

## 5. واپس بھیجنے والی مختصر report

```text
Tested branch/HEAD:
Build label/date:
Windows version / dotnet --info:
Core build: errors / warnings:
Tests build: errors / warnings:
Desktop build: errors / warnings:
Full test summary: Total / Passed / Failed / Skipped / duration:
Optional StockTake subset summary:
App launch / launcher HEAD before-after (if run):
Manual cases actually PASS:
FAIL (exact first error / sanitized relevant log):
UNRUN cases and reason:
Synthetic isolated DB/config confirmed (no real customer data):
```

`test.log`،firstcompileerrorاورضروریscreenshotsکیsanitizedcopyدیں؛password/PIN/token،realcustomerdataیاغیرضروریprivateconfigنہیں۔ ایکfullgreenCore/TestsrunبھیپوریWPF/printer/Settings/BackupSync/guideUIیاinstallerکیcertificationنہیں۔
