# باقی کام، GitHub اور test installer — v0.104.0

> **تازہ داخلی مرجع:** پہلے [HANDOFF.md](../HANDOFF.md) پڑھیں؛موجودہ اجازت/برانچ/اگلاکام صرف وہاں سے۔ آئندہ ترتیب [۱۶حصوںکےمنصوبے](REMAINING-16-PORTIONS-URDU.md)،حالت/ثبوت [مخصوص رپورٹ](CURRENT-STATUS-AND-EVIDENCE-URDU.md)،فیصلے [رجسٹر۱۲۴](OWNER-DECISIONS.md#decision-d-124) میں ہیں۔ **نیچےپرانےورژن/دوسریبرانچ/next/UNRUN/ورکفلونہہونےکیعبارتاپنےتاریخیوقتکیہے،موجودہحکمنہیں۔** اصل تاریخ/متن برقرار؛غیرحل شدہ تضاد پر پہلے پوچھیں۔ اس دستاویزی حوالگی سے کوئی نیا حصہ شروع نہیں۔

> **✅ حصہ۵ کے نئے براہِ راست راستوں کی خودکار تصدیق — نسخہ۰٫۱۶۶٫۰:** بارہ الگ ونڈوز/اے فور اعمال،منتخب شناختیں محفوظ،ڈائیلاگ کے بعد تازہ اجازت/ریڈر؛رپورٹ/ہسٹری میں لازمی بیرونی مدت+انتباہ۔ اصل ونڈوز رن۴۶۴۵۴۳۴۴۱۰۶: صفر خرابیاں/۳۲ انتباہات؛۴۲۹۳ کامیاب،صفر ناکام/چھوڑے گئے،۲ منٹ۱۵ سیکنڈ؛الگ۱۱جانچوں والا صفحہ ساز قدم کامیاب۔ ۱۴۱پائتھن/۱۵۶سورس جانچیں،۳۲نئی منفی تبدیلیاں مسترد۔ [اصل ثبوت،فہرست اورحدود](WINDOWS-DIRECT-PRINT-PART5-CONTINUATION-URDU.md)۔ ⏳ اصل بٹن/پرنٹر/ڈرائیور کی عملی قبولیت باقی؛پرانے۳۱۵سروس/ٹیسٹ/SQL اور۲۰۲ڈیسک ٹاپ طریقے اصل؛تھرمل/مالی حساب محفوظ۔ اس قدم کے بعد رک گئے؛حصہ۶/مقدار/انسٹالرنہیں۔


> **⏳ حصہ ۵ کا محدود پہلا قدم — نسخہ ۰٫۱۶۵٫۰؛خودکار جانچ کامیاب:** موجودہ بل/کھاتے کے پیش نظارے میں ونڈوز/اے فور،اجتماعی اے فور کا حقیقی ڈرائیور راستہ،ڈائیلاگ کے بعد تازہ اجازت/دستاویز؛تھرمل اصل۔ حتمی اصل ونڈوز رن۴۶۴۴۹۸۳۲۲۰۷: صفر خرابیاں/۳۲ انتباہات؛۴۲۶۵ کامیاب،صفر ناکام/چھوڑے گئے،۱ منٹ۵۲ سیکنڈ؛الگ۱۱جانچوں والا اصل ونڈوز صفحہ ساز قدم بھی کامیاب۔ ۱۴۰ پائتھن/۱۵۵ سورس جانچیں کامیاب۔ [ثبوت اورکھلی حدود](WINDOWS-PAGE-PRINT-PART5-URDU.md)۔ باقی براہِ راست صفحات اوراصل پرنٹر قبولیت ابھی کھلے؛پورا حصہ۵مکمل نہیں،حصہ۶/انسٹالرشروعنہیں۔ اس محدود قدم کے بعد رک گئے۔


> **✅ حصہ ۴ کی خودکار تصدیق — نسخہ ۰٫۱۶۴٫۰:** کھلی ہسٹری میں موجودہ اجازت/سیشن کے مطابق لاگت،منافع اور مجموعوں کا کیش صاف؛کالم کی بائنڈنگ درست۔ اصل حتمی ونڈوز رن۴۶۴۰۸۶۶۷۰۰۷: صفر خرابیاں/۳۴ انتباہات؛۴۲۴۲ کامیاب،صفر ناکام/چھوڑے گئے،۲ منٹ۲۰ سیکنڈ۔ ۱۳۹ پائتھن،۱۵۴ سورس جانچیں؛۲۷ نئی منفی تبدیلیاں مسترد۔ [اصل لاگ،ابتدائی فکسچر ناکامی اورحدود](PRODUCT-HISTORY-LIVE-MASK-PART4-URDU.md)۔ ⏳ اصل ونڈوز/دوسرے کاؤنٹر کی دستی قبولیت باقی؛دوسرے کاؤنٹر کی جانچ ایک سیکنڈ کے وقفے سے،صفر تاخیر کی ضمانت نہیں۔ پہلے تین حصے،اصل مالی حساب،گائیڈ اورانسٹالر محفوظ؛اس حصے کے بعد رک گئے۔


> **✅ PT-123 — حصہ۳ کی خودکار تصدیق، v0.163.0 Hoya:** بیرونی ڈیٹا الگ،profit/lifetime fields نہیں؛پہلے کا بقایا صرف عدد،منتخب مدت کی مکمل انٹریز/اشیا اورالگ مجموعے،بعد سےآج تک صرف خالص تبدیلی کا عدد۔ ہرaccount/report/historyoutputپر مدت+وارننگ؛singlebillاصل،مدت نہیں۔ اصل Windows run46404867029: صفرخرابیاں/۳۴انتباہات،۴۲۰۳کامیاب/صفرناکام/صفرچھوڑے گئے،۱منٹ۴۱سیکنڈ؛نئے۴۴casesشامل۔ ۱۳۸Python اور۱۵۳staticجانچیں کامیاب۔ [اصل لاگ،ابتدائیcompilerدرستگی اورحدود](EXTERNAL-DOCUMENTS-PART3-URDU.md)۔ ⏳ اصلWindowsUI/پرنٹرعملیقبولیت الگ باقی۔ پہلےدوحصےاورتمامپرانےtests/services/SQL/گائیڈاصل۔ فوری کھلیhistorymaskingاگلاالگکام؛اسحصےکےبعدرکگئے۔


> **✅ PT-122 — صرف حصہ۲ کی خودکار تصدیق:** v0.162.0 Peperomia،منفرد پی ڈی ایف نام،exclusive عارضی فائل اورمکمل بند ہونے کے بعد no-replace حتمی نام۔ اصل Windows run46383370656: صفرخرابیاں/۳۴انتباہات؛۴۱۵۹کامیاب/صفرناکام/صفرچھوڑے گئے،۱منٹ۴۷سیکنڈ۔ ۱۳۶Python جانچیں اور۱۵۲static checks کامیاب۔ [نفاذ،لاگ اورحدود](PDF-UNIQUE-EXPORT-PART2-URDU.md)۔ پہلاcartحصہ قبول،بالکل اصل؛حصہ۳شروعنہیں کیا۔ باہرprofit/lifetime خریداری نہیں،singlebillپرمدت نہیں،کھاتےپرہربارمدت+warning؛مقدارکاقدم۱اورtypeddecimal کی تازہ ہدایات رپورٹ میں درج،ابھینافذ نہیں۔ اس حصے کے بعد رک گئے؛اگلاحصہ خودسےشروعنہ کریں۔


> **⏳ PT-121 — مالک کے دس فیصلوں کا مشترک منصوبہ؛صرف پہلا محدود حصہ:** v0.161.0 Fittonia میں Remove صرف منتخب cart row ہٹاتا ہے؛null/stale/busy/current-access پر انکار،اصل quote اورتمام185 C# testfiles/4131cases/39SQL/81services محفوظ۔ [رائے،ترتیب،باقی سوال اورجانچ](TEN-DECISIONS-PLAN-AND-CART-REMOVE-URDU.md)۔ Guide content/design اصل؛نیا Next/Previous/right-click صرف آئندہ محدود اجازت،ابھی نہیں بنایا۔ ✅ نئی Windows run46375735074 کامیاب:0errors/34warnings،4131PASS/0FAIL/0SKIP؛135Python checks کامیاب۔ ⏳ اصل WPF row-click قبولیت الگ باقی۔ اس حصےکےبعدرکیں،باقیحصےخودسےشروعنہکریں۔


> **✅ PT-120 — نئی اصل Windows Release build/tests کامیاب:** 0 errors/34 warnings؛4131 PASS/0 FAIL/0 SKIP،2m17s؛run46370028069۔ مالک کی گائیڈ قبولیت برقرار؛134 Python scripts بھی کامیاب۔ [نتیجہ،باقی جامع کام اور403 کی وضاحت](COMPLETION-AND-403-CLARIFICATION-URDU.md)۔ Settings endpoint کا403 workflow چلانے کی رکاوٹ نہیں؛⏳ پوری ایپ کی آخری تکمیل/عملی قبولیت اورinstaller ابھی باقی۔


> **✅ PT-119 — مالک نے گائیڈ مکمل آزما کر منظور کر دی؛ مزید گائیڈ تبدیلی نہیں چاہیے۔** v0.160.1 کے 4131/4131 Windows tests بھی PASS ہیں۔ [قبولیت اور ٹیسٹ انسٹالر کی حیثیت](GUIDE-ACCEPTED-INSTALLER-READINESS-URDU.md)۔ ⏳ یہاں Windows/.NET/Inno دستیاب نہیں اور کوئی فعال build workflow نہیں؛ Setup.exe نہیں بنی۔ باقی ایپ کی جانچ اور production launch الگ ہیں۔ صرف documentation بدلی ہے۔


> **✅ PT-118 — مالک کا اصل Windows v0.160.1 Calathea:4131 PASS/0 FAIL/0 SKIP/4131،7m35s؛ALL GREEN۔** [اصل نتیجہ اور باقی حدود](GUIDE-CALATHEA-WINDOWS-VERIFIED-URDU.md)؛چھ پرانی GuidePreference failures اب اس suite میں باقی نہیں،4131 کو UNRUN نہ کہیں۔ ⏳ نئی Desktop/UI theme-switch crash/DPI قبولیت،34 سابق warnings اور binding review الگ باقی؛یہ پورے app/installer کی منظوری نہیں۔ صرف docs؛code/tests/version اصل،نیا feature یاportion6/installer نہیں۔


> **⏳ PT-117 — اصل Windows v0.160.0:4125PASS/6FAIL/4131،7m30s؛Core/Tests/Desktop build کامیاب،34 warnings/0 errors:** چھ failures صرفGuidePreferenceTests،الگ اصلtheme-switch frozen-brush crash؛v0.160.1 Calathea میںIsValid پرJsonIgnore،Read میںexplicit InvalidDataException catch اورguide-local brush replacement/live DynamicResource consumers۔ [وجہ،اصل نتیجہ،محدود اصلاح،rerun](GUIDE-PREFERENCES-WINDOWS-FIX-URDU.md)؛تمام185 testfiles/4131cases/39SQL/81 business services/layout اصل۔ نیاWindows rerun UNRUN،warnings/UI-DPI قبولیت باقی؛نہ نئےfeatures/portion6/installer۔


> **⏳ PT-116 — v0.160.0 Maranta، منظور شدہ guide حصہ2:** «next» پر clickable measured path/دو قطاریں+مزید راستہ،بائیں overlay/pin،article title+outline اسی scroll میں،صرف guide کی PC-local per-login پسند (columns/text/theme/reset)۔ [نفاذ،identity کی حد،Windows قبولیت](GUIDE-APPROVED-PART2-URDU.md)؛183 پرانے testfiles/39SQL/81 business services/اصل guide محفوظ،32 additive public cases،4131 متوقع UNRUN۔ Window1020×740 اصل؛260/sidebar اورheader/DPI fit ابھی Windows پر ناپنا باقی۔ دونوں code حصوں کے بعد رکے؛نہ portion6/durable identity/installer،نہ نیا runtimePASS۔


> **⏳ PT-115 — v0.159.0 Myosotis، منظور شدہ guide حصہ1:** تازہ اجازت کے مطابق صرف compact LTR toolbar، الگ X/label–gap–Home–Back اور بائیں`>>`؛چھ bilingual icon cards،actual desired-width columns/max2 pinned۔ [نفاذ،عبوری فرق،Windows قبولیت](GUIDE-APPROVED-PART1-URDU.md)؛182 پرانے testfiles/39SQL/guide/business source اصل،20 additive public cases،4099 متوقع UNRUN۔ Windows/WPF/DPI measurements باقی؛حصہ2 (clickable path/left sidebar/article/preferences) شروع نہیں،منظوری پر رکے۔ پچھلاWindows4038PASS/21FAIL تاریخی نتیجہ برقرار،نیاPASSنہیں۔


> **⏳ PT-114 — v0.158.4 Lunaria،Startup recovery source blocker:** «next» پر receipt verification میںReadسےRequireEditکےwrite-Txguardکاتضادملا؛صرفMatchesStartupRecoveryمیںTx،generalguard/اصلreceipt/DB-firstmanual+audit/Windowsbest-effort/replaypolicyاصل۔ [وجہ/محدودثبوت/باقی](STARTUP-RECOVERY-TRANSACTION-URDU.md)؛پرانیغلطstaticReadexpectationدرست،نہbypass۔ تمام182C#testfiles/39SQL/StartupService/Database/Desktopاصل،4079casesبرقرارUNRUN۔ اصلWindowsv0.158.1نتیجہ4038PASS/21FAIL/4059ہی؛نئےfixسے20Startupfailuresحلشدہنہیںکہے،Windowsrerun/fullerrorsدرکار۔ Guidegridروکا،نہ6/installer۔

> **⏳ PT-113 — اصل Windows v0.158.1 Primula:4038PASS/21FAIL/0skip/4059،7m50s:** یہنیاactualنتیجہہے،نہfullgreen؛commit/SDK/Desktopproofنہیں۔ GuideاگلاgridقدمروککرصرفProvisionalMoneytestکیgappedfixtureدرست:001–023پھر024–039،اصل4INSERTs/مالیassertionsبرقرار؛productionSQL/runner/startup/guideاصل۔ [وجہ/ثبوت/باقی](PROVISIONAL-MIGRATION-FIXTURE-URDU.md)؛نیاv0.158.3Nerine/4079casesبرقرار،WindowsrerunUNRUN۔ StartupRecovery19+StartupClose1ابھیکھلے؛اگلےboundedreviewکیلئےاصلErrorMessage/stackیاfulltest.logدرکار،نہاندازےسےpolicyfix،نہ6/installer۔

> **⏳ PT-112 / D-123 — v0.158.2 Scilla،guide Step3:** «next» پر sidebar ہر نئی view میں بند،arrow سے zero-reservation overlay،Pin سے260+16 جگہ؛کم width/height پر temporary overlay،جگہ واپس تو Pin بحال،Unpin overlay۔ Search/tree state اصل؛Step1/2 برقرار۔ Shell کی صرف guide-entry focus call بدلی تاکہ hidden search sidebar نہ کھولے؛Docs Loaded بھی visible entry۔ [نفاذ/ثبوت/Windows باقی](GUIDE-REDESIGN-STEP3-URDU.md)؛20 نئے public tests،4079 متوقع **UNRUN**،181 پرانے testfiles/39 migrations/guide content اصل۔ Measured Auto/2/3 grid/preferences/themes/search/resume بعد کےsteps؛نہ WPF/runtime PASS،نہ پرانےfailuresحل،نہ6/installer۔

> **⏳ PT-111 / D-123 — v0.158.1 Primula،guide Step2:** «next» پر چھ homecards برقرار،الگ compact direct-child directory اور مکمل article کے اوپر clickable heading outline سورس میں؛heading jump نیا Back درجہ نہیں۔ Directory کے تمام authored blocks/tables «اس حصے کی مکمل رہنمائی» سے دستیاب،ایک main scroll؛Step1 Back/Esc/directClose/breadcrumb برقرار۔ [نفاذ/جانچ/Windows باقی](GUIDE-REDESIGN-STEP2-URDU.md)؛14 نئے public tests،4059 متوقع **UNRUN**،180 پرانے testfiles/39 migrations/guide content اصل۔ Sidebar overlay/pin،measured grid،preferences/themes/search/resume بعد کے steps؛نہ full WPF/Windows PASS،نہ پرانے failures حل،نہ6/installer۔

> **⏳ PT-110 / D-123 — v0.158.0 Freesia،guide Step1:** مالکنےپورانقشہاورقدم وارcodeمنظورکیا؛ابصرفstructuralBack/Esc،homeسےclose،بڑاگولdirectCloseاورdisplay-onlybreadcrumbسورس میں؛thirdHomebuttonنہیں۔ [حتمیفیصلے/نفاذ/باقی](GUIDE-REDESIGN-STEP1-URDU.md)؛12نئےpublictests،4045متوقع،نیاWindows/WPFUNRUN۔ تمام179پرانےtestfiles/39migrationsاصل۔ چھبڑےحصے،scrollکمکرنا،فیloginlocalpreferencesاورباقیhybrid/overlay/pin/grid/theme/search/resumeآئندہقدموںمیں؛ابھیمکملنہیں۔ نئیصریحguideاجازتپچھلےProvisionalMoneyاگلےکامکیترجیحبدلتیہے،ناکامیاںحلنہیںہوئیں؛6/installerنہیں۔


> **⏳ PT-109 — v0.157.4 Nigella:** صرفCatalogmigrationtestکیgappedlegacyfixtureدرست:001–025پھر026–039؛پہلے031–039بھیچلنےسے039کوunitsنہیںملتاتھا۔ [اصلوجہ/محدودثبوت/حدود](CATALOG-MIGRATION-FIXTURE-URDU.md)؛اصلcompany/link/unitassertionsبرقرار،exactledger/idempotency/integrityاضافی؛39productionmigrations/servicesاصل،4033casesبرقرار۔ Ownerv157.1اصل4009PASS/24FAIL؛نیاWindowsrerunباقی۔ اگلیاجازتپرفقطProvisionalMoneymigrationfailure؛Startup19+Close1کھلے،6/installerنہیں۔


> **⏳ PT-108 — v0.157.3 Ixia:** صرف GuideLibrary opening test کی staleR3expectation کوreviewedR7کیا؛چھroots/date/samplecontentبرقراراورexactIDs/orderاضافی۔ مرکزیguide/nativeJSON/offlinebookاورservice/migrationsاصل؛4033casesبرقرار۔ [اصلثبوت/محدودجانچ/باقی](GUIDE-R7-TEST-EXPECTATION-URDU.md)؛v157.1مالکنتیجہ4009PASS/24FAILہے،v157.2/v157.3Windowsrerunباقی۔ اگلیاجازتپرفقطCatalogmigrationmissingunitsfailure؛Startup19+Close1اورProvisionalmigrationبھیکھلے،6/installerنہیں۔


> **⏳ PT-107 — اصل Windows v0.157.1 نتیجہ:** Core/Tests build ہوئی؛**4009 PASS/24 FAIL/0 SKIP/4033 total،7m37s**،نہUNRUNنہfullgreen۔ v0.157.2 Salvia میں صرف پہلے CustomDefinition Move test کی early revoked-session expectation درست،owner-denial/state/receipt assertions برقرار اور revoked replay coverage اضافی؛service/policy/migrations اصل۔ [اصل24failures/محدوداصلاح/حدود](WINDOWS-V1571-TEST-FAILURES-URDU.md)؛نیاWindowsrerunباقی۔ اگلی اجازت پر صرف GuideLibrary R3/R7 failure؛Startup19+Close1 اورmigration2 کھلے،6/installerنہیں۔


> **⏳ PT-106 — v0.157.1 Lobelia source patch:** مالککااصلv0.157.0Windowsbuild **FAIL:1CS7036/3Corewarnings/30.07s**؛CaptureCountEditکیReadSheetcallمیںلازمیتیسراargumentغائب،ابexplicit`false`۔ [اصلثبوت/اصلاح/حدود](WINDOWS-V1570-BUILD-FAILURE-URDU.md)؛پچھلاsourceauditcompilerنہیںتھااورarityغلطیچھوٹگئی۔ تمام179C#testfiles/4033cases/39migrationsاصل؛148staticاور7نئیin-memorymutationsصرفمحدودثبوت،نیاWindowsbuild/testsUNRUN۔ 3دکھائیwarningsحلنہیںہوئیں؛3418PASSتاریخیثابت،6/installerنہیں۔ اگلاقدمv0.157.1کااصلrerun،نہنیاpolicyسوال۔

> **⏳ PT-105 — StockTake source audit،runtime closure نہیں:** ✅22 public routes/6 observed writers/12 Desktop call-sites کی inventory،37 محدود source assertions؛کوئی نیا bounded-source blocker نہیں ملا۔ [مجموعی audit/باقی](STOCKTAKE-SOURCE-CLOSURE-AUDIT-URDU.md)؛[Windows acceptance checklist](STOCKTAKE-WINDOWS-ACCEPTANCE-URDU.md)۔ v0.157.0/4033 C#/Windows-WPF-printer UNRUN؛9 StockTake files کے305 cases اسیsuiteکاحصہ،PASSنہیں۔ Code/tests/39 migrations/version/guide اصل؛3418 PASS تاریخی ثابت۔ اگلاblocker مالککےcurrentWindowslogs،نہنیاMCQ/جعلیsourcefix؛D-120/A/D-121/A/D-122/Aبرقرار،باقی1تا5کھلے،6/installerنہیں۔

> **⏳ PT-104 — v0.157.0 Cosmos:** StockTake print auth/cost/sheet کی ایک read snapshot،verified-empty-only hint اور pinned local Print read guard سورس میں؛input/stock posting guard اصل۔ ✅147 static،38 نئی lexical mutations/24 نئے Python SQL plans محدود؛⏳26 نئے public C# cases/4033 suite/Windows-WPF-printer UNRUN،3418 PASS تاریخی ثابت۔ [نفاذ/ثبوت/حدود](STOCKTAKE-PRINT-READ-OUTCOME-URDU.md)؛D-120/A،D-121/A،D-122/A اور39 migrations برقرار۔ اگلی اجازت پر صرف StockTake source closure audit/Windows checklist reconciliation،نیاpolicyسوالیا6/installerنہیں۔ نیچے PT-103 کے unimplemented خلا اب تاریخی review ہیں۔

> **⏳ PT-103 — صرف read/print/reset جائزہ:** checked Desktop failure کو verified empty نہیں بناتا،مگر print auth/cost/data کی shared snapshot اور پہلی read failure کے empty hint میں خلا باقی۔ ✅14 current SQL probes +2 الگ DESIGN-ONLY snapshot controls؛[اصل حد/ثبوت/اگلا محدود منصوبہ](STOCKTAKE-READ-PRINT-RESET-REVIEW-URDU.md)۔ Code/tests/39 migrations/version اصل،v0.156.0/4007 C#/Windows UNRUN،3418 PASS تاریخی ثابت۔ اگلی اجازت پر صرف print-snapshot/verified-empty-hint/local-read-guard اصلاح؛D-120/A،D-121/A،D-122/A برقرار،نیاD-123سوالیا6/installerنہیں۔

> **⏳ PT-102 — v0.156.0 Zinnia / D-122-A:** مالک نے A منتخب کیا؛ہر counted ordinary/Found دوا کے لیے current active/stored scope کی whole-set Apply preflight،zero شامل،uncounted/history/math اصل۔ ✅146 static،23 نئی lexical mutations اور166 نئے Python plans صرف محدود ثبوت؛⏳36 نئے public C# cases/4007 suite/Windows UNRUN،3418 PASS تاریخی ثابت۔ [نفاذ/فیصلہ/ثبوت/باقی](STOCKTAKE-SCOPE-APPLY-OUTCOME-URDU.md)؛D-120/A،D-121/A،39 migrations برقرار؛اگلی اجازت پر باقی StockTake sheet/history read/refusal-reset review،6/installer نہیں۔ نیچے PT-101 کا جوابباقی اور اسguardکاunimplemented ہونا اب تاریخی ہے۔

> **⏳ PT-101 — صرف scope/active lifecycle جائزہ:** ✅96محدودcurrentSQLplans؛room/categoryبدلنےسےoldApplytokenنہیںبدلتا،productinactiveپرoldtokenرکتامگرفریشreviewکےبعدApplyممکن۔ [اصلحد/ثبوت/ایکA-Bسوال](STOCKTAKE-SCOPE-ACTIVE-LIFECYCLE-REVIEW-URDU.md)؛D-122ابھیمنتخبنہیں،Aکیcurrentcountedmembershipشرطصرفتجویز۔ Code/version/tests/39migrationsاصل؛v0.155.0/3971C#/WindowsUNRUN،3418PASSتاریخیثابت۔ اگلاعملجواباورنئیاجازتکےبعد؛D-120/AاورD-121/Aبرقرار،6/installerنہیں۔

> **⏳ PT-100 — v0.155.0 Aster:** savedcountedFoundکیany-batch(inactive/zeroبھی)preflight،اصلD-120کےبعداورپہلیpostingwriteسےپہلےsharedApplyمیں؛zeroشامل،uncounted/history/مالیحساباصل۔ ✅145static،19نئیlexicalmutations/56نئےPythonplansمحدود؛⏳28نئےC#cases/3971suite/WindowsWPFUNRUN،3418PASSتاریخیثابت۔ [نفاذ/ثبوت/حدود](STOCKTAKE-FOUND-APPLY-PREFLIGHT-OUTCOME-URDU.md)۔ D-120/A/D-121/A/39migrationsبرقرار؛اگلیاجازتپرscope/active-lifecyclereview،باقی1تا5کھلے،نیاD-122یا6/installerنہیں۔ نیچےPT-99کاunimplementedguardابصرفتاریخیجائزہہے۔

> **⏳ PT-99 — صرف پرانیFound/legacyApplyکاجائزہ:** ✅40محدودcurrent/historical-rowSQLplansاور8الگDESIGNONLYcontrols؛oldinvalidFoundrowکافریشreview/stockguardاسکیeligibilityثابتنہیںکرتا،10+GINTI12=22خطرہباقی۔ [ثبوت/اگلامحدودpreflightمنصوبہ](STOCKTAKE-LEGACY-FOUND-APPLY-REVIEW-URDU.md)۔ Code/tests/39migrations/versionاصل؛v0.154.0/3943C#/WindowsUNRUN،3418PASSتاریخیثابت۔ اگلیاجازتپرcountedFoundکیno-batchwhole-setApplypreflight؛D-120/A/D-121/A/uncountedcontractبرقرار،scope/active-lifecycleالگباقی،نیاD-122یاMCQنہیں؛6/installerنہیں۔

> **⏳ PT-98 — v0.154.0 Dahlia / D-121-A:** مالک نےAمنتخبکیا؛نئیFoundrowsکیلئےsharedno-batch(inactive/zeroبھیمنع)/storedscope/any-sheetpredicate،currentwrite-Txrecheck،checkedsearchfailure≠emptyاورguardedDesktoplistسورس میں۔ ✅144static،40نئیlexicalmutations/68نئےPythonplansصرفمحدودثبوت؛⏳38نئےC#cases/3943suite/WindowsWPFUNRUN،مالککا3418PASSثابت۔ [تفصیل/گزشتہتینcheckpoints/باقی](STOCKTAKE-FOUND-ELIGIBILITY-OUTCOME-URDU.md)۔ D-120/A/39migrations/مالیحساباصل؛پرانیغلط-eligibleFoundrowsخوددرستنہیںہوئیں،اگلیاجازتپرانکیlegacyApplyreview؛باقی1تا5کھلے،6/installerنہیں۔ نیچےPT-97کاجوابباقیابصرفتاریخیہے۔

> **⏳ PT-97 — صرف Found eligibility/legacy جائزہ:** ✅36 محدود extracted-SQL plans؛fresh search سے پہلے آئی batch بھی Found/GINTI بن سکتی ہے،scope اور picker fail-empty کی حدود درج۔ یہ fix یا C#/WPF PASS نہیں۔ [جائزہ،ثبوت اور ایک A/B سوال](STOCKTAKE-FOUND-ELIGIBILITY-REVIEW-URDU.md)؛inactive batch history کے لیے A بالکل no-batch (تجویز)،B no-active-batch؛جواب باقی،D-121 منتخب نہیں۔ Code/tests/39 migrations/version اصل،v0.153.0/3905 UNRUN؛مالک کا3418PASS ثابت۔ اگلا حصہ صرف جواب اور نئی اجازت کے بعد bounded eligibility/read اصلاح؛D-120/A برقرار،باقی1تا5/Windows کھلے،6/installer نہیں۔ نیچے پرانے checkpoints تاریخی ہیں۔

> **⏳ تازہ5.1 — v0.136.0 Comfrey:** CustomFieldOn/OffکاcheckedobservedTx،Owner/entityCASقبلno-op،exactdefensiveentityreceipt؛Update/OnOffکاوہیsharedpersistentguard،pinneddisplayedintent،ackقبلinputconsumption/callbacks،normalblankeditorشامل۔ [PT-78/حدود](CUSTOM-DEFINITION-ACTIVE-OUTCOME-URDU.md)؛[پچھلاUpdate/PT-77](CUSTOM-DEFINITION-UPDATE-OUTCOME-URDU.md)۔24نئےC#cases/3397suiteUNRUN؛128static/37نئیlexical/32PythonSQLplansمحدود،اصلWindows/provider/WPFنہیں۔ CustomAdd/Move،imperativeSettings/registry/StockTakeباقی؛v0.134.0اصلbuildFAIL/CS0411fixکاrerunاور3warningsابھیباقی؛1تا5بندہونےسےپہلے6/installerنہیں۔ نیچےپرانےcheckpointاعداد/pauseاپنےوقتکےتاریخیہیں۔

> **⏳ تازہ اصل build blocker — v0.134.1 Borage source fix:** مالک کےv0.134.0WindowsrunمیںCorecompileFAIL،1CS0411/3warnings،36.79s؛tests/appنہیںچلے۔ Product.UpdateکےobservedTxمیںexplicitobject?اورno-op/finalreturnnullکی3محدوداصلاحات؛[اصلثبوت/وجہ/حدود](WINDOWS-V1340-BUILD-FAILURE-URDU.md)۔126static/3نئیlexicalregressionsمحدود؛3347C#suiteاوراصلWindowsrerunابھیباقی۔ CustomFieldimplementationpaused؛پہلےیہblocker،پھر1تا5باقی؛6/installerنہیں۔ نیچےv0.134.0/docs-onlyاورپرانےنتائجتاریخیہیں۔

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

## تازہ checkpoint — v0.113.0 Dune / حصہ35؛مستقل5/6/7/15/16/23/25

[1–36حیثیت](NUMBERED-WORK-STATUS-URDU.md)،[PT-55](POS-PHASE4-PART35-URDU.md)،[trace](POS-PHASE4-DRAFT-HELD-CURRENT-REVIEW.md)۔136نئےC#cases/2615suiteUNRUN؛currentdraft/heldreaders/writers،Purchasemetadata-vs-costpayload،typeonlydiscardprobe،explicitheldcount،stalelist/timer/modalrecheck/SAVED۔

1. **5/6/7/15/16/21/23:** remainingquickadd/fullPOS/session/preparedoutputcallers،same-role-ID/CAS؛authoredunsavedPOScartنہیںمٹایا۔
2. **24/25:** whole-draftpremark/Create/finalizefaults،heldResumeکےبعدUIreconstruction،stock/expense/recoveryPR/file/actualCOMMIT-I-O/provider/busy/productionjournal/crossprocess/durableidentity۔
3. **26–29/2/4/30–35:** encryptedbackup/restore/newPC/cloud،Windows2615+build/logs/results/fixes/hardware/isolation۔
4. **36:** کامیابgatesکےبعدمجازsingle-doubleclicktestinstaller؛**ابھینہیںبنا،FullPhase4OPEN۔**

36categories،36Nextنہیں؛3–6roundsمشروطاندازہ،deadlineیاupperboundنہیں۔ ہرportiondocs+samebranchcommit/push+actualremoteverify؛اصلshopپرsyntheticpostsنہیں۔ نیچےپرانےcheckpointsتاریخیہیں۔

## تازہ checkpoint — v0.112.0 Shore / حصہ34؛مستقل5/6/7/17/20/23/24/25

[1–36حیثیت](NUMBERED-WORK-STATUS-URDU.md)،[PT-54](POS-PHASE4-PART34-URDU.md)،[trace](POS-PHASE4-QUARANTINE-CURRENT-REVIEW.md)۔79نئےC#cases/2479suiteUNRUN؛Quarantinecurrentread/count/Txstoreddecider،readfailure!=zero،UIcapability/detachedrowguard/consume-before-reload/SAVED۔

1. **5/6/7/15/17/21/23:** باقیdraft-save-open/held/quickadd/fullPOS/session/preparedoutputcallers،same-role-ID/CAS؛Alertscannerseparaterouteunchanged۔
2. **24/25:** باقیstock/expense/recoveryPR/draft/file/actualCOMMIT-I-O/provider/busy/productionjournal/crossprocess/durableidentity؛legacybatch/fallbackedgecasesکیالگجانچ۔
3. **26–29/2/4/30–35:** encryptedbackup/restore/newPC/cloud،Windows2479+build/logs/results/fixes/hardware/isolation۔
4. **36:** کامیابgatesکےبعدمجازsingle-doubleclicktestinstaller؛**ابھینہیںبنا،FullPhase4OPEN۔**

36categories،36Nextنہیں؛3–6roundsمشروطاندازہ،deadlineیاupperboundنہیں۔ ہرportiondocs+samebranchcommit/push+actualremoteverify؛اصلshopپرsyntheticpostsنہیں۔ نیچےپرانےcheckpointsتاریخیہیں۔

## تازہ checkpoint — v0.111.0 Inlet / حصہ33؛مستقل5/6/7/15/17/21/23/24

[1–36حیثیت](NUMBERED-WORK-STATUS-URDU.md)،[PT-53](POS-PHASE4-PART33-URDU.md)،[trace](POS-PHASE4-RECEIPT-CURRENT-REVIEW.md)۔95نئےC#cases/2400suiteUNRUN؛receipt/historycurrentreaders،independentpurpose/modulegrants،Txstoredreprintaudit،Historydeniedpayload/timercleanup۔

1. **5/6/7/15/17/21/23:** باقیquarantine/draft-save-open/held/quickadd/fullPOS/sessioncallers،same-roleID/CAS؛already-openpreview/file/paperrecallنہیں۔
2. **24/25:** باقیstock/expense/recoveryPR/draft/file/actualCOMMIT-I/O/provider/busy/productionjournal/crossprocess/durableidentity۔
3. **26–29/2/4/30–35:** encryptedbackup/restore/newPC/cloud،Windows2400+build/logs/results/fixes/hardware/isolation۔
4. **36:** کامیابgatesکےبعدمجازsingle-doubleclicktestinstaller؛**ابھینہیںبنا،FullPhase4OPEN۔**

36categories،36Nextنہیں؛3–6roundsمشروطاندازہ،deadlineیاupperboundنہیں۔ ہرportiondocs+samebranchcommit/push+actualremoteverify؛اصلshopپرsyntheticpostsنہیں۔ نیچےپرانےcheckpointsتاریخیہیں۔

## تازہ checkpoint — v0.110.0 Sandbar / حصہ32؛مستقل5/6/7/15/17/23

[1–36حیثیت](NUMBERED-WORK-STATUS-URDU.md)،[PT-52](POS-PHASE4-PART32-URDU.md)،[trace](POS-PHASE4-COUNTER-CURRENT-ACCESS-REVIEW.md)۔74نئےC#cases/2305suiteUNRUN؛currentSale/Returnreaders/Txstoredwriter/requiredlookupactors،SaleDraftpremarkاورReturnstaleUI/timer۔ مالیtailsاور165otherCorefilesunchanged۔

1. **5/6/7/15/17/23:** remainingreceipt/history/quarantine/draft-save-open/held/quickadd/fullPOScachedUIاورactualsession/same-roleID/CAS۔ Currentaccountguardمکملauthenticationنہیں۔
2. **24/25:** دیگرstock/expense/recoveryPR/draft/files/realCOMMIT-I/O،provider/busy/productionjournal/crossprocessاورdurablerequestidentity۔
3. **26–29/2/4/30–35:** encryptedbackup/restore/newPC/cloud،Windows2305+build/logs/results/fixes/hardware/isolation۔
4. **36:** gatesکےبعدمجازsingle-doubleclicktestinstaller؛**ابھینہیںبنا،FullPhase4OPEN۔**

36نمبر36Nextنہیں؛3–6roundsمشروط،deadlineنہیں۔ ہرportiondocs+samebranchcommit/push+actualremoteverify؛اصلshopپرsyntheticpostsنہیں،verifiedbackup+الگDB/photos/config۔ نیچےپرانےcheckpointsتاریخیہیں۔

## تازہ checkpoint — v0.109.0 Harbour / حصہ31؛مستقل15/17/19/23–25

[1–36حیثیت](NUMBERED-WORK-STATUS-URDU.md)،[PT-51](POS-PHASE4-PART31-URDU.md)،[trace](POS-PHASE4-COUNTER-POSTING-INTEGRITY-REVIEW.md)۔ Sale/customerReturn55نئےC#cases/2231suiteUNRUN؛acknowledgedcommitSAVED/localresetblock/consumedform/quarantineverdict۔ CoreSaleunknowndrawerابdenyاورsameTxrecheck؛مالیSave-tailاور167otherCorefilesunchanged۔

1. **23–25/15/17/19:** C#execution؛دیگرstock/expense/files،partialrecoveries/PR/returns،draftpremark-finalize-restore/actualCOMMIT-I/O،provider/busy/productionjournal/crossprocess؛durablerequestidentityOPEN۔
2. **5/6/7:** Sale/Returnسمیتremainingcurrent-session/modulecallers،parentworkflows/CAS/cachesاورWindowsfocus/regrant۔
3. **26–29/2/4/30–35:** files/encryptedbackup/restore/newPC/cloud،Windows2231+build/logs/results/fixes/hardware/isolation۔
4. **36:** انgatesکےبعدمجازsingle-doubleclicktestinstaller؛**ابھینہیںبنا،FullPhase4OPEN۔**

36نمبر36Nextنہیں؛3–6roundsمشروط،deadlineنہیں۔ ہرportiondocs+samebranchcommit/push+actualremoteverify؛اصلshopپرsyntheticpostsنہیں،verifiedbackup+الگDB/photos/config۔ نیچےپرانےcheckpointsتاریخیہیں۔

## تازہ checkpoint — v0.108.0 Headland / حصہ30؛مستقل16/18/23–25

[1–36حیثیت](NUMBERED-WORK-STATUS-URDU.md)،[PT-50](POS-PHASE4-PART30-URDU.md)،[trace](POS-PHASE4-STOCK-POSTING-INTEGRITY-REVIEW.md)۔ Purchase/SupplierReturn50نئےC#cases/2176suiteUNRUN؛acknowledgedcommitSAVED/localreentry/postedformcleanupاورloadverdictsourceمکمل۔ Coreمالیpolicyunchanged؛DraftpremarkالگTx،پورےdraftatomicrollbackکادعویٰنہیں۔

1. **23–25:** Sale/customerReturnکےintegratedfault/retry/postcommitflows؛پھرremainingstock/expense/files/draftpremark-finalize-restore/actualCOMMIT-I/O،provider/busy/productionjournal/crossprocess؛durablerequestidentityOPEN۔
2. **5/6/7:** حقیقیsession/CAS/remainingcallers/parentworkflows/cachesاورWindowsregrant/focus۔
3. **26–29/2/4/30–35:** files/encryptedbackup/restore/newPC/cloud،Windows2176+build/logs/results/fixes/hardware/isolation۔
4. **36:** انgatesکےبعدمجازsingle-doubleclicktestinstaller؛**ابھینہیںبنا،FullPhase4OPEN۔**

36نمبر36Nextنہیں؛3–6integratedroundsمشروط،deadlineنہیں۔ ہرportiondocs+samebranchcommit/push+actualremoteverify؛اصلshopپرsyntheticpostsنہیں،verifiedbackup+الگDB/photos/config۔ نیچےپرانےcheckpointsتاریخیہیں۔

## تازہ checkpoint — v0.107.0 Breakwater / حصہ29؛مستقل23/24/25

[1–36حیثیت](NUMBERED-WORK-STATUS-URDU.md)،[PT-49](POS-PHASE4-PART29-URDU.md)،[trace/حدود](POS-PHASE4-LEDGER-POSTING-INTEGRITY-REVIEW.md)۔ Ledger-pairCollect/Pay32C#cases/2126suiteلکھے:statementfault/retry/books/payment/drawer/concurrency؛سبC#UNRUN۔ UIlocalreentry/acknowledgedsuccessSAVEDاورfailedreloadcleanupsourceشامل؛Coreمالی/transactioncodeunchanged۔

1. **23:** اصلC#provider/parallel/busy،productionjournal،cross-process/PCاورCOMMIT-I/Oambiguityباقی۔
2. **24:**32نئےcasesواقعیچلانا،پھرSale/Purchase/Return/stock/payment/audit/file/commitfaultmatrix۔
3. **25:** localUIlatchglobalidempotencyنہیں؛requestidentity/restart/timeout/partialrepeatsاورباقیpostcommitpathsباقی۔
4. **5/6/7:** حقیقیsession/remainingcallers/parentworkflows/CAS/othercachesاورWindowsregrant/focus۔
5. **26–29/2/4/30–35:**files/encryptedbackup/restore/newPC/cloud،Windows2126+build/tests/results/fixes/hardware/isolation۔
6. **36:** انgatesکےبعدمجازsingle-doubleclicktestinstaller؛**ابھینہیںبنا،Phase4OPEN۔**

ہرportiondocs+samebranchcommit/push+actualremoteverify۔36نمبر36Nextنہیں؛مشروطroundestimate deadlineنہیں۔ نیچےکےcheckpointsتاریخی؛اصلshopپرsyntheticpostsنہیں،verifiedbackup+الگDB/photos/configلازم۔

## تازہ checkpoint — v0.106.0 Estuary / حصہ28؛مستقل5/6/7/24/25

[مکمل1–36حیثیت](NUMBERED-WORK-STATUS-URDU.md)،[PT-48](POS-PHASE4-PART28-URDU.md)،[trace](POS-PHASE4-CATALOG-CURRENT-REVIEW.md)۔16catalog/unitwriterscurrentProductsOwner/Manager/storedaudit،read-onlyreaderبرقرار،staleforms/failedlistscleanup،explicitRefresh،SAVED/Brandpartialcommit claritysourceشامل۔49نئےC#cases/2094suiteUNRUN۔

1. **5:** حقیقیsessionbinding/remainingcallers؛storedIDsessionproofنہیں۔
2. **6:** باقیparent/workflow/actorlesslookupcallerreconciliation،versionCAS؛Brandname/linkالگTxہیں۔
3. **7:** Windowsfocus/bindings/timers/regrant/otherdialogs/cache/inlinequickaddrefreshUX۔
4. **23–25:** اگلیintegratedfault/retry/duplicates/concurrencypriority؛C#faulttestsواقعیچلاناباقی۔
5. **26–29:** files/encryptedbackup/restore/newPC/cloudintegration؛**2/4/30–35:**2094+Windowsbuild/tests/results/fixes/hardware/isolation۔
6. **36:** اصلbuild/test/installgatesکےبعدمجازsingle-doubleclicktestinstaller؛**ابھینہیںبنا**۔

Phase4OPEN؛ہرحصہdocs+samebranchcommit/push+actualremoteverify۔36نمبر36Nextنہیں،مشروطroundestimate deadlineنہیں۔ نیچےکےcheckpointsتاریخی؛SupplierBطےہے،اصلshopپرsyntheticpostsنہیں؛verifiedbackup+الگDB/photos/configلازم۔

## تازہ checkpoint — v0.105.0 Harbor / حصہ27؛مستقل نمبر5/6/7

[1–36کیالگالگحیثیت](NUMBERED-WORK-STATUS-URDU.md)،[PT-47](POS-PHASE4-PART27-URDU.md)،[trace/حدود](POS-PHASE4-RECORD-WRITE-CURRENT-REVIEW.md)۔ Customer null-custom-map updateپرcurrentCustomersaccount،Product کےتینwritesمیںstoredProductsmanager/audit،stored-cost patchمیںfreshmain+Cost،pinnedcustomerform/staleproductmodalcleanup/SAVEDsourceشامل۔ Cashierphone/managerlimit،authorednewcost/non-costCorepatch/POSquickcustomer برقرار۔ **36نئےfacts/2045C#casesWindowsUNRUN**؛Python/staticکوruntimePASSنہکہیں۔

1. **5:** باقیcaller/account/sessionreconciliation؛storedIDکوauthenticatedsessionنہکہیں۔
2. **6:** باقیparent/workflow/catalogroutes،versionCASاورactualTxfaults۔
3. **7:** باقیeditors/cache/dialogs،حقیقیWindowsfocus/timers/regrant/failedread/SAVEDثبوت۔
4. **23–25:** integratedfault/retry/duplicates/concurrency؛**26–29:**files/encryptedbackup/restore/newPC/cloud۔
5. **2/4/30–35:**2045+tests/build/results/fixes،Windows/hardware/isolation۔
6. **36:** کامیابWindows/build/test/installgatesکےبعدواحدsendabledouble-clicktestinstaller؛**ابھینہیںبنا**۔

پوریPhase4OPEN؛36نمبر36Nextنہیں،3–6مزیدintegratedroundsمشروطاندازہنہdeadlineنہحد۔ ہرportiondocs+samebranchcommit/push+actualremoteverification۔ نیچےتمامپرانیگنتیاںتاریخیہیں؛SupplierBطےہے،دوبارہسوالنہیں۔ اصلshopپرsyntheticpostsنہیں؛verifiedbackup+الگDB/photos/configلازم۔

## تازہ checkpoint — v0.104.0 Knot / حصہ26؛مستقل نمبر8

[مکمل نمبر وار1–36حیثیت](NUMBERED-WORK-STATUS-URDU.md)،[PT-46](POS-PHASE4-PART26-URDU.md)،[trace/حدود](POS-PHASE4-CUSTOM-MANAGER-CURRENT-REVIEW.md)۔ ManagerمیںcurrentOwnerUI،failedlist/selection/inputsصفائی،selectedpersisteddefinitioncomparison،stableallowedtickاورSAVEDpostcommitreloadfailureشامل۔ **32نئےfacts/کل2009C#casesWindowsUNRUN۔** نمبر8کیlimitedsourceاصلاحہوئی؛Windows/timer/focus،check-use/atomicCAS/othereditorssyncابھیباقی۔ حساب/parentservices/Photo/Native/backup/Blackbox/BookCheckunchanged۔

1. اگلا **5/6/7**: باقیrecord/sessioncallersاورstaleoutputs؛UserIDکوauthenticatedsessionproofنہکہیں۔
2. **23–25**: integratedfault/rollback/retry/duplicates/concurrency؛**26–29**files/encryptedbackup/restore/newPC/cloud۔
3. **2/4/30–35**: اصلWindows2009+tests/build/results/fixes/screens/hardware/isolation۔
4. آخر **36**: مجازواحدsendabledouble-clicktestinstaller؛**ابھینہیںبنا**۔

آئندہ ہرNextپرکامکےوہی مستقلنمبر،sourceمیںکیاہوا،اصلجانچvsUNRUN،اسینمبرکےباقیکاماورnextnumbers/docs/actualcommitpushremoteverificationکیالگتفصیللازم۔36items،36Nextنہیں؛3–6مزیدمربوطroundsمشروطاندازہ،حدیاوعدہنہیں۔ **نیچےتمامپرانےcheckpointsتاریخیہیں؛گنتی/کھلےفیصلے/installerمثالکےلیےموجودہاوپروالیحیثیتدیکھیں۔ SupplierBطےہے،دوبارہسوالنہیں۔**

## تازہ checkpoint — v0.103.0 Turnstone / حصہ25

Custom values کے shared writer میں current actor/stored audit،answers reader میں existing parent،editor کی stale rows/staged file metadata صفائی اور SAVED؛Native metadata کی failed selection صفائی/current definition check/timers۔ **32 نئے facts/کل1977 C# cases Windows UNRUN۔** [PT-45](POS-PHASE4-PART25-URDU.md)،[trace/حدود](POS-PHASE4-CUSTOM-VALUES-CURRENT-REVIEW.md)۔ POS quick-create کی موجودہ caller-owned module policy برقرار؛تمام parent commands/session کی blanket certification نہیں۔ حساب/Photo/backup/Blackbox/BookCheck unchanged۔

1. Custom-definition manager stale UI،باقی parent record create/update/read/session اوردوسرے cached outputs۔
2. Cross-service fault/rollback/retry/concurrency،duplicate saves/file cleanup/collision/powerloss۔
3. Files/cloud،password A/DPAPI/new-PC encrypted restore،interrupted swap/rollback،واقعی الگ DB/photos/config integration۔
4. Windows1977+ tests،Desktop/WPF/timers/keyboard/printer/scanner/camera/screenshots اور نتائج کی fixes۔
5. پھر مجاز واحد sendable double-click test installer،shortcuts/startup/upgrade/uninstall/new-PC جانچ۔ **ابھی installer نہیں بنا۔**

**3–6 مزید مربوط review/result چکر مشروط اندازہ ہے**؛حد یا وعدہ نہیں،findings سے بڑھ سکتا ہے۔ ہرportion docs+sameactivebranchcommit/push+actualremoteverification؛نیچےپرانےcheckpointتاریخیہیں۔

## تازہ checkpoint — v0.102.0 Whimbrel / حصہ24؛کیا باقی ہے؟

PhotoServiceکےcurrentgallery/writers/covers/ownavatar،stalegallery/preview/recordtitleصفائی،freshpath/timer/stagedparentrollback/SAVEDstatusشامل۔ [PT-44](POS-PHASE4-PART24-URDU.md)،[trace/حدود](POS-PHASE4-PHOTO-CURRENT-REVIEW.md)۔ **30نئےfacts/کل1945C#casesWindowsUNRUN۔** Native/customfieldsکےموجودہchecksدیکھنےسےانکیپوریاجازت/sessionreviewمکملنہیںہوا؛اسحصےمیںانکاسورسunchanged۔ حساب/Blackbox/BookCheck/backupformatunchanged۔

1. Native/customfieldvalues،recordcallers،staleeditors/outputsاوراصلsessionidentity؛دوسرےpagesکیcachedcovers/shellavatarبھیباقی۔
2. Cross-servicefault/rollback/retry/concurrency/cache،duplicateactionsاورfilecopy/collision/cleanup/powerloss۔
3. Files/cloud،passwordA/DPAPI/new-PCencryptedrestore،interruptedrestore/rollbackاورالگDB/photos/configintegration۔
4. Windows1945cases،Desktop/WPFbuild،keyboard/timers/camera/viewer/printer/scanner/screenshotsاورنتائجکیfixes۔
5. پھرمجازواحدsendabledouble-clicktestinstaller؛shortcuts/startup/upgrade/uninstall/new-PCجانچ۔ **ابھیinstallerنہیںبنا۔**

**تقریباً3–6مزیدمربوطreview/resultچکر**مشروطاندازہہے،deadline/upperboundنہیں؛findingsسےبڑھسکتا۔ ہرportiondocs+samebranchcommit/push+actualremoteverifyلازم؛نیچےتاریخیcheckpointsہیں۔

## تازہ checkpoint — v0.101.0 Dunlin / حصہ23؛کیا باقی ہے؟

Settingsکیcurrenttransactionalwrites،precisePOS/Backup/Syncdelegation،17runtimequietkeys،fixedsystemstartup،workbookOwnergate،futureCloudkeyauditredactionاورstaleSettings/typedsecretcleanupشامل۔ پرانےauditنہیںبدلے؛حساب/Blackbox/BookCheck/backupformatunchanged۔ [PT-43](POS-PHASE4-PART23-URDU.md)،[trace/حدود](POS-PHASE4-SETTINGS-CURRENT-REVIEW.md)۔ **36نئےfacts؛1915C#cases/WindowsUNRUN۔**

1. اگلاboundedجائزہ:Native/customfields،photo/secret/recordread-write-outputاوراصلsessionidentity؛یہحصہپورےSettings/sessionکاسرٹیفکیٹنہیں۔
2. Cross-servicefault/rollback/retry/concurrency/locking،Settingscachefreshness/ordering،postcommitfailuresاورduplicateactions۔
3. Files/cloud،اصلpasswordA/DPAPI/new-PCencryptedrestore،interruptedrestore/rollbackاورالگDB/photos/configintegration۔
4. اصلWindows1915cases،Desktop/WPFbuild،keyboard/timers/registry/printer/scanner/screenshotsاوراننتائجکیfixes۔
5. پھرمجازواحدsendabledouble-clicktestinstaller؛shortcuts/startup/upgrade/uninstall/new-PCجانچ۔ **ابھیinstallerنہیںبنا۔**

**تقریباً3–6مزیدمربوطreview/resultچکر**مشروطاندازہ،deadline/upperboundنہیں؛findingsسےبڑھسکتا۔ ہرportiondocs+samebranchcommit/push+actualremoteverifyلازم؛نیچےتاریخیcheckpointہیں۔

## تازہ checkpoint — v0.100.0 Sanderling / حصہ22؛کیا باقی ہے؟

Database/permissionconnectionکیsourceاصلاح:اپنیconnectionکاہیtransaction،جاریtransactionسےgrant/revokeکیread؛failedgrantreaddeny،کامیابmissinggrantپرrole-defaultبرقرار۔ Same-instance synchronous serializationپورےپروگرامکیthread/sessioncertificationنہیں۔ [PT-42](POS-PHASE4-PART22-URDU.md)،[trace/حدود](POS-PHASE4-TRANSACTION-PERMISSION-REVIEW.md)۔ **27نئےfacts،1879C#cases/WindowsUNRUN۔** Accounting/Blackbox/BookCheck/SupplierB/backupAunchanged۔

1. باقیSettings/native/custom/photo/secretfields،shell/sessionاورrecordauthorization؛ordinaryCan/MapForمکملsigned-insessionproofنہیں۔
2. Cross-servicefault/rollback/retry/concurrency/locking،duplicatesاورpostcommitfailures؛sharedinstancegateسےcross-instance/processproofنہیںملتا۔ Settingscache/reloadاورreturnedFail-commitsکیحدباقی۔
3. Files/cloud،passwordA/DPAPI/new-PCencryptedrestore،interruptedrestore/rollbackاورواقعیالگDB/photosکیintegration۔
4. اصلWindowsپر1879cases،Desktop/WPFbuild،keyboard/timers/printer/scanner/screenshots؛پھراننتائجکیfixes۔
5. پھرمجازواحدsendabledouble-clicktestinstaller؛shortcuts/startup/upgrade/uninstall/new-PCجانچ۔ **ابھیinstallerنہیںبنا۔**

**تقریباً3–6مزیدمربوطreview/resultچکر**مشروطاندازہ،deadline/upperboundنہیں؛findingsسےبڑھسکتا۔ ہرportiondocs+samebranchcommit/push+actualremoteverifyلازم؛نیچےتاریخیcheckpointہیں۔

## تازہ checkpoint — v0.99.0 Curlew / حصہ21؛کیا باقی ہے؟

گلہکےcurrentCashreads،Open/ClosetransactionاورHandovercurrentactor/recipient،unknown-vs-closed،staleUI/outputsکےsourceراستےبدلے؛13accountingSQLunchanged۔ [PT-41](POS-PHASE4-PART21-URDU.md)،[trace/حدود](POS-PHASE4-SHIFT-CURRENT-REVIEW.md)۔ **1852C#cases/WindowsUNRUN؛88static،16syntheticSQLprobes،19source mutationsruntimeنہیں۔**

1. **اگلیsourceترجیح:** sharedDatabase._transactionاورPermissionServiceکےدوسرےconnectionکابرتاؤباقیtransactionalservicesمیں؛گلہsameconnectionاستعمالکرتاہےمگرglobalhazardابھینہیںحل/executeہوا۔
2. باقیSettings/native/custom/photo/secretfields،shell/session/recordauthorizationاورcross-servicefault/rollback/retry/concurrency۔
3. Files/cloud،originalpasswordA/DPAPI/new-PCbackuprestore،interruptedrestore/rollbackاورواقعیالگDB/photosکیintegration۔
4. اصلWindowsپرتمام1852cases،Desktop/WPFbuild،keyboard/timers/printer/scanner/screenshotsاوراننتائجکیfixes۔
5. پھرauthorizedواحدsendabledouble-clicktestinstaller،shortcuts/startup/upgrade/uninstall/new-PCverification؛**ابھیexeinstallerنہیںبنا۔**

**تقریباً3–6مزیدمربوطreview/resultچکر** مشروطاندازہ،deadline/upperboundنہیں؛connection/Windowsنتائجسےبڑھسکتا۔ Version0.99productionreadyنہیں۔ Blackbox/BookCheckD-115سےآگےنہیںکھولا۔ ہرportiondocs+samebranchcommit/push/actualremoteverifyلازم۔ نیچےکےcheckpointsتاریخیہیں۔

## تازہ checkpoint — v0.98.0 Godwit / حصہ20

Parenttabsابcurrentown-modulevisibility/detach/fallback،fullstaffrostercurrentOwner-only،گلہکےلیےالگcurrentCashactive-personpicker؛stalesettingsstaffselection/permissions/pricing/secretsصاف،allowedformsبرقرار۔ [PT-40](POS-PHASE4-PART20-URDU.md)،[trace](POS-PHASE4-PARENT-ROSTER-REVIEW.md)۔ **1817C#cases/WindowsUNRUN؛87static،15syntheticSQLprobes،17source mutationsruntimeنہیں۔** اگلاموزوںباقیراستہگلہکےmonetaryreads/Open-Close-Handoverfault/atomicity،پھرfullSettings/session/record/concurrency/files/cloud/restore/Windows۔ Blackbox/BookCheckD-115سےآگےنہیںکھولا۔ **تقریباً3–6مزیدمربوطreview/resultچکر** مشروط،deadline/upperboundنہیں؛Windowsنتائجسےبڑھسکتا۔ Single double-click test installer مجازمگرSDK/Windows/Inno/build/test/isolatedrestore/packagingثبوتابھیباقی؛installerنہیںبنا۔ ہرportiondocs+samebranchcommit/push/actualremoteverifyلازم۔ نیچےcheckpointتاریخیہیں۔

## تازہ checkpoint — v0.97.0 Lapwing / حصہ19

Recovery/ماہانہ report کے current module reads،fresh copy،failed read پرstale labels/selection/last-slip cleanup اورactiveviewchecksشامل؛حساب/taxsettingsunchanged۔ [PT-39](POS-PHASE4-PART19-URDU.md)،[trace](POS-PHASE4-RECOVERY-MONTHLY-REVIEW.md)۔ **1789C#cases/WindowsUNRUN؛86static،14syntheticSQLprobes،15source mutationsruntimeنہیں۔** اگلی ترجیح parent/container/admin navigation اورsession/record/fault/concurrency،پھرfiles/cloud/Windows/installerگنجائش؛Blackbox/BookCheckکوD-115سےآگےنہیںکھولا۔ **تقریباً3–6مزیدمربوطreview/resultچکر** مشروط اندازہ،deadline/upperboundنہیں۔ Single double-click test installer مجاز مگرابھیSDK/Windows/Inno/build/test/isolatedrestore/packagingثبوتنہیں؛exeنہیںبنا۔ ہرportiondocs+samebranchcommit/push/actualremoteverificationلازم۔ نیچےکی checkpointentries تاریخی ہیں۔

## حصہ18 کے بعد موجودہ ترجیح

Customercollection/repSaveمیںاندرTxcurrentactor؛Doctor/lifetimeprofitcurrentCustomers+Profit/main،repProducts؛freshprofile/receipt،staleUIcleanupاورtimersشامل۔ [PT-38](POS-PHASE4-PART18-URDU.md)،[trace](POS-PHASE4-CUSTOMER-CURRENT-REVIEW.md)۔ **1765C#cases/WindowsUNRUN؛85static،13syntheticSQLprobes،13mutationsruntimeنہیں۔** Blackbox/Audit/BookCheckنہیںبدلے؛D-115کےمطابقنئیBookCheckmaskingشروعنہیںکی۔ باقیoutputs/Tax/parentadmin/session/record/fault/concurrency/files/cloudاورWindowsPT-35تا38/installerکھلےہیں۔ اندازہ **3–6مزیدمربوطreview/resultچکر**،نتائجسےبڑھسکتا؛وعدہنہیں۔ اسLinuxمیںSDK/WPF/Innoنہیں،installerابھینہیںبنا۔ ہرportiondocs+samebranchcommit/push/remoteverificationلازم۔ نیچےکیترجیحاتتاریخیہیں۔

## تازہ چھوٹا patch — D-115

آپکیہدایتپرصرفBlackboxmenuvisibility:Audit+Cost+Profit+mainON۔ [Scope/حدود](BLACK-BOX-MENU-VISIBILITY.md)۔ BookCheck/Auditinternalsنہیںبدلے؛fullPhase4،باقیreviewاورWindows/installerابھیopen۔1741C#casesUNRUN؛permission/mainتبدیلیکےبعدنیاsign-inmenuبناتاہے،فوریrebuildنہیں۔ حصہ17کےباقی3–6integratedroundsکااندازہاسچھوٹےpatchسےcompletionوعدہنہیںبنتا۔

## حصہ17 کے بعد موجودہ ترجیح

SupplierکےلیےآپکاBاستثناابsourceمیںشامل:account/paid/payable/statement/Pay/SRمالیرقمCost/mainOFFکےباوجود،inferenceقبول؛directitem/batch/traycostالگCost+main۔ Quantity-onlySR,currenttransactionalactor,staleUIcleanupاورfreshprofilesharing۔ [PT-37](POS-PHASE4-PART17-URDU.md)،[trace](POS-PHASE4-SUPPLIER-ACCOUNTING-REVIEW.md)۔ **1740C#cases/WindowsUNRUN**؛84static،12memorySQLprobes،13mutationsruntimeنہیں۔ WindowsPT-35/36/37،باقیoutputs/BookCheck/session/record/fault/concurrency/files/cloudاورinstallerباقی۔ اندازہ **3–6 مزید مربوطreview/resultچکر**،نتائجسےبڑھسکتا؛وعدہنہیں۔ TestinstallerکیاجازتہےمگرLinuxمیںWPF/Innoنہیں؛installerابھینہیںبنا۔ ہرportiondocs+samebranchcommit/push+remoteverificationلازم۔ نیچےکیترجیحاتتاریخیہیں۔

## تاریخی حصہ16 کے بعد ترجیح

Stock Minus میں current reader،الگ Cost/main valuation/total masks،raw Audit note کے لیے دونوں مالی grants/main،اور transaction کے اندر موجودہ reviewer check شامل ہے۔ اصل stock/episode/valuation SQL نہیں بدلا۔ [PT-36](POS-PHASE4-PART16-URDU.md)،[trace/حدود](POS-PHASE4-STOCK-MINUS-REVIEW.md)۔ **1716 C# cases اورWindows UNRUN**؛83 static/11 SQLite probes runtime نہیں۔ اگلی اہم عملی gates PT-36 اورPT-35 کے الگ Windows tests/DPAPI/new-PC restore ہیں۔ باقی financial outputs،Supplier policy،session/record/stale objects،fault/concurrency/files/cloud اورinstaller کھلے ہیں۔ اندازہ **3–6 مربوط review/result چکر**،نتائج سے بڑھ سکتا ہے؛وعدہ نہیں۔ Board51/57 audit فیصد نہیں؛ذیل کے حصوں کے اندازے تاریخی ہیں۔

## تاریخی حصہ15 کے بعد ترجیح

Password backup کا coherent source راستہ شامل:manual/auto/full safety/rollback/current-user DPAPI/اصلpasswordrestore/Owner-onlylegacy۔ [PT-35](POS-PHASE4-PART15-URDU.md)،[حدود/evidence](POS-PHASE4-ENCRYPTED-BACKUP-REVIEW.md)۔ **Windows1692C#cases،DPAPI/ACL،حقیقیnew-PCrestore/faultmatrix UNRUN**؛82static اورPythonmodel runtimeنہیں۔ Installerنہیںبنا۔ اگلیاہمgateواقعیالگWindowsVMمیںencryptedbackup+restoreہے؛اسکےبغیرپرانےbackupsنہdeleteکریں۔ باقیاندازہتقریباً **3–7 مربوط review/result چکر**؛Supplierpolicy/session/StockMinus/otheroutputs/fault/files/cloud/fullPhase4کھلےہیں۔ موجودہ feature board **51 done/6 partial** ہے: F-36 کی نئی security extension کو Windows/PT-35 کے لیے دوبارہ partial رکھا،feature حذف نہیں ہوا۔ یہ audit فیصد نہیں۔ ذیل کے حصہ14 اور پرانے اندازے تاریخی ہیں۔

## تاریخی حصہ14 کے بعد باقی کام

Explicit owner-default bulk gate اورAuditmetadata/search boundary source میں شامل؛editableproduct/mixedfileمکملمالیاجازتکےبغیرانکار،چارCSVdoorsپرbulkgate۔ [PT-34](POS-PHASE4-PART14-URDU.md)،[trace](POS-PHASE4-BULK-AUDIT-REVIEW.md)۔ **اب فوری اگلا کام:آپ کا منتخب A password backup**—setup،protectedautomaticcredentials،authenticatedencryptedpackage،restore/safety/rollbackاورlegacyrecoveryایکساتھ۔ [منظورشدہcontract](SECURE-BACKUP-PASSWORD-PLAN.md)؛**موجودہZIP/DBbackupsابھیencryptedنہیں**۔

1641C#cases **UNRUN**؛81static checks اور10isolatedSQLiteprobes PASS،runtimeنہیں۔ نئےbackupscopeکےساتھباقیاندازہ **4–8 مربوطچکر**،Windows/faultنتائجپربڑھسکتاہے؛گارنٹی/upperlimitنہیں۔ Supplierpaid/payable/PaySRفیصلہ،StockMinus/باقیoutputs/session/fault/files/cloud/Windowsبھیopen۔

## گزشتہ مکمل اشاعت

حصہ13 v0.91.0 commit `f17e2dd5e93c1160134c0b01a1603a1839d443d3` اسی branch پر کامیابی سے push ہوا؛remoteexactSHA/cleantreeverifyہوئے۔ حصہ14کےلیےبھیآخرمیںاصلcommit/push/remoteverificationلازم؛یہparagraphخوداشاعتکاثبوتنہیں۔

## گزشتہ v0.87 GitHub اشاعت

تمام جمع شدہ source/docs تبدیلیاں commit `f36a349` میں محفوظ؛ پہلے سے remote پر موجود history کو برقرار رکھتے ہوئے merge `ce1e543` اسی branch `arena/b4b7bf7b-area11a` پر **کامیابی سے push ہوا**۔ Force-push نہیں کیا؛merge کا source tree وہی جانچا ہوا v0.87 snapshot ہے۔ اب اسی branch سے source لیا جاسکتا ہے؛`main` میں merge یا installer release کا دعویٰ نہیں۔ ہر آئندہ مرحلے میں docs+commit+push لازمی ہدایت D-112 میں درج ہے۔

**گزشتہ publication کے checks:**76 static PASS؛پانچ isolated SQLite probes PASS؛guide کے36 lessons کی exact MD/HTML parity،نئے plan کے local links اور staged diff/hygiene checks PASS۔اس وقت1493 C# cases / Windows build / installer runtime UNRUN تھے۔

**تاریخ:2026-11-10۔** یہ موجودہ source/evidence کی صورت حال ہے؛ مکمل audit یا Windows منظوری نہیں۔ مالک کی نئی ہدایت: ہر مرحلے میں دستاویزات اپڈیٹ اور اسی Arena branch پر commit/push بھی لازم؛ کامیابی صرف اصل Git نتیجے کے بعد کہیں۔ Installer بنانے کی اجازت اب test کے لیے مل گئی ہے؛ اس کا مطلب production منظوری نہیں۔

## تاریخی v0.92 منصوبہ — نیچے کی پرانی گنتی موجودہ حیثیت نہیں

Feature board میں57 میں52 done/5 in progress ہے، لیکن یہ **audit کی90% تکمیل نہیں**۔ بڑے features بنے ہوئے ہیں؛ہر permission route،fault اور Windows action کی تصدیق الگ باقی ہے۔ صاف قابل عمل تخمینہ: **3–6 مزید مربوط code-review مرحلے +1–2 Windows result/fix چکر،یعنی تقریباً4–8 مرتبہ**۔ یہ وعدہ یا upper limit نہیں؛runtime failures یا نئے فیصلے سے بڑھ سکتا ہے۔ باریک غیرضروری حصوں کی بجائے مربوط bounded کام ایک ساتھ کریں؛ہر مرحلے میں باقی فہرست کم/اپڈیٹ کریں۔

| کام کا گروپ (لازماً الگ چکر نہیں) | باقی کام | تکمیل کا مطلوبہ ثبوت |
|---|---|---|
|1–2| Password backup integration اور باقی مالی rollout: دیگر outputs/StockMinus؛raw amounts/aggregates کی inference |page+Cost/main rule،masked0 کو اصلی خرید نہ بنانا،نئے tests اور واضح trace |
|3|Supplier عام paid/payable،Pay/SR،statement/WhatsApp/export پالیسی؛Reports/workbook/audit/دیگر exports کا باقی مالی دائرہ |نیچے والا کھلا فیصلہ،پھرایک ہی approved rule کی route-to-output مطابقت؛ممکن ہے ایک سے زائد مرحلے لگیں |
|4|موجودہ session/account/role/record-ID،stale objects،permission read failure،draft/Park/repost |مجاز identity/target کی جانچ،revocation limits اور regression matrix؛local User object کو authenticated session نہ سمجھنا |
|5–6|پیسے/stock/returns/split/loyalty/expense cross-page reconciliation؛duplicates،parallel requests،audit failure/rollback |actual batch floor،Extra sale-only،B560/540 برقرار؛isolated execution/fault evidence |
|7|imports/workbook/formula/HTML/archive/image bounds؛backup/restore failure drill؛cloud data/credential/isolation |حدود،rollback/data preservation،صرف الگ test storage/remote fixture؛اصل دکان کا data نہیں |
|8–9|26routes،8Settings حصے،36guide lessons کا مکمل action reconciliation؛native keys/DPI/scanner/printer؛installer/upgrade/uninstall |جہاں واقعی Windows/hardware لازم وہاں اصل نتیجہ،نہ static کو runtimePASS کہیں؛obsolete removal صرف owner approval |
|الگ1–2 Windows چکر|1641موجودہ tests،Desktop build،محفوظ test installation،حقیقی screenshots/logs اور اصلاح/retest |نئے build کا اصل سبز نتیجہ؛v0.80کے1333PASS/4FAIL کو نئے result کا بدل نہ سمجھیں |

جدول کام کے بڑے حصے دکھاتا ہے،لازماً اتنے الگ “next” نہیں۔ متعلقہ چھوٹے audits ایک ساتھ ہوسکتے ہیں؛fault/Windows میں نئی خرابی ملے تو مزید چکر لگیں گے۔ یہ صرف cost چھپانا نہیں،منظورشدہ Phase4 کی15-dimensional جانچ بھی ہے۔

### تاریخی Supplier سوال — اب حل شدہ،دوبارہ نہ پوچھیں

یہ جگہ پہلےSupplieraccount/Pay/SRpolicyکاopenسوالتھی۔ بعدمیںمالکنے **exceptionB** منظورکیا،حصہ17/D-114میںsourceشامل:Suppliersکیجائزاجازتسےaccountingamounts/Pay/SRبرقرار،directitem/batchcostالگCost+main۔ [PT-37](POS-PHASE4-PART17-URDU.md)۔ **موجودہکاماسفیصلےکیexecution/reconciliationہے،نیاMCQنہیں۔**

## ابھی کون سے checks کیے جاسکتے ہیں؟

- Repository source/static guard، C# grammar/member resolution، version/runner alignment، generated rules/checklist، guide MD/HTML parity، links اور diff whitespace۔
- دس synthetic in-memory SQLite probes:audit-metadata، purchase-preparation،expense-visibility،stock-valuation،batch-read،purchase-read،permission-inspector،BookCheck-snapshot،Extra،time-correction۔ یہ اصل shop DB نہیں کھولتے۔
- انہیں .NET build/xUnit/WPF/printer/security PASS نہ کہیں۔1641 C# cases یہاں ابھی UNRUN ہیں۔ پرانے Windows کے چاروں failures کی شناخت/source fix ہوچکی؛ نئے runtime نتیجے کا انتظار ہے۔

## Test installer ابھی کیوں نہیں دیا گیا؟

اس Linux workspace میں `dotnet`، Windows/WPF اور Inno Setup/ISCC نہیں۔ Repository میں `.github/workflows` فعال نہیں؛ Actions runs بھی0 ملے۔ GitHub Actions permissions endpoint نے403 دیا؛ اس سے عام git push کی ناکامی اخذ نہیں کی، نہ settings بدلنے کا دعویٰ۔ `tools/ci/build.yml` اب Windows build/test اور اختیاری installer artifact کی template ہے، فعال/چلایا ہوا workflow نہیں۔ اسے فعال کرنے کے لیے GitHub integration کو workflow-write اجازت درکار ہوسکتی ہے؛ credentials chat میں کبھی نہ دیں۔

**ابھی کوئی installer.exe بنایا، Windows پر چلایا یا release upload نہیں کیا گیا۔** Unsigned test installer پر Windows SmartScreen warning آسکتی ہے۔ Source میں کھلے permission راستوں اور نئے Windows run کی عدم موجودگی کی وجہ سے production استعمال منظور نہیں؛ الگ VM/spare PC پر testing ہی scope ہے۔

## Windows پر ایک فائل والا installer بنانے کا موجودہ راستہ

1. اسی updated branch کا source لیں؛ Windows10 x64 build1809 یا جدید، .NET10 SDK اور Inno Setup6 چاہیے۔ پہلے اپنے پرانے Windows log کی copy بچائیں۔
2. `tools\RUN-TESTS.cmd` چلائیں؛1641 موجودہ cases کا اصل result/log دیکھیں۔ پھر `dotnet build Area11.sln -c Release` سے Desktop بھی بنائیں؛ صرف Core/Tests build، WPF کا ثبوت نہیں۔ Failure آئے تو اگلے قدم کو مؤخر کریں۔
3. کامیاب Windows build/tests کے بعد `tools\MAKE-SETUP.cmd` double-click۔ یہ self-contained win-x64 program اور Inno Setup سے ایک فائل `dist\Area11-Setup-v0.92.0.exe` بناتا ہے؛ یہ **متوقع output** ہے، یہاں موجود file کا دعویٰ نہیں۔ یہ local script خود tests نہیں چلاتی، قدم2 الگ ضروری ہے۔
4. Test install صرف ایسی الگ Windows VM/spare PC میں کریں جس پر shop database نہ ہو۔ Installer `C:\Program Files\Area11`، machine-wide autostart/shortcuts اور `C:\ProgramData\Area11` استعمال کرتا ہے۔ اسی PC پر صرف دوسرا exe/install folder **الگ data نہیں**۔ پہلی app startup database کھول/migrate کرسکتی ہے؛ “installer میں DB نہیں” کا مطلب live DB بےاثر رہنا نہیں۔
5. اپنے اصل shop PC پر استعمال سے پہلے verified backup + restore proof،1641 tests، permissions/PT34 اور UI/hardware checks چاہیے۔ Upgrade/uninstall کے data-preservation دعوے کو بھی الگ test میں ثابت کریں۔
6. English setup، desktop/Start shortcut، login version0.92.0، autostart ON/setting OFF، single instance، app icon اور receipt logo کا الگ ہونا ملائیں۔ Focus safety/PT checks بھی اصل Windows پر۔

[جامع ثبوت](POS-PHASE4-EVIDENCE.md) — [تازہ PT34](POS-PHASE4-PART14-URDU.md) — [اصل Windows v0.80 failure trace](WINDOWS-V080-TEST-REPORT-REVIEW.md)۔
