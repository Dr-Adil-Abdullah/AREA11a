# حصہ ۶ (الف) — ایک والٹ سے دوسرے والٹ میں پیسہ

**تاریخ:** 2026-11-30 · **حالت:** **CI ہری** — 4624/4624، 0 ناکام، 0 چھوڑے گئے
**ٹیسٹ:** 4614 → **4624** (+10) · **گیٹ:** 174 → **174 OK** · **CI:** ✅ **`47634121147`**

---

## ایک سطر میں

**ایک ٹرانسفر اب ایک ہی حقیقت ہے، دو کال نہیں:** ایک ٹرانزیکشن میں تین سطریں — پیسہ نکلا،
پیسہ پہنچا، اور فیس اپنی الگ سطر — سب **ایک ہی `transfer_id`** کے نیچے، اور id خدمت خود بناتی
ہے تاکہ آدھا ٹرانسفر کبھی لکھا ہی نہ جا سکے۔

---

## مالک نے کیا کہا، اور کیا بنا

| مالک کا جملہ | کیا بنا |
|---|---|
| «پہلے ٹرانسفر» (حصہ ۶ کے تین ٹکڑوں میں سے) | `OnlineTransferService.Move` — ایک دروازہ، ایک ٹرانزیکشن |
| «فیس کی الگ سطر (پرانا اصول)» | `fee` کی اپنی سطر، **نکلنے والے** والٹ پر؛ آنے والے حصے پر فیس **صفر** — ورنہ ایک ہی روپیہ دو بار |
| «ایک سے نکلا، دوسرے میں پہنچا» | `transfer_out` + `transfer_in` + `fee`، ایک `transfer_id` |
| (قائم) «والٹ کبھی منفی نہیں» | رقم **اور** فیس دونوں ملا کر جانچا، ٹرانزیکشن کے اندر |
| (قائم) «ایک رسید ایک بار» | مستقل شناخت `online.transfer` — دوبارہ کوشش پر **وہی** id، کوئی دوسری سطر نہیں |

---

## دس نامزد ٹیسٹ — ہر وعدہ ایک نام

| ٹیسٹ | کیا ثابت کرتا ہے |
|---|---|
| `AMoveWritesBothHalvesAndTheFeeUnderOneId` | تین سطریں، ایک id؛ بیلنس 1000 − 600 − 5 = 395 اور 600 (نہ کہ 595) |
| `TheFeeIsItsOwnRowAndIsNotCountedTwice` | فیس ایک بار؛ 493، نہ کہ 486 |
| `AMoveBiggerThanTheWalletIsRefusedAndNothingIsWritten` | انکار + «Rs 100» نامزد + کوئی سطر نہیں |
| `TheFeeIsCountedAgainstTheWalletToo` | 100 کا پورا نکالنا + 5 فیس ⇒ انکار؛ بغیر فیس وہی ٹرانسفر ✅ |
| `AWallettCannotMoveMoneyIntoItself` | دو سطریں ایک والٹ میں صفر بن جاتیں ⇒ صاف انکار |
| `AMoveOfNothingOrANegativeFeeIsRefusedByName` | صفر «records nothing»، منفی فیس نامزد |
| `ThePreviewShowsBothBalancesAndWritesNothing` | دونوں بیلنس پیشگی، **کچھ لکھا نہیں**، اور جہاں لکھنا انکار کرتا وہاں پیشگی بھی |
| `TheSameRequestIdMovesTheMoneyOnce` | دوبارہ کوشش = وہی id، کتاب میں ایک بار |
| `AFailedArrivalLeavesNoDeparture` | **اصل وعدہ:** آنے والا حصہ ناکام ⇒ نکلنے والا بھی غائب، فیس بھی، بیلنس اپنی جگہ |
| `TheMoveIsInTheAuditTrailWithBothWallets` | آڈٹ میں «easypaisa -> jazzcash Rs 200 (+fee Rs 3)» |

---

## ایک دریافت — اور وہ سبق جو پہلے بھی ملا تھا

**`Move` کو دو بار نام دیا:** ایک nested کلاس اور ایک میتھڈ، دونوں «Move» ⇒ `CS0102`۔

گو کہ یہ سب سے تیز اور سب سے واضح ناکامی تھی، اہم بات یہ ہے: **مقامی گیٹ اسے نہیں پکڑ سکتا۔**
وہ اصل C# پارس کرتا ہے اور members حل کرتا ہے، مگر **کمپائل نہیں کرتا** — تو duplicate member
name اس کی آنکھ سے اوجھل ہے۔ یہ بالکل وہی قسم ہے جس کا جواب صرف Windows CI دے سکتا ہے، اور
اس نے سات سیکنڈ میں دیا۔ کلاس کا نام `TransferInput` ہو گیا، میتھڈ کا نام `Move` رہا (مالک کا لفظ)۔

---

## `Money.Format` — چوتھی بار

`Money.Format(100000)` = **«Rs 1,000»** (ہزار کا کوما)، نہ کہ «Rs 1000»۔ میں نے `"Rs 1000"`
ڈھونڈا، CI نے پکڑا۔ **عدد درست تھا، چھپائی میری یاد میں غلط۔** اب assertion پروگرام کی اپنی
زبان بولتی ہے۔

---

## ایک اور بات جو کھل کر کہنی ہے

تیسری ناکامی میں میری دو assertions غلط تھیں، کوڈ درست:

1. **گنتی:** میں نے «دو سطریں» مانگیں؛ حقیقت **تین** تھی (opening + نکلا + پہنچا)۔
2. **پیغام:** میں نے «jazzcash» نام مانگا؛ ٹرگر کا استثنا **باہر کے handler** تک پہنچتا ہے، تو
   مالک کا جملہ عمومی ہے — «The move was not recorded. Nothing was moved.» **یہ جملہ سچ ہے** اور
   اسی وعدے کی حفاظت یہ ٹیسٹ کرتا ہے۔ سطروں کی گنتی اور دونوں بیلنس اب بھی ثابت کرتے ہیں کہ کوئی
   آدھا ٹرانسفر نہیں بچا۔

---

## ثبوت

| چیز | کہاں |
|---|---|
| سروس | `dotnet/Area11.Core/Services/OnlineTransferService.cs` (نیا) |
| ٹیسٹ | `dotnet/Area11.Tests/OnlineTransferTests.cs` (نیا، 10 facts) |
| شناخت | `OperationIdentityService.OperationOnlineTransferCreate` + اپنا تصدیقی سوال |
| گیٹ | 174 OK (571 فائل، 13291 member، 0 مسئلہ) |
| CI | `47634121147` — **success**, `Test synthetic databases only: success` |

---

## دانستہ باقی

- **والٹ کا کوئی صفحہ ابھی نہیں** — سروس تیار ہے، کاؤنٹر کا دروازہ نہیں۔ جب مالک کہیں گے،
  پیشگی (`Preview`) اسی خدمت سے جڑ جائے گی تاکہ صفحہ وہی جملے بولے جو لکھائی بولتی ہے۔
- **حصہ ۶ کا بقیہ:** شفٹ کی آن لائن گنتی (ہر والٹ: کتنا آنا چاہیے / ملا / فرق، `reconcile.onlineLimit`)
  — مالک کا اگلا «نیکسٹ» اسی کے لیے ہے۔
- **مالک کے PC چیک** — کوڈ کی گرینی اُس کا متبادل نہیں۔

---

## فائل بدلی

```
نیا:      dotnet/Area11.Core/Services/OnlineTransferService.cs
نیا:      dotnet/Area11.Tests/OnlineTransferTests.cs
نیا:      docs/PHASE-06A-ONLINE-TRANSFER-URDU.md
بدلی:   dotnet/Area11.Core/Services/OperationIdentityService.cs   (operation + سوال)
بدلی:   tools/RUN-TESTS.cmd                                       (EXPECTED=4624)
بدلی:   docs/OWNER-DECISIONS.md                                   (D-159)
بدلی:   HANDOFF.md                                                (ایک پیراگراف)
```
