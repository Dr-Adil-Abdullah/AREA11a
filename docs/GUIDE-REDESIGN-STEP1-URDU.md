# PT-110 — منظور شدہ گائیڈ، پہلا محدود قدم: Back / Close

> **تازہ پیش رفت:** اگلے «next» پر [Step3 sidebar/overlay/Pin](GUIDE-REDESIGN-STEP3-URDU.md) سورس میں؛نیچےاسcheckpointکیحیثیتتاریخی،حتمیD-123اورپچھلےcontractsبرقرار۔

> **تازہ پیش رفت:** مالک کے اگلے «next» پر [Step2](GUIDE-REDESIGN-STEP2-URDU.md) سورس میں؛نیچے Step1 کے وقت کی حیثیت تاریخی ہے،حتمی D-123 تقاضے برقرار۔

## منظور شدہ فیصلہ D-123 — مکمل نقشہ محفوظ، نفاذ قدم وار

مالک نے تحقیق کے بعد اپنی hybrid ترتیب اور دونوں میتھڈز منظور کرکے واضح طور پر کوڈ کی اجازت دی، مگر ایک ساتھ پوری تبدیلی سے منع کیا۔ یہ guide کا منظور شدہ ذیلی کام ہے؛کاروباری حصہ6 یا installer کی اجازت نہیں۔ پچھلا آٹھ بڑے حصوں کا ہدف اور Esc=directClose/clickable breadcrumbs اب منسوخ ہیں۔

### حتمی تقاضے — سب کو implemented نہ سمجھیں

1. **صرف دو Back/Close controls:** پیچھے ہر بار ایک structural parent،ہوم سے بند۔ بڑا گول×اور«واپس کام پر» کسی بھی درجے سے فوراً guide بند؛اصل فارم برقرار۔ Esc=Back،نہClose؛BackspaceبھیBack،مگرسرچمیںحرفمٹائے۔ Breadcrumbصرفمتن،نہتیسراHomeبٹن۔ عامtopiccards/search/پن/گرڈcontrolsاسپابندیکاحصہنہیں۔
2. **تین الگ سطحیں:** ہومپرکھلےکارڈز،حصےمیںبراہِ راستموضوعاتکیمختصرفہرست،مضمونمیںreadingجگہاوراوپرheadingoutline۔
3. **صرفچھبڑےحصے:** اضافیموادچھٹےحصےکےپورشنزمیں؛آٹھکاہدفختم۔ Layoutاضافیrecordsپرcrashنہہو،لیکننیابڑاحصہمنظورنہیں۔ Scrollکمکرناہے،ختمکرنا/متنکاٹنانہیں۔
4. **Sidebar:** ہرنئےکھلنےپربند،تیرسےoverlay(گرڈنہیںبدلے)،Pinپرجگہلےاورزیادہسےزیادہ2columns،Unpinسےoverlay۔
5. **ہومپرواپسی:** دوبارہکھلنےپراپناہوم؛«جہاںچھوڑاتھا»کارڈمیںمضمون/آخریheading۔ stableIDs،غائبrouteکیصافfallback۔
6. **پسند:** اسیPCپرہرAREA11loginکیالگ؛نہہوسکےتومقامیdefault،businesssettingsسےالگ۔ Resetصرفguideپسند۔ Auto+2/3محفوظپسند،ہومپرپھیلاؤ/سکیڑو؛effectivegridچوڑائی/اونچائی/font/titleدیکھے،عارضیlayoutپسندoverwriteنہکرے۔ خالیجگہخالی۔
7. **انداز/متن:** صاف،گرم،ٹھنڈا؛آزادرنگنہیں۔ headingاورخاصلفظکےدواaccentroles،neutraltext/background/borderالگ؛طےشدہspacing،متن−/+۔
8. **سرچ/کیبورڈ:** اوپراورsidebarایکquery؛کھلےguideمیںCtrl+K۔ Arrows/Enter/Home/End/Tab،واضحموٹافوکس؛سرچکیnativeeditingاورCopyمحفوظ۔
9. **دو میتھڈ:** مواد/config/themeکیالگذمہداریاں،گنتی/ترتیبڈیٹاسے؛نامعلومconfigکومحفوظvalidateکرنا،arbitrarycodeنہیں۔ Missingdata،noresults،لمبامضمون/table،اردوwrap/bidi،بڑافونٹ،کمwindow،savefailure،updateمیںغائبIDsکیپہلےسےfallback۔
10. **جانچ:** Docs1020×740بیس،1366×768اور1920×1080،100/125/150%جہاںقابلِ عمل؛outerwindow≠clientarea۔ پچھلے800/544/820widthاورچھcardheight440/496/556/640حسابصرفinitialproposal،ناپےہوئےWindowsنتائجنہیں؛اصلfont/عنوانکیmeasurementضروری۔

## ⏳ اس checkpoint میں صرف Step1 کا سورس نفاذ

- نیا public pure `GuideNavigation` صرفlibrary/parentgraphپرlocationرکھتاہے؛browserclickstackنہیں،businessDBنہیں۔ `TryGoBack()` topicسےparent/homeپرجاتا؛homeسےfalseیعنیhostکوcloseدرخواست۔
- UIکیتمامexistingtopicdoors(کارڈ،tree،search،contextualDocs،relatedlink)ایک`ShowTopic`locationاپڈیٹکرتےہیں۔ Directleafکھولنےسےبھیواپسیاسکےاصلparentکیطرفہے۔ نامعلومrouteکاexistingHomefallbackبرقرار۔
- HeaderمیںBackاور48×48گولClose،نظرآنےوالا«واپس کام پر»متن؛headerreading/homeScrollerکےباہرہے۔ SidebarکاپراناHomeبٹنہٹایا؛breadcrumbابصرفTextBlock۔ SearchکاClear×صرفqueryصافکرتاہے،closecontrolنہیں؛نظامکیwindowchromeاصل۔
- PreviewKeyDownصرفunmodifiedEsc/Backspaceروکتا؛TextBox/RichTextBox/PasswordBoxمیںBackspaceاصلediting۔ EscہمیشہstructuralBack۔ Heldkeyکےrepeatسےمتعدددرجےخودبخودنہیںگزرتے؛ایکpressایکقدم۔ Modifierوالےshortcutsاسhandlerنےنہیںلیے۔
- BackکےبعدموجودBackbuttonپرفوکس؛دونوںreturncontrolsکیkeyboardfocusborderموٹی۔ CrossپرانےCloseRequestedhostpathکوہیبلاتاہے،نہbusinesscommand۔ Shell/GuideContextکےoriginalfocus/formpreservationبےتبدیلی۔
- ReadfailureمیںnavigationmodelنہبناتوبھیBack/Closeexitدستیاب۔

**مثال:** ہوم=درجہ1،sales=2،sales.pos=3،sales.pos.search=4۔ آخریtopicسےBackکیچارالگدرخواستیں:POS،sales،home،close۔ چارtopicancestorsوالےحقیقیSettingsleafکےلیےhomeسمیتپانچقدمہونگے؛ہرtopicایکدرجہ،arbitraryclicksنہیں۔ Headingjumpنیاtopicدرجہنہیںبنتا(headingoutlineاگلےقدممیں)۔

## ٹیسٹ اور سچّی حدود

- **12 additive public C# tests**:home-close،root-home-close،four-step،directleaf،sibling/crossrootنوclickhistory،unknownlinkstate،Reset،homeکےrepeatrequests،displaypathسےآزادparent،nullconstructor،تمام96packagedtopicsکےاصلparentchains۔ تمام179پرانےtestfilesاصل؛اب180files/**4045cases**متوقع۔ نئے12کیexecution **UNRUN**۔
- نئیboundedsource/XMLcontractاور **21 in-memorymutations** headerwiring،Back/Closeفرق،Esc/Backspaceediting،repeatguard،nonclickablebreadcrumbاورthirdHomebuttonکیعدم موجودگیجانچتےہیں۔ یہC#compilerیاWPFfocusproofنہیں۔
- Local .NETSDK/Windowsدستیابنہیں؛productioncodeکانیااصلbuild،4045suite،keyboard/mouse/RTL/DPI/windowfitابھیUNRUN۔ Staticchecksسےruntimecertificationنہیں۔
- مالککاپہلاv157.1run4009PASS/24FAIL/4033تھا؛بعدوالااصلrun **4010PASS/23FAIL/0skip/4033،7m25s** ہے۔ بعدوالےexcerptمیںversion/commitنہیںاورGuideابھیexpectedR3؛اسےcurrentPT-108/109کیverificationنہیںکہا۔ ProvisionalMoneyfixtureاورStartupRecovery19+StartupClose1حل نہیںکیے؛catalog/guidepatchedsourceکارننسخہتصدیقکےبغیرنہمانیں۔
- **148 repository static checks PASS**؛491C#grammarfiles،5078calls/11343memberreferences،0staticissues۔ **3165 native-guide static/data اور310 navigation assertions PASS**؛central/native/offlineR7/6roots/96topicsعیناصل۔ یہcompiler/WPFنہیں۔
- **59 source-negative scripts اور62 SQLite scripts PASS**؛ہرscriptکےبعدتمامC#filesاورتینمتعلقہcheckersکےSHA256عیناصل۔ نئی21in-memorymutationsبھیاسیگروہکاحصہ؛کوئیruntimeclaimنہیں۔
- Checklistgenerator:57features،0done/57partial/0notstarted؛نیاversionlabel،کوئیجھوٹیcompletionنہیں۔ `git diff --check`صاف۔
- **تحفظ:** PT-109کے1017trackedpathsمیں994عیناصل،23متعلقہexistingpathsاور4نئےpaths۔ تمام179پرانےC#testfiles/39migrationsبےتبدیلی؛ایکاضافیtestfileکے12Factsسے4045متوقع۔ تمامbusinessservices،Shell/GuideContext/GuideWindowاورباقیViews/ViewModels،GuideLibrary،auth/settingsاورcentral/native/offlineguideعیناصل۔ Existingcheck_repo/native-guidecheckersعیناصل؛navigationcheckerمیںپرانےتمامchecksعیناصل،صرفنیاStep1contractاضافی۔ کوئیdelete/renameنہیں۔
- Samebranchcommit/pushاوراصلremotecommit/tree/blobverificationکیchatتصدیقpublicationکےبعد؛یہپیراخودremoteproofنہیں۔

### Windows کی الگ Step1 قبولیت — ابھی UNRUN

- Dashboardسےکھولیں؛اصلtypedworkبرقرار۔ HomeپرBackیاEscگائیڈبند،بغیرکسیSave/Cancel/Refreshکے۔
- sales.pos.searchسےBack/Escکیچارالگpresses:POS→sales→home→اصلکام؛directcontext/searchentryپربھیاصلparentchain،نہپچھلےclickedtopics۔
- ہرlevelاورscrollpositionسے×فوریclose؛جہاںمناسبہواصلbusinessfocusواپس۔ الگmodelessDocswindowمیںبھیوہیقواعداورownerبرقرار۔
- سرچمیںBackspaceصرفحرفمٹائے؛Escparent/home/closeقواعدپرچلے۔ HeldEsc/Backspaceباہرeditingایکpressمیںصرفایکقدم؛modifiershortcutsاورCopy/Pasteاصل۔
- breadcrumbclickسےکچھنہبدلے؛کوئیالگHomebuttonنہیں۔ Backکےبعدواضحkeyboardfocus۔ Missingguidefileمیںدونوںexitpathsکامکریں۔
- 1020×740اور1366×768/1920×1080،مختلفDPIپرheader/circle/label/focusنہکٹے؛اسقدممیںno-scrollنیاlayoutنفذنہیںہوا۔

## مرحلہ وار باقی کام — ابھی implemented نہیں

1. ⏳ Step1کیاصلWindows/WPFقبولیت؛code/sourcechecksاسکامتبادل نہیں۔
2. ❌ اگلامحدودقدم:hybridHome/section-directory/articleاورheadingoutline؛موجودہcard-and-articlelayoutابھیاصل،sidebarابھیبند/overlay/pinنہیں۔
3. ❌ Sidebaroverlay/pinاورwidth/height/font-awareAuto2/3،چھcardmeasurement،چھوٹیwindowfallback۔
4. ❌ فیloginمقامیpreferences/default/reset/resumeاورheadingIDs۔
5. ❌ صاف/گرم/ٹھنڈا،متنcontrols/inlineemphasis،دوطرفہsharedsearch/Ctrl+Kاورباقیمکملkeyboardnavigation۔
6. ⏳ آخریregression/Windowsقبولیت؛یہguideکیذیلیگنتیہے،کاروباریحصہ6کیمنظورینہیں۔

ہرآئندہcheckpointکےبعدجانچاورboundedreport؛اگلےحصےکیلئےنئیاجازت۔ اسStep1کوپوراredesignمکملنہکہیں۔
