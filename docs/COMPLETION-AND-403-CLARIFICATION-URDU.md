# PT-120 — ایپ مکمل ہونے کی وضاحت، اضافی جانچ اور GitHub 403

> **✅ تازہ اصل Windows نتیجہ:** Run [46370028069](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46370028069)،commit `7ab421657d249987d2d1fe54d2f7c180eb0ccbf1`: پورا Release build کامیاب،0 errors/34 warnings؛4131 PASS/0 FAIL/0 SKIP،test duration2m17s۔ Settings endpoint کا403 اس کام کی رکاوٹ نہیں۔ یہ installer یا پوری ایپ کی آخری قبولیت نہیں۔

## موجودہ فیصلہ

**پوری ایپ کو ابھی مکمل اور دکان پر لانچ کے لیے منظور شدہ نہیں کہتے۔** یہ صرف انسٹالر کی کمی نہیں: منظور شدہ آخری جامع جائزہ اور اصل Windows/آلات/بیک اپ/انسٹال کی قبولیت باقی ہیں۔ دوسری طرف فروخت، خرید، اسٹاک، رپورٹس، تصاویر، بیک اپ اور sync کا بنیادی code موجود ہے؛14 حصوں کی پرانی فہرست میں «شروع نہیں» کا مطلب ان features کا بالکل غائب ہونا نہیں، اس نئے جائزے کے مرحلے کا شروع نہ ہونا تھا۔

- ✅ موجودہ application v0.160.1 Calathea؛ مالک کا اصل Windows نتیجہ **4131 PASS،0 FAIL،0 SKIP،7m35s** برقرار۔
- ✅ گائیڈ مالک کی طرف سے مکمل آزما کر منظور؛ اسے دوبارہ pending یا تبدیل نہیں کیا۔
- ⏳ پورے کام کی تکمیل اور دکان پر launch کی منظوری الگ ہے۔ کوئی فیصد یا حتمی تاریخ بلا ثبوت نہیں۔

## اس درخواست پر کی گئی مقامی جانچ

تمام `tools/check_*.py` scripts کو committed HEAD `8f3c1fb8455fb11ed302879154ca25394dab9a4e` کی الگ عارضی کاپی پر **ترتیب وار** چلایا؛mutation checks اصل checkout پر نہیں چلائے۔ Synthetic SQLite اور عارضی فائلیں؛ کوئی live shop/remote database استعمال نہیں کیا۔

- 134 scripts میں پہلی کوشش پر **133 PASS**؛ `check_native_guide.py` کو archive میں `.git` history نہ ہونے سے infrastructure error ملا۔ اسے خاموشی سے PASS نہیں گنا۔
- اسی read-only script کو اصل checkout کی دستیاب Git history کے ساتھ دوبارہ چلایا: **3165 assertions PASS**۔ نتیجتاً تمام **134 Python check scripts** اپنی متعلقہ کامیاب execution رکھتے ہیں۔
- عارضی کاپی کے تمام پہلے سے موجود tracked files کے SHA256 پہلے/بعد برابر؛mutation checks نے کوئی اصل مواد نہیں چھوڑا۔
- `tools/build_rules_matrix.py --check`: PASS۔
- یہ اضافی source/reference checks ہیں؛نئے 4131 C# runtime tests یا Windows UI/پرنٹر/DPAPI ثبوت نہیں۔ پہلے سے ثابت مالک کے 4131 PASS اپنی جگہ برقرار ہیں۔

## ابھی کون سا development اور کون سی عملی جانچ باقی ہے؟

1. حصے1 تا5 میں پہلے کیے گئے source fixes کے بعد باقی actual Desktop flows،modal/re-entry،permission revoke اور ambiguous-result acceptance کو موجودہ source سے ملانا؛صرف green unit suite سے ہر UI route بند نہیں ہوتا۔
2. حصہ6 کی cross-page/reopen/restart retry safety کا جامع جائزہ اور منظور شدہ design/نفاذ: موجودہ local guards کو global durable identity نہیں کہتے۔ ہر operation کے لیے نیا design ابھی خود سے نافذ نہیں کیا؛مالی duplicate/retry کے اصول اندھا دھند بدلنا محفوظ نہیں۔
3. فروخت/خرید/واپسی/وصولی/ادائیگی/خرچ/گنتی اور cash/stock/reports کا integrated ملاپ؛باقی privacy/export اور خراب فائلوں کے راستے۔
4. encrypted backup کو الگ Windows ماحول میں اصل restore کے ساتھ ثابت کرنا،غلط password/خراب package پر محفوظ انکار،نئے PC پر بحالی؛Windows startup/lock،پرنٹر،اسکینر اور دیگر استعمال ہونے والے آلات۔
5. Cloud استعمال کرنا ہو تو الگ test remote پر sync/retry/access جانچ؛اصل credentials یا اصل shop remote پر آزمائشی records نہیں۔
6. آخر میں unsigned test installer بنانا،clean install/upgrade/uninstall اور data preservation؛اس کے بعد launch کا الگ فیصلہ۔

یہ bounded باقی scope ہے،نہ ہر پرانے «باقی» جملے کی نئی تصدیق،نہ تمام features کے نہ بنے ہونے کا دعویٰ۔ [منظور شدہ مراحل](REMAINING-14-PORTIONS-URDU.md) میں پرانے اعداد کو تازہ نتیجہ نہ سمجھیں۔

## 403 کا مطلب اور حل

دوبارہ تصدیق کی گئی: `GET /repos/Dr-Adil-Abdullah/AREA11a/actions/permissions` پر **403 Resource not accessible by integration**۔ یہ GitHub integration کو Actions کی repository settings پڑھنے کی اجازت نہ ملنے کا جواب ہے؛ایپ کا runtime error،test failure یا repository push failure نہیں۔ Repository metadata میں push/admin دکھنے سے ہر integration endpoint کی اجازت ثابت نہیں ہوتی۔

**403 اکیلا یہ ثابت نہیں کرتا کہ Windows workflow لکھنا یا چلانا ممنوع ہے۔** اسی لیے صرف tests کا فعال workflow `.github/workflows/windows-validation.yml` شامل کیا؛موجودہ Arena branch کے متعلقہ push پر Windows2022/.NET10 میں Release build اور synthetic C# suite چلاتا ہے۔ نہ installer،نہ app launch/install،نہ deployment،نہ secrets۔ صرف CI infrastructure؛application/version/colour/tests/SQL اصل ہیں۔ اس کی publication اور اصل کامیاب run کی تصدیق اوپر اور نیچے درج ہے؛فائل بننے کو کامیاب run نہیں کہا۔

اگر workflow کی اجازت بھی رکے تو repository owner اپنے GitHub browser میں **Settings → Actions → General** میں Actions کی اجازت دیکھے؛پھر GitHub App کی repository access/درکار permission update دیکھے۔ Organization policy ہو تو administrator درکار ہو سکتا ہے۔ صرف repository workflow کے `GITHUB_TOKEN` کو write دینے سے Arena integration کے اس settings endpoint کا403 لازماً حل نہیں ہوتا؛ہمیں validation کے لیے contents:read ہی چاہیے۔ کوئی password/token chat میں نہیں دینا۔ اصل authentication error آئے تب Arena میں GitHub connection دوبارہ درست کرنا ہوگا؛اس endpoint403 کو پورا connection خراب ہونا نہیں کہتے۔

Windows پر local build/test/packing کا راستہ اس403 سے آزاد ہے؛[محفوظ طریقہ](GUIDE-ACCEPTED-INSTALLER-READINESS-URDU.md)۔ Installer کے لیے Inno Setup6 build PC پر درکار؛test installation صرف الگ VM/spare PC پر۔

### اصل workflow کوشش1

Workflow کا push کامیاب ہوا: `cf1b57c935e1d7c8e452868148a9f1a44dfa3f42`۔ GitHub نے اسے فعال کر کے Windows run **46369801069** شروع کیا۔ اس سے ثابت ہوا کہ settings endpoint کا403 workflow-write/run کی رکاوٹ نہیں۔

پہلی کوشش49s میں repository-check step پر ناکام؛C# restore/build/test تک نہیں پہنچی،لہٰذا اسے ایپ build یا4131 suite کی نئی ناکامی نہیں کہتے۔ تفصیلی logs کا redirect `results-receiver.actions.githubusercontent.com` اس ماحول کی outbound host حد سے نہیں کھل سکا؛Checks API نے صرف exit1 بتایا۔ اگلی کوشش میں UTF-8 output مقرر اور اصل check/build/test کے نتائج GitHub annotations میں بھی رکھے،تاکہ allowed API سے اصل وجہ پڑھی جا سکے۔ کوئی check ہٹایا/کمزور نہیں کیا؛exit code برقرار۔ ابھی اصل static failure کی وجہ ثابت نہیں،قیاس سے application code نہیں بدلا۔

### اصل workflow کوشش2 — کامیاب

- Commit `7ab421657d249987d2d1fe54d2f7c180eb0ccbf1`،run [46370028069](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46370028069)،job141684473479؛Checks API اورActions API سے `completed/success` کی تصدیق۔
- Windows2022/.NET10: repository checks،restore،Core+Tests+WPF Desktop کا **Release build کامیاب،34 warnings،0 errors،30.10s**۔
- **4131 PASS /0 FAIL /0 SKIP /4131،2m17s**؛یہ اصل نئی agent-triggered Windows execution ہے،مالک کے پہلے7m35s والےrun کی نقل نہیں۔
- TRX نتیجہ `windows-validation-results` artifact میںupload ہوا؛یہ installer نہیں۔ Counts/build summary allowed Checks API annotations سے براہ راست پڑھی گئیں؛مکمل raw log redirect اس sandbox میں اب بھی دستیاب نہیں۔
- پہلی repository-check failure کی exact traceback دستیاب نہیں؛UTF-8/diagnostics تبدیلی کے بعد اسی اصل application/tests پر کامیابی ثابت ہے،مگر پہلی وجہ کو یقینی application bug یا یقینی encoding bug نہیں کہتے۔
- 34 warnings باقی ہیں؛اب انہیں صرف «سابق warnings» یاzero نہیں کہتے۔ Build/suite کی کامیابی تمام nullable/binding routes یا عملی devices کی تصدیق نہیں۔ Node20-deprecation کا Actions warning بھی نظر آیا؛job کامیاب ہونے کا بدل یا blocker نہیں۔
- Application code،185 testfiles،39 migrations،81 services،version/colour/icon/build scripts اصل؛صرف CI infrastructure اورdocumentation بدلی۔ کوئی نیا application feature یاinstaller نہیں بنایا،باقی development/audit کو مکمل نہیں کہا۔

## مالک کو ابھی کیا کرنا ہے؟

**403 کے لیے ابھی کچھ نہیں:** Windows workflow چل کر کامیاب ہو گیا۔ صرف اس settings API کو پڑھنے کے لیے غیرضروری write permissions، token یا reconnect نہ کریں۔ Repository owner کو Actions settings تب دیکھنی ہوں گی جب آئندہ اصل workflow permission failure آئے؛ موجودہ 403 کو ایپ کی خرابی نہ سمجھیں۔

4131 suite یا گائیڈ کی وہی جانچ دوبارہ مانگنا ضروری نہیں۔ اصل shop پر launch/تجرباتی posts نہ کریں۔ باقی development/audit کو agent کے کام کے طور پر کھلا رکھا ہے؛ اسے صرف مالک کے انجام دینے والا installer مرحلہ نہیں بنایا۔ جو چیز یہاں ممکن نہیں وہ الگ Windows VM/spare PC پر physical keyboard/scanner/printer، end-to-end حساب، encrypted restore اور آخر میں install/upgrade/uninstall کی عملی قبولیت ہے۔ تفصیل گفتگو میں بھی بتائی گئی؛ فائل کھولنا لازمی نہیں۔
