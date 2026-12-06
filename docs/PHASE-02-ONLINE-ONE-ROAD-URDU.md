# حصہ ۲ — آن لائن پیسہ: ایک ہی راستہ (`WriteOnlineEntry`)

**تاریخ:** 2026-12-06 · **حالت:** کوڈ لکھا جا چکا، ٹیسٹ لکھے جا چکے، **Windows پر چلانا باقی**
**ٹیسٹ:** 4556 → **4571** (+15) · **گیٹ:** 174 → **174 OK** · **CI:** ✅ **`47605917747`** — **4571/4571**، 0 ناکام، 0 چھوڑے گئے، 15/15 مراحل (پہلی رن `47605453058` سرخ: میری ٹیسٹ غلطی — نیچے درج)

---

## ایک سطر میں

اب **ہر آن لائن روپیہ ایک ہی دروازے سے** لکھا جاتا ہے — `online_entries` میں سطر اور `payments`
میں اس کا آئینہ، **ایک ہی ٹرانزیکشن** میں، ایک ہی طریقے سے۔ ایک جیتا، دوسرا نہیں۔

یہی وہ چیز ہے جو مالک کے نکتہ ۵ («اصل گھر `online_entries`، `payments` آئینہ + `online_entry_id`،
ایک `WriteOnlineEntry`، ایک `Tx`») کا مطلب تھا۔

---

## کیا بنا

| کیا | کہاں |
|---|---|
| **ایک دروازہ** `Write(...)` — سطر + آئینہ + فیس، ایک `Tx` میں | `Area11.Core/Services/OnlineLedgerService.cs` (نئی فائل) |
| **بیلنس ہر بار گن کر** — کوئی محفوظ کالم نہیں | `OnlineLedgerService.BalancePaisa` |
| **کبھی منفی نہیں** — رقم **اور فیس** دونوں کے بعد کا بیلنس جانچا جاتا ہے | `Write` کے شروع میں |
| **فروخت** کا آن لائن حصہ اسی دروازے سے | `SaleService.cs` → `PaymentPlan.Received` |
| **والٹ کا نام** بل پر (Easypaisa/JazzCash/بینک) | `SalePaymentInput.Tag` (نئی پراپرٹی) |
| **رسید:** «Online, Easypaisa» — گاہک کا نام/نمبر **نہیں** | `ReceiptService.cs` (`MethodLabel`) |
| **کاؤنٹر:** کون سا والٹ — صرف آن لائن حصے پر نظر آتا ہے | `PosView.xaml` + `PosViewModel.cs` |
| **وقت درستی:** `payments` کے ساتھ `online_entries` بھی ہلتی ہے | `TimeCorrectionService.cs` |
| **BookCheck کا نیا قاعدہ (۱۲واں):** «An online payment is in the book and on the bill» | `BookCheckService.cs` |

### دو بگ جو **اسی حصے میں پکڑے اور بند کیے گئے**

1. **فیس دو بار گھٹ رہی تھی۔** فیس کی اپنی سطر `direction='fee'` ہے، اور میں نے بیلنس کے فارمولے
   میں والد سطر کا `fee_paisa` بھی گھٹا دیا تھا — یعنی ایک ہی ۵۰ روپے دو بار۔ python ریپلیکا نے
   پکڑا (۵۰ روپے بچنے چاہیے تھے، صفر آئے)۔ اب فیس **صرف اپنی سطر سے** گنتی ہے۔
2. **بیلنس غیر محسوس طور پر منفی ہو سکتا تھا۔** جانچ صرف «نکلنے والی رقم ≤ بیلنس» تھی، مگر فیس
   بعد میں الگ سطر بنتی تھی: ۱۰۰ نکالو، پھر ۱ فیس ⇒ منفی ۱۔ اب **ہر سمت** کے لیے **کام کے بعد کا
   بیلنس** جانچا جاتا ہے، اور دو ٹیسٹ اسی کو پکڑتے ہیں۔

> یہ دونوں اس لیے لکھے ہیں کہ مالک کا اصول ہے «اندازہ مت لگاؤ»۔ اعداد python ریپلیکا سے جانچے
> گئے، پھر اسی بگ کو ٹیسٹ سے بند کیا گیا۔

### اور CI نے ایک تیسری غلطی پکڑی — میری، ٹیسٹ کی

پہلی رن (`47605453058`) **سرخ** ہوئی، اور کارڈ صاف کہتا ہے: میں نے `Money.Format` کا نتیجہ
`"100.00"` سمجھا تھا، مگر وہ **`Rs 100`** لکھتا ہے۔ **کوڈ درست تھا، ٹیسٹ غلط** — `Assert.Contains("100.00", ...)`
دو ٹیسٹوں میں گِرا۔ اب asserts اسی زبان میں ہیں جو پروگرام بولتا ہے (`Rs 100`، `Rs 5`)، اور یہ اسی
وجہ سے آئینے میں بہتر ہوئے:
- انکار کی جانچ اب **الفاظ** بھی دیکھتی ہے، نہ صرف عدد۔
- «آنے والی رقم سے بڑی فیس» کا پیغام **الگ** ہے («The fee … is more than the money arriving»)، کیونکہ
  «Rs 0 cannot leave it» کہنا مالک کو غلط عدد پر بھیجتا (اور یہ غلط بھی ہے — پیسہ آنے والا تھا)۔

---

## فزیکلی کہاں دیکھیں (PC پر)

### 1. نیا دروازہ — کوڈ میں
```
dotnet\Area11.Core\Services\OnlineLedgerService.cs
```
پڑھیں: شروع میں تبصرہ ہے کہ یہ دروازہ کیوں ہے؛ `Write` کے اندر تین INSERT ہیں (سطر، آئینہ، فیس)؛
اور `BalancePaisa` میں وہ تبصرہ جہاں «فیس دو بار» کی غلطی کا ذکر ہے۔

### 2. فروخت — کاؤنٹر پر
1. POS کھولیں، چند چیزیں ڈال کر بل بنائیں۔
2. **Payment = split**، **Paid by = online**، رقم لکھیں (مثلاً 150)۔
3. اب **«Wallet (online part)»** کا خانہ نظر آئے گا — **Easypaisa / JazzCash / Bank**۔
4. ایزی پیسہ رکھ کر بل محفوظ کریں۔
5. **رسید** نکالیں: `Online, Easypaisa    150.00` لکھا ہوگا — **گاہک کا نام یا نمبر نہیں**۔
6. DB Browser → `online_entries` → اس بل کی ایک سطر (`direction = in`, `sale_id` بھرا)؛
   `payments` → اسی بل کی آن لائن سطر جس میں `online_entry_id` اسی سطر کا نمبر ہے۔

### 3. کبھی منفی نہیں — خود جانچیں
DB Browser → `online_entries` میں کوئی سطر نہ ہو تو بیلنس صفر ہے۔ اب کاؤنٹر سے **صرف آن لائن** بل
نہ بنا کر (فی الحال فروخت میں آن لائن صرف split میں ہے) `online_entries` میں کچھ نہ ڈالیں، بلکہ
**BookCheck** کھولیں (Reports/Black box) — نواں قاعدہ `An online payment is in the book and on the bill`
دکھے گا، اور صفر خرابی کے ساتھ **سبر** ہوگا۔

### 4. وقت درستی — باریک مگر اہم
کوئی آن لائن بل بنائیں، پھر **bill time fix** (مالک کا راستہ) سے اس بل کی تاریخ/وقت بدلیں۔
DB Browser میں دیکھیں: `payments.date` **اور** `online_entries.date` **بالکل برابر** ہوں گے۔
(پہلے صرف `payments` ہلتی تھی، کتاب نہیں — یعنی ایک ہی روپیہ دو دنوں میں گنتی۔)

### 5. BookCheck کا نیا قاعدہ — منفی صورت دیکھیں
DB Browser → `payments` میں آن لائن سطر کی `amount_paisa` **ہاتھ سے** بدل دیں (مثلاً 15000 → 15100)۔
پھر BookCheck چلائیں: قاعدہ سرخ ہوگا اور `ONL-<نمبر>` / `PAY-<نمبر>` کے ساتھ وہ سطر نامزد کرے گا۔
**یہی اصل ڈیزائن ہے** — پروگرام خود کبھی ایسا نہیں کرتا، مگر باہر سے ہاتھ ڈالا گیا فوراً پکڑا جاتا ہے۔
(جانچ کے بعد وہ سطر واپس 15000 کر دیں یا ڈیٹا ری سیٹ کر دیں۔)

---

## ٹیسٹ (15 نئے facts)

`dotnet\Area11.Tests\OnlineLedgerTests.cs` — ہر وعدہ ایک نامزد ٹیسٹ:

| ٹیسٹ | کیا ثابت کرتا ہے |
|---|---|
| `AnOnlineBill_LeavesOneBookLineAndOneMirrorThatPointAtEachOther` | ایک سطر + ایک آئینہ، دونوں ایک دوسرے کا نمبر رکھتے ہیں |
| `TheBillStillSaysExactlyWhatItSaid_AndTheBooksPassEveryRule` | بل کا کل/ادا/باقی ویسا ہی + BookCheck صفر خرابی |
| `ABillWithNoOnlinePart_WritesNoBookLine` | پرانا کیش بل پرانی شکل میں، کتاب خالی |
| `TheReceiptNamesTheWalletAndNeverTheCustomer` | «Online, Easypaisa» — نام/نمبر نہیں |
| `AnOlderOnlineBill_WithNoTag_StillPrintsOnePlainWord` | پرانا بل بغیر ٹیگ ویسا ہی چھپتا ہے |
| `TheBookRefusesToGoBelowZero_AndSaysHowMuchIsThere` | انکار + رقم نامزد + کچھ نہیں لکھا |
| `TheFeeIsItsOwnLine_AndTheBalanceCountsIt` | 10,000 + 50 الگ سطریں، بیلنس صفر |
| `AMoveThatEmptiesTheWalletAndThenChargesAFeeIsRefused` | **بگ #۲** کا ٹیسٹ |
| `MoneyArrivingWithAFeeBiggerThanTheMoneyIsRefused` | 10 آیا، فیس 15 ⇒ «5.00» کا نام لے کر انکار |
| `AFeeWithoutATransferIsRefused_BecauseItWouldBelongToNothing` | فیس بغیر ٹرانسفر مسترد |
| `TheWalletNamedOnTheBill_IsTheWalletThatGetsTheLine` | JazzCash کہا تو JazzCash لکھا |
| `TheCounterIsToldWhichWalletsThisShopActuallyUses` | کاؤنٹر کی فہرست کتاب سے، کوڈ سے نہیں |
| `FixingABillsTime_MovesTheBookLineWithIt` | دونوں تاریخیں برابر |
| `BookCheckNamesABookLineThatTheBillDoesNotHold` | ہاتھ سے بدلی سطر `ONL-` کے ساتھ نامزد |
| `BookCheckStaysQuietWhenThePairAgrees` | اور قاعدہ واقعی **دیکھتا** ہے (`Checked >= 1`) |

**پرانے ٹیسٹ:** `BookCheckTests.AFreshShopHasNothingToComplainAbout` میں `11` → `12` کیا گیا —
**وجہ کے ساتھ** (قاعدہ بڑھا تو گنتی بھی بڑھی؛ کوئی قاعدہ ہٹایا نہیں گیا)۔ باقی کوئی پرانا ٹیسٹ نہیں چھیڑا۔
`tools\RUN-TESTS.cmd` میں `EXPECTED=4571` (4556 + 15)۔

---

## جو ابھی نہیں بنا (اور دانستہ)

- **حصہ ۳:** اسی دروازے سے **ٹرانزیکشن آئی ڈی** (txn_ref) کاؤنٹر پر پوچھنا — فی الحال کالم موجود ہے،
  کاؤنٹر نہیں پوچھتا۔
- **حصہ ۳:** واپسی کا `online_refund` — کالم موجود، راستہ نہیں۔
- **حصہ ۵:** خرچ / مالک کا کھاتہ / پیشگی — اسی دروازے سے ہوں گے۔
- **حصہ ۶:** شفٹ/ٹرانسفر/ریکونسل + ایزی پیسہ→جاز۔
- **حصہ ۸:** `alert_key UNIQUE` توڑنا (مالک نے کہا **پہلے پرانے ٹیسٹ چیک کرو**)۔

---

## Windows پر جانچ (جب CI ہری ہو)

```cmd
RUN-TESTS.bat          → آخری سطر: Total: 4571
tools\CHECK-AREA11.cmd → OK - 174 checks
```
پھر اوپر کے **پانچ فزیکلی راستے** (کاؤنٹر، رسید، کتاب، وقت درستی، BookCheck منفی صورت)۔
