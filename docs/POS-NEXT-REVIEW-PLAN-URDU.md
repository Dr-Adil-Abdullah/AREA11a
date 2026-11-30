# POS، رعایت اور مکمل جائزہ — مالک کی جانچ کے لیے یکجا منصوبہ

> **تازہ داخلی مرجع:** پہلے [HANDOFF.md](../HANDOFF.md) پڑھیں؛موجودہ اجازت/برانچ/اگلاکام صرف وہاں سے۔ آئندہ ترتیب [۱۶حصوںکےمنصوبے](REMAINING-16-PORTIONS-URDU.md)،حالت/ثبوت [مخصوص رپورٹ](CURRENT-STATUS-AND-EVIDENCE-URDU.md)،فیصلے [رجسٹر۱۲۴](OWNER-DECISIONS.md#decision-d-124) میں ہیں۔ **نیچےپرانےورژن/دوسریبرانچ/next/UNRUN/ورکفلونہہونےکیعبارتاپنےتاریخیوقتکیہے،موجودہحکمنہیں۔** اصل تاریخ/متن برقرار؛غیرحل شدہ تضاد پر پہلے پوچھیں۔ اس دستاویزی حوالگی سے کوئی نیا حصہ شروع نہیں۔

> **⏳ تازہ5.1 — v0.136.0 Comfrey:** CustomFieldOn/OffکاcheckedobservedTx،Owner/entityCASقبلno-op،exactdefensiveentityreceipt؛Update/OnOffکاوہیsharedpersistentguard،pinneddisplayedintent،ackقبلinputconsumption/callbacks،normalblankeditorشامل۔ [PT-78/حدود](CUSTOM-DEFINITION-ACTIVE-OUTCOME-URDU.md)؛[پچھلاUpdate/PT-77](CUSTOM-DEFINITION-UPDATE-OUTCOME-URDU.md)۔24نئےC#cases/3397suiteUNRUN؛128static/37نئیlexical/32PythonSQLplansمحدود،اصلWindows/provider/WPFنہیں۔ CustomAdd/Move،imperativeSettings/registry/StockTakeباقی؛v0.134.0اصلbuildFAIL/CS0411fixکاrerunاور3warningsابھیباقی؛1تا5بندہونےسےپہلے6/installerنہیں۔ نیچےپرانےcheckpointاعداد/pauseاپنےوقتکےتاریخیہیں۔

> **⏳ تازہ اصل build blocker — v0.134.1 Borage source fix:** مالک کےv0.134.0WindowsrunمیںCorecompileFAIL،1CS0411/3warnings،36.79s؛tests/appنہیںچلے۔ Product.UpdateکےobservedTxمیںexplicitobject?اورno-op/finalreturnnullکی3محدوداصلاحات؛[اصلثبوت/وجہ/حدود](WINDOWS-V1340-BUILD-FAILURE-URDU.md)۔126static/3نئیlexicalregressionsمحدود؛3347C#suiteاوراصلWindowsrerunابھیباقی۔ CustomFieldimplementationpaused؛پہلےیہblocker،پھر1تا5باقی؛6/installerنہیں۔ نیچےv0.134.0/docs-onlyاورپرانےنتائجتاریخیہیں۔

> **⏳ checkpoint کی حد:** اس فائل کے نتائج/اعداد اسی درج شدہ checkpoint کے ہیں؛پرانے pending یا not-started جملوں کو موجودہ حالت نہ سمجھیں۔ [تازہ مجموعی رپورٹ](COMPLETE-STATUS-AND-DECISIONS-URDU.md) اور[فیصلوں کا index](DECISION-REGISTER-INDEX-URDU.md) پہلے دیکھیں؛نیا Windows PASS فرض نہیں۔

> **⏳ D-117 — موجودہ مکمل حالت پہلے یہاں پڑھیں:** [ہوا/باقی کام،دیر اور عارضی اندازہ](COMPLETE-STATUS-AND-DECISIONS-URDU.md)؛[تمام117 فیصلے + پانچ بنیادی اصول](DECISION-REGISTER-INDEX-URDU.md)؛[اگلا CustomField Update جائزہ شروع](CUSTOM-FIELD-NEXT-SCOPE-URDU.md)۔ Code v0.134.0/3347suiteUNRUN؛اس documentation turn میں production code نہیں بدلا۔ نیچے پرانے checkpoint کے نتائج اور “شروع نہیں” والے جملے اپنے وقت کے تاریخی ہیں،موجودہ منظوری/نتیجہ نہیں؛پہلے1تا5 بند،پھر6۔

## ⏳ تاریخی Native-field checkpoint — v0.134.0 Eglantine

**5.1 جاری؛1تا5 کے باقی کام اور ضروری تصدیق سے پہلے6 نہیں۔** Native Required/Optional میں loaded-baseline prepare،modal کے بعد دوبارہCAS،observed outcome اور exact saved row handoff؛Save خود پوری فہرست تازہ نہیں کرتا۔ Unknown/SAVED-callbackfailure پر invalidation،automatic timer/regrant سے نہیں کھلتا؛Explicit Refresh Fields سے موجودہ حالت دیکھ کر نیا ارادہ،نہ durable identity۔ Owner/risk/financial rules برقرار۔ ⏳21 نئے C# cases/3347 suite UNRUN؛✅125 محدود static،45 نئی lexical mutations،30 Python WAL/DELETE plans؛اصل .NET/provider/WPF ثبوت نہیں۔ [⏳ جائزہ/PT-76/باقی5.1](NATIVE-FIELD-OUTCOME-REVIEW-URDU.md)؛[⏳14حصے](REMAINING-14-PORTIONS-URDU.md)۔ Remaining custom/imperative writers،startup registry اور Windows تصدیق باقی؛StockTake بعد میں اسی5 میں۔ ❌6/installer شروع نہیں۔


## ⏳ موجودہ حصہ2/14 — v0.120.2 Willow

✅ مالککےاصلv0.120.1WindowsrunسےCore/TestsDebugcompileثابت؛2963total/2941PASS/22FAIL/0skip۔ ⏳ان22ناکامیوںکی14testfilesمیںfixtureاصلاح؛productioncode/حساب/permissionsنہیںبدلے،2963casesبرقرار؛نیاWindowsrerunباقی۔ [⏳ نتیجہ/حدود](WINDOWS-V1201-TEST-REPORT-REVIEW.md)؛[⏳14حصے](REMAINING-14-PORTIONS-URDU.md)۔ حصہ3شروعنہیںکرنا؛صرفحصہ2کیاجازتملی۔ پرانے“حصہ1تصدیقباقی/حصہ2غیرمنظور”نوٹساببعدکیاسentryسےمتروک،پرانےrunhistoricalہیں۔


## ⏳ موجودہ کام — v0.120.1 Alder،نئے منصوبے کا حصہ1/14

✅ DocumentFieldTestsمیںExpenseListکوexplicitOwnerدیا؛اصلassertionsاورproductioncodeبرقرار۔ ⏳اصلcompileابھیغیرمصدقہ(.NETSDKغائب)،2963C#casesUNRUN۔ [⏳ مکملمنصوبہ/حدود](REMAINING-14-PORTIONS-URDU.md)؛اگلاپورشنصرفنئیاجازتسے،مختصرخلاصہ3–4لائن؛پرانیportion42تککیentriesتاریخیہیں۔


## ⏳ Latest — v0.120.0 Shale: portion42 / stable17–19,23–25 ledger outcomes

⏳ Customer Collect/Supplier Pay now observe existing Tx no-commit evidence;unknown COMMIT/rollback never promises Nothing changed. Customers/Recovery Receive/Suppliers Pay use existing PostingAttemptGuard:before service,ack before callbacks,only explicit no-commit retries;unknown/SAVED cleanup failure survives Refresh/regrant until verified page reopen.Consumed amount/note cleared after reload/callbacks;legitimate fresh partial payments remain allowed.47newC#source cases/2963suite ALL UNRUN. [⏳ PT-62](POS-PHASE4-PART42-URDU.md),[⏳ trace](POS-PHASE4-LEDGER-OUTCOME-REVIEW.md),[⏳ stable1–36](NUMBERED-WORK-STATUS-URDU.md). ✅ New local probe:37 migrations/12 actual ledger-SQL rollback/retry plans+6 synthetic ack/refresh/reopen-boundary cases;31 lexical mutations rejected/restored. NOT C#/provider/WPF proof. ✅ Financial SQL/Tx callback bodies,settlement/SupplierB/current-access policy,RecoveryService read/slip/accounting and old tests retained. ⏳ No durable request key or cross-page/restart/cross-PC dedup;parent creation UI/other gallery writes/remaining callers/session/CAS/provider/parallel/powercut/restore-cloud/Windows-build-results-hardware-isolation/FullPhase4 OPEN. ❌ Installer binary NOT BUILT. ⏳ Eachportiondocs+samebranchpublication+independentactualremoteverification;36categories≠36Nexts. Earlier checkpoints historical.


## ⏳ Latest — v0.119.0 Moraine: portion41 / stable12,23–25,28 photo file faults

⏳ Photo Add and staged Product/Customer/Supplier creation now track the exclusively created bounded copy before writes; GUID names never overwrite collisions. Cleanup uses each existing transaction's observed outcome: confirmed no-commit only; unknown keeps/logs copy and returns verify-before-retry. Gallery Add has window-local unknown/ack-refresh latch, not reset by Refresh/regrant.28newC#source cases/2916suite ALL UNRUN. [⏳ PT-61](POS-PHASE4-PART41-URDU.md),[⏳ trace](POS-PHASE4-PHOTO-FILE-FAULT-REVIEW.md),[⏳ stable1–36](NUMBERED-WORK-STATUS-URDU.md). ✅ New local reference:17 Python file cases+37 migrations/3 actual photo INSERT rollback plans+1 synthetic lost-ack retention;23lexical mutations rejected/restored. NOT C#/provider/WPF proof. ✅ Financial SQL/current access/other services and old tests retained. ⏳ Parent creation UI retries,other gallery actions,session/CAS/provider COMMIT/parallel/powercut/global identity,recovery financial paths,restore-cloud/Windows-build-results-hardware-isolation/FullPhase4 OPEN. ❌ Installer binary NOT BUILT. ⏳ Eachportiondocs+samebranchpublication+independentactualremoteverification;36categories≠36Nexts. Earlier checkpoints historical.


## ⏳ تازہ حیثیت — v0.118.0 Sedge / حصہ40

⏳5–7/17/21/23PRcurrentactor/read/write/receipt؛stored audit،explicitPagefailure،completeheader+lines،action/3stimerdeniedcleanup/regrantfreshRefresh،detachedrowguard۔99نئےC#cases/2888suiteUNRUN۔ ✅مالیSQL/helpers/receiptComposeبرقرار؛دوپرانےtestsمیںصرفOwnerargument۔ ✅35Pythonactordenials/actualreadSQL+27lexicalmutationsمقامیPASS،اصلC#/WPF/securityproofنہیں۔ [⏳ PT-60](POS-PHASE4-PART40-URDU.md)،[⏳ trace](POS-PHASE4-PROVISIONAL-CURRENT-REVIEW.md)،[⏳1–36](NUMBERED-WORK-STATUS-URDU.md)۔ ⏳remainingcallers/session/CAS/provider/durableidentity/parallel/recovery-files،26–29restore/cloud،2/4/30–35Windows/results/hardware/isolationباقی۔ ❌36installerbinaryنہیںبنی؛⏳FullPhase4OPEN۔ ⏳ہرportiondocs+samebranchpublication+actualremoteverification؛36categories≠36Nexts،3–6roundsمشروطتخمینہ۔

## ⏳ تازہ حیثیت — v0.117.0 Bracken / حصہ39

⏳ مستقل17/19/23–25:PRSave/Link/Cancelexplicitoutcome/localretry/ackcleanupguard؛پراناtargetاورLoadکااگلاautomaticselectionصاف،دونوںdecisionfieldsصاف۔45نئےC#cases/2789suiteUNRUN۔ ✅financialSQL/privatehelpers/Link+CancelTxbodyunchanged؛نئیrefund/draftpolicyنہیں۔ ✅36SQLfaults+retry/29lexicalnegativechecksمقامیPASS،C#/WPF/providerCOMMITنہیں۔ [⏳ PT-59](POS-PHASE4-PART39-URDU.md)،[⏳ trace](POS-PHASE4-PROVISIONAL-POSTING-REVIEW.md)،[⏳1–36](NUMBERED-WORK-STATUS-URDU.md)۔ ⏳اگلاPRcurrentactor/read/receipt/read-verdict5–7/17/21،باقیrecovery/files/provider/durableidentity/parallel؛26–29restore/cloud،2/4/30–35Windows/results/hardware/isolation۔ ❌36installerbinaryنہیںبنی؛⏳FullPhase4OPEN۔ ⏳ہرportiondocs+samebranchpublication+actualremoteverification؛36categories≠36Nexts،3–6roundsمشروطتخمینہ۔

## ⏳ تازہ حیثیت — v0.116.0 Tarn / حصہ38

⏳ مستقل20/23–25:expense/drawing/write-off/Applyمیںexplicitno-commit،localretry/unknown/acknowledgedcleanupguards؛59نئےcases/2744C#suiteUNRUN۔ ✅financialSQL/privatehelpers/once-onlyApplyبرقرار،expenseauto-draftنہیں۔ ✅34SQLfaults+retry/33lexicalnegativechecksمقامیPASS؛یہC#/WPF/providerCOMMITنہیں۔ [⏳ PT-58](POS-PHASE4-PART38-URDU.md)،[⏳ trace](POS-PHASE4-EXPENSE-STOCK-FAULT-REVIEW.md)،[⏳1–36](NUMBERED-WORK-STATUS-URDU.md)۔ ⏳اگلاباقیrecoveryPR/files/provider/identity/parallel،5–7session/callers،26–29restore/cloud،2/4/30–35Windows/results/hardware/isolation۔ ❌36installerbinaryنہیںبنی؛⏳FullPhase4OPEN۔ ⏳docs+samebranchpublication+actualremoteverificationہرportion؛36categories≠36Nexts،3–6roundsمشروطاندازہنہupperbound۔

## ⏳ تازہ حیثیت — v0.115.0 Cairn / حصہ37

✅ مالک کے نئے انتخاب درج:عامSave→sharedDraft→اسیIDسےPost؛عامdraftکوParkنہیں؛✅مکمل/⏳جاری/❌شروعنہیں۔ ⏳مستقل15/16/23/24/25sourceمیںhandoff،unknownsave/partialcleanupguards؛41نئےC#cases/2685suiteUNRUN۔ [⏳ PT-57](POS-PHASE4-PART37-URDU.md)،[⏳ trace](POS-PHASE4-AUTOMATIC-DRAFT-REVIEW.md)،[⏳1–36](NUMBERED-WORK-STATUS-URDU.md)۔ ⏳اگلا23–25باقیfaults/provider/identity،5–7remainingcallers/session/fullPOS،26–29restore/cloud،2/4/30–35Windows/results/hardware/isolation۔ ❌36installerbinaryنہیںبنی؛⏳FullPhase4OPEN،36categories≠36Nexts،3–6roundsمشروطتخمینہ۔ ⏳ہرportiondocs+samebranchpublication+actualremoteverification۔

## تازہ حیثیت — v0.114.0 Lichen / حصہ36

آپ کے منظور کردہ linked recovery draft اور unknown posting marker کی source implementation؛مستقل15/23/24/25۔ [PT-56](POS-PHASE4-PART36-URDU.md)،[trace/حدود](POS-PHASE4-RECOVERY-FAULT-REVIEW.md)،[1–36حیثیت](NUMBERED-WORK-STATUS-URDU.md)۔29نئےcases/2644C#suite یہاں UNRUN؛103static،synthetic SQLite/lexical checks اصل Windows نہیں۔ اگلا23–25کے باقیintegratedfaults/provider/identity،5–7remainingcallers/session/fullPOS،26–29restore/cloud،2/4/30–35Windows/results/hardware/isolation؛36installer NOT BUILT۔ FullPhase4 OPEN؛36categories≠36Nexts،3–6rounds مشروط تخمینہ۔ نیچے پرانے checkpoints تاریخی ہیں؛ہر حصہ docs+samebranchcommit/push+actualremoteverify۔

**تازہ حیثیت — فیز4 حصہ6، v0.84.0 Lapwing:** سابق owner-only اصول کے مطابق custom definitions/live-owner transaction checks، public field read/save current modules اور bill-time correction کا ایک فوری read-plan-write transaction شامل۔ [شواہد/باقی حدود](POS-PHASE4-DEFINITION-TIME-REVIEW.md)، [PT-26](POS-PHASE4-PART6-URDU.md)۔1421 written C# cases یہاں UNEXECUTED؛72 static checks/الگ synthetic SQLite runtime نہیں۔ parent/session/valuation/finance/files/cloud/Windows audit جاری، installer نہیں؛ نیچے سابق نوٹس تاریخی ہیں۔

**تازہ حیثیت — فیز4 حصہ5، v0.83.0 Snipe:** اسی جاری فیز4 میں مالک کے واضح management انتخاب D-109 کے مطابق History purchase rate/total/summary اور Reorder LastCost mask؛ snapshot current-reader gates اور checked Report Days شامل۔ [شواہد/باقی حدود](POS-PHASE4-SNAPSHOT-REVIEW.md)، [PT-25](POS-PHASE4-PART5-URDU.md)۔1401 C# cases لکھے مگر یہاں نہیں چلائے؛71 static checks runtime نہیں۔ Reports DeadStock valuation اور عمومی session/finance/files/cloud/Windows audit ابھی OPEN؛ اگلا حصہ اسی فیز4 کا، installer نہیں۔ نیچے سابق حصوں کے نوٹس تاریخی ہیں۔

**موجودہ حیثیت — فیز4 حصہ4، v0.82.0 Godwit:** مالک کے next سے فیز4 جاری ہے؛ حصے1–4 کے bounded source fixes موجود، مکمل جامع audit ابھی OPEN۔1377 C# cases لکھے، یہاں نہیں چلائے؛70 static checks runtime نہیں۔ [موجودہ Products/Reports شواہد](POS-PHASE4-CATALOG-REVIEW.md)، [PT-24](POS-PHASE4-PART4-URDU.md)، [26 routes/8 Settings/36 اسباق register](POS-PHASE4-EVIDENCE.md)۔ نیچے ابتدائی منصوبے کی تاریخی حیثیت برقرار ہے؛ دوبارہ فیز4 کی اجازت مانگنے کی ضرورت نہیں۔ installer منظور نہیں۔

**حیثیت:** تازہ next سے فیز3 منظور، پھر مالک کے **b** سے جزوی return طریقہ B منظور: پہلے560 پھر باقی540، نہ کہ550/550۔ **v0.78.0 Avocet میں فیز1/2/3 کا source موجود؛ Windows build،1300-case run اور PT-20/21/22 عملی تصدیق باقی۔** فیز4 جامع review ابھی نہیں ہوا؛ اگلا next فیز4۔ یہ security certification یا runtime PASS نہیں۔ [فیز3 استعمال/آزمائش/بندش](POS-PHASE3-TEST-URDU.md)؛ [فیز2 نامہ](POS-PHASE2-TEST-URDU.md)۔

## مختصر نقشہ — پہلے یہ پڑھیں

| فیز | کام | تکمیل پر مالک کیا آزمائے گا؟ |
|---|---|---|
| 1 | مستقل سرچ پینل، زیادہ Cart جگہ، keyboard/focus، واضح ہلکے گول بٹن | بغیر بل محفوظ کیے تلاش، منتخب دوا Add، keyboard navigation، لمبا Cart |
| 2 | ہر شخص کی permissions، الگ item editor، profit/total حساب، دوہری رعایت کی روک تھام | مثالوں کے totals، per-user حدیں، انکار کے پیغامات، one-bill override/reset |
| 3 | بل بننے کے بعد الگ Extra Discount، رسید، وصولی، واپسی/رپورٹس | 1120 − 20 = 1100، صفر بقایا، cash drawer، cap، reprint/refund |
| 4 | 15 نکات کے تحت صفحہ وار code/guide review، bugs اور مکمل/باقی رپورٹ | اپ ڈیٹ اردو کتاب، page coverage، مسئلوں کی حیثیت، Windows/physical checklist |

مالک کا **next** فیز1 کی منظوری ہے؛ فیز1 v0.76.0، فیز2 v0.77.0 اور فیز3 کا code v0.78.0 میں کیا گیا۔ اس کے بعد ہر **next** پر اگلا فیز۔ کوئی فیز tests میں رکا ہو تو اسے مکمل کہہ کر آگے نہیں بڑھنا۔ ہر فیز کے متعلقہ tests، guide اور handoff اسی فیز کے ساتھ؛ آخری فیز تک documentation ملتوی نہیں۔

## فیز 1 — POS کی جگہ اور کی بورڈ

### منظور شدہ کام

- B طرز: ایک طرف مستقل مختصر search pane، ساتھ بڑا Cart۔ خالی search پر پوری catalog یا hidden medicine selection نہیں۔
- Counter کے اندر دہرایا POS/title/subtitle اور cashier/admin نام ہٹانا؛ اصل shell navigation/user identity برقرار۔ Refresh دستیاب۔
- Park cart، Save draft، Open drafts، Parked carts، Reprint وغیرہ مناسب padding، نرم گول کنارے، ہلکا highlight؛ بہت بڑے/شوخ نہیں۔
- Counter کھلے اور کامیاب Add ہو تو سرچ فوکس؛ quantity/rate/customer/cash لکھتے وقت زبردستی فوکس نہ چھیننا۔ Scanner کی keyboard-like input کی حقیقت بتانا؛ unrelated inputs سے ہر scan پکڑنے کا جھوٹا وعدہ نہیں۔
- سادہ تیر موجودہ حصے کے اندر؛ Shift+تیر سے حصے بدلنا۔ TextBox میں Left/Right text caret، ComboBox/list/grid میں native selection محفوظ۔ Tab/Shift+Tab متبادل راستہ۔ actual section map اور focus indication guide میں درج۔
- Search textbox Enter صرف exact barcode scan؛ fuzzy name خود Add نہیں۔ Results میں focused selected row Enter یا double-click سے ایک بار Add۔ Cart row Enter/double-click کا item editor فیز 2 میں؛ فیز 1 میں غیر موجود مالی سہولت کا دعویٰ نہیں۔
- F4، guarded Complete sale، owned success modal، independent AutoPrint، fixed footer اور bounded scrolling برقرار۔

### قبولیت/جانچ

Blank/name/typo/exact barcode/unknown scan/no stock refusal، Add کے بعد reset، 5–10 cart lines، short window/DPI، no double-add، rate/cash typing محفوظ۔ اس فیز میں مالی calculation/default نہیں بدلیں گے۔ Windows/visual proof الگ pending اگر یہاں دستیاب نہ ہو۔

## فیز 2 — اجازتیں اور اصل رعایت کا حساب

### صرف مالک کا per-person panel

صرف مالک ہر شخص کی اجازتیں/حدیں بدلے؛ manager یا cashier اپنی/دوسروں کی limits نہیں بدل سکتا۔ ہر شخص کے لیے الگ:

1. دستی قیمت ایڈٹ کی اجازت اور زیادہ سے زیادہ فیصد کمی۔
2. فروخت کی رقم پر رعایت کی اجازت/زیادہ سے زیادہ فیصد۔
3. منافع پر رعایت کی اجازت/زیادہ سے زیادہ فیصد۔
4. ایک بل کے لیے bill basis بدلنے کی اجازت۔
5. فیز 3 میں الگ Extra Discount کی اجازت اور روپے فی بل کی حد۔

نئے اختیارات سب کو خودکار نہ دیں۔ موجودہ owner recovery/manage ability، user migration اور safe initialization code میں inspect کرکے documented کریں؛ کسی پرانے role cap کو نئی per-person اجازت سمجھ کر چپکے سے bypass نہ کریں۔

### ہر item کی چار حالتیں

- **Normal:** bill discount میں شامل۔
- **Manual final rate:** قیمت کم یا زیادہ خود لکھی؛ bill discount سے باہر۔
- **Line discount on profit:** اسی item کے منافع سے فیصد؛ bill discount سے باہر۔
- **Line discount on selling total:** اسی item کی فروخت سے فیصد؛ bill discount سے باہر۔

ایک وقت میں ایک حالت، دوبارہ stacked line/manual discount نہیں۔ Reset to normal سے دوبارہ bill discount میں شامل۔ بعد کی normal D/E lines پر موجودہ bill discount خود لاگو۔ الگ adjustments والی ایک product/unit کی lines غلط merge نہ ہوں۔ item editor میں unit/strength/pack، reference rate، final rate، واضح basis؛ authorized cost/profit visibility کے تحت actual batch cost، gross profit اور denominator کے نام سمیت margin۔

**مثال:** A=100 کو manual95، B=100 کو selling-total20% یعنی80، C=100 normal؛ bill selling-total10% صرف C پر90؛ total265۔ A کو110 کیا تو110 ہی، اس پر bill discount نہیں۔

### bill basis اور safeguards

- ابتدائی default profit، موجودہ shop کے مستقبل کے bills بھی؛ مالک Settings میں profit/total بدل سکتا ہے۔ محفوظ پرانے bills/history unchanged۔
- اجازت یافتہ user صرف موجودہ bill کا basis بدل سکے؛ popup خصوصاً profit→total پر واضح۔ اگلا نیا bill Settings default سے شروع، hardcoded profit نہیں اگر owner نے default total کیا ہو۔
- total bill basis >5% پر ہر save سے پہلے confirmation، typing popup نہیں؛ confirmation per-person cap توڑنے کا اختیار نہیں۔
- دستی کمی reference selling rate کے مقابلے میں cap۔ 1200 پر20%=240، minimum960؛ 980 نہیں۔ cost1000 ہو تو minimum1000۔ تجاوز پر maximum reduction/minimum allowed واضح؛ خاموش clamp نہیں۔
- خرید سے نیچے final sale کسی role حتیٰ کہ owner کو بھی نہیں؛ actual allocated batch cost، no per-sale bypass۔ line/bill discount کے بعد check، پھر فیز3 Extra Discount کے بعد bill-level cost safety بھی۔ ایک profitable line سے دوسری loss-making line کو چھپانا نہیں۔
- permissions/caps/cost صرف UI نہیں، quote/create service پر بھی۔ rounding integer paisa، packs/batches، split payments، loyalty/special-rate interaction، stock/credit locks محفوظ۔
- preview/quote/saved sale/receipt/draft/park/return ایک ہی محفوظ حساب پر۔ data/schema change درکار ہو تو non-destructive migration، defaults اور old-bill compatibility tests۔

### قبولیت/جانچ

Cost200/sale300/10%: profit290، total270؛ mixed normal/manual/line bases، role-independent per-user caps، unauthorized override، limit-bypass attempts، zero/negative profit، pack/fraction/rounding، draft resume اور repeated save۔ test data میں ہی committed sale/return tests۔

## فیز 3 — الگ Extra Discount / Cashier Tolerance

### مالک کی آخری وضاحت — یہی نافذ ہوگی

**بل مکمل بننے کے بعد روپے کی اضافی رعایت۔ کسی product کا rate، quantity، پہلے کی الگ رعایت یا bill-percent دوبارہ نہیں بدلنا۔** یہ item adjustment نہیں اور normal/manual line eligibility سے بند نہیں؛ سب items پہلے adjusted ہوں تب بھی owner کی دی ہوئی Extra Discount اجازت کے اندر چل سکے۔

مثال:

| حساب | روپے |
|---|---:|
| سابق تمام حساب کے بعد بل | 1120 |
| Extra Discount | −20 |
| آخری قابل ادا | 1100 |
| وصولی | 1100 |
| بقایا | 0 |

- الگ field/button سے Extra Discount یا مطلوبہ کم final total داخل کرنا؛ قبل از apply دونوں values واضح۔ صرف کمی، قیمت بڑھانے والی rounding اس درخواست کا حصہ نہیں۔
- مالک ہر شخص کے لیے اجازت اور روپے فی bill cap مقرر کرے؛ 20/30/50 مثالیں ہیں، سب کو automatic50 نہیں۔ بار بار apply سے cap reset یا accumulate bypass نہیں۔
- عام فیصد کی رعایت سے الگ مقرر روپے والی اجازت؛ اس میں line rates/discounts untouched۔ below-cost safeguard اور zero/negative total validation پھر بھی۔
- Receipt/reprint میں اصل calculated total، Extra Discount اور final payable الگ؛ صرف1120 printable payable اور اندر1100 رکھنا نہیں۔ tax نہیں۔
- Discount، cash received، change، due/credit، shift drawer، reports، profit اور audit سب reconcile۔ کم وصولی خود سے Extra Discount نہ بنے؛ معافی نہ ہو تو due۔
- Sale-level original/extra/final values، actor/time محفوظ؛ Park/Draft اور validation میں صحیح بحالی، sale posting transaction میں atomic record۔
- **Product lines rewrite یا Extra Discount کو item price/line discount بنا کر محفوظ نہیں کرنا۔** Returns میں bill-level رعایت کا settlement لازمی دیکھنا تاکہ original paid amount سے زیادہ refund نہ ہو؛ مالک نے مثال کے بعد **B** منتخب کیا: اصل item amount پہلے، پھر final bill کی باقی قابلِ واپسی حد؛560 پھر540، دونوں اکٹھے1100۔ cap آخری درج return line سے کم، وجہ واضح؛ أصل فروخت کی لائنیں نہ بدلیں۔

### قبولیت/جانچ

Allowed1120→1100، denied user، cap exceeded، repeated apply/edit/reset، below-cost refusal، full/partial return consistency، receipt/reprint، partial cash/credit، shift totals اور app reload۔ محفوظ test data، حقیقی shop میں fake bill نہیں۔

## فیز 4 — 15 نکاتی صفحہ وار جائزہ اور مکمل کتاب

ہر موجودہ navigation page/settings کا inventory، متعلقہ View/ViewModel/service/data/permission path کا review، guide lesson سے mapping۔ review evidence/status لکھنا؛ صرف فہرست ہونا PASS نہیں۔ اتنا بڑا review ایک turn میں verify نہ ہوسکے تو اسی فیز کی حقیقی باقی checklist بتانا، final کا جھوٹا دعویٰ نہیں۔

1. **رقم اور rounding:** paisa، packs، quantity، preview/save/receipt، split/cash/change، invalid input۔
2. **رعایت کی ترتیب:** line vs bill exclusivity، extra separate، loyalty/special rate، caps، no hidden double discount۔
3. **Actual cost:** batches/expiry/units، تاریخی لاگت، zero/negative margin، consistent allocation۔
4. **Bills/returns:** محفوظ snapshots، partial/full refund، paid-vs-refunded limits، history unchanged۔
5. **Stock/atomicity:** تمام roles پر sufficient stock، expired/repeated product، transaction rollback، concurrent sale۔
6. **Double execution:** double-click/Enter/F4 repeat، modal/print failure سے duplicate sale/stock/payment نہیں۔
7. **Permissions:** owner-only admin، UI+service enforcement، cost/profit secrecy، direct-call bypass۔
8. **Record access:** customer/user/partner IDs سے unauthorized record/report/attachment، موجودہ cloud/shop boundaries؛ hypothetical multi-tenancy کو ثابت شدہ feature نہ سمجھنا۔
9. **Login/secrets:** PIN/password/reset/session، logs/exports، owner recovery، lockdown escape record۔
10. **Inputs/files:** SQL parameters، imports، photos/paths، zip traversal، malformed files، receipt/HTML escaping۔
11. **Backup/cloud:** isolation جہاں موجود، credentials، sync/export، restore failure/rollback؛ دوسرا program folder الگ database کی ضمانت نہیں۔
12. **Other finance:** customer/supplier credit، mixed supplier payment، expenses، loyalty، reports reconciliation؛ stock-tag label-only۔
13. **Draft/Park:** rates/bases/adjustments restore، stale permissions/stock revalidation، no hidden selected medicine۔
14. **UI/keyboard:** small screen/DPI، scanner focus، accessible controls، fixed checkout، optional panels اور section shortcuts۔
15. **Obsolete/pending/guide:** duplicate feature evidence، whole-feature removal صرف مالک کی batch approval، tests/static/physical statuses الگ۔

واضح محدود bug ملے تو درست کرکے کیا/کیوں/test بتانا؛ policy decision یا بڑی feature removal پر پہلے وضاحت پھر MCQ۔ security/financial correctness کی مطلق ضمانت یا ہر code path run ہونے کا دعویٰ نہیں۔

## گائیڈ، screenshots اور test/rollback

- پڑھنے/print کے لیے: `docs/USER-GUIDE-URDU.html`، offline browser۔
- قابل ترمیم source: `docs/USER-GUIDE-URDU.md`۔
- یہ مکمل منصوبہ: `docs/POS-NEXT-REVIEW-PLAN-URDU.md`۔
- کتاب میں پہلے مختصر option summary، پھر الگ نمبر وار detailed lessons، button کے اصل نام، مثال، expected result، error/واپسی کے قدم۔ ہر page/settings کو source سے ملانا۔
- اصل Windows screenshots نہ ہوں تو fake screenshot نہیں؛ owner images ملیں تو متعلقہ جگہ، ورنہ ترتیب وار واضح متن/tables۔
- verified backup اور واقعی الگ test data/environment کی تصدیق؛ پہلے unposted cart سے preview، save/return tests test data پر۔
- Settings سے bill basis بدل کر future bills کا سابق حساب منتخب کیا جاسکے؛ line reset/Extra Discount remove الگ actions، اجازتوں کے تحت۔ یہ نئی schema والی app سے پرانی binary چلانے یا پرانا backup overwrite کرنے کے برابر نہیں؛ ایسا rollback data loss دے سکتا ہے۔
- ہر فیز کی completion میں: version/files، changes، fixed bugs، tests واقعی executed یا صرف written، static results، Windows/physical pending، owner test steps اور باقی کام۔ installer صرف الگ واضح اجازت پر؛ اس منصوبے سے installer authorized نہیں۔

## ابھی کی آخری حیثیت

بنیادی UI/discount/permission/Extra Discount فیصلے واضح؛ مزید وہی سوال دوبارہ درکار نہیں۔ جزوی return کا سوال پوچھا اور B جواب ملا؛ یہی نافذ ہے، دوبارہ یہی سوال نہیں۔ نئی حقیقی ambiguity پر مثال کے ساتھ پوچھیں۔ v0.78.0 میں فیز1/2/3 source موجود؛ Windows/runtime proof باقی۔ اگلے next پر فیز4 review؛ اسے پہلے سے مکمل نہ سمجھیں۔

### فیز4 کی تازہ پیش رفت — v0.79.0، حصہ1

فیز4 شروع ہے، مکمل نہیں۔ 26 routes، Settings کے8 contents اور36 lessons کا evidence register [یہاں](POS-PHASE4-EVIDENCE.md)؛ مالک کی موجودہ شناخت، راز reset، recovery atomicity اور تصاویر کے محفوظ filenames کے محدود fixes شامل۔ 1325 C# cases صرف لکھے گئے، Windows پر چلنے باقی۔ اگلا حصہ اسی فیز کا direct-service/finance/files/cloud/UI اور مکمل کتاب reconciliation ہے؛ Settings index0 کی shell reachability بھی باقی۔ [اس حصے کی محفوظ آزمائش](POS-PHASE4-TEST-URDU.md)۔

### فیز4 حصہ2 — v0.80.0

Settings identity0/Fields7 کی source درستگی، native fields کا موجودہ active owner اور Doctors/ProductHistory کے explicit profit fields درست۔ جامع audit ابھی جاری،1337 C# cases صرف لکھے؛ [method-wise شواہد](POS-PHASE4-ACCESS-REVIEW.md) اور [اردو محفوظ آزمائش](POS-PHASE4-PART2-URDU.md)۔ اگلی ترجیح actorless ledger/catalog read APIs، cost/profit projections اور باقی permissions/session matrix؛ پھر finance/files/cloud/guide/Windows باقی کام۔

### فیز4 حصہ3 — v0.81.0

Customer/Supplier ledger کے list/account/statement/month/bulk/expired methods میں caller/current active account/module checks اور customer explicit profit masks؛ UI/PDF/WhatsApp/print callers ساتھ بدلے۔1357 C# cases صرف لکھے،69 static checks؛ جامع audit ابھی جاری۔ [شواہد/حدود](POS-PHASE4-LEDGER-REVIEW.md)، [اردو PT-23](POS-PHASE4-PART3-URDU.md)۔ اگلی ترجیح catalog safe/cost results/callers اور باقی cost/profit/session/finance/files/cloud/guide/Windows۔


## فیز4 حصہ7 — تازہ D-110، مکمل rollout ابھی باقی

مالک کے تازہ جواب کے مطابق View Profit اور View Purchase Cost الگ، دونوں پر مشترک main switch اور متعلقہ page/module شرط؛ D-109 management-only پالیسی superseded۔ v0.85.0 میں catalog/History/Reorder/DeadStock/ReportTotals/quote اور product-preparation boundary منتقل۔ **invoice/supplier-ledger/batch/stock-take/expense/audit/workbook/دوسرے exports ابھی باقی؛ everywhere consistency مکمل نہیں**۔1445 C# cases UNRUN،73 static checks PASS؛ [مخصوص trace/باقی راستے](POS-PHASE4-FINANCIAL-VISIBILITY-REVIEW.md)، [PT-27](POS-PHASE4-PART7-URDU.md)۔ اگلا کام منظورشدہ D-110 کا باقی rollout، پھر جامع فیز4؛ دوبارہ checkbox انتخاب نہیں پوچھنا۔
