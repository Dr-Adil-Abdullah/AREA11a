# PT-91 — Count/Clear: پرانی کھلی گنتی کا محدود جائزہ

**⏳ 2026-11-10؛ موجودہ build v0.150.0 Hyacinth،سورس checkpoint `9a5451f`۔** مالک کے تازہ `next` سے صرف پچھلے خلاصے میں بتایا گیا **جائزہ** منظور ہوا۔ اس حصے میں production code،migration،test،runner،guide،version یا رنگ نہیں بدلے۔ نیچے اصلاح **منصوبہ** ہے، نافذ شدہ حفاظت نہیں۔ [پچھلا PT-90](STOCKTAKE-STOCK-GUARD-URDU.md) اور [D-120/A](OWNER-DECISIONS.md#decision-d-120) برقرار ہیں؛وہ سوال دوبارہ نہیں پوچھنا۔

## ⏳ سادہ مسئلہ اور حساب کا خطرہ

دو اسکرینیں ایک ہی گنتی کی قطار کھولیں۔ پہلے شخص نے **90** محفوظ کیے؛دوسری پرانی اسکرین **80** محفوظ کرے تو نئی90بغیرconflictکے80بن سکتی ہے۔ اسی پرانی اسکرین کا **Clear** نئی90کوخالی بھی کرسکتا ہے۔ Clearکا مطلب **ابھی نہیں گنا** ہے،صفر نہیں۔ Count/Clearاسی وقت stockیاپیسےنہیںبدلتے،لیکنمالکبعدمیںاسیبدلیsheetسےApplyکرےتومقداراورfrozen-costshortage/excessپراثرپڑسکتا ہے۔ اسے صرف ظاہری مسئلہ نہیں کہنا۔

**D-120/Aکیحفاظت اس سے الگ ہے:** stockنہبدلاہوتوstockrevisionوہی رہتی ہے؛sheetکیگنتیبدلنےپراسguardکوفیلہوناضروری نہیں۔ اسی لیےPT-90کوCount/Clearیاreviewed-sheetApplyکیپوریحفاظتنہیںکہاگیا۔ Stockبدلےتوپہلےسےمنتخبcancel/new/recountہی،کوئیsilentrebaseنہیں۔

## ⏳ موجودہ سورس میں کیا ملا

| راستہ | سورس کی حالت | باقی خطرہ |
|---|---|---|
| `StockTakeService.Count` | callسےپہلے`_permissions.Can`؛writeTxمیںline/product/sessionدوبارہپڑھتا،open/finite/nonnegative/wholeunitچیک؛`WHERE id=@id`سےcount/actor/time/noteلکھتا،totalsاسیTxمیں | displayedrowکیbaselineنہیں؛پچھلیquantity،noteیاکسیاورکیگنتیبدلےتوبھیoverwrite |
| `ClearCount` | callسےپہلےpermission؛Txمیںopen-sessionjoin؛rowIDسےتمامcountfieldsNULL،totalsاسیTxمیں | نیاcountہونےکیمعلومشرطنہیں،staleClearنئیگنتیمٹاسکتاہے |
| pack/baseunit | CountکےSELECTمیںموجودہ`box_strips/strip_tablets/base_unit`آتےہیں | تازہconversionپڑھنامفیدہےمگرپرانےنظرآنےوالےارادےسےبرابریثابتنہیں؛پرانےpackکی1boxنئےpackکےحسابسےلکھسکتیہے |
| public `Sheet`/`StockTakeLine` | count/unit/entered/note/actorlabel/timeآتےہیں؛costکیprojectionالگ | loadededitversion،packcontextاورmonotoniccountrevisionنہیں؛displayname/timeکوidentityنہمانیں |
| current authorization | Count/Clearمیںpre-Tx`Can`ہے،اسےغائبنہیںکہتے؛`Can`اپناsession/grantcheckکرتاہے | writeTxکےاندرcurrentstoreduser/role/active/grant/sessionکیباقاعدہدوبارہتصدیقنہیں؛revocationraceکیعملیجانچباقی |
| outcome | Count/Clearپر`_db.Tx`ہے،rollback/atomicityکاصفرحفاظتنہیں؛exceptioncatch/log/friendlyresultبھیہے | `TransactionOutcome`نہیںدیتے؛`ServiceResult.Fail`سےknown-no-commitاورunknownCOMMITمیںفرقنہیںملتا؛exactstoredrowreceiptبھی نہیں |
| Desktop Count/Clear | Applyکا`_posting`guardblockedہوتوروکتےہیں؛خودCount/Clearاسguardکوشروع/observe/ackنہیںکرتے | صرفApplyکیlocalحفاظتکواندراجکےانراستوںکیunknown-resultحفاظتنہیںکہہسکتے |
| UI success/refresh | Countمیںqty/noteاورClearمیںqtyصاف،پھر`ReloadSheet`؛Sheet،covers،Historyکیالگreads؛پہلیuncountedrowکاانتخابہوسکتا ہے | storedsuccessاوربعدکےcallback/readfailureمیںفرقواضحنہیں؛typedintentمنتخبrowکےساتھpinنہیں،selection/filter/Refreshاورknownconflictپرحفاظتمتعیّنکرنیہے |

`BEGIN IMMEDIATE`ایکوقتکےwritersکوسلسلہوارکرتاہے؛لیکن**دوسریاسکرینکاپراناارادہنہیںپہچانتا**۔ نئیrowدوبارہپڑھکرپرانیinputاسپرلکھدینامحفوظcompare-and-swapنہیں۔ اسیطرحصرف`counted_at`یاquantityکوملاناتمامchangesکیevidenceنہیں:ایکsecondمیں90→80→90ہوسکتاہے۔

## ✅ محدود SQL جائزہ / ⏳ service اور Windows نہیں چلے

الگtemporarysyntheticSQLitefilesمیںتمام **38اصلmigrationSQL**،foreignkeysOn،WALاورDELETEدونوں۔ اصلCountSELECT،CountUPDATE،ClearUPDATEاورRefreshTotalsUPDATEسورسسےنکالے؛Pythonنےtransactions/دوconnections/inputs/branches/conversionحسابچلایا۔ ہرmodeکے6plans،کل **12**:

| # | ہر mode میں reproduction/control | مشاہدہ |
|---|---|---|
| 1 | دونوںscreensکیپرانیuncountedrow؛نیا90،پرانا80 | آخر80،نیا90overwrite |
| 2 | پرانیscreenکےبعدنیا90؛پراناClear | آخرNULL،نیاcountمٹگیا |
| 3 | پہلے90/اصلnote؛دوسرےنےصرفnoteبدلا؛پرانےنے80/اصلnoteلکھا | نئیnoteبھیضائع؛صرفquantitybaselineکافی نہیں |
| 4 | ایکsyntheticsecondمیں90→80→90؛note/actorبھیوہی | visiblesnapshotاورtimestampواپسوہی؛صرفtime/visiblevalueسےABAکیپہچاننہیں |
| 5 | پراناpack2×10،پھرcurrentpack3×12؛1boxکاارادہ | extractedcurrentSELECTکےfactorsسےPythonconversion36،پرانا20نہیں؛یہC#Packsکاپروگرامچلانانہیں |
| 6 | sessionappliedکیا | control:CountSELECTمیںapplied،Clearکیopenlookupخالی؛Pythonنےwriteنہیںچلایا۔ یہclosedsheetکوserviceسےواقعیآزمانانہیں |

✅ انplansکےآخرbatchquantity100،stockrevisionrowsاورsyntheticstock-guardmarkerاصل؛sales/purchases/payments/stock_movementsصفر؛foreignkeycheckصاف۔ یعنیCount/Clearکیsheeteditکوstockguardبنانےکیجعلیدلیلنہیںملی۔ **یہ10defect/weak-tokenexamples+2closed-statecontrolsہیں،12نئےxUnittestsیاfixesنہیں۔**

دہرائی کی حد:سورسکے`Count`سےپہلا`SELECT i.id`اور`UPDATE stock_take_items`،`ClearCount`سے`UPDATE stock_take_items`،`RefreshTotals`سے`UPDATE stock_takes`نکالیں۔ تمامmigrationsترتیبسےapplyکریں؛ایکsyntheticowner1،product1(cost20000،pack2×10)،batch1qty100،openST1اورitem1(book100،cost20000)بنائیں۔ دومختلفconnectionsکیread/successiveimmediatewriteسےاوپرکےstepsچلائیں؛Countکےparameters`diff=q-100/value=(q-100)*20000`،unit=unit،entered=q،userId1،ایکfixedsecond؛packcaseمیںunitbox/entered1اورcurrentfactors۔ ہرCount/ClearکےساتھاصلRefreshTotalsSQLاسیTxمیں۔ یہصرفسورسکےSQLکیreproductionہے،.NETcontrolflow،authorizationیاproviderfaultکیreproductionنہیں۔

اصلservicefileکاSHA-256: `b4c570aa46ffabc6517dfc4484701b5130f977998eaa9ddff06c6820260578db`۔ اسحوالےپرquerySHA-256:

- Countread: `f2651503571ab36bcc09fc1c545cc196c1a2e673f1625d53ddc60cdd5c77cd60`
- Countupdate: `d5adc56a91aeb066ae16b3f1853400069d60adf8852904e1dd25dde0867068d5`
- Clearupdate: `9600e750db21699ede8d60404dc6736e39f724f66d2189e176c1b10b78d7da6b`
- Totals: `3350eb4da213378c53dc97ea371afe22e5c8e50db0087ac15816a162ca1512f0`

## ⏳ اگلی اجازت پر محدود اصلاح کا منصوبہ — ابھی نافذ نہیں

1. **Coherent public edit loader:** authorizedsnapshotمیںsession/lineidentity،openstatus،rawcountfields،pack/baseunitاورwhole-unitpolicyایکساتھ؛موجودہ`EditVersion`طرزکیimmutablelocalbaselineاورdefensivepublicform۔ Displayedcosthiddenہوتوtokenمیںخامcostserialization/financialleakنہیں۔ ControllerکاخودلائیویعنیSaveکےوقتbaselineبنادیناپرانےارادےکیverificationنہیں۔
2. **Count revision:** snapshotvaluesکےساتھmonotonicrowrevisionکیappend-onlymigrationدرکارہوسکتیہے؛count/note/clearاورواپسبرابرآنےوالیتبدیلیکیevidence،timestampکومنفردنہمانیں۔ Productpack/unitpolicyکیchange/ABAحدبھیواضحکریں؛صرفcountrevisionکوانسبکاحلنہکہیں۔ Revisionrowversionہے،نہrun/requestIDنہحصہ6۔ نئیmigrationسےپہلےscopeاورlegacybehaviorکاreview؛038نہیںبدلنی۔
3. **Checked Count/Clear:** loadedform/versionلازمی؛sameDB/scope/ID،currentstoredactor/permission/sessionاورopenstatuswriteTxکےاندراورcount/pack/policybaselineقبلwriteچیک۔ Conflictپرکوئیکاروباریwriteنہیں،freshreviewکےبغیرنئیbaselineپرoldinputنہیں۔ موجودہfinite/whole/baseconversion/frozencost/totals/null≠zeroقواعداورD-120stockbaselineاصل۔ StockبدلنےپرCountسےپراناstockguardتازہنہیںہوگا۔
4. **Observed result:** دونوںwritesپر`TransactionOutcome`،صرفثابتrollback/prewriteپر`NoCommitConfirmed`؛unknownپراندازہنہیں۔ اصلstoredrow+exactnextbaselineکاreceipt؛costprojectionسےrawvaluationنہیںبنانی۔ Totalsاسیtransactionمیں؛knownconflict،acknowledgedsaveاورunknownکےالگنتائج۔
5. **Pinned UI/retained guard:** Count/Clearکیoperationسےپہلےمنتخبrow/session/qty/unit/notepin؛مشترکہpersistentguard،ack/receiptپہلے،پھرtypedworkconsume/callback۔ UnknownیاSAVED-cleanupfailureپرRefresh/filter/selection/دیگرmutatorsسےدوبارہwriteنہیں؛resultاورtypedintentمحفوظ۔ Knownconflictپرlatestدیکھنےکاواضحراستہ،مگرخاموشrebase/automaticretryنہیں۔ Typedworkدوسریrowپرمنتقلنہہو۔ Readfailureکوempty/notcountedکیverifiedحالتنہکہیں۔
6. **Legacy callers/باقی حد:** پرانےpublicCount/Clearکےتمامcallersگننا،Desktopکوcheckedراستےپرلانا؛unversionedcompatibilityrouteکودیکھےبغیرپوراخطرہبندنہیںکہنا۔ اصلtestsنہیںبدلنے؛صرفadditivepublic-pathcases۔ Open/AddFound/CancelکیunknownoutcomesاورApplyکےdisplayed-count/sessionintentguardالگباقی؛checkedCount/Clearانہیںخودحل نہیںکرتے۔

یہimplementationengineeringکامنصوبہہے،کوئینیاکاروباریA/BفیصلہیاD-121فرضنہیں۔ اگرنفاذمیںواقعیblockingbusinesschoiceنکلےتوسادہوضاحتکےبعدایکبارسوال؛D-120دوبارہنہیں۔

## ⏳ نفاذ کے بعد مطلوب ثبوت

- Public-servicetests: دوeditorsکےSave/Save،Save/Clear،Clear/Save،دوClear،note-only،same-secondABA،pack/baseunit/policychange،wrongDB/scope/ID،missingversion،revoked/inactive/forgedactor،closedsession؛failureپرrow/totals/audit/stockguard/revisionsاصل۔
- Count/ClearکےBEFORE/AFTERfault،rollback،retry،deferredCOMMITfailure/unknown،trigger-storedreceipt؛successreceiptdefensiveاورcosthidden؛zero/uncounted/fractional/legacynegative/frozenvaluationکیپرانیتصدیقبرقرار۔
- WindowsWPF: دوpages/دوPCs،rowselection/filter/Refreshکےساتھtypedwork،doubleclick/reentry،ackقبلcallback،SAVEDcleanupfailure/unknownblockedstate،read/cover/historyfailure،نوٹسکاصافEnglishپیغام۔ Python/staticانکیسند نہیں۔

## ⏳ موجودہ checkpoint اور اگلا کام

ایپ **v0.150.0**،متوقعC#suite **3778 UNRUN**؛مالککاv0.138.0Windows **3418PASS/0FAIL/0skip،6m50s**ثابتہے،pendingنہیں۔ نئیDesktop/3778suiteاسسےثابتنہیں؛پرانے30warningsحلکہےنہیں۔ اسdocumentationcheckpointمیں120numbereddecisionsبرقرار؛کوئیtestیاmigrationاضافی نہیں۔

اگلیصریحاجازتپرصرفاوپرCount/Clearکیمحدوداصلاح،coordinatedنیاversion/color/docsاورadditivepublictests؛اسکےبعدبھیOpen/AddFound/Cancel/Applyintent/read-reset،Settingsکیباقیحد،guideUIاور1تا5کیضروریWindows/providerتصدیقکھلی۔ **❌ حصہ6/durableoperationidentity/installerشروعنہیں۔**

## ✅ اس documentation checkpoint کی محدود تصدیق

140 repository/static checks پاس؛rules matrix up-to-date؛Progress کے بعد checklist دوبارہ بنائی،اس کے دونوں outputs بے تبدیلی۔ تمام 962 پچھلے tracked paths برقرار؛714 dotnet/tools/runner files کا Git مواد اصل (21 پرانے Windows scripts میں checkout کے CRLF کو LF سے ملا کر)؛38 migrations،172 پرانی C# test files،BuildInfo/theme/icon،suite3778 اور guide/decisions/checklist/matrix اصل۔ Source grammar/reference check اصل C# compilation نہیں۔ کوئی نئی source-negative یا پوری SQL suite rerun اس docs-only حصے کے نام پر claim نہیں؛PT-90 کے نتائج اپنی سابقہ حد میں ہیں۔

## ⏳ بعد کی منظور شدہ محدود implementation

مالک کے `nextg` پر [PT-92](STOCKTAKE-COUNT-EDIT-OUTCOME-URDU.md) میں checked Count/Clear کی محدود source اصلاح شامل ہوئی؛یہ PT-91 کا جائزہ اپنی تاریخ پر اصل ہے۔ اب v0.151.0/3818suiteUNRUN؛مکملStockTake/Windowsاورlegacyحدابھیباقی۔
