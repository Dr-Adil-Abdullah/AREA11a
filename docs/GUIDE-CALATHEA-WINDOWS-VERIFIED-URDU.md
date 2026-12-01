# PT-118 — v0.160.1 Calathea کی اصل Windows test تصدیق

> **✅ PT-119 — مالک نے گائیڈ مکمل آزما کر منظور کر دی؛ مزید گائیڈ تبدیلی نہیں چاہیے۔** v0.160.1 کے 4131/4131 Windows tests بھی PASS ہیں۔ [قبولیت اور ٹیسٹ انسٹالر کی حیثیت](GUIDE-ACCEPTED-INSTALLER-READINESS-URDU.md)۔ ⏳ یہاں Windows/.NET/Inno دستیاب نہیں اور کوئی فعال build workflow نہیں؛ Setup.exe نہیں بنی۔ باقی ایپ کی جانچ اور production launch الگ ہیں۔ صرف documentation بدلی ہے۔


## ✅ مالک کا فراہم کردہ نتیجہ

```text
Build under test : v0.160.1 (Calathea)
Passed: 4131, Failed: 0, Skipped: 0, Total: 4131
Duration: 7 m 35 s
ALL GREEN - 4131 of 4131 cases passed, failed: 0
```

یہ **واقعی چلائی گئی مکمل Windows Core/Tests xUnit suite** کا نتیجہ ہے،محض متوقع count،Python یاsource check نہیں۔ v0.160.1 کے4131 tests اب UNRUN نہیں۔ پچھلی v0.160.0 کی چھ `GuidePreferenceTests` failures اس نئے مکمل run میں باقی نہیں؛انہیں دوبارہ pending نہیں کہا جائے گا۔

مالک نے ایک ہی نتیجے کا runner خلاصہ اوراصل test output دونوں بھیجے؛اسے دو الگ آزاد runs نہیں گنا۔ Log میںCore/Tests build output اورnet10.0 target موجود ہے۔ اصل run کاexact HEAD،SDK version اورrun date نہیں دی گئی؛موجودہ محفوظ source checkpoint `1314bb808d3622e3c6fbe1e6c045594b0d966bf9` ہے،مگراسے مالک کےrun سے آزادانہ معلوم شدہHEAD نہیں کہتے۔

## ⏳ اس سے کیا ثابت نہیں ہوا

- یہ output `Area11.Desktop` کی نئی v0.160.1 build یاwindow کھلنے کی الگ تصدیق نہیں۔ پرانی v0.160.0 کی Desktop build کامیابی تاریخی ثبوت ہے۔
- Theme بدلنے والا اصلWPF frozen-brush crash،System/Dark/Light/Reset cycle اورپہلے سے کھلے متن/tables کا درست رنگ لینا اب بھی عملی جانچ چاہتے ہیں۔ [سورس اصلاح اور crash کی تفصیل](GUIDE-PREFERENCES-WINDOWS-FIX-URDU.md)۔
- Back/Home/X،typed work/focus،بائیں overlay/Pin،clickable راستہ،1020×740/760×500،اردو اورDPI fit کےscreenshots/عملی نتیجہ نہیں ملا۔260/sidebar اوردیگرابتدائیbudgets حتمی ناپے ہوئے نہیں۔
- پچھلیbuild کی34 warnings یاcrash report میںذکرشدہ536 binding entries خودبخود حل شدہ نہیں۔ نیاtest log incremental build ہے؛warnings دوبارہ نہچھپناzero-warning ثبوت نہیں۔
- پوریsuitegreen ہوناپرنٹر/اسکینر،حقیقیcloud/backup-restore،بندش/retry کیتمامشرائط یاپوریایپ/installerکیقبولیت نہیں۔ اگلےمنظورشدہکاماورباقیجانچکیترتیباصلرہےگی؛portion6/installerخودسےشروعنہیں۔

## اگلا محدود قدم

نئی v0.160.1 میں Desktop build/guide کھول کر **System → Dark → Light → System → Reset**،پہلے سے کھلا article/table،Home/Back/X اور اصل کام/focus آزمائیں۔ کامیابی یا باقی خرابی کا اصل نتیجہ ریکارڈ ہوگا۔ انہی4131 tests کو بلاوجہ پھرUNRUN کہہ کر دوبارہ نہیں مانگیں گے؛اگلی code تبدیلی پر متعلقہ rerun الگ ہوگا۔

## اس checkpoint میں کیا بدلا

صرف نتائج اور باقی حدود کی documentation،feature-board کی generated checklist اور اسی branch پر publication۔ Application code،185 test files/4131 cases،SQL،version/colour/icon اورbuild scripts نہیں بدلے؛نئی build نہیں بنائی۔
