# PT-111 — گائیڈ کا دوسرا محدود قدم: ہوم، فہرست، مضمون

> **تازہ پیش رفت:** اگلے «next» پر [Step3 sidebar/overlay/Pin](GUIDE-REDESIGN-STEP3-URDU.md) سورس میں؛نیچےاسcheckpointکیحیثیتتاریخی،حتمیD-123اورپچھلےcontractsبرقرار۔

**v0.158.1 Primula — 2026-11-10؛ D-123 کے بعد مالک کے «next» پر۔**

## اس قدم میں کیا بدلا

- ہوم کے **چھ کھلے کارڈ** برقرار؛ اس قدم میں نیا بڑا حصہ، خودکار column measurement یا preferences شامل نہیں۔
- جس topic کے براہِ راست بچے ہیں، وہ اب **الگ مختصر directory** ہے: مکمل چوڑائی کی wrapping قطاریں، اصل ترتیب، ذیلی موضوعات کی تعداد۔ پرانے 220 چوڑے cards اور ان کا 150 اونچائی والا اندرونی scroll ختم۔ کسی پوتے کو غلط طور پر براہِ راست بچہ نہیں بنایا۔
- موجودہ مواد میں 15 directories ہیں۔ ان کے **178 blocks / 15 tables** حذف نہیں کیے: قطاروں کے نیچے «اس حصے کی مکمل رہنمائی» کھولیں۔ اس کے متن اور تمام table cells اسی ایک directory scroll میں آتے ہیں؛ کوئی نیا navigation درجہ نہیں۔ UI پہلی بار expand پر بنتی ہے، نئی file/database read نہیں۔ دوسرے حصے پر جانے سے پچھلا body صاف اور disclosure بند؛ نئی directory شروع سے دکھانے کی درخواست۔
- بغیر بچوں والے **81 مضامین** میں پوری reading جگہ ہے۔ ان کے **1043 blocks / 83 tables** اصل ترتیب میں؛ اوپر «اس مضمون میں» کے تحت **337 headings** کے clickable links۔ یہ شمار packaged data کا ہے، UI runtime proof نہیں۔
- outline، مکمل مضمون اور «بھی دیکھیں» کے links **ایک ہی reading scroll** میں ہیں۔ الگ related-links scroll ختم۔ Outline میں ہر link اصل rendered heading paragraph کا target رکھتا ہے؛ ایک جیسے نام بھی الگ block positions ہیں۔ Heading click صرف `BringIntoView` کرتا ہے، topic/navigation نہیں بدلتا۔ یہ block index موجودہ document کا پتہ ہے، مستقبل کا محفوظ resume heading ID نہیں۔
- کارڈ/قطار اور outline/related buttons کے لیے local موٹا keyboard focus؛ wrapping labels اور accessible names۔ مکمل spatial-arrow/focus-on-reflow منصوبہ بعد میں ہے، اس قدم میں مکمل قرار نہیں دیا۔

## پچھلا رویّہ محفوظ رکھنے کی حد

Step1 کے Back/Esc/Backspace، گھر سے close، بڑا گول×فوری close، read-only breadcrumb اور دو navigation/exit controls کے contracts برقرار۔ Search/tree/context/related links سب اسی `ShowTopic` دروازے سے page منتخب کرتے ہیں؛ parent، sibling یا direct deep-link کی واپسی click history نہیں، اصل parent ہے۔ Parent اور براہِ راست بچوں کو related links میں دوبارہ نہیں دکھایا۔ Home دونوں content surfaces بند اور پرانی temporary UI صاف کرتا ہے۔

`GuideLibrary`،`GuideNavigation`،guide JSON/source/offline book،GuideContext/GuideWindow،Dashboard،Shell،کاروباری services/ViewModels،39 SQL migrations اور تمام **180 پہلے سے موجود C# test files** اصل ہیں۔ Guide R7/date/content unchanged۔ کوئی startup preload،business Save/Cancel/Refresh،مالی/stock policy یا حقیقی shop experiment نہیں۔ صرف release کی مشترک brand brushes/icon/labels لازمی colour rule کے مطابق بدلے۔

## جانچ — ثبوت کو runtime نہ سمجھیں

- **14 اضافی public-path C# Facts**: root/intermediate directory،leaf article،direct-child ترتیب،unknown/null،اصل block indices،duplicate headings،table/item exclusion،بے-heading مضمون،directory کا مکمل متن،navigation unchanged،read-only collection اور تمام96 packaged topics/content serialization۔ اب **4059 متوقع cases**؛نئے tests سمیت پورا suite **UNRUN**۔
- `check_guide_navigation.py`: **312** source/data assertions؛ پرانے tree/selection/related/Back guards برقرار۔ پرانی مشترکہ article+child Expander row assumptions کی جگہ الگ directory/article،full body اور actual heading target contracts؛جان بوجھ کر پرانے layout کے guards خاموشی سے bypass نہیں کیے۔
- `check_guide_back_source_negative.py`: **21** in-memory regressions rejected؛ Step1 سالم۔
- `check_guide_hybrid_source_negative.py`: **31** in-memory regressions rejected: غلط mode،چھپے بچے/blocks/tables،غلط heading target،heading سے ShowTopic،outline نیچے،کھوئی directory guidance،nested scroll وغیرہ۔ فائلیں probes کے بعد byte-exact۔ یہ lexical guards ہیں،WPF execution نہیں۔
- `check_native_guide.py`: **3165** source/data assertions؛ parity/offline/read-only contracts۔
- `check_repo.py`: **148 PASS**؛493 C# files کی grammar،5094 calls/11359 member references،0 static issues۔ Rules matrix up-to-date،`git diff --check` صاف۔ یہ compiler نہیں۔
- **60 source-negative scripts + 62 SQLite scripts PASS**،ترتیب وار؛ہر script کے بعد تمام C# files اور تین relevant checkers کے SHA-256 اصل۔ مکمل local output `/tmp/pt111-all-probes.txt`؛Python SQLite plans،Microsoft.Data.Sqlite/.NET integration tests کا بدل نہیں۔
- Step1 commit `2ce567c9f7428ddaa964258c4449c2eaf1e68ee8` کے1021 tracked paths میں997 اصل،24 intentional modified،4 نئے؛کوئی حذف نہیں۔180 پرانے testfiles اور39 production migrations exact؛services/ViewModels/Shell/Dashboard/GuideContext/GuideWindow/GuideLibrary/GuideNavigation/guide content بھی exact۔ `/tmp/pt111-preservation.json`۔ اصل پرانا combined layout نئے presentation contract سے بھی reject ہوا؛یہ صرف source-level distinction ہے۔

**اس Linux ماحول میں .NET SDK اور Windows/WPF نہیں؛ compile،heading scroll،keyboard focus،DPI/layout یا 4059 tests کا PASS دعویٰ نہیں۔** پچھلے Windows failures/warnings الگ کھلے ہیں؛3418 PASS تاریخی ثابت ہے،نئی build کا ثبوت نہیں۔ مالک کے 4010 PASS/23 FAIL/4033 log کا exact commit غیرمصدقہ؛اس قدم سے انہیں حل شدہ نہیں کہا۔

## Windows پر لازمی آزمائش — ابھی باقی

1. isolated test copy میں exact commit/version چیک؛ Core/Tests **اور Desktop** build؛پھر پوری4059 suite کی actual pass/fail/skip/warnings محفوظ کریں۔ `RUN-TESTS` اکیلا Desktop build نہیں۔
2. پہلے سے typed کاروباری فارم سے intentional Guide/Docs کھولیں۔ Home پرچھ cards؛Sales میں direct children صرف compact rows؛POS میں اگلی directory؛Search سے براہِ راست deep article۔ Back/Esc سے ہر بار parent،home سے close؛×ہر جگہ فوراً close،اصل متن/focus برقرار۔ Search میںBackspace حرف مٹائے۔
3. root اور intermediate directory دونوں میں پوری guidance expand کریں؛آخری متن اور tables کے ہر cell کو دیکھیں؛دوسری directory پر پرانا body/scroll نہ رہے۔ collapse سے موضوع کی ساخت یا Back steps نہ بدلیں۔
4. لمبا article،بغیر-heading article اور repeated heading names کی synthetic fixture: mouse/Tab/Enter سے ہر outline entry اصل heading تک جائے؛پھر Back topic کا parent ہو،پچھلی heading نہیں۔ Outline/body/related ایک scroll؛کوئی متن/table/related link کٹا نہ ہو۔
5. Cards،directory،outline،related،search/tree میں Enter/Tab/ShiftTab/focus؛select topic sync اور ancestor expansion؛context/direct-search deep links،unknown/missing/corrupt data fallback دوبارہ دیکھیں۔
6. Docs1020×740 اور1366×768/1920×1080،100/125/150%DPI؛لمبے اردو/English mixed labels اور چھوٹی window میں wrapping/scroll۔ متن چھوٹا کرکے یا content کاٹ کر fit نہیں کرنا۔

## اگلا الگ checkpoint

منظور شدہ نقشے کا اگلا محدود قدم **sidebar بند سے کھلے،overlay/Pin،جگہ کم ہو توoverlay** ہے؛اس کی regression پہلے دو steps کے خلاف ہوگی۔ اس وقت sidebar اب بھی پرانے انداز میں visible ہے،ابھی اسے حتمی closed-by-default نہ سمجھیں۔ Measured Auto/2/3 grid،per-login local guide preferences،themes/textsize،shared search،spatial keys اورresume بعد کے checkpoints ہیں۔ نیا policy سوال،portion6 یاinstaller نہیں۔

حتمی اصل نقشہ: [D-123 / Step1](GUIDE-REDESIGN-STEP1-URDU.md)۔
