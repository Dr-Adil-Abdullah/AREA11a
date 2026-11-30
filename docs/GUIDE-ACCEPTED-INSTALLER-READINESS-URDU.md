# PT-119 — گائیڈ منظور؛ ٹیسٹ انسٹالر کی تیاری کی حیثیت

> **✅ PT-120 — نئی اصل Windows Release build/tests کامیاب:** 0 errors/34 warnings؛4131 PASS/0 FAIL/0 SKIP،2m17s؛run46370028069۔ مالک کی گائیڈ قبولیت برقرار؛134 Python scripts بھی کامیاب۔ [نتیجہ،باقی جامع کام اور403 کی وضاحت](COMPLETION-AND-403-CLARIFICATION-URDU.md)۔ Settings endpoint کا403 workflow چلانے کی رکاوٹ نہیں؛⏳ پوری ایپ کی آخری تکمیل/عملی قبولیت اورinstaller ابھی باقی۔


## ✅ مالک کی عملی قبولیت

مالک نے بتایا کہ گائیڈ کو مکمل اوپر نیچے، سب کچھ آزما کر دیکھا، بالکل ٹھیک ہے اور مزید تبدیلی نہیں چاہیے۔ **گائیڈ کی عمومی عملی قبولیت اب owner-confirmed ہے؛ وہی guide کام دوبارہ pending نہیں۔** گائیڈ میں کوئی نئی تبدیلی نہیں کی۔

v0.160.1 Calathea کے **4131 PASS /0 FAIL /0 SKIP،7m35s** پہلے ہی ثابت ہیں۔ [اصل Windows نتیجہ](GUIDE-CALATHEA-WINDOWS-VERIFIED-URDU.md)۔ Test run اور مالک کی guide قبولیت الگ الگ ثبوت ہیں۔ ہر DPI کی عددی پیمائش یا screenshot فراہم نہیں ہوا؛وہ مخصوص ثبوت ایجاد نہیں کرتے، مگر اس سے مالک کی عمومی guide قبولیت بھی رد نہیں ہوتی۔

## باقی کام اور درخواست کی حد

مالک نے باقی ضروری کام پہلے کرنے، اور کام نہ رہنے پر test installer بنانے کو کہا۔ یہ production launch یا پچھلی ترتیب کے حصے 1 تا 5 کے تمام prerequisites بند ہونے کا ثبوت نہیں۔ کوئی نیا قابلِ تصدیق guide code blocker نہیں ملا؛ دوسرے کاروباری workflows، آلات،بیک اپ/بحالی اور پوری ایپ کی باقی قبولیت کو guide سے اخذ نہیں کیا۔ حصہ 6/durable identity خود سے شروع نہیں کیا۔

## انسٹالر ابھی یہاں کیوں نہیں بن سکا

- مقامی ماحول میں Windows/WPF،.NET SDK،Inno Setup/Wine دستیاب نہیں۔
- `.github/workflows` موجود نہیں؛GitHub workflow list اورActions runs خالی ملے۔ `tools/ci/build.yml` صرف template ہے۔
- Actions permissions API نے **403 — Resource not accessible by integration** دیا۔ یہ اس endpoint کی اجازت کی حد ہے؛عام git push یا پورا GitHub disconnected ہونے کا ثبوت نہیں۔
- کوئی workflow فعال،repository setting تبدیل یاinstaller build/install/upload نہیں کیا۔ **کوئی downloadable Setup.exe موجود بنانے کا دعویٰ نہیں۔**

## موجودہ Windows build راستہ

`tools\MAKE-SETUP.cmd` اور `tools/install/Area11.iss` پہلے سے موجود ہیں۔ Script .NET 10 self-contained win-x64 publish اور Inno Setup 6 سے packing کرتی ہے؛ خود tests نہیں چلاتی۔

ضروری readiness / باقی قبولیت اور test-installer کی حد پوری ہونے کے بعد،Windows build PC پر .NET 10 SDK اور Inno Setup 6 کے ساتھ:

```bat
dotnet build Area11.sln -c Release
dotnet test dotnet\Area11.Tests\Area11.Tests.csproj -c Release --no-build
tools\MAKE-SETUP.cmd
```

**ہر command کا نتیجہ دیکھیں؛failure پر اگلا command نہ چلائیں۔** پہلے کامیاب Debug 4131 run کو پھر pending نہیں کہا؛ یہ Release packaging کی الگ جانچ ہے۔ کامیاب packing کے بعد متوقع فائل:

```text
dist\Area11-Setup-v0.160.1.exe
```

یہ expected path ہے، یہاں بنی ہوئی فائل نہیں۔ Inno Setup صرف build PC پر چاہیے، ایپ استعمال کرنے والے PC پر نہیں۔ Unsigned test setup کو signed production release نہیں کہیں گے۔

## الگ Windows ماحول کیوں لازم ہے

صرف دوسرا program folder الگ data environment نہیں۔ Setup، Program Files/ProgramData،Windows startup اور shortcuts استعمال کرتا ہے۔ `Area11.iss` کا postinstall،`Area11.exe --enable-autostart` چلاتا ہے؛آخر میں app کھولنے کا انتخاب بھی ہے۔ لہٰذا «package میں DB نہیں» سے «اصلshop DB پر کوئی اثر ناممکن» اخذ نہیں ہوتا۔

Install جانچ صرف **الگ VM/spare Windows PC،بغیر حقیقی shop data/config یا network share** پر ہوگی۔ Clean install،startup/shortcut،upgrade،uninstall اور data preservation کی جانچ الگ؛ اصل shop launch کی منظوری بعد میں۔

## اس checkpoint میں تبدیلی

صرف قبولیت اورbuild-readiness کی documentation۔ Application/guide code، 185 test files/4131 cases، 81 services، 39 SQL،version/colour/icon،build scripts اورworkflow template اصل ہیں۔ **نئی build،installer artifact یاfeature نہیں بنایا۔**
