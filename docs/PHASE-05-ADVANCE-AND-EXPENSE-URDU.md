# حصہ ۵ — خرچ اور نکاسی آن لائن والٹ سے، اور دونوں پیشگیاں

**تاریخ:** 2026-11-30 · **حالت:** **CI ہری** — 4614/4614، 0 ناکام، 0 چھوڑے گئے؛ PC چیک مالک کے پاس
**ٹیسٹ:** 4601 → **4614** (+13) · **گیٹ:** 174 → **174 OK** · **CI:** ✅ **`47626630372`**

---

## ایک سطر میں

**خرچ اور مالک کی نکاسی اب کیش یا آن لائن والٹ — دونوں سے** ادا ہو سکتے ہیں (دراز میں صرف کیش
گھٹتا ہے، مگر رپورٹ میں خرچ **ہر حال** گنے جاتے ہیں)؛ **گاہک کی پیشگی** قبول ہوتی ہے (ادھار
منفی ہو جاتا ہے، پیسہ ہمارے پاس محفوظ)؛ اور **سپلائر کی پیشگی روکی نہیں جاتی — صرف الرٹ**، جیسا
مالک نے کہا: «روکنا نہیں، صرف الرٹ، جیسے spec 9.1.3».

---

## مالک نے کیا کہا، اور کیا بنا

| مالک کا جملہ | کیا بنا |
|---|---|
| «خرچ کیش یا آن لائن والٹ سے ادا ہو» | `ExpenseService.AddExpense` کا `PaidMethod` — `cash` دراز سے، `online` والٹ سے (`Cause="expense"`)، رپورٹ میں خرچ **دونوں صورتوں** میں گنا |
| «مالک کی نکاسی بھی» | `DrawingService` میں `PaidMethod` — `online` پر والٹ سے (`Cause="drawing"`)، سامان کی نکاسی پر طریقہ NULL (پیسہ دیا ہی نہیں) |
| «گاہک ہمارے پاس پیسہ پہلے رکھے، ادھار صفر سے کم ہو» | گاہک `Collect` پر زیادہ رقم **جائز**؛ بیلنس منفی (−100)؛ صفحے پر «paid Rs 1 more than was owed — it is kept as an advance» |
| «ہم سپلائر کو پہلے پیسہ دیں، سامان بعد میں — روکنا نہیں، صرف الرٹ» | سپلائر `Pay` پر **کوئی انکار نہیں**؛ بیلنس منفی؛ `AdvanceNote` میں «paid Rs … ahead of any goods — this is an advance (credit), not a mistake» |
| «دونوں کے اپنے اپنے نامزد ٹیسٹ، ایک دوسرے میں نہ ملیں» | گاہک: `MoreMoneyThanTheUdhaar_IsKeptAsAnAdvance_AndTheBalanceSaysSo`، `MoneyOnAClearAccount_IsKeptAsAnAdvance`، `ACustomerMayPayMoreThanHeOwes_AndTheExtraIsSaidInWords` — سپلائر: `PayingASettledSupplier_IsAllowedAsAnAdvance`، `PayingMoreThanIsOwed_IsKeptAsAnAdvance_AndTheBookSaysSo`، `AFailedAdvancePaymentLeavesNoRowAndNoBalance` |

---

## سپلائر کی پیشگی **آن لائن والٹ سے** — یہ نئی زمین تھی

پہلے `SupplierLedgerService.Pay` میں آن لائن کا **کوئی راستہ ہی نہیں** تھا (صرف `payments` میں
سطر، والٹ بےخبر)۔ حصہ ۵ میں یہ لکھا:

- `Pay(..., string? tag = null)` — آن لائن پر والٹ کا نام **لازمی**؛ بغیر نام کے صاف انکار:
  «Choose which wallet the supplier was paid from (Easypaisa, JazzCash, a bank) — an online payment
  without a wallet is money nobody can find again. Nothing was paid.»
- انکار **ٹرانزیکشن کے اندر** ہے، `try` سے پہلے نہیں — گیٹ P42 کا معاہدہ: **صرف دو** قطعی
  پیشگی انکار (رقم نہیں، طریقہ غلط)۔ تیسرا پیشگی انکار معاہدے سے باہر ہوتا۔
- والٹ میں سطر: `Direction="out"`, `Cause="purchase"`, `SupplierId` — **آئینہ نہیں** (`out` پر
  mirror نہیں بنتا)، کیونکہ `payments` کی اپنی سطر `Pay` خود لکھتا ہے۔
- والٹ میں پیسہ نہ ہو تو انکار **والٹ کا اپنا قاعدہ** ہے: «There is only Rs 0 in easypaisa, so
  Rs 100 cannot leave it.»

---

## ایک اصل نقص — جو **حصہ ۵ کے دوران میں نے خود پیدا کیا، اور CI نے پکڑا**

### ایک رسید، دو سطریں: آن لائن وصولی دوگنی گنتی جا رہی تھی

جب میں نے گاہک کی آن لائن وصولی کو والٹ سے جوڑا (`fix 6`)، والٹ کی سطر میں `CustomerId` بھی
بھیجا۔ `OnlineLedgerService` کا **آئینہ** (`payments` میں سطر) اسی `CustomerId` پر بنتا ہے:

```
Collect:      INSERT INTO payments  →  سطر A (100 روپے)
OnlineLedger: mirror                →  سطر B (100 روپے، A کی بہن)
```

کتاب میں ۱۰۰ آیا، **۲۰۰** گنا گیا۔ گاہک کے صفحے کا «BooksMatch» سرخ ہوا۔ یہ ٹھیک وہی چیز ہے جس
سے مالک نے منع کیا: **«ایک رسید ہمیشہ ایک بار»** — اور یہ میری ہی غلطی تھی۔

**درست:** آن لائن وصولی پر `Collect` **خود** `payments` نہیں لکھتا — والٹ کا آئینہ ہی وہ سطر ہے،
اور اس کی id `Written.PaymentId` سے واپس آتی ہے۔ کیش/کارڈ پرانا راستہ ہی چلتے ہیں۔ آئینہ نہ ملے
تو وصولی **مکمل انکار** (آدھی رسید سے بدتر کچھ نہیں)۔

---

## بارہ مزید اسباب، ہر ایک CI کے سرخ کارڈ سے

مالک کا اصول: «اندازہ مت لگاؤ، اپنی غلطی کھل کر نامزد کرو»۔ ہر ناکامی اپنے ٹیسٹ کے نام سے
پکڑی گئی، اور ہر حل میں **وجہ** لکھی گئی:

| # | CI کا نام | اصل وجہ | حل |
|---|---|---|---|
| 1 | `Part5AdvanceAndExpense…` | میں نے `100001` کو ۱ روپیہ سمجھا؛ وہ **۱ پیسہ** ہے («Rs 0.01») | جمع `100100` ⇒ −100 اور «Rs 1» |
| 2 | `MoreMoneyThanTheUdhaar…` وغیرہ | پرانے ٹیسٹ «زیادہ ادائیگی انکار» مانگتے تھے | مالک کے `follow` فیصلے سے نئی حقیقت، **وجہ ہر سطر میں** |
| 3 | دونوں identity ٹیسٹ | نامعلوم طریقہ `try` **سے پہلے** مسترد ہوتا ہے ⇒ کوئی سطر ہی نہیں | انکار «آن لائن بغیر والٹ» (ٹرانزیکشن کے اندر) |
| 4 | `CS0103 wallet` | اعلان `try` کے اندر، identity باہر استعمال | اعلان باہر، انکار اندر — تینوں سروسز سکین |
| 5 | `LedgerPostingIntegrity…` | fixture کے اچھوتے کھاتے **صفر نہیں**، ۱۰۰۰۰۰ سے کھلتے ہیں | `Reconcile` کے اعداد وہی ۱۰۰۰۰۰ |
| 6 | `ACustomerMayPay…` + `Overpayment…` | صفحہ **opening_balance_paisa** سے گنتا ہے، `balance_paisa` سے نہیں | دونوں کالم ایک ساتھ |
| 7 | `DistinctLegitimatePartialPayments…` | والٹ کا نام صرف گاہک کے دروازے پر دیا | **دونوں** دروازے |
| 8 | `Overpayment…` (دوبارہ) | ایک گنتی اپڈیٹ کی، دوسری بھول گیا | دونوں گنتیاں |
| 9 | `LaterCollectionDoesNotRewrite…` وغیرہ | سکین کا انداز ہی غلط تھا (`Assert.False + Collect`) | ہر آن لائن `Collect/Pay` پر اینکر شدہ سکین |
| 10 | `DistinctLegitimate…(supplier, online)` | والٹ میں **پیسہ ہی نہیں** تھا | fixture میں `opening` سطر (Rs 500) |
| 11 | `CompetingOverSettlement…` | دو مقابل ادائیگیاں **دونوں جائز** ہیں اب (پیشگی) | گنتی = واقعی کامیابیاں، ids الگ الگ |
| 12 | `AFailedAdvancePayment…` (نیا) | ایک کامیاب اور ایک ناکام ادائیگی ایک گنتی میں | الگ ٹیسٹ — ثبوت **مضبوط**، گنتی بڑھی |

---

## ٹیسٹوں کے نام، اور گیٹ کی کھلی اپڈیٹ

**پرانے ٹیسٹ بدلے، حذف نہیں کیے** (مالک کا `follow` فیصلہ) — ہر بدلی ہوئی سطر میں وجہ:

| پرانا نام | نیا نام / حالت |
|---|---|
| `MoreMoneyThanTheUdhaar_IsRefused` | `…IsKeptAsAnAdvance_AndTheBalanceSaysSo` |
| `MoneyOnAClearAccount_IsRefused` | `MoneyOnAClearAccount_IsKeptAsAnAdvance` |
| `PayingASettledSupplier_IsRefused` | `PayingASettledSupplier_IsAllowedAsAnAdvance` |
| `PayingMoreThanIsOwed_IsRefused` | `PayingMoreThanIsOwed_IsKeptAsAnAdvance_AndTheBookSaysSo` |

**گیٹ کے اعداد بڑھے، کبھی گھٹے نہیں:**

| چیز | پہلے | اب | کیوں |
|---|---|---|---|
| `EXPECTED` (RUN-TESTS.cmd) | 4613 | **4614** | نیا نامزد ٹیسٹ |
| `SupplierAccountingAccessTests` facts | 24 | **25** | کامیاب/ناکام ادائیگی ایک گنتی میں نہیں |
| `\.Pay(…, supplier, N, "cash", null)` | 6 | **8** | الگ ٹیسٹ کی اپنی کالیں |

---

## ثبوت

| چیز | کہاں |
|---|---|
| گاہک کی پیشگی | `CustomerLedgerTests` ×2، `Part5AdvanceAndExpenseTests.ACustomerMayPayMoreThanHeOwes…` |
| سپلائر کی پیشگی (کیش) | `SupplierLedgerTests.PayingASettledSupplier…`، `PayingMoreThanIsOwed…` |
| سپلائر کی پیشگی (آن لائن والٹ) | `Part5AdvanceAndExpenseTests` (SupPay advance), `LedgerOutcomeFaultTests` |
| ادائیگی کی اٹامک پن | `SupplierAccountingAccessTests.AFailedAdvancePaymentLeavesNoRowAndNoBalance` |
| خرچ آن لائن والٹ سے | `Part5AdvanceAndExpenseTests` (expense + wallet rows), `ShiftTests` |
| مالک کی نکاسی آن لائن | `Part5AdvanceAndExpenseTests` (drawing + wallet rows) |
| ایک رسید ایک بار | `Part5AdvanceAndExpenseTests`, `LedgerPostingIntegrityTests.BothAccountBooks…` |

**Windows CI:** `47626630372` — **4614/4614، 0 ناکام، 0 چھوڑے، 15/15 مراحل۔**

---

## دانستہ باقی (حصہ ۶ اور آگے)

- مالک کے **PC چیک** حصہ ۵ پر — کوڈ کا ثبوت CI ہے، مگر مالک کی آنکھ کا ثبوت الگ ہے۔
- شفٹ/رکونسل میں والٹ کی گنتی کی مکمل اکائیاں (حصہ ۶)۔
- `alert_key UNIQUE` اور پرانے الرٹ (حصہ ۸)۔

---

## فائل بدلی

```
نیا:      docs/PHASE-05-ADVANCE-AND-EXPENSE-URDU.md
بدلی:   docs/OWNER-DECISIONS.md                          (D-158)
بدلی:   docs/HANDOFF-*.md                                (ایک لائن)
بدلی:   tools/check_repo.py                              (گنتیاں 25 / 8، وجہ لکھی)
بدلی:   tools/RUN-TESTS.cmd                              (EXPECTED=4614)
```
