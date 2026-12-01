# PT-109 — Catalog migration test کی پرانی schema fixture درست

> **تازہ PT-113:** مالککااصلv0.158.1نتیجہ **4038PASS/21FAIL/4059**؛[ProvisionalMoneyfixtureکیالگاصلاح/ثبوت/باقی](PROVISIONAL-MIGRATION-FIXTURE-URDU.md)۔ Guideاگلاgridقدمروکا،موجودStep1–3اصل؛نیچےاسپرانےcheckpointکےUNRUN/اگلےکامکےجملےتاریخیہیں،نہنئیexecutionکیحیثیت۔

## اصل نتیجہ اور اس حصے کا دائرہ

مالک کے اصل **v0.157.1 Lobelia** Windows run میں **4033total،4009PASS،24FAIL،0skip،7m37s**۔ `CatalogTests.CatalogOrderMigration_PreservesAnExistingCompanyAndProductLink` line220 پر MigrationRunner.ApplyPending نے `SQLite Error 1: no such table: main.units` دیا۔ موجودہ اجازت `next` صرفاسیCatalogfailureکیلئےہے؛ProvisionalMoneymigrationاورStartupکی20ناکامیوںکیاصلاحاسحصےمیںنہیںکی۔

نئے **v0.157.4 Nigella** اورپچھلےv157.2/v157.3کیWindows/.NETexecutionابھی **UNRUN**؛اصل24ناکامیوںمیںسےکتنیابختمہوئیں،یہنئےrunکےبغیرنہیںکہہسکتے۔ Core/Testsکاv157.1compileثابتہے،Desktop/WPF/printeracceptanceالگباقی۔ Warningsحلہونےکاثبوتنہیں۔ Logمیںexactcommit/SDK/run-dateنہیں۔

## ✅ سورس اور الگ SQLite سے ثابت وجہ

پرانےtestنےlegacyfolderمیںتمامSQLfilesکاپیکیں،صرف026–030نکالیں۔ یوںتاریخی001–025کےبعد031–039بھیچلیں؛یہحقیقیپراناشاپschemaنہیںبلکہدرمیانسےمigrationsغائبfixtureتھی۔

- 027ہی `units` بناتیہے؛028اسکیwhole_onlypolicyلگاتیہے۔
- 039میںunitsپرstock-takeunitrevisiontriggersہیں؛fixtureنے027نکالی،039نکالینہیں۔
- MigrationRunnerفائلنامکیordinalترتیبمیںہرpendingfileاپنیtransactionمیںچلاتاہے؛گمشدہdependenciesکیفرضیتعمیرنہیںکرتا۔
- نئیisolatedPythonSQLiteprobeنےWALاورDELETEدونوںمیںاسیپرانیgappedinventoryسے039پر **عین `no such table: main.units`** دوبارہحاصلکیا؛039ledgerentryاوراسیfileکیpackrevisiontableدونوںrollbackہوئے۔ یہاصلC#providerexecutionنہیں،اصلimmutableSQLکیPythontransactionmodelجانچہوتیہے۔

اسثبوتکیبنیادپرproductionmigration039یاMigrationRunnerبدلنےکیضرورتنہیںملی؛اسےتماممکاناتکیلئےمکملcertificationنہسمجھیں۔

## محدود اصلاح — صرف ایک موجودہ test

`CatalogTests.CatalogOrderMigration_PreservesAnExistingCompanyAndProductLink` میں:

1. migrationinventoryکوordinalsortکیا؛legacyfilesصرفنام **026_سےپہلے**،یعنی001–025کیcontiguousprefix۔ مستقبلکیlatermigrationخودبخوداسپرانےschemaمیںنہیںجائےگی۔
2. assert:25legacyfiles/25applied؛unitsاوروہcompanysort_orderابھیموجودنہیں۔ یہtestواقعیpre026ہے،currenttemplateنہیں۔
3. اصلlegacycompany/productکےدونوںINSERTبےتبدیلی؛پھرproductionfolderکےتمامpendingmigrationچلتےہیں:آج **14**،یعنی026–039۔
4. پراناhardcoded **5** ابدرستنہیںتھا؛صرفاسے14کرنےکےبجائےexpectedpendinginventoryminuslegacyprefixسےحساب،ساتھ **تمامexpectedmigrationIDsکاعینledgerسےموازنہ**۔ یہکمmigrationیاخاموشskipکوقبولکرنانہیں۔
5. فوراًدوبارہApplyPendingکاassert **0**،integrity_check **ok**،foreign-key-checkcount **0**۔
6. اصلcompanyname/phone/notes/sort0،productcompanylink1اورinjectionwhole_only1کیتمامassertionsبرقرار۔ Factکانام،countاورfixtureکےباقیtestsاصل۔

تمام39productionSQLfiles،MigrationRunner،businessservices،دوسریMigrationTestsfixture،guide/UIاورمالیحساببےتبدیلی۔179testfiles/4033casesبرقرار؛صرفایکCatalogFactدرستاورمضبوط۔ version/color/iconنئےcheckpointکیپہچانکیلئےcoordinatedہیں۔

## محدود جانچ اور تحفظ

- نئیsource-negativeprobeprefix/order،legacy25،missing-schema،pendingcount،rerun0،exactledger،integrity/FKsاوراصلrow/unitassertionsکیموجودگیجانچتیہے؛ **19 in-memoryremovalmutationsreject**۔ یہC#compilerنہیں۔
- نئیSQLiteprobeاصل39immutableSQLfilesاورC#FactسےextractکئےہوئےدونوںاصلINSERTsچلاتیہے۔ **2old-fixturereproductions +2corrected-prefixplans**،WAL/DELETEمیں:prefix25،pending14،rerun0؛تمام39ledgerIDs،companyfields/productlink،originalproductunit/cost100/retail200،injectionwhole-only،integrity/FKsمحفوظ۔ Pythonخودtransaction/ledgerloopماڈلکرتاہے؛یہMigrationRunnerیاMicrosoft.Data.Sqliteexecutionنہیں۔
- **148 repository static checks PASS**؛489C#grammarfiles،5076calls/11341memberreferences،0staticissues۔ **3165 native-guide اور309 navigation static/data assertions PASS**؛R7/6roots/96topicsبےتبدیلی۔ یہcompiler/WPFنہیں۔
- **58 source-negative scripts اور62 SQLite scripts PASS**؛ہرscriptکےبعدتمامC#files،check_repoاورguidecheckerکےSHA256عیناصل۔ نئی19removalmutationsکےعلاوہاصلPT-108HEADکیgappedCatalogfixtureنئےboundedsourcecheckنےrejectکی۔
- Checklistgenerator:57features،0done/57partial/0notstarted؛versionlabelکےعلاوہstatusاصل۔ `git diff --check` صاف۔
- **تحفظ:** PT-108کے1014trackedpathsمیں **993عیناصل،21متعلقہexistingpathsاور3نئےpaths**۔179testfilesمیں178عیناصل؛CatalogTestsمیںصرفمتعلقہFactکیbodyبدلی۔ باقیتمامFacts/InlineDataبےتبدیلی،کل4033۔ اسFactکےاصلINSERTsاورپرانےcompany/link/unitassertionsعیناصل؛صرفپرانا5migrationassertدرستfullpendinginventoryاورexactledgerسےبدلا۔39SQLmigrations،MigrationRunner،باقیservices،ProvisionalMoneyfixture،guide/UIاورexistingcheckersبےتبدیلی؛کوئیdelete/renameنہیں۔
- Samebranchcommit/pushاوراصلremotecommit/tree/blobverificationکیchatتصدیقpublicationکےبعد؛یہپیراخودremoteproofنہیں۔ نیاWindowsrerunلازم؛fullsuiteیاStockTake/1تا5مکملنہیں۔

## اگلا قدم — نئی اجازت کے بعد

صرف `MigrationTests.ProvisionalMoneyMigration_BackfillsOldLinesAndPayments` کیاصلlegacyfixtureاورbackfillassertionsکاالگboundedreview۔ وہاںبھیmissingunitsعلامتہے،مگرCatalogfixسےوہfileخودنہیںبدلیاوراسکاPASSفرضنہیں۔ اسکےبعدStartupRecovery19/StartupClose1الگباقی۔ حصّہ6/installerیاlive-shopregistry/dataپرتجربہنہیں۔

مالکجبWindowsجانچکرےتوموجودہv0.157.4پر `tools\RUN-TESTS.cmd` کاپوراtest.logمحفوظکرے؛total4033سےکمقبولنہیں،fullsuiteکیقبولیتfailed0پر۔
