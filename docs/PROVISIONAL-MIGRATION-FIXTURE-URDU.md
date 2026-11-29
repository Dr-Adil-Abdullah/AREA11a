# PT-113 — اصل v0.158.1 Windows نتیجہ؛ ProvisionalMoney کی تاریخی test fixture

> **تازہ PT-114:** [Startup receipt transaction کی محدود سورس اصلاح](STARTUP-RECOVERY-TRANSACTION-URDU.md)؛Readسےwrite-guardپورانہیںہوتاتھا،ابTx۔ اصلWindowsنتیجہ4038PASS/21FAIL/4059،نیاv0.158.4/4079rerunUNRUN؛تمامپرانےtestsاصل،نہpolicyبائیپاسنہguidegridشروع۔

## مالک کا نیا اصل ثبوت

| چیز | اصل بھیجا ہوا نتیجہ |
|---|---|
| Banner | **v0.158.1 Primula** |
| متوقع/اصل total | **4059 /4059** |
| Passed /Failed /Skipped | **4038 /21 /0** |
| وقت | **7m50s** |
| Assembly | `Area11.Tests.dll (net10.0)` |

یہ Windows پر واقعی چلنے والی Core/Tests suite ہے،نہ UNRUN نہ full green۔ اس سے پہلے والے4010PASS/23FAIL excerpt کے برخلاف اس نئے excerpt میں **version موجود ہے**؛exact commit،SDK،run timestamp،تمام warnings،Desktop/WPFbuild اورUIacceptance پھر بھی موجود نہیں۔ اس نتیجے کو v0.158.2 sidebar یا نئی v0.158.3 کیexecution نہ کہیں؛وہاں4079متوقعہیں۔ پرانے3418PASSتاریخیثابتہیں،latestresultاب4038PASS/21FAILہے۔

ناکامیوں کی تقسیم:

- `StartupRecoveryOutcomeTests`: **19** cases — `CleanupUsesExactCapturedKindAndValueNotBooleanSnapshot` کے7 kinds،`LegacyBestEffortCleanupNeverClaimsVerifiedAbsenceOrPermitsBlindReplay` کے2 throws،`ConcurrentDifferentEntryIsNotDeletedOrRestored` کے2 machine،`UnreadableInitialSnapshotSkipsThatStoreButNotManualCommitOrOtherCleanup` کے2 machine،`FullyVerifiedCompletedRecoveryMayAcceptANewExplicitRequest`،`LaterModeWriterStopsRemainingCleanupAndReceiptDoesNotRebase`،`StuckEntryStillAllowsManualButWarnsAndPreventsBlindSameServiceReplay` کے2 machine،`EntryReappearingDuringOtherCleanupIsReportedNotQuietlyDeletedAgain`،`ManualAndSystemAuditCommitBeforeAnyCheckedWindowsMutation`۔
- `StartupCloseTests.ResetToManual_ClearsModeAndEntry`: **1**۔
- `MigrationTests.ProvisionalMoneyMigration_BackfillsOldLinesAndPayments`: **1**؛552ms،`SQLite Error 1: 'no such table: main.units'`۔ Stack: `MigrationRunner.ApplyPending` line69،testline334،یعنی legacy schema بناتے وقت۔

GuideLibraryR3اورCatalogfixtureکیپرانیناکامیاںاس21کیفہرستمیںنہیں؛اسےانکیپچھلیسورساصلاحسےمطابقتکہہسکتےہیں،نہپورےapplication/WPFکیقبولیت۔ فراہمکردہStartupnamesانکیErrorMessage/actualexpectedvalues/stackکیجگہنہیں؛ان20کواسقدممیںاندازےسےنہیںبدلا۔

## اس checkpoint کا دائرہ

گائیڈ کا اگلا measured-grid قدم **روکا**۔ صرفتفصیلیerrorوالاProvisionalMoneyfixture درست؛باقیStartup19+Close1کھلے۔ Startupsecurity/recoverypolicy،اصلfinancialallocation،productionmigration،حقیقیshopdata/WindowsregistryیاguideStep1–3کوچھیڑنےکیضرورتنہیںملی۔ نئیpolicy/حصہ6/installerنہیں۔

## سورس اور الگ SQLite سے وجہ

TestپراناdatabaseبنانےکیلئےسبSQLfilesکاپیکرتاتھا،صرف**024–030**نکالتاتھا۔ یوں001–023کےساتھ**031–039**بھیlegacyfolderمیںچلتےتھے؛یہحقیقیpre024تاریخیschemaنہیںبلکہدرمیانمیںdependenciesغائبfixtureتھی۔

- 027 `units` بناتی ہے؛039اسtableپرstock-takeunitrevisiontriggersبناتیہے۔ پرانیfixtureمیں027غائب،039موجودتھی۔
- ImmutableproductionSQLکوPythonSQLiteکےWALاورDELETEدونوںمیںچلاکرعینmissingunitsدوبارہآیا۔039کاledgerrowاوراسیfileکیpackrevisiontableدونوںrollbackہوئے۔
- MigrationRunnerاپنیordinalfileترتیب،ہرfileکیtransactionاورexactledgerکاماصلکررہاہے؛صرفٹیسٹپاسکرنےکیلئے039،runnerیاunitsکیفرضیtest-onlytableنہیںبنائی۔ یہboundeddiagnosisہے،تمامproductionmigrationpathsکیcertificationنہیں۔

## محدود اصلاح — ایک موجودہ Fact،کوئی test کم نہیں

`MigrationTests.ProvisionalMoneyMigration_BackfillsOldLinesAndPayments`:

1. اصلmigrationinventoryordinalsort؛legacyfolderمیںصرف**024_سےپہلے**،یعنی**001–023**کیcontiguousprefix۔ بعدکیmigrationخودبخودlegacyبنانےمیںنہیںجائےگی۔
2. assert23files/23applied؛units،provisionalitemsکےrefund/costsnapshotcolumnsاورpaymentکاprovisionalreturnlinkواقعیابھیموجودنہیں۔ لہٰذاtestcurrenttemplateپرغلطیسےنہیںچلرہا۔
3. اصل**چارINSERTsعینبرقرار**:دوproducts،دوbatches،cancelledPRheader10001اوراسکیدوitems۔
4. پوریproductioninventoryکےremainingmigration؛آج**16یعنی024–039**۔ پرانا7کاassertصرف16سےبدلنانہیں:expectedpendingکوinventoryminusprefixسےحساب،**تمام39expectedledgerIDsکاعینموازنہ**،فوراًrerun**0**،integrity**ok**اورforeign-key-check**0**اضافی۔
5. اصلتماممالیassertionsبرقرار:10001کل؛5001+5000allocation،nonnegative،costsnapshots500/700،**صرفایکpayment−10001**،cancelleddocumentکےreportrows0۔ نہreport/paymentsemanticsبدلیں،نہassertionsنرمہوئیں۔
6. نئیlambdasمیں`file`نامہے؛موجودouter`path`سےC#local-shadowingنہہو۔ Localstaticgrammarcompilerنہیں،Windowscompileابھیلازم۔

## محدود جانچ

- `check_provisional_migration_fixture_source_negative.py`: **28** in-memory token-removal regressions rejected؛prefix/order/schemaabsence،exactpending/ledger/idempotency/integrity/FKsاوراصلmoneyassertionsکیboundedsourceموجودگی۔ فائلunchanged؛یہC#executionنہیں۔
- `check_provisional_migration_fixture_sqlite.py`: اصل39SQLfilesاوراسیC#FactسےextractچارINSERTs؛**2old-fixturereproductions +2corrected-prefixplans**،WAL/DELETEمیںprefix23+pending16+rerun0۔ exactledger،5001/5000،cost500/700،one−10001payment،report0،اصلheader/items،integrity/FKsمحفوظ۔ یہPythonکاorderedtransaction/ledgermodelہے،نہMigrationRunner/Microsoft.Data.Sqliteکیexecution۔
- **148 repository static checks PASS**؛495C#grammarfiles،5094calls/11383memberreferences،0staticissues۔ Nativeguide3165/navigation312/sidebar41boundedassertionsPASS؛rulesmatrixup-to-date،`git diff --check`صاف۔ یہcompiler/WPFنہیں۔
- **62 source-negative scripts +63 SQLite scripts PASS**؛ہرscriptکےبعدتمامC#filesاور4relevantcheckersکےSHA-256exact۔ `/tmp/pt113-all-probes.txt`۔ PythonplansکوMicrosoft.Data.Sqlite/.NETtestsنہیںکہا۔
- Base`37530ad5039ddf870d8d7097e0764c2660a8108d`کے1030trackedpathsمیں1006exact/24intentionalmodified+3نئے؛کوئیdeleteنہیں۔182oldtestfilesمیں181exact؛MigrationTestsمیںصرفیہFactbodyبدلی،باقیfileexact۔ اسیFactکےچارINSERTsاورپرانےمالیassertionlinesexact؛Fact/Theory/dataattributesبےتبدیلی،**4079C#casesنہکمکیےنہبڑھائے**۔39productionSQL،MigrationRunner،تمامservices/ViewModels/Desktopviews/guidecontentاورexistingcheckersexact۔ `/tmp/pt113-preservation.json`۔ اصلgappedfixtureنئےsourcecontractسےrejectہوئی۔
- نئےversionکاپوراWindowsrerunابھی**UNRUN**۔ Samebranchcommit/pushاورremotecommit/tree/blobsکیاصلverificationpublicationکےبعدchatمیں؛یہتحریرخودremoteproofنہیں۔

## اب Windows پر کیا درکار ہے

1. isolatedtestcopyمیںتازہexactcommit/versionچیککریں؛نئی**v0.158.3 Nerine**،**4079expected**۔ یہsidebarکے20نئےtestsبھیشاملکرتیہے؛پچھلااصلv158.1run4059تھا،اسے4079کیexecutionنہسمجھیں۔
2. `tools\RUN-TESTS.cmd` کاپورا`test.log`محفوظکریں۔ Total4079سےکمقبولنہیں،fullgreenصرفfailed0۔ اسpatchسےپیشگی«اب20ہیfailہوںگے»کانتیجہنہیںنکالا۔
3. Startupکےپہلےfailingcaseکا**ErrorMessage،expected/actualاورپوریstack**بھیجیں؛یاپورا`test.log`۔ Namesسےrootcauseنہیںفرضکرنا۔ اگلامحدودreviewاسی20میںپہلیثابتStartupfailureہوگا؛blindassertion/message/policyتبدیلیاورlive-registryتجربہنہیں۔
4. Core/TestsکاWindowsrunDesktopbuildنہیں؛guideStep1–3کیWPF/keyboard/overlay/DPIاورtypedformfocusقبولیتالگباقی۔ Measuredgridپراسerrorcheckpointکےبعدالگاجازتپرجانا۔

[پچھلا Catalog fixture checkpoint](CATALOG-MIGRATION-FIXTURE-URDU.md) · [GuideStep3](GUIDE-REDESIGN-STEP3-URDU.md) · [پہلاWindowsfailurelog](WINDOWS-V1571-TEST-FAILURES-URDU.md)
