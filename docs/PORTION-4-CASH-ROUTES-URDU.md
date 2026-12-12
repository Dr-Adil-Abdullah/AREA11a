# حصہ ۴ — مالی راستوں میں مستقل شناخت (صرف سیدھے پیسے والے راستے) — نتیجہ

**نسخہ ۰٫۱۶۹٫۰ — Heliotrope** · ۱ دسمبر ۲۰۲۶ · مرجع: [۱۶ حصے](REMAINING-16-PORTIONS-URDU.md) حصہ ۴ · پیش خیمہ: [حصہ ۳ رپورٹ](PORTION-3-DURABLE-IDENTITY-URDU.md)

## دائرہ اور اجازت (مالک کے طے کردہ)

مالک کے «نیکسٹ» پر **صرف حصہ ۴**، اور اس میں **صرف پانچ سیدھے پیسے والے راستے** — مالک کے واضح اختیار کے مطابق:

| راستہ | سروس | شناخت کی قسم (`operation`) |
|---|---|---|
| واپسی (کسٹمر ریٹرن) | `ReturnService.Create` | `return.create` |
| گاہک وصولی (کھاتہ) | `CustomerLedgerService.Collect` | `collection.create` |
| سپلائر ادائیگی | `SupplierLedgerService.Pay` | `payment.create` |
| خرچ | `ExpenseService.AddExpense` | `expense.create` |
| مال نکلنا (cash + goods دونوں) | `ExpenseService.AddDrawing` | `drawing.create` |

- **جان بوجھ کر شامل نہیں:** فروخت (Sale)، خرید (Purchase)، اسٹاک گنتی (stock-take)، نقصان/کمی کی تسنید (stock-minus review)، اور متعلقہ ڈرافٹ (document drafts) — سب اگلے حصوں کے فیصلے ہیں؛ڈرافٹ نظام بعینہٖمحفوظ۔ مالی فارمولے، اصل رعایت/تقسیم، تاریخی بلز اور پرانی شناختیں **نہیں چھیڑے گئے**۔
- دائرہ: پوری دکان — سب کاؤنٹر؛ذخیرہ: دکان کی SQLite؛ریکارڈز ہمیشہ رکھے جائیں؛نامعلوم انجام: صرف مالک/مینیجر تصدیق پہلے — حصہ ۳ کی بنیاد بعینہٖ۔
- مثال/ڈھانچہ: ہر راستے میں **پہلے** سستی جانچیں (خرابی/صفر مقدار/نامعلوم کیٹیگری/مالک نہیں) — تاکہ کوئی ادھورا شناخت ریکارڈ بےوجہ نہ بنے؛پھر Tx A (pending)، پھر کاروباری Tx میں **اسی ٹرانزیکشن کے ساتھ** `Complete` (committed + نتیجہ)۔ دوہرا مالی اندراج اب ان پانچ راستوں پر بھی ناممکن ہے۔

## مسئلہ کیا تھا

حصہ ۳ نے مشترک بنیاد (`operation_identity`، migration 040) اور ایک مثال راستہ (پروڈکٹ create) دیا تھا۔ لیکن خرچ، وصولی، ادائیگی، واپسی اور مال نکلنا — جہاں اصل پیسے جاتے ہیں — اب بھی صرف عارضی میموری گارڈ (`PostingAttemptGuard`) پر تھے: کرش/بندش/جواب کھونے پر دوہرا اندراج ممکن تھا، اور دوبارہ کوشش پر پرانی رسید/کوڈ کے بجائے صرف خطا پیغام ملتا۔

## کیا بنایا

**۱۔ مشترک بنیاد پر پانچ نئے راستے (کوئی نیا میکانزم نہیں):**
ہر راستہ: `BeginComposed` (دکان کی داخلی شناخت + content_hash سے بندھی) → کامیابی پر replay/refusal، failure modes حصہ ۳ کے مطابق؛کاروباری لکھائی کے ساتھ **اسی Tx میں** `Complete`؛مانیٹر شدہ rollback ⇒ `failed` (محفوظ ریٹرائی)؛کرش ⇒ اگلے آغاز میں `unknown` ⇒ مالک/مینیجر تصدیق کے بغیر ممنوع (اب **ہر قسم کے عمل کے لیے الگ واضح عبارت**، مثلاً «کیا یہ واپسی واپسیوں کی لسٹ میں درج ہے؟»؛نامعلوم قسم کے لیے محفوظ عمومی عبارت)۔

**۲۔ Replay (جواب کھو گیا ⇒ وہی نتیجہ، دوبارہ نہیں):**
`AlreadyCommitted` پر محفوظ نتیجہ (وہی رسید/کوڈ/رقم) لوٹایا جاتا ہے اور انتباہ کے ساتھ «not saved again / not received again / not paid again / not recorded again» — اندراج **دوبارہ کبھی نہیں** ہوتا؛آڈٹ/اسٹاک/بیلنس میں کچھ نیا نہیں لکھا جاتا۔ خرچ/مال نکلنا/واپسی کے نتائج میں warning اب **value** میں سفر کرتا ہے (`Warnings` اب قابلِ ترتیب)، کھاتہ/سپلائر نتائج کے لیے envelope انتباہ (ان ماڈلز میں Warnings فیلڈ نہیں — جان بوجھ کر مدعمة)۔

**۳۔ Startup تصدیق پرامپٹ میں واضح عبارت:**
`OperationIdentityService.VerificationQuestion(operation)` — ایک ذریعہ؛`App.xaml.cs` اب ہر ادھورے عمل کے لیے اس کی قسم کے مطابق اردو سوال دکھاتا ہے (پروڈکٹ = پہلے جیسا؛collection/payment/expense/drawing/return = نئے سوالات؛نامعلوم/نیا راستہ ⇒ عمومی عبارت)۔

**۴۔ شناخت اختیاری پیرامیٹر:**
ہر سروس کے طریقہ میں `string? operationId = null` — پرانے/بغیر شناخت کے کال بالکل غیرمتاثر (legacy path)۔ ViewModels ہر fresh editor instance کے لیے نیا GUID بناتے ہیں؛Commit کے بعد فوری نیا GUID (شناخت "خرچ ہو چکی" — اگلی باضابطہ درخواست تازہ)۔

**۵۔ Counter-integrity کی جانچ بغیر تبدیلی کے پاس:**
`tools/check_repo.py` کا Pos/Returns اسی-tx ترتیب کا حکم (Tx → RequirePostingReader → literal `return Save(connection, input, reader);`) **فائل میں بعینہٖ** برقرار رکھا گیا — `ReturnService.Create` میں ایک مقامی پل (local function) identity کو `SaveCore` تک پہنچاتا ہے؛checker میں ایک لفظ بھی نہیں بدلا۔

## فیصلے

- **پانچ راستے صرف** — فروخت/خرید/گنتی/کمی نظر حصہ ۴ میں نہیں (مالک کی صراحت)؛اسٹاک-مائنس کبھی بغیر اجازت نہیں شامل کیا گیا۔
- **ڈرافٹ بغیر تبدیلی** — محفوظ ڈرافٹ نظام کا مالک ہے؛identity اس کے متوازی چلتی ہے، اس کی جگہ نہیں۔
- **نتیجہ فوراً، عمل دوبارہ نہیں** — مالک کے دائمی ریکارڈ کے اصول کے مطابق (حصہ ۳)۔
- **نامعلوم ≠ دوبارہ کوشش** — سب راستوں پر مالک/مینیجر تصدیق؛کیشیئر نااہل۔
- **مالی فارمولے/تاریخی بل/پہلے سے committed شناختیں نہیں چھیڑیں گے** — codemod نہیں؛صرف اختیاری parameter اور داخلی ترتیب۔
- **خرچ کی «نامعلوم کیٹیگری» اور صفر/منفی مقدار** — شناخت بننے سے پہلے مسترد (کوئی ادھورا pending ریکارڈ نہیں)۔
- شکرانہ: سیدھے پیسے والے راستوں پر replay کا نیا کوڈ `ReplayCommitted/Replay*` + `Refused*` کے طور پر ہر سروس میں الگ (ایک مشترک مددگار تک واپس نہیں لایا گیا — ہر راستے کی عبارت اپنی جگہ واضح رہے)۔

## جانچیں

**17 نئے ٹیسٹ** (`dotnet/Area11.Tests/OperationIdentityCashRoutesTests.cs`)؛متوقع کل **4326 → 4343** (facts 2671 + inline 1672):

| شرط | ثبوت |
|---|---|
| واپسی دہرانے پر وہی نتیجہ | `ARepeatedReturnPress_ReplaysTheSavedReturn_WithoutDoublingIt` |
| بدلتا مواد ⇒ انکار | `TheSameReturnIdentity_DifferentDetails_IsRefused_AndWritesNothing` |
| ریٹرن overshoot rollback ⇒ failed ⇒ درست ریٹرائی | `AReturnThatOvershootsTheBill_RollsBack_MarksFailed_AndAFixedRetryProceeds` |
| واپسی interrupted ⇒ مالک تصدیق؛absent ⇒ ریٹرائی | `AnInterruptedReturn_WaitsForVerification_ThenRetryIsAllowedWhenAbsent` |
| present ⇒ ہمیشہ بند | `AVerifiedPresentReturn_IsClosedForever_NeverRetried` |
| گاہک وصولی دہرانے پر وہی رسید | `ARepeatedCollectionPress_ReplaysTheSameReceipt_WithoutCollectingTwice` |
| بیلنس سے زیادہ ⇒ rollback ⇒ failed ⇒ ریٹرائی | `ACollectionAboveTheBalance_RollsBack_MarksFailed_AndAFixedRetryProceeds` |
| سپلائر ادائیگی دہرانے پر وہی رسید | `ARepeatedSupplierPaymentPress_ReplaysTheSameReceipt_WithoutPayingTwice` |
| payable سے زیادہ ⇒ rollback ⇒ failed ⇒ ریٹرائی | `ASupplierPaymentAboveThePayable_RollsBack_MarksFailed_AndAFixedRetryProceeds` |
| خرچ دہرانے پر وہی Id | `ARepeatedExpensePress_ReplaysTheSavedExpense_WithoutWritingTwice` |
| نامعلوم کیٹیگری ⇒ کوئی شناخت صف نہیں | `AnExpenseWithUnknownCategory_NeverCreatesAnIdentityRow` |
| صفر مقدار مال نکلنا ⇒ کوئی شناخت صف نہیں | `AnInvalidDrawing_NeverCreatesAnIdentityRow` |
| cash drawing دہرانے پر وہی Id | `ARepeatedCashDrawingPress_ReplaysTheSavedDrawing_WithoutWritingTwice` |
| cash drawing interrupted ⇒ تصدیق ⇒ ریٹرائی | `AnInterruptedOwnerDrawing_WaitsForVerification_ThenRetryIsAllowed` |
| goods overshoot ⇒ rollback ⇒ failed ⇒ ریٹرائی | `AGoodsDrawingThatExceedsStock_RollsBack_MarksFailed_AndAFixedRetryProceeds` |
| goods دہرانے پر اسٹاک دوبارہ کم نہیں | `ARepeatedGoodsDrawingPress_ReplaysTheSameEntry_WithoutTakingStockTwice` |
| کیشیئر مال نکلنا نہیں لکھ سکتا؛کوئی شناخت صف نہیں | `ACashier_CannotStartAnOwnerDrawing_AndNoIdentityRowIsCreated` |

ہر ٹیسٹ میں رقم، اسٹاک (`batches.qty_base`)، آڈٹ (`audit_logs`) اور کھاتہ (`customers/suppliers.balance_paisa`) کا ملاپ موجود ہے۔

```text
// ٹٹول (لوکل): python3 tools/check_repo.py → 156 checks OK (بطور حصہ اس رپورٹ کے؛C# grammar اختیاری طور پر skip)
```

## اصل ونڈوز بلڈ/لاگ (حتمی)

- اس حوالگی میں `dotnet` SDK موجود نہیں تھا؛تقسیم (کمٹ `0fd0106`) کے فوراً بعد Windows validation **دو بار** dispatch ہوئی — push run [46631066984](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46631066984) اور دستی dispatch [46631077159](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46631077159) — **دونوں conclusion: success** (workflow کے ہر مرحلے exit 0: Repository checks → restore → Release build Core/Tests/Desktop → مکمل synthetic test suite (`dotnet test`، کوئی خرابی نہیں) → WPF page smoke)۔
- `dotnet test` کا exit code اس workflow میں صرف صفر خرابی پر 0 ہوتا ہے؛متوقع کل **4343** (facts 2671 + inline 1672، مقامی گنتی سے مماثل) — پورا TRX/لاگ حاصل نہیں ہو سکا (اس sandbox سے artifact/log ہوسٹ بلاک/ناکام؛`gh run view --log` اور artifact download دونوں EOF)، اس لیے per-test تفصیل محفوظ رن artifact (`windows-validation-results`, 14 روز) اور owner کی Windows مشین پر دیکھنی ہے۔
- ورژن: **0.169.0 Heliotrope** — `BuildInfo.cs`، `Theme.xaml`، `Directory.Build.props`، `RUN-TESTS.cmd` (EXPECTED=4343)، `START-AREA11.bat`، `SEND-REPORT.cmd`، `VERSIONS.md`، `area11.ico` — سب اسی قدم میں بنڈل؛check_repo.py **مسلسل HEAD کا unchanged** ہے (156/156 OK)۔

## حدود — عملی قبولیت کھلی

- **اصل Windows پر عملی فلو** — ہر پانچوں راستوں پر دباؤ/کرش/دوبارہ آغاز — خود نہیں آزمایا؛Windows قبولیت کھلی (حصے ۱–۳ کی طرح)۔
- **دو کاؤنٹر LAN** — ایک کاؤنٹر کا ادھورا ریکارڈ دوسرے پر `unknown` بننا؛اصل ہارڈویئر پر جانچ نہیں ہوئی۔
- فروخت، خرید، گنتی، کمی نظر، ڈرافٹ — **جان بوجھ کر بند**؛حصہ ۴ کی مکملاتی صرف پانچ راستے ہیں۔
- replay رسید/پیپر پرانے کوڈ/رسید کے ساتھ دوبارہ چھاپ سکتی ہے (خودکار طور پر صحیح رویہ) — پرنٹ کی عملی قبولیت الگ سے کھلی۔
- کھاتہ/سپلائر replay انتباہ envelope میں آتا ہے (ماڈلز میں Warnings نہیں)؛خرچ/مال نکلنا/واپسی value میں — دونوں سطح کا ڈھانچہ جان بوجھ کر مختلف۔
- 32 انتباہات وہی سابق فہرست؛نئی انتباہات متعارف نہیں ہوئیں (تصدیق ونڈوز رن میں)۔

## کمٹس

- `git log` کے ذریعہ بتائیں — آخری کمٹ ID عموماً اسی رپورٹ میں ذکر کے بغیر، ناقابلِ اعتبار ہیش دعویٰ نہیں کیا جاتا۔
