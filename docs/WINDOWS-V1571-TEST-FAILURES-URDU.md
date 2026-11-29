# PT-107 — اصل v0.157.1 Windows نتیجہ اور پہلے ناکام ٹیسٹ کی محدود اصلاح

> **تازہ PT-113:** مالککااصلv0.158.1نتیجہ **4038PASS/21FAIL/4059**؛[ProvisionalMoneyfixtureکیالگاصلاح/ثبوت/باقی](PROVISIONAL-MIGRATION-FIXTURE-URDU.md)۔ Guideاگلاgridقدمروکا،موجودStep1–3اصل؛نیچےاسپرانےcheckpointکےUNRUN/اگلےکامکےجملےتاریخیہیں،نہنئیexecutionکیحیثیت۔

## ✅ مالک کے بھیجے ہوئے ثبوت

- Launcher/test header: **v0.157.1 Lobelia**؛ متوقع اور اصل دونوں **4033**۔ Core اور Tests کے DLL بنے، net10.0 پر test assembly چلی۔ یوں پچھلا CS7036 blocker اس run میں نہیں آیا۔
- **4009 پاس،24 ناکام،0 skipped،کل4033،7 منٹ37 سیکنڈ**۔ یہ سبز run نہیں؛ پچھلا “نیا rerun UNRUN” اب اسی تاریخی version کے لئے درست موجودہ حیثیت نہیں۔
- Excerpt میں exact commit،SDK version اور تازہ full-solution/Desktop build،app launch یا printer/UI acceptance نہیں۔ ان کی تصدیق نہ سمجھیں۔ پہلے دکھائی3 warnings یا پرانا30-warning baseline حل ہونے کا ثبوت بھی نہیں۔
- Run کی تاریخ log میں موجود نہیں؛release کی تاریخی2026-11-10 تاریخ کو actual execution timestamp نہ سمجھیں۔

## ⏳ اسی حصے کا دائرہ: صرف پہلی ناکامی

`CustomDefinitionMoveOutcomeTests.CurrentSessionOwnerAndStoredAuditNameAreCheckedBeforeBoundaryDecision`،line178۔ Assert.Contains نے `owner` مانگا،اصل error تھا `The account or password/PIN changed. Sign in again.`۔

سورس میں `CustomFieldService.Move` پہلے write transaction میں `OwnerAccess.Require` بلاتا ہے۔ `OwnerAccess.Require` میں `db.Sessions.Require(actor)` current-owner lookup سے پہلے ہے۔ AuthenticatedSessionService stored role کو login lease کے role سے ملاتا ہے؛role بدلنے پر lease revoke کرکے یہی account-change error دیتا ہے۔ یہ درست پہلے انکار ہے،اجازت bypass یا خاموش boundary success نہیں۔ صرفmessageپاسکرنےکیلئےproductionauthorizationکیترتیببدلناحفاظتکمکرتا۔

### کیا بدلا

اسی ایک موجودہ public-path test کو درست اور مزید مضبوط کیا؛نام،Factاورcasecountبرقرار:

1. مصنوعی/بغیر-session actor کا انکار،current stored audit name اورsuccessful checked Move کی اصل assertions برقرار۔
2. owner سے manager بننے کے بعد پرانے login پر **exact account-change refusal**؛NoCommit،nullreceipt/token،auditcountاورپوریfixturestateبےتبدیلی۔
3. تازہ authenticated manager پر اصل **owner denial** اب الگ چیک؛NoCommit،nullreceipt/token،auditcountاورپوریstateبےتبدیلی۔ اس login کا اپنا auth audit baseline کے بعد capture ہوتا ہے،Move کے auditcountکو ہی compareکیاجاتاہے۔
4. stored role واپس owner کرنے پر بھی پرانا revoked login دوبارہ استعمال نہیں؛**exact invalid-session refusal**،NoCommit،nullreceipt/tokenاورstate/auditبےتبدیلی۔

کوئیservice،authorizationpolicy،financialmath،migration،guideیاUIbehaviorنہیںبدلا۔ تمام179testfilesموجود،178عیناصل،ایکtestfileکیصرفاسیFactمیںadditivecoverage/صحیحearlier-errorassertion؛4033casesبرقرار۔v0.157.2 **Salvia** صرفاسtest-correctioncheckpointکوپہچاننےکیلئےcoordinatedversion/color/iconہے۔

## ⏳ باقی ناکامیوں کی اصل فہرست — اس حصے میں اصلاح یا PASS کا دعویٰ نہیں

| گروہ | اصل ناکام cases | اصل symptom |
|---|---:|---|
| پہلا CustomDefinition Move test |1| اوپر درج early-session بمقابلہ owner-message expectation؛سورساصلاح،rerunباقی |
| GuideLibraryTests.OpeningDataHasExactlySixRoots |1| expectedR3،actualR7؛صرفversionassertionکاسراغ،چھrootsیاپوراguideغلطہونےکاثبوتنہیں |
| CatalogTests.CatalogOrderMigration_PreservesAnExistingCompanyAndProductLink |1| MigrationRunner.ApplyPending: `no such table: main.units` |
| MigrationTests.ProvisionalMoneyMigration_BackfillsOldLinesAndPayments |1| یہیmissingunits؛fixtureیاmigrationکیاصلوجہکیجانچباقی،productionmigrationبدلنےکااجازتیفیصلہنہیں |
| StartupRecoveryOutcomeTests |19| نیچےمکملinventory؛cleanupskipped/startupsettingschangedwarnings،mutationsنہہونااورmode/stateassertions |
| StartupCloseTests.ResetToManual_ClearsModeAndEntry |1| line393:expectedFalse،actualTrue |
| **کل** |**24**| **4009PASSانناکامیوںکوختم نہیںکرتے** |

StartupRecovery کی19 ناکام cases:
- CleanupUsesExactCapturedKindAndValueNotBooleanSnapshot:multi/dword/expand/qword/string/none/binary (**7**)۔
- LegacyBestEffortCleanupNeverClaimsVerifiedAbsenceOrPermitsBlindReplay:throwsTrue/False (**2**)۔
- ConcurrentDifferentEntryIsNotDeletedOrRestored:machineFalse/True (**2**)۔
- UnreadableInitialSnapshotSkipsThatStoreButNotManualCommitOrOtherCleanup:machineFalse/True (**2**)۔
- FullyVerifiedCompletedRecoveryMayAcceptANewExplicitRequest (**1**)۔
- LaterModeWriterStopsRemainingCleanupAndReceiptDoesNotRebase (**1**)۔
- StuckEntryStillAllowsManualButWarnsAndPreventsBlindSameServiceReplay:machineTrue/False (**2**)۔
- EntryReappearingDuringOtherCleanupIsReportedNotQuietlyDeletedAgain (**1**)۔
- ManualAndSystemAuditCommitBeforeAnyCheckedWindowsMutation (**1**)۔

انStartupfailuresکاکوئیمشترکrootcauseابھیثابتنہیں؛انہیںWindowspermissionsیاایکہیbugکہہکرنظراندازنہیںکیاگیا۔ Live-shop registry یاdataپرتجربہنہیں۔

## جانچ اور حدود

Local .NET SDK/Windows دستیاب نہیں۔ نیا v0.157.2 test/build **UNRUN**؛پہلےtestکےruntimePASSیااب23remainingکااندازہactualنتیجہنہیں۔ static/mutation/SQLiteچیکسcompilerیا4033suiteکیجگہنہیں۔ دستیاب آخری جانچ:

- **148 static checks PASS**؛489C#grammarfiles،5076calls/11341memberreferences،0staticissues۔ یہ compiler نہیں۔
- **56 source-negative scripts اور61 SQLite scripts PASS**؛ہرscriptکےبعدتمامC#files/checkerکےSHA256عیناصل۔ نئیassertion-preservationprobeنے8in-memoryremovalmutationsrejectکیں؛sourceکوڈسکپرنہیںبدلا۔ یہtestexecutionنہیں۔
- **3164 guide اور309 navigation static/data assertions PASS**؛6roots/96topicsR7بےتبدیلی۔ انکاپاسہونااصلGuideLibraryTestsکےR3/R7failureکاruntimefixنہیں۔
- Checklistgenerator:57features،0done/57partial/0notstarted؛نیاversionlabel،کوئیجھوٹیcompletionنہیں۔ `git diff --check` صاف۔
- PT-106کے1010trackedpathsمیں989عیناصل،21متعلقہexistingpathsاور2نئےpaths۔179testfilesمیں178عیناصل؛ایکفائلکیصرفمتعلقہFactکیbodyبدلی،Fact/InlineDatacountاصل؛تمام39migrations،CoreServices،DesktopViews/ViewModels،guideاورcheck_repo.pyبےتبدیلی۔ کوئیdelete/renameنہیں۔
- اسیbranchکیcommit/pushاوراصلremoteverificationکیchatتصدیقpublicationکےبعد؛یہلکھاہواپیراخودremoteproofنہیں۔

## اگلا قدم

مالککی نئیاجازت پر صرفاگلیناکامی `GuideLibraryTests.OpeningDataHasExactlySixRoots` کاboundedreview/fix؛باقیStartup/migrationگروہنہیںچھپانے۔ اصلWindowsجانچکیلئےv0.157.2پر `tools\RUN-TESTS.cmd` اورپوراtest.logمحفوظکریں؛تعداد4033سےکمنہہو،کامیابیصرفfailed0پرمکملsuiteکیلئے۔ Desktop/WPF/printerقبولیتالگ؛حصہ6/installerنہیں۔
