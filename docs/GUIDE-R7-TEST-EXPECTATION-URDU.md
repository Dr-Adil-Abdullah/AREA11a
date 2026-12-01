# PT-108 — GuideLibrary R3/R7 ناکامی کی محدود اصلاح

## ✅ اصل Windows ثبوت اور اس حصے کی اجازت

مالک کے v0.157.1 Lobelia run میں Core/Tests بنے؛4033میں4009PASS،24FAIL،0SKIP،7m37s۔ اسیrunکی `GuideLibraryTests.OpeningDataHasExactlySixRoots` line47 پر expected **R3**،actual **R7** تھا۔ اس حصے کیلئےمالکنے `continue` کہا؛صرفاسیguide-testfailureکیاصلاحکیگئی،باقیmigration/Startupگروہنہیںچھیڑے۔

یہexcerptDesktop/WPFbuildیاguidewindowکھلنےکاثبوتنہیں۔ v0.157.2 اوراسنئےv0.157.3کاWindowsrerunنہیںآیا؛ابfailed22رہگئےکہنااندازہہوگا،actualنتیجہنہیں۔ Runکیexactdate/commit/SDKversionexcerptمیںنہیں۔

## ✅ سورس سے ثابت وجہ

- Reviewed central source `docs/guide/guide-source.json`: **R7 /2026-11-10**،6roots/96topics۔
- `tools/build_native_guide.py` اسیcentralversion/dateکوpackaged `dotnet/Area11.Desktop/Resources/Guide/guide.json` اورofflinebookمیںبناتاہے؛generatedoutputsکیexactparityچیککامیاب۔
- Tests.csprojاسیpackagedJSONکو `Guide/guide.json` کےنامسےtestoutputمیںcopyکرتاہے۔ `GuideLibrary.Load` bundleکیmetadataپڑھتاہے؛وہR7خودنہیںبناتا۔
- TestمیںابھیR3literalتھا،حالانکہpackagededitionR7ہے۔ اصلfailureکودبانےکیلئےR7dataکوR3کرنا،assertionہٹانایاخودloadedVersionسےexpectedبنادرستحل نہیں۔

## کیا بدلا،کیا اصل رہا

`GuideLibraryTests.OpeningDataHasExactlySixRoots` میںصرفR3کوexplicit **R7**کیا،اوراسیFactمیںrootsکےexactIDs/orderکیassertionاضافی:

`sales → stock → customers → money → system → basics`

اصلsynthetic6roots،packaged6roots،date2026-11-10اور `sales.no-bill`/`system.settings.printing`/`basics.login` کےnonemptyblocksکیتمامassertionsبرقرار۔96topics/content/controlgroups/linksوالاالگexistingFactبھیبےتبدیلی۔ Testcaseکوحذف،skipیادوسرےFactمیںتبدیلنہیںکیا؛کل4033اورتمام179testfilesبرقرار۔

`tools/check_native_guide.py` میںایکاضافیboundedsourceparitycheckہے: C#testکیpinnedversion/dateکوcentralreviewedmetadataسےملاتااوراصلroot/contentassertionsکیموجودگیچیککرتاہے۔یوںcentralguideبدلےاورteststaleرہےتواگلاstaticguidecheckرکےگا۔ یہlexicalcheckہے،compiler/C#runtimeنہیں۔ نئیin-memorynegativeprobeR3،self-derivedexpected،wrongdate،دونوںsix-rootassertionsکاحذف،wrongrootorderاور3sampleassertionsکاحذفrejectکرتیہے۔

Guideکےمتن،centralJSON،packagedJSON،offlinebook،GuideLibraryservice،DesktopViews/ViewModels،businessservices،مالیحساباور39migrationsمیںکوئیتبدیلینہیں۔ v0.157.3 **Ixia** کیversion/color/iconصرفنئےcheckpointکیپہچانکیلئےcoordinatedہیں۔

## دستیاب جانچ،حدود اور تحفظ

نئےC#test/Windowsbuildکیexecution **UNRUN**؛local.NETSDK/Windowsنہیں۔ staticکوWindowsPASSنہسمجھیں۔ Executed محدود checks:

- **148 repository static checks PASS**؛489C#filesgrammar،5076calls/11341memberreferences،0staticissues۔ نئیguidecontractجانچالگguidecheckerکاحصہہے،ان148میںنیاcompilerclaimنہیں۔
- **3165 native-guide static/data assertions اور309 navigation assertions PASS**؛central/native/offlineexactparity،6roots/96topicsبرقرار۔
- **57 source-negative scripts اور61 SQLite scripts PASS**؛ہرscriptکےبعدتمامC#filesاوردونوںمتعلقہcheckersکےSHA256عیناصل۔ نئیguideprobeکی **9 in-memory mutations reject**؛اسکےعلاوہاصلPT-107HEADکیR3والیtestfileنئےcheckنےrejectکی۔ یہC#executionنہیں۔
- Checklistgenerator:57features،0done/57partial/0notstarted؛صرفموجودہversionlabelبدلا۔ `git diff --check`صاف۔
- PT-107کے1012trackedpathsمیں **990عیناصل،22متعلقہexistingpathsاور2نئےpaths**۔ تمام179testfilesموجود؛178عیناصل،صرفGuideLibrarytestکیایکFactمیں1literalاور3اضافیسطور۔ اسچھوٹےpatchکوواپسکرنےپرپوریپرانیtestfilebyte-textعیناصل؛Fact/InlineDatacount4033expectationاصل۔ تمام39migrations،services،GuideLibrary،DesktopViews/ViewModels،مرکزی/native/offlineguideاورcheck_repo.pyاصل۔ کوئیdelete/renameنہیں۔
- اسیbranchکیcommit/pushاوراصلremotecommit/tree/blobverificationکیchatتصدیقpublicationکےبعد؛یہپیراخودremoteproofنہیں۔

## تین checkpoints کا مختصر حساب

- **PT-106:** مالککےv157.0CorecompileکےCS7036کیلئےReadSheetکاrequiredfalseargument؛بعدکےمالکv157.1runمیںCore/Testsbuildاور4033executionثابت۔ یہfullDesktopacceptanceنہیں۔
- **PT-107:** پہلےCustomDefinitionMovefailureمیںstalesessionکےاصلearlierrefusalکیtestexpectationدرست،ownerdenialاورrevoked-replay/state/receiptcoverageبرقرار/اضافی؛نیاruntimePASSباقی۔
- **PT-108:** موجودہR7کےمطابقguide-testexpectationدرست،rootidentity/orderاورanti-driftstaticcheckاضافی؛نیاruntimePASSباقی۔

## اگلا محدود قدم — نئی اجازت لازم

اصل24failuresمیںسےدوtestexpectationsکےsourcepatchہوئےہیں؛دونوںکاWindowsrerunباقی،باقی22کاعلاجاسحصےمیںنہیںہوا۔ نئی اجازتپرفقط `CatalogTests.CatalogOrderMigration_PreservesAnExistingCompanyAndProductLink` کے `no such table: main.units` کیfixture/migrationboundaryجانچ؛دوسرےProvisionalMoneymigrationtestاورStartupRecovery19/StartupClose1کھلےرہیںگےجب تکالگثبوتنہملے۔ Historicalschemaیaproductionmigrationاندازےسےنہبدلیں۔

جبمالکWindowsجانچکرےتوموجودہv0.157.3Ixiaپر `tools\RUN-TESTS.cmd` کاپوراlogمحفوظکرے؛4033سےکمtotalقبولنہیں،fullsuitecompletionکیلئےfailed0لازم۔ guideUI/WPF/printerقبولیتالگ،حصہ6/installerنہیں۔
