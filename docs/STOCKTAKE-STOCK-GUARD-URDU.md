# PT-90 — D-120/A: اسٹاک بدلے تو StockTake Apply کی روک

**⏳ موجودہ حصہ5،v0.150.0 Hyacinth،2026-11-10۔** مالک نے PT-89 کے سوال کا جواب **a** دیا؛A کو [D-120](OWNER-DECISIONS.md#decision-d-120) میں درج کیا۔ B منتخب نہیں ہوا۔ یہ صرف Apply کے stock-change خطرے کی محدود اصلاح ہے، پورے StockTake/Settings/1تا5 کی تکمیل نہیں۔

## ⏳ منتخب اصول اور موجودہ source

گنتی کے متعلقہ stock میں تبدیلی معلوم ہو تو **پورا Apply، پہلے stock write سے پہلے رک جاتا ہے**۔ پرانی sheet،گنتیاںاورnotesحوالےکےلیےرہتےہیں؛وجہکےساتھCancel،نیاStockTakeسیشن،دوبارہجسمانیگنتی۔ خودکارcancel،silentrefresh/rebase،sale/purchaseکوالٹنااورBکاoverwrite/نیاvaluationformulaشاملنہیں۔

- `StockTakeService.OpenInside` میںbookfreezeاورہرrowکیstockbaselineایکہیwrite transactionمیں۔ `AddFound`میںنئیfoundrowکیbaselineاسیاضافےکےtransactionمیں؛اسrowکےلئےوہلمحہآغازہے،نہپرانےsessionکیبعدمیںخاموشمرمت۔
- `ApplyInside` میں**تمامcountedrows**پہلےچیک؛اسکےبعدہیGINTI/batchUPDATE/movement/status/audit۔ آخرکیrowخرابہوتوپہلیصحیحrowبھیApplyنہیں۔ `BEGIN IMMEDIATE`اسیDBکےدوسرےwriterکوقبولہونےوالےcompareاورwriteکےدرمیاننہیںآنےدیتا؛موجودہobservedApplyoutcomeبرقرار۔
- موجودہbatchکےلئےbatchID/productID/qty/activeاورstockrevisionملتےہیں۔ Foundrowکےلئےمتعلقہproductکیتمامbatchrowsاورproductstockrevisionملتےہیں؛بعدکیreceipt،batchtransferیابننےکےبعدdeleteہوکرواپسخالیہوجانےوالاsetبھیپکڑاجاتاہے۔
- Count،ClearCount،Sheet،History،Current،RefreshاورApplyپرانےstockbaselineکوتازہنہیںبناتے۔ دوبارہCountیاClear/CountسےD-120کیروکختم نہیںہوتی۔
- missing/blank/ناموافقbaselineیاrevisionevidenceپرrefuse،defaultzeroکوجھوٹیverificationنہیںمانتے۔ UIکاپہلےسےموجودApplyfailureراستہاصلپیغامدکھاتاہے: **Nothing was applied… cancel… NEW session and count again**؛کوئینیاbusinessSave/Cancelبٹنیاخودکارclickنہیں۔
- UncountedrowsApplyنہیںہوتیں،اسلیےصرفانکےstockمیںتبدیلیunchangedcountedbatchکورہنےدیتی ہے۔ ایکہیproductکیالگuncountedbatchکیحرکتعامcountedbatchکونہیںروکتی؛foundrowپورےproductکودیکھتیہے۔ countedzeroبھیcountہے،اسےروککابائیپاسنہیںبنایا۔

## ⏳ Migration 038 — صرف stock-change evidence

پہلی37migrationfilesلفظبہلفظاصلہیں۔ نئی`038_stock_take_stock_guard.sql`:

1. `stock_take_stock_revisions`اور`stock_take_product_revisions`بناتیہے؛موجودہbatch/productکیinitialrevision0seed۔
2. Batchinsert،حقیقیqty/product/activeupdateاورdeleteپرSQLitetriggersrevisionبدلتےہیں؛producttransferمیںپرانااورنیاproductدونوں۔ Productinsertکاپناinitialrevisionrowبھی۔ حذفکیevidenceرہتیہےتاکہdelete/reinsertیاfoundinsert/deleteچھپنہجائے۔ یہproductionکوbusinessrowsdeleteکرنےکیازتازہاجازتنہیں؛testکےdeletesصرفsyntheticfixtures/corruptionہیں۔
3. Quantity100→95→100یاactiveOn→Off→Onبھیپرانامحفوظstockنہیں؛revisionچلچکیہے۔ صرفqty=qtyجیسینو-opwriteکوحرکتنہیںکہتے۔ Cost/retailpriceکےبدلنےپراسstockrevisionکانہیںچلناجان بوجھکرہے؛frozenvaluationپرانےاصولپررہتیہے۔
4. `stock_take_items.stock_guard`nullabletechnicalsnapshotہے؛oldopenrowsکےلیےکوئیجعلیbaselineنہیںبھرتی۔ اپڈیٹسےپہلےکیاopenشیٹچاہےquantityاببھیبرابرہو،evidenceنہہونےپرApplyنہیں؛پرانیگنتیاںمحفوظ،Cancel/new/recount۔ applied/cancelledhistoryنہیںبدلتی۔
5. Triggersاسیbusinesstransactionکاحصہہیں؛اصلstockwrite/Applyrollbackہوتوrevisionبھیrollback۔ Purchase/Sale/ReturnکےSQLformulasیاordinarynegative-stockguardنہیںبدلے۔ Stockwritersکیtransactionsمیںابچھوٹےmetadatawritesاضافی ہیں؛اصلprovider/LAN/performanceکیجانچباقی۔

یہstock-domainrevisionہے،durablerun/requestidentity،postingdeduplicationیاحصہ6نہیں۔ timestampclockپربھروسہنہیں؛نہنئیPCidentityنہinstaller۔ DBbackups/restore،cloudmerge،externaltriggertampering،counterreset،غیرمعمولیprimary-keyrewritesیاخراب/maliciousrawSQLکےخلافsecurityسندنہیں۔ Mixed-old/newbinariesمیںپراناApplyاسنئیشرطکوخودنہیںجانتا؛تمامcountersکیہمآہنگupgradeاورالگعملیجانچضروریہے۔

## ⏳ کیا جان بوجھ کر اصل رکھا

`ApplyInside`کاپراناstock/movement/frozen-costvaluation/GINTI/status/auditحصہنہیںبدلا؛صرفاسسےپہلےpreflightاورreadمیںbaselinefieldاضافی۔ `diff = counted − frozen book`ابصرفunchangedstockپرجائزApplyمیںچلتاہے؛Bکیlivecorrection/الگvarianceپالیسیمنتخبنہیںہوئی۔ Owner/currentreader،Costprojection،D-93minuscorrection،finite/non-negative/wholeunits،uncounted≠zeroاورonce-onlyاصولاصل۔ StartupD-119/CاورFocusD-118/A،protected-close/Shift/shutdown،finance/decrementservices،cartاورprintingکےsourceاصل۔

Count/Clearکیstalerowoverwrites،pack/unitchange،Open/AddFound/Cancelکےباقیoutcomes،displayedsheet/sessionکیApplybaselineاورUIresetکےreadfailureاسچھوٹےحصےکاحل نہیں۔ ApplicationکےموجودہApplyguardمیںconfirmedno-commitپرنئیکوششکیگنجائشہے،لیکنوہیstalesessionدوبارہstockguardپھرrefuseکرتاہے؛unknowncommitکاguardپرانےاصولکےمطابقبند۔ کسیعامRefreshکوunknownoperationکیتصدیقنہیںکہتے۔

## ✅ محدود مقامی ثبوت / ⏳ حقیقی execution باقی

- ✅ **140repository/staticchecks**؛C#grammar/referencechecks،.NETcompilerنہیں۔
- ✅ **41نئیlexicalmutations**reject،exactbytesبحال؛تمام **47source-negative scripts**پاس۔ یہC#guardیاSQLiteproviderکانتیجہنہیں۔
- ✅ **38migrations،44نئےsyntheticPythonWAL/DELETEplans**؛اصل038triggersاورextractedbaseline/read/apply/movementSQL۔ Unchanged/no-op/cost-only/unrelatedstockکیاجازت؛qty95/105/tinychange/qtyABA/activeABA/producttransferABA،missinglegacy/invalidguard/missingrevision،Countagain،foundreceipt/insert-deleteABA/missingproductrevisionکیروک؛revisionrollback،دوcountedrowsکیpreflightاور37→38اصلSQLupgradeمیںoldbaselineNULL/oldcountمحفوظ۔ Pythonاپنیfingerprintencoding،controlflowاورtransactionsچلاتاہے؛C#service/authorization/guard/providerCOMMITfault/WPFکاexecutionنہیں۔
- ✅ نئیmigrationکےساتھپرانےstock-postingSQLکے44BEFORE/AFTERfault+rollback/retryplans،books/drawer/3paymentmethods/sampleکیreferenceجانچ؛تمام54SQLitereference scriptsنئیschemaکےساتھپاس؛یہSettings/recovery/sessionاورباقیreferenceplansکیصرفاسیحدمیںجانچہوئی۔ Nativeguide/offlinebookparity/3154staticdata/309navigationپاس؛صرفstock.countموضوعبدلا،باقی95topics/R3metadataبرقرار۔ انہیںrealSale/Purchase/.NETPASSنہیںکہتے۔
- ⏳ **30نئےpublic-serviceC#cases،3778کیمتوقعپوریsuiteUNRUN**۔ یہاں.NETSDK/Windowsنہیں۔ اصلserviceTestsمیںunchangedfrozenmath/once-only،تینquantitychanges،ABA/active/producttransfer،actualSaleکےبعدrefusal،cost/no-op،uncountedدوscopeمثالیں،whole-setrefusal،تینlegacy/badbaselines،Count/RefreshاورClear/Countnorebase،Cancel/new/recount،missingrevisions،foundunchanged/receipt/insert-delete/cost/zero،rollbackاوردوsessions/Applyguardکےcasesتحریرہیں،چلائےنہیں۔
- ✅ مالککااصلv0.138.0Windows/.NET10 **3418PASS/0FAIL/0skip،6m50s**ثابت،pendingنہیں؛بعدکے360casesاورنیاDesktopاسکاثبوتنہیں۔ پرانے30warningsحلکہےنہیں۔

## ⏳ اصل Windows/provider/WPF matrix

الگsyntheticshopمیںCore/Tests/DesktopDebugاورRelease،3778/0fail/0skip،38migrationledger؛پرانیopen/applied/cancelledsheetکیupgrade؛دوPCs/LAN/WAL/DELETE/busy/connectionfailure؛actualsale/purchase/return/adjustmentکےدورانOpen→Count→Apply؛quantityواپسبرابرہونابھیrefuse؛finalcompareکیwrite-reservation؛triggerrollback/COMMITunknown/metadataIOfailure،newID/last_insert_rowid/pooling؛بڑےsheetکیbaselineperformance؛counteditکےباوجودstockbaselineنہبدلنا؛clearinstructionsاورoldsheetpreservation/cancel/new/recount؛نیاsessionصحیحfrozenstockسےApply؛Costhidden/whole/negativelegacy/GINTI/uncountedاورprotected-close/Shiftکےپرانےاصول۔ کوئیlive-shopیاحقیقیregistryexperimentنہیںکیا۔

## ⏳ اگلا الگ محدود کام

نئیاجازتپرStockTakeCount/Clearکےcoherentloadedrow/pack/unit/sessionbaseline،currentwrite-Txauthorization،observedoutcomeاورsharedretainedUIguardکاreview۔ پھرOpen/AddFound/Cancel/Applydisplayedintentاورread/resetfailureکیباقیحد؛SettingsBackup/Syncruntimebookkeeping،guideUIاور1تا5کیضروریWindows/providerWPFتصدیق۔ **❌ حصہ6/durableoperationidentity/installerشروعنہیں۔** D-120/Aمنتخبہوچکا،دوبارہA/Bنہپوچھیں۔

✅ آخریbaselineaudit:پچھلےf0cbb87کےتمام957trackedpathsبرقرار؛171پرانےC#testfilesاور37پرانیمigrationsلفظبہلفظاصل۔ Count/Clear/CancelاورApplyکاپراناstock/movement/valuationحصہاصل؛صرفcapture/read/preflight/helpersاضافی۔ باقیCore/DB/Tx/financialservices/Startup/FocusاورDesktopview/viewmodelcodeاصل؛version/theme/icon/runner/guideہدفکےمطابق۔ D-01تاD-120کی120numberedindexrowsموجود؛D-00بنیادیاصولالگاصل۔ Checklistکے57partialstatusesنہیںبدلے،rulesmatrixمیںصرفdocumentationtrace۔

## ⏳ بعد کا PT-91 جائزہ

[Count/Clear کا محدود جائزہ مکمل ہوا،اصلاح نہیں](STOCKTAKE-COUNT-CLEAR-REVIEW-URDU.md)۔ اگلا کام نئی اجازت پر checked Count/Clear کی محدود implementation؛اوپر اگلاreview والا جملہ PT-90 کے وقت کی حد ہے۔ Stock-change A برقرار؛stale-count اور باقی StockTake ابھی کھلے۔

**⏳ بعد کا PT-92:** [Count/Clear کی محدود source اصلاح](STOCKTAKE-COUNT-EDIT-OUTCOME-URDU.md) شامل؛D-120/A stock baseline اور Apply Core اصل۔ PT-90 کے Count/Clear ابھی نہیں والے جملے اپنے checkpoint کی حد ہیں؛پوریStockTake/Windowsاببھیباقی۔
