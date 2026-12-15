# حصہ ۲ — لازمی ابتدائی پاس ورڈ اور لاگ رازداری — نتیجہ

**نسخہ ۰٫۱۶۷٫۰ — Verbena** · ۳۰ نومبر ۲۰۲۶ · مرجع: [۱۶ حصے](REMAINING-16-PORTIONS-URDU.md) حصہ ۲

## اجازت اور دائرہ

مالک کے «نیکسٹ» پر **صرف حصہ ۲**؛حصہ ۳ یااس کے بعد کاکچھ نہیں۔ یہ مشین Windows نہیں ہے؛جانچ گٹ ہب کے Windows VM پر ہوئی ہے۔ ڈیسک پر عملی بیہیavier قبولیت کھلی ہے (نیچے)۔

## مسئلہ کیا تھا

صرف سائن اِن پردے پر تنبیہ تھی («the admin password is area11») — **پابندی نہیں**:کوئی بھی کاروباری پردہ کھول سکتاتھا، ریکوری دروازے سے بھی، اسٹاف PIN سے بھی۔ لاگ/ٹریل/کِریش رپورٹ میں `Environment.UserName`/`MachineName` اور صارف-پروفائل راستے سفر کرتے تھے۔

## کیا بنا (صفر پالیسی خاموش تبدیلی)

**۱۔ فیکٹری پاس ورڈ تک کاروباری پردہ بند — ایک ہی سڑک پر:**
`dotnet/Area11.Desktop/App.xaml.cs → OpenShell` — ہر داخلی راستہ (سائن اِن، «Forgot password?» ریکوری دروازہ، اسٹاف) اسی راستے سے گزرتا ہے؛`UsesDefaultOwnerPassword` true ہو تو کاروباری پردہ کبھی نہیں بنتا، logout/fresh sign-in لوٹتا ہے۔
- مالک کو **واحد دکان کا ایک بار کا لازمی تبدیلی ڈائیلاگ** `DefaultPasswordChangeWindow` ملتا ہے؛غیر-مالک (اسٹاف PIN) کے لیے پردہ بند رہتا ہے اور وضاحت والا باکس آتا ہے۔
- **نجاح ⇒ دوبارہ سائن اِن لازمی:** کامیاب تبدیلی کے بعد ڈیٹابیس دوبارہ جانچا جاتا ہے؛سیشن کا credential stamp بدل چکا ہوتا ہے،اس لیے مالک سائن اِن اسکرین پر واپس جاتا ہے اور **نئی پاس ورڈ سے** داخل ہوتا ہے۔ (متبادل — بغیر دوبارہ سائن اِن کا شفاف session re-bind — ریپو کی منظور شدہ سیشن ساخت میں گہرا تبدیلی ہوتا؛نہیں بنایا؛اگر مالک چاہے تو الگ اجازت سے بنایا جا سکتا ہے۔)
- **منسوخی ⇒** سیشن منسوخ؛کہیں کاروباری پردہ نہیں کُھلتا؛وارننگ باکس؛دوبارہ سائن اِن۔
- **ناکام لکھائی ⇒** ٹرانزیکشن پوری نہیں اترتی؛«The credential was not saved; no commit was made.»؛پردہ بند؛ڈائیلاگ کھلا رہتا ہے، دوبارہ کوشش یا منسوخی ممکن؛نصف ادھوری تبدیلی ممکن نہیں (ٹیسٹ موجود)۔
- **دوبارہ آغاز ⇒** `UsesDefaultOwnerPassword` ہر بار `Create()` سے ڈیٹابیس سے تازہ پڑھا جاتا ہے؛پابندی ری اسٹارٹ پر بھی برقرار (ٹیسٹ "RestartCase")۔
- **بیک اسٹاپ:** ڈائیلاگ کہتا ہے «ہو گیا» مگر ڈیٹابیس اب بھی فیکٹری لفظ سے تصدیق کرے تو حصہ کامیاب **نہیں** سمجھا جاتا؛پردہ بند رہتا ہے۔
- **فail-closed:** فیکٹری چیک کا اپنا پڑھنا ناکام ہو تو نتیجہ اب true (پردہ بند) ہے — پہلے false (پردہ کھلا) تھا؛یہ جان بوجھ کر مضبوطی ہے۔
- **ریکوری دروازہ چھیڑا نہیں:** مالک کی منظور شدہ بازیابی پالیسی ویسے کی ویسی ہے — گیٹ ریکوری راستے پر بھی لگتا ہے (پردہ بند)،یہ حصہ بذات خود پاس ورڈ تبدیلی کا واحد راستہ ہے۔

**۲۔ لاگ رازداری (محدود اصلاح):**
- نیا `LogRedactor` (Core): صارف-پروفائل راستے (`C:\Users\<نام>`، دُہری ب slash اقسام، `/home/<نام>`) اور secret key=value جوڑے (`password=`، `pin:`، `recovery word =`، `token`، `credential`) `***` میں بدلتا ہے؛عام نثر کبھی نہیں چھیڑی جاتی۔
- `CrashLog.Build` — پوری رپورٹ redact ہو کر لکھی جاتی ہے؛`Computer :` اب `hidden`۔
- `RunTrail` — تمام lines لکھنے سے پہلے redact؛header میں `Computer: hidden` / `Windows : hidden` / `Folder :` redacted؛سیشن ختم لائن میں اب **رੋਲ** (آدمی نہیں)۔
- `AppServices` — اسٹارٹ اپ لاگ سے `as {Environment.UserName}` ہٹا دیا۔ ٹریل کی `signed in` لائن اب رول دکھاتی ہے۔
- دکان کی روزمرہ لاگ (`app-*.log`، shop folder، support کیلئے بھیجی نہیں جاتی) میں عملی نام برقرار — جان بوجھ کر؛ محدود اصلاح کا یہی مطلب ہے۔
- `RunTrail.Step` اور `CrashLog` رپورٹ **بھیجے جانے والے دستاویزات ہیں** — اس لیے وہاں سخت تبدیلیاں ہیں؛یہی فرق ہے۔

**۳۔ ورژن اور اس کا لازمی نمبر:** ریپو کے قانون کے مطابق کوڈ بدلتے ہی ورژن ۰٫۱۶۷٫۰/Verbena/#6E4A3A؛`Directory.Build.props`،`Theme.xaml`،`area11.ico` (دوبارہ بنائی)،`START-AREA11.bat`،`RUN-TESTS.cmd`،`SEND-REPORT.cmd`،`CHECKLIST-URDU.md/.html`،`VERSIONS.md` ہم آہنگ؛`tools/check_repo.py` **156 checks OK** (اس دوران `RUN-TESTS.cmd` کا EXPECTED 4293→4314 ہونے کو پکڑا — یہی اس کا کام ہے)۔ `ReleasedOn=2026-11-30` — اس ماحول کی تاریخ؛۱۰ نومبر والا تاریخی اجرا لیبل محفوظ؛difference اب بھی حل نہیں کیا (گھنٹہ بند نہیں)۔

## جانچیں جو کی گئیں (پلان کی مانگ کے مطابق)

| پلان کی شرط | ثبوت | کہاں |
|---|---|---|
| پہلا داخلہ | `FreshInstall_FactoryWordOpensTheSeat_AndBusinessStaysClosed`؛وینڈوز بلڈ میں 21 نئے کیس داخل | `DefaultPasswordTests.cs`؛CI رن |
| غلط تصدیق | `Change_RejectsMismatch_AndWritesNothing`،`Change_RejectsAShortPassword`،`Change_RefusesTheFactoryWordItself` (صفر لکھائی) | `DefaultPasswordTests.cs` |
| منسوخی | ڈائیلاگ کا Cancel/X → سیشن منسوخ، پردہ بند، دوبارہ سائن اِن؛UI قبولیت Windows پر کھلی | `DefaultPasswordChangeWindow.xaml.cs`؛`App.xaml.cs` |
| لکھائی خرابی | `AFailedWrite_FailsClosed_AndNothingIsHalfWritten` — `users` ٹیبل عارضی rename کرکے ثبوت کہ نصف تبدیلی ممکن نہیں؛پڑھائی خرابی fail-closed (`SeedService`) | `DefaultPasswordTests.cs`؛`SeedService.cs` |
| دوبارہ آغاز | `ChangePersistsAcrossAFreshServiceInstance_TheRestartCase` | `DefaultPasswordTests.cs` |
| موجودہ درست اکاؤنٹ | `Change_Succeeds_FactoryStopsWorking_NewPasswordWorks` (نئی لاگ اِن کامیاب،پرانا `area11` فیل) | `DefaultPasswordTests.cs` |
| حساس متن کی منفی جانچ | `CrashReportText_RedactsUserProfilePathsAndSecretPairs`،`RunTrail_HidesComputerAndAccountName_AndRedactsLinesSentForSupport`،`LogRedactor_*` (۱۰ نظریے) | `DefaultPasswordTests.cs` |
| غیر-مالک ناقابلِ تبدیلی | `NonOwnerCannotChangeTheOwnerPassword` | `DefaultPasswordTests.cs` |
| آڈٹ بلا سیکریٹ | `TheAuditRecordsTheChange_NeverThePassword` (`secret_change`،نیا پاس ورڈ کہیں نہیں) | `DefaultPasswordTests.cs` |

**کل نئے کیس: 21** (4293 → **4314**)۔ ایک دھیان: پہلے `users` ٹیبل rename کا پہلا ورژن ایک ہی scope میں دو `connection` متغیرات ڈیکلیئر کرتا تھا — ریپو کا C# چیکر نے پکڑا؛درست کرکے دوبارہ جانچا۔

## اصل ونڈوز بلڈ/لاگ

- [رن 46484611109](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46484611109)،جاب `142080714069`،head `60b4ad8` (کمٹ `ed23b9d` + `60b4ad8`): **۰ خرابیاں،۳۲ انتباہات**؛**4314 PASS / 0 FAIL / 0 SKIP** (2m33s)؛الگ ۱۱ WPF صفحہ ساز قدم **سب PASS**؛Repository checks اور C# grammar (523 files) **OK**؛`tools/check_repo.py` 156/156۔
- پہلا dispatch [رن 46483481922](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46483481922) (head `ed23b9d`) میں 4313 PASS — اس کے بعد لکھائی-خرابی ٹیسٹ اور EXPECTED 4314 شامل کرکے 60b4ad8 پر دوبارہ dispatch کیا گیا؛حتمی ثبوت 46484611109 ہے۔
- محفوظ نقلیں: [portion-2-windows-run.json](evidence/portion-2-windows-run.json)،[portion-2-windows-annotations.json](evidence/portion-2-windows-annotations.json) (SHA-256 `docs/evidence/README-URDU.md` میں) — artifact retention ۱۴ دن،اس لیے نقلیں یہاں محفوظ ہیں۔
- **۳۲ انتباہات پھر بھی «۳۲» ہی ہیں** — tail-echo ہر رن میں بدلتا ہے؛مقام وار اتحاد اب بھی صرف ۱۶ تک پہنچتا ہے؛~۱۶ اب بھی Windows مشین کے مکمل لاگ میں ہیں (حصہ ۱ کی حد برقرار)۔

## حدود — عملی قبولیت ابھی کھلی

- اصل Windows ڈیسک ٹاپ پر پورا فلو (سائن اِن → area11 → لازمی ڈائیلاگ → کامیابی → دوبارہ سائن اِن → کاروباری پردہ) — **خود نہیں آزمایا**؛یہ ناگزیر ہے Windows مشین پر ( حصہ ۱۶)۔ خودکار جانچ Desktop XAML event flow کا متبادل نہیں۔
- Kiosk/fullscreen پہلی تنصیب کا فلو، اسٹاف کے لیے وضاحتی باکس کی پڑھائی، × بندش کے دوران ڈائیلاگ — Windows قبولیت کھلی۔
- لاگ کی عملی ضروریات کے اپنے معیار پر:«مالک سے بھیجنے کے بعد support کیا دیکھتا ہے» کا مکمل آڈٹ نہیں (حصہ ۱۳)۔
- یہ حصہ **پوری ایپ کے ۳۲ انتباہات یاہیں پالیسی بدلنے کی اجازت نہیں لیتا**؛کوئی مالی حساب/رعایت/اسٹاک/گائیڈ ٹچ نہیں۔

## commits اور ریموٹ

- `ed23b9d` — حصہ ۲ نفاذ (v0.167.0)؛`60b4ad8` — لکھائی خرابی ٹیسٹ + EXPECTED 4314
- `arena/5ed934d6-area11a` ریموٹ پر سنک؛ورکنگ ٹری صاف؛چھونا ہی نہیں ہے کسی محفوظ حصے/مالی/گائیڈ کا
