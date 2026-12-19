# اصل سابق ونڈوز ثبوت — مستقل حوالگی نقل

یہ اصل سابق رن کی پہلے GitHub CLI/API سے حاصل شدہ،اس ماحول کی عارضی فائلوں سے بعینہٖ محفوظ مشینی نقل ہے؛نئی رن،آزاد ڈیجیٹل دستخط یاہرcompilerwarningکا مکمل log نہیں۔ کوئی دکان DB،تصویر،credential یااصل صارف لاگ شامل نہیں۔ رن کا کوڈ `3ca46eba2a46c25f5f660d7c85190545b22ddde5`،رن `46454344106`،جاب `141973088186`۔

- [اصل گٹ ہب رن](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46454344106)
- [مشینی run/job/step نتیجہ](print-part5-windows-run.json)
- [اصل check annotations](print-part5-windows-annotations.json):بلڈ/ٹیسٹ خلاصےاورCIاطلاعات؛اس میںCIکیNodeتنبیہکو۳۲compilerwarningsمیںخودسےجمع نہ کریں۔
- [انسانی رپورٹ:جانچا کمٹ،اعداد،محفوظ کوڈ اورحدود](../WINDOWS-DIRECT-PRINT-PART5-CONTINUATION-URDU.md#L57)

۴۲۹۳مرکزی کامیاب/صفر ناکام/صفر چھوڑے گئے،صفر بلڈ errors/۳۲warnings،الگ۱۱WPFصفحہ سازجانچیں؛یہ hardware/button clicks نہیں۔ مکمل test TRXاورتمامrawbuildoutputان دوAPIنقلوںمیںنہیں؛اصلworkflowکیartifactretention۱۴دنہے،بعدمیںدستیابنہہو تو مکمل لاگ رکھنے کا دعویٰ نہ کریں۔ Python/فائل تقابل کے پچھلےنتائج انسانی رپورٹ میں ہیں؛اسے نئےماحول میں دوبارہ چلنا نہ کہیں۔

Git/APItimestampsاورفراہم کردہ موجودہ تاریخ میں فرق نامعلوم؛اصل bytes/timestampsمحفوظ،تبدیل نہیں کیے۔ SHA256ذیل میں اصل عارضی ماخذاوراس نقل کی بعینہٖمطابقت بتاتا ہے،ماخذکی آزاد authenticityکی سند نہیں۔

|فائل|SHA256|
|---|---|
|`print-part5-windows-run.json`|`f2d524bb38b6120f4dd8933f8cf4b4631f92cb172dfd6580703952e708424f76`|
|`print-part5-windows-annotations.json`|`ea1b52ca184498bd53a118059c6b7cf6f32f008ae808c4058a611107271d3bee`|

## حصہ ۱ کی تازہ وینڈوز رن کی نقلیں (۳۰ نومبر ۲۰۲۶)

مالک کے «نیکسٹ» پر حصہ ۱ مکمل کرنے کے بعد اسی (دستاویزی) درخت پر [دوبارہ وینڈوز رن 46480810277](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46480810277)،جاب `142067302085`،head `be00e72` — **0 errors/32 warnings؛4293 PASS/0 FAIL/0 SKIP؛۱۱/۱۱ WPF صفحہ ساز PASS**۔ یہ اصل Windows ثبوت ہے (کوئی مقامی .NET نہیں)؛نئی رن ہے،پرانی رن کی جگہ نہیں لیتی:

- [رن/جاب نتیجہ](portion-1-windows-run.json) (conclusion/headSha/steps؛14 دن artifact retention)
- [Check-run annotations](portion-1-windows-annotations.json) — جزوی tail؛CI کی Node انتباہ compiler warnings میں شمار نہ کریں

|فائل|SHA-256|
|---|---|
|`portion-1-windows-run.json`|`d5c92cee1520471369360b1f67578fc216058a1e62e51678869138d46760e880`|
|`portion-1-windows-annotations.json`|`003e2b087afd3473b7216ddb7ecb53960f47d24d3bcb7380d5054e09115e9be7`|

## حصہ ۲ کی تازہ وینڈوز رن کی نقلیں (۳۰ نومبر ۲۰۲۶)

مالک کے «نیکسٹ» پر حصہ ۲ مکمل کرنے کے بعد [وینڈوز رن 46484611109](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46484611109)،جاب `142080714069`،head `60b4ad8` — **0 errors/32 warnings؛4314 PASS/0 FAIL/0 SKIP؛۱۱/۱۱ WPF صفحہ ساز PASS**۔ اس سے پہلے dispatch [رن 46483481922](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46483481922) (head `ed23b9d`) 4313 PASS — لکھائی-خرابی ٹیسٹ شامل کرنے پر دوبارہ dispatch اور 4314 کی تکمیل؛حتمی ثبوت اسی رن کو سمجھا جائے:

- [رن/جاب نتیجہ](portion-2-windows-run.json) (conclusion/headSha/steps؛14 دن artifact retention)
- [Check-run annotations](portion-2-windows-annotations.json) — tail؛اس میں بھی CI کے Node/analyser انتباہ compiler warnings میں شمار نہ کریں

|فائل|SHA-256|
|---|---|
|`portion-2-windows-run.json`|`a1e9288dbc0d60cf620cfde82b13a2b4d8c4cc7ff0c3c59c411ea8a83c93cf17`|
|`portion-2-windows-annotations.json`|`d3e5618a3a660abdfc1081f82ba4a711fc877b9c8e7dc9558e0b4166622bea28`|

## حصہ ۳ کی تازہ وینڈوز رن کی نقلیں (۳۰ نومبر ۲۰۲۶)

مالک کے «نیکسٹ» پر حصہ ۳ مکمل کرنے کے بعد [وینڈوز رن 46567323166](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46567323166)،جاب `142369470759`،head `be691b0` (commit `be691b03ab21f0127236bbdceddff51bb38ef3d1`) — **0 errors/32 warnings؛4326 PASS/0 FAIL/0 SKIP؛۱۱/۱۱ WPF صفحہ ساز PASS**۔ اس سے پہلے dispatch `46567079450` (head `b97cbf3`) دو compiler errors کے ساتھ ناکام؛درستگی و دوبارہ dispatch، حتمی ثبوت یہی رن ہے:

- [رن/جاب نتیجہ](portion-3-windows-run.json) (conclusion/headSha/steps؛14 دن artifact retention)
- [Check-run annotations](portion-3-windows-annotations.json) — tail؛CI کے Node/analyser انتباہ compiler warnings میں شمار نہ کریں

|فائل|SHA-256|
|---|---|
|`portion-3-windows-run.json`|`ae07e009b6330997c85cdc4a232452f3324a3deaadf16a91ce490acc0ca05c78`|
|`portion-3-windows-annotations.json`|`2f44c19b0e759e579b71e9c422eb12e8f28daf041cb7a0505844d589622f6928`|
