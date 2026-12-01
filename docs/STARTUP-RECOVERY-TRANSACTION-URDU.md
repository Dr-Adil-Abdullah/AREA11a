# PT-114 — Startup recovery رسید کی تصدیق میں transaction کی غلطی

**v0.158.4 Lunaria — مالک کے اگلے «next» پر صرف Startup کی پہلی ناکامی کا bounded source review/fix۔**

## اصل Windows ثبوت اور دائرہ

تازہ اصل run وہی **v0.158.1 Primula —4038PASS/21FAIL/0skip/4059،7m50s** ہے۔ پھرProvisionalMoneyfixtureکیv0.158.3سورساصلاحہوئی؛اسکارننتیجہابھیفراہمنہیں۔ StartupRecoveryکے19اورStartupCloseکے1casesناکامفہرستمیںتھے؛انکیactualErrorMessage/expected-actual/stackابھیموجودنہیں۔ اسreviewسےنئیWindowsexecutionیاان20کےختمہونےکانتیجہنہیںنکالا۔

Guideکااگلاmeasuredgridقدمابھیروکا۔ نہنیاpolicyفیصلہ،نہscreen-lock/closepermission/registrytrustکیترتیب،نہحصہ6/installer/live-shopتجربہ۔

## سورس سے ثابت اندرونی تضاد

عام`StartupService.ResetToManual()`کےcallpathمیں:

1. `_settings.ResetStartupForRecovery()`اپنیobserved`Database.Tx`میںmanualmodeاور`protection_reset`systemauditمحفوظکرتاہے،اصلreceiptبناتاہے؛transactioncommitہوکرختمہوتیہے۔
2. Cleanupسےپہلے`MatchesStartupRecovery(receipt)`اصلreceiptکیcurrentstateسےتصدیقکرتاہے۔ **پراناسورس`_db.Read(...)`استعمالکرتاتھا۔** عامstandalonecallمیںاسوقتکوئیactiveDBtransactionنہیں۔ `Database.Read`صرفconnectionکھولتاتھا،writeTxنہیں۔
3. وہverification`RequireEdit(connection, receipt, ...)`بلاتیہے؛یہابتدامیں`_db.RequireWriteTransaction(connection)`بلاتاہے۔ Databaseکیاصلشرط`_transaction is null`،read-onlysnapshot،یاغلطconnectionپرانکارہے؛exceptiontext **`Edit comparison must run inside its write transaction.`** سورسمیںہے،اسےمالککےlogکاصلerrortextنہکہیں۔
4. Verificationکاعمومیcatchاسexceptionکو**false**بنادیتاتھا۔ نتیجتاًmode/auditمحفوظہونےکےباوجودmachine/usercleanupدونوں«settingschanged/couldnotverify»سمجھکرskipہوتے،warningsآتییں،اسیserviceکابلائنڈreplayبندرہتاتھا۔ Legacy`StartupClose`testمیںبھیstoreenabledرہنےسے`Assert.False(store.Enabled)`کےخلافیہیpathبنتاہے۔

یہdeterministicsource-preconditioncontradictionہے،Windowsregistryکےrightsکاتجربہنہیں۔ ناکامlistکےexactkindcleanup،stuck/concurrent/unreadablesnapshot،legacy،repeatverifiedrequestاورentryreappearingوالےtestsسباسیverificationgateسےگزرتےہیں۔ اسلئےیہانکی**ممکنہمشترکوجہسےمطابق**ہے؛بغیرWindowsrerunیہنہیںکہتےکہیہیہرactualfailureکیواحدوجہتھی۔

## صرف محدود runtime-source اصلاح

`SettingsService.MatchesStartupRecovery`میں **`_db.Read` سے `_db.Tx`**؛دووضاحتیcommentsاضافی۔ یہیhelperجنpreconditionsپرمنحصرہےابانہیںپوراکرتاہے۔

- General`RequireEdit`اور`Database.RequireWriteTransaction` **اصل**؛انکیحفاظتہٹاکریاکمکرکےtestپاسنہیںکیے۔ Read-only`Snapshot`بھیانguardconditionsکوپورانہیںکرتی،اسےبدلکےلگاناحلنہیں۔
- Verificationمیں**کوئیsetting/auditSQLwriteنہیں**۔ Write-capabletransactionاصلDatabase/receipt/fingerprintcompareکیلئےreservationہے،نہmanualmodeدوبارہمحفوظ،نہreceiptکوcurrentvalueپرrebase۔
- Verificationtransactionاپنابولیننتیجہدینےسےپہلےختمہوتیہے؛اسےWindows`Replace`/`Disable`callbacksکےگردلمبانہیںرکھا۔ Manual+auditکااصلcommitپہلےہی؛Windowscleanupابھیاَلگbest-effortstageہے،DB/registryکیایکdistributedatomictransactionکادعویٰنہیں۔
- Busy/failedtransactionیامختلفbaselineپرتصدیقfalseاورwarningsہی؛بدلیentryکومٹانایاrestoreکرنا،unknownکوemptyماننا،legacyboolکوexactreadbackماننااورblindpartialreplayابھیمنع۔ Writerlockملنےمیںانتظار/انکارہوسکتاہے؛اسصورتکومکملsuccessنہیںکہا۔
- FocusGuard،D-118/A،D-119/C،currentmode-readfallback،closepermission،Setup/autostartmodechanges،مالی/stockrulesاصل۔ `StartupService.cs`،`Database.cs`،DesktopاورتمامexistingC#testsاصل۔

## پرانی static جانچ نے کیا چھوڑا

پہلی`check_repo.py`verificationcontractنے **غلط`_db.Read`کوہیلازم**کررکھاتھا؛وہcallinghelperکیwrite-transactionpreconditionسےاسےنہیںملاتی تھی۔ اسےصافطورپراب`_db.Tx`کیشرطسےدرستکیا،guardبائیپاسنہیںکیا۔

نیا`check_startup_recovery_transaction_source_negative.py`صرفin-memoryسورسجانچہے: **12 bounded assertions /10 rejected mutations**۔ پرانےReadپرواپسجانا،read-onlySnapshot،receiptcompareہٹانا،catchکوtrue،verificationمیںmutation،generalwriteguard/Databaseidentity/fingerprintcomparisonکمکرناسبreject۔ فائلیںbyte-exact؛یہC#executionکیجگہنہیں۔

اصل`StartupRecoveryOutcomeTests`کے**27publiccases**اور`StartupCloseTests`سمیت **تمام182پرانےC#testfilesعیناصل**؛کوئیassertionنرم،Skipیاtestکم/زیادہنہیں۔ **4079متوقعcases**برقرار۔ انہیاصلtestsکاپوراWindowsrerunلازمہے۔

## محدود مقامی جانچ

- Existingrecoveryguardکی **50 lexical mutations PASS**؛وہmanual/audit/commit/receipt/guard/cleanupکےcontractsابھیاصلرکھتاہے۔
- ExistingrecoverySQLprobeکے **8Python-ownedWAL/DELETEplansPASS**:manual+auditatomicity،Focusunchanged،setting/auditrollback،reviewedretry؛اصل39productionSQL۔ یہSQLprobeپہلےبھیPASSتھی،اسنےC#`Read`vs`Tx`callerbugکوexecuteنہیںکیا؛ابھیبھیاسےruntimeproofنہیںکہا۔
- **148 repository static checks PASS**؛495 C# grammarfiles،5094calls/11383memberreferences،0staticissues۔ Nativeguide3165/navigation312/sidebar41source-dataassertionsPASS؛rulesmatrixup-to-date،`git diff --check`صاف۔ Compiler/WPFproofنہیں۔
- **63 source-negative scripts +63 SQLite scripts PASS**،ترتیبوار؛ہرscriptکےبعدتمامC#filesاور4relevantcheckersکےSHA-256exact۔ `/tmp/pt114-all-probes.txt`۔
- Base`4c83ad5ca935e4067b85b9869601789ca0c36558`کے1033trackedpathsمیں1009exact/24intentionalmodified+2نئے،کوئیdeleteنہیں۔ تمام182oldtestfiles/39SQLاصل؛SettingsServiceمیںصرفیہmethodکاRead→Txاوردوcomments،باقیfileexact۔ check_repoمیںصرفمتعلقہexpectationکاRead→Tx،باقیcheckerexact۔ Database/StartupService/دیگرservices/Desktop/guidecontentاورپرانےrecoveryprobesexact؛4079casesبرقرار۔ `/tmp/pt114-preservation.json`۔ اصلReadverifierنئےboundedcontractسےrejectہوا؛C#runtimereproductionنہیں۔
- Samebranchcommit/pushاورremotecommit/tree/blobsکیاصلverificationpublicationکےبعدchatمیں؛یہتحریرخودremoteproofنہیں۔

**مقامی.NETSDK/Windows/WPFنہیں۔ نیاcompile،Microsoft.Data.Sqlite/provider،27recoverycasesیا4079suiteUNRUN۔** Sourcebugکاواضحہوناریرنکیضرورتختمنہیںکرتا؛پرانےwarningsحلشدہنہیں۔

## اگلا حقیقی ثبوت

1. isolatedtestcopyمیں **v0.158.4 Lunaria** اورexactcommitچیککریں؛`tools\RUN-TESTS.cmd`سےfull`test.log`رکھیں۔ موجودہexpected**4079**ہے؛پرانی4059والیfolderکونئیbuildکیverificationنہکہیں۔
2. Outcomeمیںtotal/pass/fail/skip،SDK/commitاورwarningsبھیجیں۔ اگرStartupمیںکوئیcaseباقیfailہوتواسکاactualErrorMessage/expected-actual/پوریstackدرکار؛پہلےسے«اب0یا20fail»کیپیشگوئینہیں۔
3. اگرCore/TestsgreenہوبھیتوDesktopbuild/Shift-at-startup/واقعیHKLM-HKCUaccess/readback اورguideWPF/typedfocus/DPIالگقبولیتہیں۔ حقیقیshopregistryپرتجربےاسreviewکااجازتنامہنہیں۔ اگلابoundedقدمactualrerunکےپہلےباقیfailureپر؛نہابھیguidegrid،نہنیاpolicyسوال۔

[اصل Windows log /Provisional fixture](PROVISIONAL-MIGRATION-FIXTURE-URDU.md) · [پہلاrecoverycheckpoint](STARTUP-RECOVERY-OUTCOME-URDU.md) · [GuideStep3](GUIDE-REDESIGN-STEP3-URDU.md)
