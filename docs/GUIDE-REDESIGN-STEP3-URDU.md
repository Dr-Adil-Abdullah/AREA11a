# PT-112 — گائیڈ کا تیسرا محدود قدم: بند sidebar، overlay، Pin

> **تازہ PT-113:** مالککااصلv0.158.1نتیجہ **4038PASS/21FAIL/4059**؛[ProvisionalMoneyfixtureکیالگاصلاح/ثبوت/باقی](PROVISIONAL-MIGRATION-FIXTURE-URDU.md)۔ Guideاگلاgridقدمروکا،موجودStep1–3اصل؛نیچےاسپرانےcheckpointکےUNRUN/اگلےکامکےجملےتاریخیہیں،نہنئیexecutionکیحیثیت۔

**v0.158.2 Scilla — 2026-11-10؛ D-123 کے تحت مالک کے اگلے «next» پر۔**

## اس قدم میں سورس کی تبدیلی

- ہر **نئی GuideView** اپنی نئی `GuideSidebar` state رکھتی ہے: شروع میں بند،کوئی saved/global Pin نہیں۔ Dashboard سے دوبارہ کھولنے پر نئی home view اور بند sidebar؛contextual Docs کی پہلے سے منظور شدہ direct-topic opening برقرار۔ پہلے سے کھلی Docs window کو دوسرے موضوع پر لانا اسی session کا حصہ ہے،نئی window نہیں۔
- Header کا **«◀ فہرست» تیر** sidebar کو اسی guide body کے اوپر کھولتا ہے۔ بند/overlay میں sidebar اور gap columns دونوں صفر؛main grid کا column اور دو columns والا موجودہ home layout نہیں بدلتے۔ الگ Popup/window یا business navigation نہیں۔ Toggle header میں overlay کے باہر رہتا ہے؛Back/Close بھی اپنی جگہ۔
- **Pin** اور جگہ کافی ہو تو sidebar کے لیے **260 WPF units +16 gap**؛باقی content اپنی جگہ میں reflow کرتا ہے۔ **Unpin سے overlay**،نہguide بند،نہhome reset۔ اس checkpoint میں RootGrid پہلے کی طرح دو columns ہے،اس لیے Pin میں دو سے زیادہ نہیں؛بعد میں Auto/2/3 الگ مرحلہ ہے۔
- ابتدائی safe pin budget: اصل `GuideBody.ActualWidth >= 820` اور `ActualHeight >= 240`؛یعنی sidebar/gap کے بعدکم ازکم544 چوڑائی کا content budget۔ کم جگہ میں **عارضی overlay**،صارف کا Pin intent اسی کھلی view میں برقرار،جگہ واپس ملنے پر Pin بحال۔ Mode کا مختصر پیغام صاف بتاتا ہے کہ Pin ابھی effective نہیں۔ یہ اعداد **card/font/content کی مکمل measurement نہیں**؛measured grid مرحلہ باقی ہے۔ Outer window یا screen pixels کے بجائے guide body کے WPF units استعمال ہوتے ہیں۔
- Overlay کی چوڑائی دستیاب body سے زیادہ نہیں؛negative/NaN/infinity dimensions صفر محفوظ budget بنتے ہیں،exception/negative allocation نہیں۔ Body اپنے bounds میں clip ہے۔ انتہائی چھوٹی جگہ پر متن چھوٹا نہیں کیا؛قابلِ استعمال tiny-window/RTL/font fallback کی Windows آزمائش پھر بھی باقی ہے۔
- Overlay کے نیچے dismiss layer ہے: اس پر click صرف sidebar چھپاتا ہے اورclick consume کرتا ہے،نیچے card/form activate نہیں ہوتا۔ Covered main guide controls عارضی disabled،تاکہTab/Enter چھپے controls کو activate نہ کریں۔ Sidebar چھپانے یا main کو disable کرنے سے پہلے فوکس visible toggle پر منتقل کرنے کی درخواست۔ Guide header کے Back/Close تک رسائی برقرار۔
- Toggle کھولنے پر search پر فوکس؛data failure میں disabled search کے بجائے Pin پر۔ Header toggle اور Pin کا موٹا focus stroke بٹن کے اوپر paint ہوتا ہے،اس کی layout size بدل کر grid نہیں ہلاتا۔ Closing sidebar Pin intent صاف کرتا ہے؛اگلی arrow press ہمیشہ overlay ہے۔
- Search query،results،native tree/selection/ancestor expansion اورcurrent article resize/Pin/toggle پر **دوبارہ نہیں بنتے**۔ Search arrows سے selection بدلنے پر sidebar خود بند نہیں ہوتی؛صارف toggle یاباہرclick سے بند کرکےپڑھ سکتا ہے۔ اس سے existing native search selection/editing برقرار ہے۔ Escape کو sidebar-dismiss نہیں بنایا: **Esc اب بھی structural Back** ہے۔

## Opening focus میں لازمی محدود اصلاح

پہلے Shell کھلتے ہی `FocusSearch()` بلاتا تھا؛اب search بند sidebar میں ہے۔ صرف وہ guide-only call `FocusEntry()` ہوئی جو visible header toggle پر فوکس کرتی ہے،sidebar نہیں کھولتی۔ Separate GuideWindow کے Loaded پر بھی یہی entry focus۔ Shell کی کاروباری navigation،original typed-form/focus restoration،close/security handlers اورGuideContext بےتبدیلی؛یہ نیا business command نہیں۔ Native-guide checker کی اسی intentional focus expectation کو نئے closed-entry contract سےبدلا؛باقی checks اصل۔

## پچھلے دونوں steps کی حفاظت

- Back/Esc/Backspace ایک structural parent،homeسےclose؛بڑا گول×فوریclose،breadcrumbصرفمتن،تیسراHome/Returncontrolنہیں۔ Sidebar/Pin عامguide-controlsہیں،نئےnavigationدرجےنہیں۔
- چھ homecards،compact direct-child directories،پورا directory authored body/disclosure،مکمل article/heading outline/relatedlinks ایک reading scroll؛`GuidePage` اور`GuideNavigation` اصل۔
- `ApplySidebarLayout` میں نہ`ShowTopic`/`ShowHome`،نہdocument/children/search clear،نہbusiness I/O۔ کھلے article کا متن صرف جگہ کے مطابق reflow ہوسکتا ہے؛اس checkpoint میں manual scroll-position/focus-on-grid-reflow persistence کا نیا دعویٰ نہیں۔
- تمام **181 پرانے C# test files**،39 production migrations،services/ViewModels،guide source/native JSON/offline book،GuideLibrary/GuidePage/GuideNavigation،GuideContext،Dashboard،GuideWindow.xaml اورShellWindow.xaml اصل۔ ShellWindow.xaml.cs میںصرفguide-focuscall،GuideWindow.xaml.cs میںصرفentry-focusLoadedhook؛business rules اصل۔ GuideR7/date/96topics نہیں بدلے۔

## جانچ اور حدود

- **20 اضافی public C# Facts**:closeddefaults،no reservation،arrowoverlay،close/toggle،closedPinرفض،260+16،exact width/height boundaries،narrow/short fallback،restoreintent،Unpin،hide/reopen،independentviews،invaliddimensions،tinywidth clamp اورrepeatedmeasurement۔ اب **4079 متوقع cases**،نئے20اورپوراsuite **UNRUN**۔
- `check_guide_sidebar.py`: **41** boundedsource/XML assertions؛per-viewstate،zeroreservationoverlay،samehost/z-order،bothbodydimensions،nativecontrols،safe focus،no hiddenactivation،no content rebuildاورclosedentryhosts۔
- `check_guide_sidebar_source_negative.py`: **40** in-memory regressions rejected؛static/openstate،غلط width/gap،NaN/height bypass،غلطinitialvisibility/z-order،ہمیشہreservedcolumns،غلطfocus،resizehome-reset،wronghostfocusاورsearchselectionپرخودclose۔ فائلیں byte-exact؛lexical guards ہیں،WPF execution نہیں۔
- Step1 کے **21** اورStep2 کے **31** source-negative mutations دوبارہ PASS؛navigation **312** اورnative-guide **3165** source/data assertions PASS۔ پرانے دونوں contracts/checkers اصل،بجزnative-guideکیایکintentionalentry-focusexpectation۔
- `check_repo.py`: **148 PASS**؛495 C# grammarfiles،5094 calls/11382 memberreferences،0 staticissues۔ Rulesmatrixup-to-dateاور`git diff --check`صاف؛compilerproofنہیں۔
- **61 source-negative scripts +62 SQLite scripts PASS**،ترتیب وار؛ہرscriptکےبعدتمامC#filesاور4relevantcheckersکےSHA-256اصل۔ `/tmp/pt112-all-probes.txt`۔ PythonSQLiteplans،Microsoft.Data.Sqlite/.NETintegrationexecutionنہیں۔
- Step2commit `668c18a299813dea9d7fdb4ccb07282a97c35101` کے1025trackedpathsمیں998اصل،27intentionalmodified،5نئے؛کوئیحذفنہیں۔181oldtestfiles/39productionmigrationsexact؛services/ViewModels/contentاورStep1/2helpers/checkersاصل۔ Shell/GuideWindow/nativecheckerکیصرفمذکورہentry-focusreplacementsبھیexactverifyہوئیں۔ `/tmp/pt112-preservation.json`۔ پچھلاalways-visiblesidebarسورسnewcontractسےrejectہوا؛یہboundedsourcecheckہے،liveWPFنہیں۔

**یہ Linux ماحول .NET SDK/Windows/WPF نہیں رکھتا۔ Compile،live overlay hit-testing،focus/Tab،اصل grid stability،DPI یا4079tests PASS ثابت نہیں۔** پچھلےWindows23failuresوالےexcerptکاcommitنامعلوم،وہحل شدہنہیں؛پرانے warningsبھیباقی۔3418PASSتاریخیثابتہے،اسbuildکاثبوتنہیں۔

## Windows acceptance — ابھی لازمی باقی

1. isolatedcopyمیں exactcommit/v0.158.2چیک؛Core/TestsاورDesktopدونوںbuild؛4079suiteکاactualpass/fail/skip/warningsرکھیں۔ `RUN-TESTS` Desktopbuildکاثبوتنہیں۔
2. پہلے سے typed اصل کاروباری form سےDashboardguideکھولیں:home+بندsidebar؛Tabفوکسguideکےvisibletoggleپر،نہچھپیsearchپر۔ ×سےاصلtypedwork/focusبرقرار،دوبارہguideمیںPinیاد نہ ہو۔ ContextualDocs directarticleاورnewwindowclosedsidebarبھیچیک۔
3. Arrowسےoverlay:rootcards/articleکیwidth/positionنہبدلے؛sidebar260اورbodyکیحدمیں۔ Coveredcardپرclickنہچلے،Tab/Enterسےچھپےbuttonsactivateنہہوں۔ HeaderBack/Close/toggleقابلِرسائی،Escapeparentہی ہو،overlayhideنہیں۔
4. بڑیbodyمیںPin:260+16reserve،homeزیادہسےزیادہ2columns۔ Unpin:وہیarticle/query/tree،overlay،کوئیhome-resetنہیں۔ Backdropclickصرفpanelبند؛دوسریpress/closeبننےکااثرنہہو۔
5. کھلاPinرکھکرwidth820کےآس پاساورbodyheight240کےآس پاسresize؛چھوٹاپرoverlay/صفرreservationاورhonestپیغام،بڑاپرPinrestore۔ اگرپہلےmaincontentپرفوکسہوتوچھپنےکےبعدوہاںنہرہے۔ PinintentکوUnpin/Hideصافکرے۔
6. Searchمیںtyping/Backspace/Home/End/arrowsاورresultsselection،treeکےdeepbranches،Tab/ShiftTab/Enter،longRTL/Englishlabelsاورnoresults۔ Topicselectسےoverlayخودبندنہہواورنہqueryکھوئے؛toggleبندکرکےصحیحarticle،headingjump/structuralBackپھرچیک۔
7. Docs1020×740،1366×768/1920×1080اور100/125/150%DPI؛clientbodyناپیں،outerwindowنہیں۔ کمwindow/بڑافونٹ/لمبیفہرست/خرابguidefileمیںscroll،toggle/Pin/Back/Closeقابلِاستعمالہوں؛labelیاcontentکاٹکرفٹہوناPASSنہیں۔

## اگلا الگ قدم

**Width+height+actual content/font measurement والا Auto/2/3 home grid**؛Pinکےدورانmax2اورemergency1fallback،صارفکیpreferredاورeffectiveترتیبالگ۔ اسکےبعدlocalper-loginpreferences/themes/textsize/sharedsearch/resumeاورباقیkeyboard/reflow؛انہیںابھینفذنہیںکہا۔ حصہ6،durableidentity،installerاورغیرمتعلقfinancial/StockTakeتبدیلیاںنہیں۔

[Step1 / حتمی D-123](GUIDE-REDESIGN-STEP1-URDU.md) · [Step2](GUIDE-REDESIGN-STEP2-URDU.md)
