# PT-100 — محفوظ counted Found rows کی Apply preflight

> **PT-102 follow-up:** مالک نے **D-122/A** منتخب کیا؛اب ہر counted ordinary/Found row کی current active/stored-scope Apply assertion source میں نافذ،zero شامل،uncounted skip۔ [نفاذ/36 C# cases UNRUN/باقی](STOCKTAKE-SCOPE-APPLY-OUTCOME-URDU.md)۔ نیچے scope guard کا نہ ہونا یا جواب باقی ہونا اپنے سابقہ checkpoint کی حالت ہے،موجودہ نہیں؛تاریخی evidence اپنی source SHA کے ساتھ برقرار ہے۔

**⏳ v0.155.0 Aster،2026-11-10؛حصہ5 کے اندر محدود implementation۔** مالک کے `next` سے [PT-99 کے محدود منصوبے](STOCKTAKE-LEGACY-FOUND-APPLY-REVIEW-URDU.md) پر عمل؛یہ نیا D-122،دوبارہA/Bسوال،یاپوریStockTake/Windowsتکمیل نہیں۔ D-120/A اورD-121/A برقرار۔

## سورس میں کیا بدلا

1. **Shared ApplyInside میں دو پورے preflight passes:** original open status/count-set read،پھر پوری counted sheet کا اصل `RequireFrozenStock` loop بےتبدیلی۔ اس کےبعد پوری counted sheet کا نیا `RequireUnbatchedFound` loop؛دونوں پہلے posting timestamp،batch/GINTI،movement،session status یاposting audit write سے پہلے۔ پہلیordinaryrowvalidاورآخریFoundrowinvalidہوتببھیکوئیپہلیstockwriteنہیں۔
2. **پہلے سے محفوظ Found row کی شرط:** helper اسی write transaction کی پابندی مانگتاہے۔ ordinary `BatchId.HasValue` row پرreturn؛NULL-batch row کے product کےلیے `SELECT EXISTS(SELECT 1 FROM batches WHERE product_id=@productId)`۔ **کسی بھی batch record** پرvalidationrefusal؛active/inactive/zero/historical-negativeکیچھوٹنہیں۔ money/CostPolicyکوeligibilityنہیںبنایا۔
3. **Counted zero بھی:** منتخب rows کااصلfilter `counted_qty_base IS NOT NULL`ہے؛نیاguardبعدکےpositiveGINTIbranchاورzeroکے`continue`سےپہلے۔ اس لیےoldinvalidFoundzeroبھیپوراApplyروکتاہے۔ NULL/uncountedوہیskippedrowہے،اسپرنیاglobalblockیاخودکارzeroنہیں۔
4. **ایک ہی public posting path:** `ApplyChecked` اورlegacy `Apply` دونوںsharedApplyInsideسےگزرتےہیں۔ supplied/currentOwner،active/same-role/module،enabledsessionproof،sameDB/scope/ApplyVersionCAS،observedTxclassification،exactstoredreceiptاورretainedDesktophandoffاصل۔ Legacydisabled-hostnullintentcompatibilityختم نہیںکی،مگرنیاbusinesspreflightاسrouteپربھیلازمی۔
5. **واضح refusal:** دواکےنامکےساتھEnglishپیغام: countedFoundrowکاbatchrecordموجودہے،“Nothing was applied”،پرانیsheetرکھیں،Cancel،“NEW session”اورphysicalrecount۔ existingservicecatch اسےknownpre-COMMITrollbackپر`NoCommitConfirmed=true`کےساتھواپسدیتاہے؛existingDesktopinput/statusguardاسیfailureکوconsumeکرتاہے۔ UIpostingcodeنہیںبدلا۔
6. **D-120 کی ترجیح محفوظ:** اگرvalidAddکےبعدdeliveryآئی،stockABAہویاoldbaselineغائب/malformedہوتواصلstockpreflightپہلےrefuseکرتاہے؛نیاmessageاسےreplaceنہیںکرتا۔ نئیFoundassertionخاصاسrowکوروکتیہےجسکیoldbaselineنےپہلےسےموجودbatchکوبھیunchangedمانلیاتھا۔ Refresh/Count/Clearکوئیguardتازہنہیںکرتے۔

## موجودہ کاروباری حساب اورhistoryبےتبدیلی

- نئےhelperکونئیAddکیany-sheetpredicateسےنہیںبنایا؛وہlegitFoundrowکواسہیsheetپرموجودہونےکیوجہسےغلطrejectکردیتی۔ موجودہrowکیصرفno-batchassertionالگہے،no-batchکامطلبD-121/Aوالاہی۔
- validno-batchpositiveFoundکیلئےوہیGINTI،مقدار،movements،frozenvariancecost،existingApply-timebatchcost/retail lookup اورsummary/auditSQL۔ ordinarybatchcount/negativecorrection،Owner-only/once-onlyApply،multipleopensessions،partialcountsاصل۔
- applied/closedsheetپرGINTIکاموجودہونادرستہے؛openstatuscheckاسےنئےguardسےپہلےلاککرتاہے۔ پرانیsheetکیNULL`batch_id`،receipt/historyاورclosedtotalsbackfill/repairنہیںکیے۔
- invalidrowکاخودکارclear،delete،stockoverwrite،rebaseline،globaltradinglock،نئیmigrationیاdurableoperationidentityنہیں۔ صرفrefusal؛پرانیsheetاورcountsحوالےکیلئےمحفوظ۔

## ⏳ نئے tests اورمحدود ثبوت

- `StockTakeFoundApplyPreflightTests.cs` میں **28 additive public-path C# cases**؛تمام28اورپوری **3971 suite UNRUN**۔ Existing176testfilesاصل۔ HistoricalfixturepublicSQL/readerسےپرانےpersistedstockbaselineکیcanonicalrowsبناتاہے؛کسیinternalCoretype/helperکونہیںبلاتا۔ یہfixture-onlyserializationہے،productionrepairAPIنہیں۔ حقیقیpublicApply/ApplyCheckedہیsubjectہیں۔
- Cases: active/inactivepositive/zero/historical-negative؛counted0؛checked+unversionedاورauthenticatedfreshreview؛clear/recountno-rebase؛firstordinarywriteپرtrap؛ordinary+Foundduplicate؛validhistoricalpositive/zero؛uncountedbadrow؛نیاpublicAdd→Count→Apply؛closedFoundGINTIhistory؛دومختلفFoundproducts؛frozencost؛D-120unknown/latechange؛statementrollback/samereviewretry؛deferredCOMMITunknown؛hiddenmoneyاورunprovedactor۔
- نیاsourcegateصرفlexical/ordercontractہے۔ **19 deliberate mutations reject**؛callہٹانا،active-onlyquery،zeroکابypass،positive-onlyloop،whole-setpassکوpostingtimestampکےبعدلےجانا۔ Sourceexactrestore؛یہC#compiler/DBexecutionنہیں۔
- نیا `tools/check_stocktake_found_apply_sqlite.py`: **39 اصل migrations،56 synthetic plans (28×WAL/DELETE)**؛23currentbehaviorcases/mode،2BEFORE/AFTERstatementrollback+retry،1valid-first/invalid-laterwhole-settrap،1throwingexistence-readfault،1deferredCOMMITfault۔ اصلsourceسےquery/preflight-relatedSQL،stock/intentselects،count/Applybatch/movement/status/auditSQLextract؛PythonاپناJSONencoding،authorizationassumptions،guards、integer-onlymathاورTx/faultorchestrationچلاتاہے۔ C#proof/UnitPolicy/Calc/receipts،Microsoft.Data.SqliteclassificationیاWPFنہیں۔
- old10+Found12،active/inactive/zerorecords،oldordinary+Foundduplicateاورcounted0ابscratchSQLpreflightمیںrefuse/no-write؛validFound،uncountedbadrow،twodistinctFound اورprice-onlycontrolsاپنےاصلنتائجپر۔ scope/active-lifecyclecasesصرفموجودہباقیحددکھاتےہیں،انکےApplyہونےکونئیpolicyapprovalنہیںکہا۔

## ✅ آخری محدود جانچ اورتحفظ

- **145 static checks PASS**؛487 C# grammar files،5064 calls/11260 member references،0 static issues۔ یہ compilation نہیں؛sandbox میں .NET SDK/Windows نہیں۔
- تمام **52 source-negative scripts اور59 SQLite scripts PASS**؛ہر script کےبعدتمامC#sourceاورcheck_repoکےSHA256عینبحال۔ نیا19mutation/56planثبوتانکےاندرشاملہے،انکےعلاوہدوبارہC#suiteکیگنتینہیں۔
- **3160 native-guide static/data +309 navigation assertions PASS**؛6 sections/96 topicsاصل۔ مرکزیauthoredguide **R5 /2026-11-10** سےnativeJSON/offlinebookدوبارہبنے؛Stock-takeمیںصرفاسApplyguardکااضافہ،legacyUrduMD/HTMLlesson21بھیہمآہنگ۔ Browser/WPFvisual/focusاجرائیکادعویٰنہیں۔
- **تحفظ:** PT-99کے989trackedpathsمیں960بےتبدیلی،29متعلقہexistingpathsاور4نئےpaths۔ تمام176پرانےC#testfilesاور39migrationsfilteredbytesمیںاصل؛کوئیdelete/renameنہیں۔ نئے28casesالگfileمیں۔ Serviceمیںصرفwhole-setcallاورprivateassertionکی2additions؛انہیںنکالنےپر**پوریپرانیserviceعینوہی**،یعنیتمامpostingmath/SQL/auth/receipts/readers/Count/Clear/Cancelباقیاصل۔ پرانےsourcegatesبھیbyte-for-byteاصل،صرفنیاgateadditive۔ DesktopViewModel/Viewpostingcodeبےتبدیلی۔
- BuildInfo/sharedprops/theme/icon/launchers/releaserow/checklistاورtestexpectationایکversion **v0.155.0 Aster /3971** پر؛brand `#545E76`،dark `#3C4355`،soft `#F1F3F8`۔ Featureboardکے57statusسبpartialاصل،completioncountنہیںبڑھایا؛rulesmatrixup-to-date،`git diff --check`صاف۔
- اسیbranchپرcommit/pushاورactualremoteref/commit/tree/blobsکیآزادجانچکےبعدہیpublicationکیchatتصدیق؛یہپیرابذاتِخودremoteproofنہیں۔

### گزشتہتینcheckpointsکاواضحفرق

- **PT-98:** نئیFoundAdd/searchکیD-121/Aeligibilityاورcheckedread/handoff؛38C#casesUNRUN۔
- **PT-99:** صرفoldrows/legacyApplyreview؛40current/historicalSQLplansاور8الگDESIGNONLYcontrols،applicationcodeنہیںبدلا۔
- **PT-100:** اباسیcountedFoundno-batchApplypreflightکیboundedsourceimplementation؛28C#casesUNRUN۔ Scope/activepolicyیاWindowscertificationانمیںسےکسیسےخودبخودمکملنہیںہوئی۔

## اصل Windows پر ابھی مطلوب

1. v0.155.0 build اور3971C#cases؛پرانی30warningsکیحالتالگ۔ مالککاv0.138.0 **3418PASS** ثابتتاریخیہے،نئےcodeکاPASSنہیں۔
2. محفوظsynthetictestcopyمیںoldrowsrestorefixture،currentOwner/checked/legacy/roles،wholemixedsheetکوئیpartialstockwriteنہہونا،zero/uncountedکاواضحفرق۔ Live-shopپرexperimentنہیں۔
3. refusedApplyکےبعدtypednote/count/selectionمحفوظ،knownnoccommitکےبعدnormalreviewاورCancel/new/recount؛unknownCOMMITیاSAVEDhandofffailureپراصلretainedguard/receipt،نہautomaticretry۔
4. اصلMicrosoft.Data.Sqlitefaultclassification/COMMIT،WPFcallbacks/focus/guideUIالگ؛static/PythonکوانکامتبادلPASSنہیںلکھا۔

## باقی حدود اوراگلاایکحصہ

- **Scope/active lifecycle الگباقی:** نئیAdd/searchمیںstoredscope/activeشرطہے،مگرvalidAddکےبعدproductreclassification/inactivationکیحتمیApplypolicyاسfixمیںنہیںبنائی۔ RawSQL/ناقابلِاعتبارhistoricaldataکیتمامcorruptions،دہرےNULL-foundimportrecordsیاحذفشدہhistoryکیforensicguaranteeبھیاسحصےکادعویٰنہیں۔
- LegacydisabledhostauthenticationproofکےبغیرoptionalnullCASاببھیcompatible؛metadata-onlyNotOnSheetکےبعضlegacyrowsکاtokennullہے۔ حقیقیDesktopLoadFound/checkedwritesاصل۔ یہتمامlegacywritersکیcertificationنہیں۔
- CountedoldFoundکابatchنہہوناموجودہstateکیassertionہے،کوئیsignedprovenance/rowversionmigrationنہیں۔ D-120کیrevisionevidenceالگہےاورکبھیfreshbaselineنہیںبنائی۔
- اگلیاجازتپرصرف **StockTake product scope/active lifecycle کا bounded review**: validfrozenrowکیبعدکیreclassification،currentread/Applyintentاورمحفوظموجودہcontract؛نئیpolicyضروریہو توصرفواقعیblockingایکواضحسوال۔ D-120/AاورD-121/Aدوبارہنہیںپوچھنے۔

**⏳ پوریStockTake/حصہ1تا5/Settings-BackupSync/guideUI/Windowsباقی؛❌ حصہ6/durableidentity/installer/live-shopexperimentsشروعنہیں۔**
