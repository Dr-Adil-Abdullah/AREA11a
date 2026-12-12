# حصہ ۳ — مستقل دوبارہ کوشش کی مشترک بنیاد — نتیجہ

**نسخہ ۰٫۱۶۸٫۰ — Delphinium** · ۳۰ نومبر ۲۰۲۶ · مرجع: [۱۶ حصے](REMAINING-16-PORTIONS-URDU.md) حصہ ۳

## دائرہ اور اجازت (مالک کے طے کردہ)

مالک کے «نیکسٹ» پر **صرف حصہ ۳**؛ حصہ ۴ یا مالی صفحے (بل، واپسی، کھاتہ) **بالکل نہیں** چھیڑے گئے۔ مالک نے پہلے تجاویز پر تصادق دیا:

- دائرہ: **پوری دکان — سب کاؤنٹر** (LAN پر ایک مشترک فائل کی وجہ سے قدرتی طور پر کام کرتا ہے)
- ذخیرہ: **دکان کی SQLite ڈیٹابیس میں نئی جدول** — `migration 040_operation_identity.sql`
- نامعلوم انجام: **پردہ بند — پہلے مالک/مینیجر تصدیق کریں، پھر ہی دوبارہ کوشش ممکن**
- ریکارڈ: **ہمیشہ رکھے جائیں، کوئی صفائی/حذف نہیں**
- مثال: **صرف ایک کم خطرے کا راستہ — پروڈکٹ create (آئٹم داخلہ)**؛دیگر صفحات حصے ۴ اور اس کے بعد کے مراحل میں

## مسئلہ کیا تھا

ریپو میں مکمل طور پر صرف عارضی میموری گارڈ `PostingAttemptGuard` تھا — ایپ بند/کرش ہو جائے یا عمل ادھورا رہ جائے تو درخواست کی کوئی مستقل شناخت نہیں بنتی تھی، اور ثابت نہیں ہوتا تھا کہ فروش/کمپیوٹر نے «کامیاب شدہ» لکھائی اصل میں کی تھی یا نہیں۔ دہرانے پر دوہرا اندراج ممکن تھا؛ کوئی موجودہ مائگریشن میں `operation_identity` نہیں تھی۔

## کیا بنایا

**۱۔ نیا ٹیبل — `operation_identity` (migration 040):**
`operation_id` (GUID)، `shop_key` (دکان کی داخلی شناخت `shop.instance_id`، settings میں ایک بار بنتی ہے، کبھی نہیں بدلتی)، `operation` (کب، کہاں)، `content_hash` (SHA-256)، `status` (`pending|committed|unknown|failed|resolved`), `result_json`, `note` (صرف آپریشن اور مختصر نام — کبھی قیمت/راز نہیں), اوقات۔ انڈیکس `status` اور `operation, created_at` پر۔ **ریکارڈ کبھی حذف نہیں ہوتا**۔

**۲۔ دو الگ ٹرانزیکشنز (جان بوجھ کر):**
- **Tx A** — کاروباری لکھائی سے پہلے: دکان کی داخلی شناخت یقینی بنا کر `pending` قطار ڈالی جاتی ہے (داخلہ خود واحد مستقل ثبوت)۔
- **Tx B** — اصل کاروباری لکھائی (پروڈکٹ کا INSERT) اور **اسی ٹرانزیکشن میں** صف `committed` + نتیجہ (`{"id":N}`) — آدھا لکھا کبھی نہیں۔

**۳۔ نتیجہ کی چار صورتیں (`OperationIdentityService`):**
- صف `committed` ہے ⇒ کاروباری لکھائی **دوبارہ نہیں ہوگی**؛محفوظ نتیجہ لوٹایا جاتا ہے (پروڈکٹ کا ID) — دوبارہ دباؤ/دوبارہ کوشش دونوں پر دوہرا اندراج ناممکن۔
- `content_hash` مختلف، صف `pending|unknown|committed|resolved` ⇒ **ہمیشہ انکار** (شناخت توڑ کر مواد بدلنا ممنوع)۔
- صف `failed` (مانیٹر شدہ rollback) + بدلتا مواد ⇒ اجازت — مواد درست کر کے محفوظ ریٹرائی (بقیہ ٹیبل کے ساتھ)۔
- صف `unknown` ⇒ **مالک/مینیجر کی تصدیق کے بغیر لکھائی ممنوع**؛تکثیری دروازے بند۔

**۴۔ بندش کے بعد پہچان:**
ہر آغاز پر `MarkInterrupted()` — تمام پرانی `pending` قطاریں `unknown` ہو جاتی ہیں، لاگ میں انتباہ + ایک آڈٹ صف (`operation_identity_interrupted`، صرف تعداد — کوئی نام/قیمت نہیں)۔ شیل کھلنے سے پہلے (پاس ورڈ گیٹ کے بعد، `App.xaml.cs → VerifyInterruptedOperations`) مالک/مینیجر سے **ہر ادھورے عمل پر ایک سوال**: «کیا یہ آئٹم پروڈکٹ لسٹ میں موجود ہے؟» ہاں ⇒ `resolved` (بند، دوبارہ کبھی نہیں چلے گا)؛نہیں ⇒ `failed` (محفوظ ریٹرائی کھل جاتی ہے)۔ کیشیئر تصدیق نہیں کر سکتا — خود تصدیق کا حق نہیں؛لاگ میں صرف رولسطر باقی۔

**۵۔ مثال راستہ — پروڈکٹ create فقط:**
`ProductService.Create(..., string? operationId)` — غیرمثال کالرسز / پرانے ٹیسٹس **بالکل غیرمتاثر** (optional parameter؛identity skip اگر null)۔ `ProductsViewModel` کا نیا فارم ہر fresh editor instance میں نیا GUID بناتا ہے؛سب جاری کام ایک ہی شناخت بانٹتے ہیں۔ کامیاب سیو پر فارم خود ایک بار عملی شناخت محفوظ کر چکا ہوتا ہے؛× بند/کرش پر شناخت ری سیٹ۔ نیا آئٹم لسٹ میں نہیں ملا ⇒ مالک «نہیں» کہہ کر ریٹرائی ممکن (ٹیسٹس موجود)۔

**۶۔ لاگ/آڈٹ میں مواد نہیں:**
`content_hash` ہے، متن نہیں؛`note` صرف آپریشن اور مختصر نام (80 حروف)؛کہیں بھی قیمت/PIN/پاس ورڈ نہیں۔ تصدیق پر `operation_identity_verify` آڈٹ میں صرف `present|absent` مثال۔

## فیصلے

- **نتیجہ فوراً، عمل دوبارہ نہیں** (at-least-once + مواد کا پابند، effectively-once) — مالک کی پسند (پوری دکان، دائمی ریکارڈ) کے مطابق۔
- **نامعلوم ≠ دوبارہ کوشش** — پردہ بند، مالک تصدیق؛پہلے «ابھی کر لو» والا کوئی راستہ نہیں، سوائے مالک کے «نہیں ملی» کے۔
- **مثال صرف create** — ترامیم/ڈیلیٹ/قیمت بدلنا/بلز/واپسی/کھاتہ — ہر ایک الگ جائزہ (حصے ۴–۱۶)۔ مضبوط، کم خطرے والا (پروڈکٹ create = آئٹم داخلہ) — مالک کا طے۔
- **دوبارہ آغاز پر کوئی خودکار retry نہیں** — کبھی نہیں۔

## جانچیں

**12 نئے ٹیسٹ** (`OperationIdentityTests.cs`)؛متوقع کل **4314 → 4326**:

| شرط | ثبوت |
|---|---|
| ٹیبل موجود | `TheMigrationCreatesTheTable` (migration 040 خود بخود template میں) |
| مثال راستہ کام کرتا ہے | `CreateWithout_Identity_IsTheUnchangedLegacyPath` |
| دہرانے پر وہی نتیجہ / دوہرا اندراج ناممکن | `RetryingTheSameIdentity_ReturnsTheFirstResult_WithoutRepeatingTheWrite` (ایک صف، وہی ID، انتباہ کے ساتھ) |
| بدلتا مواد ⇒ ہمیشہ انکار | `TheSameIdentityWithDifferentDetails_IsRefused_AndWritesNothing` |
| نامعلوم انجام ⇒ پہلے مالک تصدیق؛absent ⇒ محفوظ ریٹرائی | `AnInterruptedRequest_NeedsTheOwnersVerification_AbsentMeansRetryIsSafe` |
| تصدیق present ⇒ بند، دوبارہ کبھی نہیں | `VerifiedPresent_ClosesTheInterruptedRequestForever` |
| rollback مانیٹر ⇒ `failed`، درستگی ریٹرائی | `AConfirmedRollback_MarksTheIdentityFailed_AndAFixedRetryMayProceed` (بارکوڈ دوہرا) |
| دکان کی داخلی شناخت ایک بار | `TheShopKey_IsGeneratedOnce_AndKeptAcrossSessions` |
| آغاز صفائی صرف pending | `TheStartupSweep_ReportsNoInterruptions_WhenNothingWasInFlight` |
| کیشیئر نااہل | `ACashier_CannotVerifyAnInterruptedOperation` |
| آڈٹ میں مواد نہیں | `Verification_IsAudited_NeverWithContent` |
| ہیش کی پابندی | `TheContentHash_IsStableForTheSameDetails_AndDifferentForChangedDetails` |

```text
// ٹٹول (لوکل): tools/check_repo.py → 156/156 OK (526 C# files, static members 0)
```

## اصل ونڈوز بلڈ/لاگ (حتمی)

- commit `b97cbf3` پر پہلا dispatch [رن 46567079450](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46567079450) — **build FAILED: 2 compiler errors** (pattern variable `id` کا ٹکراؤ؛`List<int>`/`int[]` ناہمواری) — دونوں `ProductService.cs` میں میرے کوڈ کی تھیں؛کوئی عملی دکان/مالی کام کا اثر نہیں۔
- درستگی کے بعد دوبارہ dispatch [رن 46567323166](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46567323166)،جاب `142369470759`،head `be691b0` (commit `be691b03ab21f0127236bbdceddff51bb38ef3d1`): **۰ خرابیاں،۳۲ انتباہات؛4326 PASS / 0 FAIL / 0 SKIP**؛الگ ۱۱ WPF صفحہ ساز قدم سب PASS؛Repository checks اور C# grammar (526 files) OK؛`tools/check_repo.py` 156/156۔
- ۳۲ انتباہات وہی سابق فہرست (tail-echo بدلتا ہے؛جزوی chip value ہر رن میں بدل سکتی ہے)؛ حصہ ۱ کی معلوم حد برقرار (≈۱۶ مقامات Windows مشین کے مکمل لاگ میں)۔
- محفوظ نقلیں: [portion-3-windows-run.json](evidence/portion-3-windows-run.json)،[portion-3-windows-annotations.json](evidence/portion-3-windows-annotations.json) (SHA-256 `docs/evidence/README-URDU.md` میں)؛14 دن artifact retention۔

## کمٹس

- `b97cbf3` — حصہ ۳ نفاذ + ورژن (v0.168.0)؛`be691b0` — compiler خطائیں درست
- `arena/5ed934d6-area11a` ریموٹ پر سنک؛ورکنگ ٹری صاف

## حدود — عملی قبولیت کھلی

- **اصل Windows پر عملی فلو** — لسٹ کھول کر تصدیق باکس کا جواب دینا، × بند/کرش کے بعد ری اسٹارٹ — خود نہیں آزمایا؛Windows قبولیت کھلی (حصہ ۱ اور ۲ کی طرح)۔
- مثال میں صرف پروڈکٹ create شامل؛دوسرے صفحات حصے ۴–۱۶ میں۔ مالی صفحات (بل/واپسی/کھاتہ) **جان بوجھ کر بند**۔
- LAN پر ایک مشترک فائل میں ممکن ہے کہ ایک کاؤنٹر کا ادھورا ریکارڈ دوسرے کاؤنٹر آن کھلنے پر `unknown` بن جائے — یہی مطلوبہ رویہ ہے؛لیکن اس کی جانچ اصل دو کاؤنٹر پر نہیں ہوئی۔
- یہ حصہ ۳ کسی Windows ڈرائیور/پرنٹر/DPI کی قبولیت نہیں؛مکمل 32 انتباہات کی حتمی درجہ بندی حصہ ۱۳ میں ہے۔
- `shop.instance_id` اسی ڈیٹابیس ریسٹور/بیک اپ کے ساتھ جاتی ہے — بیک اپ درست ہے (حصہ ۱۱ اسی عمل کی گارنٹی دے گا)۔

## کمٹس

- `git log` کے ذریعہ بتائیں — آخری کمٹ ID عموماً اسی رپورٹ میں ذکر کے بغیر، ناقابلِ اعتبار ہیش دعویٰ نہیں کیا جاتا۔
