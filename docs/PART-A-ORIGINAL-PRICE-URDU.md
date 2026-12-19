# پوائنٹ A — ترمیم شدہ ریٹ پر «اصل قیمت» کا درست رہنا (اردو رپورٹ)

**تاریخ:** ۲ دسمبر ۲۰۲۶ · **برانچ:** `arena/5ed934d6-area11a` · **نسخہ:** ۰٫۱۷۴٫۰ Hibiscus **برقرار** (مالک نے نسخہ بڑھانے کو نہیں کہا)

---

## ۱۔ مالک کا مسئلہ

> «۵ گرام والی دوا کی اصل قیمت ۳۰۰ روپے ہے۔ ڈبل کلک کر کے ریٹ ۲۵۰ کر دوں تو Original Price **۵۰۰** دکھاتا ہے۔ اصل قیمت ۳۰۰ ہی رہنی چاہیے، ساتھ **Discount Rs**، **Discount %** اور **Final Price** بھی نظر آنا چاہیے۔»

## ۲۔ جڑ (root cause)

`PosViewModel.Recalculate` ہر لائن کے تینوں خانے ایک ہی نمبر — `SaleLinePricing.GrossPaisa` — سے بھر رہا تھا، اور Core اسے یوں بناتا ہے:

```csharp
var pricePerSelected = lineInput.UnitPricePaisa > 0 ? lineInput.UnitPricePaisa : Calc.Round(tierPrice * unitsPerSelected);
var gross = Calc.Round(pricePerSelected * lineInput.Quantity);   // ← ترمیم شدہ ریٹ × مقدار
```

یعنی ریٹ ۲۵۰ کرتے ہی `gross` = ۲۵۰ × ۲ = **۵۰۰** (اکائی ۲، مقدار ۱) بن جاتا تھا اور وہی «Original» میں چلا جاتا تھا۔ اصل (شیلف) ریٹ کہیں محفوظ ہی نہ تھا۔

## ۳۔ اصلاح

| کیا | کہاں | کیسے |
|---|---|---|
| لائن اپنا **شیلف ریٹ** یاد رکھے | `PosViewModel.PosCartLine.SavedRatePaisa` | لائن بنتے وقت `guideRate` (دوا کی اپنی سیو شدہ ریٹ × منتخب اکائی) کاپی ہو جاتا ہے؛ بعد کی ترمیم اسے نہیں چھوتی |
| حساب **ایک** جگہ | `Area11.Core/Utils/LineMoneyDisplay.cs` (نیا) | `OriginalPaisa`، `DiscountPaisa`، `DiscountPercentText`، `Texts` — سب ایک ہی جوڑ (original, final) سے |
| Original = مقدار × **شیلف ریٹ** | `Recalculate` | `LineMoneyDisplay.OriginalPaisa(line.Quantity, line.SavedRatePaisa)` |
| Discount Rs = Original − Final | `PosCartLine.SetLineAmounts(original, final)` | منفی کبھی نہیں (مہنگی اسپیشل ریٹ پر ۰) |
| Discount % کا نیا خانہ | `PosView.xaml` | `Header="Discount %"` · ایک اعشاریہ، `16.7%` |
| Final = Core کا اصل لائن ٹوٹل | `Recalculate` | `priced.NetPaisa` (بیچ میں بٹنے پر بھی بِل سے نہیں ٹوٹتا) |
| ایڈٹ ڈائلاگ میں بھی وہی چار نمبر | `LinePricingViewModel` | Apply سے **پہلے** «Original 300 · Discount −50 (16.7%) · Final 250» |
| بِل پر ایمانداری | `ShelfReductionText` + `HasShelfReduction` | «Below shelf price: −Rs 50» — صرف تب جب کچھ ٹائپ ڈاؤن ہوا ہو؛ بِل کا Discount خانہ بدستور ۰ (کیونکہ ٹائپ شدہ ریٹ بِل ڈسکاؤنٹ نہیں) |

**مالک کی مثال کا نتیجہ:** ۵ گرام · شیلف ۳۰۰ · ٹائپ ۲۵۰ ⇒ **Original 300 · Discount −50 · 16.7% · Final 250**۔

### دو ایسی جگہیں جہاں پھر وہی بگ لوٹ سکتا تھا — بند کر دیا

1. **محفوظ شدہ (held) کارٹ واپس کھلنا:** دونوں راستے (`OpenHeld`، recovery draft) `NewCartLine` سے گزرتے ہیں، وہاں شیلف ریٹ دوبارہ لگ جاتا ہے۔ اگر دوا کیٹلاگ سے نکل چکی ہو تو park شدہ ریٹ fallback ہے — Original کبھی جھوٹا ۰ نہیں۔
2. **ریٹ ایڈٹ کے بعد:** `EditCartLine` نئی لائن نہیں بناتا، اُسی شے کو بدلتا ہے — اس لیے `SavedRatePaisa` اپنی جگہ رہتا ہے۔

## ۴۔ جانچ

| جانچ | نتیجہ |
|---|---|
| `tools/check_repo.py` | **۱۶۰/۱۶۰** — کوئی مسئلہ نہیں (نیا `check_pos_original_price_part_a`) |
| نیا گیٹ کیا پکڑتا ہے | شیلف ریٹ کا محفوظ نہ رہنا، `priced.GrossPaisa` سے خانے بھرنا (۵۰۰ بگ کی واپسی)، Discount % کالم/بائنڈنگ کا غائب ہونا، ایڈٹ ڈائلاگ کا پیش نظارہ، بِل کی «Below shelf price» سطر |
| نئے C# کیس | `PosOriginalPriceTests` — **۶** کیس: مالک کی ۳۰۰→۲۵۰ مثال، بغیر ترمیم (کوئی ڈسکاؤنٹ نہیں)، اعشاری مقدار (۲٫۵ گرام)، مہنگی اسپیشل ریٹ (منفی نہیں)، بے معنی اِن پٹ (۰، کریش نہیں)، فیصد کی گولائی |
| متوقع کیس | `tools/RUN-TESTS.cmd` **EXPECTED=4428** (۴۴۲۲ + ۶) |
| Windows CI | **46964274656 — success** (`cdce23f`): Release build (Core+Tests+Desktop) ✔ · Test synthetic databases ✔ · WPF page-renderer smoke ✔ · Repository checks ✔ — تمام ۱۴ مرحلے سبز |

## ۵۔ جانچنے کا فزیکل راستہ (مالک کے لیے)

1. نئی بلڈ چلائیں (پرانے ۰٫۱۷۴٫۰ سے سائن اِن پر خرابی ہو سکتی ہے — دوبارہ بلڈ ضروری)۔
2. سیل POS → ۵ گرام والی دوا تلاش کریں (شیلف ریٹ ۳۰۰) → کارٹ میں ڈالیں۔
3. کارٹ میں اُس سطر پر **ڈبل کلک** → ریٹ **۲۵۰** کریں → Apply۔
4. سطر پڑھیں: **Original Rs 300 · Discount Rs −50 · Discount % 16.7% · Final Rs 250**۔
5. نیچے «Subtotal» کے نیچے: **Below shelf price: −Rs 50**۔ بِل کا «Discount» خانہ **۰** ہی رہے گا (کہ یہ بِل ڈسکاؤنٹ نہیں)۔
6. بغیر ترمیم والی دوا ڈالیں → Original = Final، Discount ۰، %۰، اور نیچے والی سطر **نہیں** آئے گی۔

## ۶۔ حدود (ایمانداری سے)

- یہ رپورٹ **سورس + اسٹیٹک گیٹ + CI** کی ہے؛ اصل WPF دکھاوٹ (گرڈ کی چوڑائی، سکرول، فونٹ) مالک کی فزیکل جانچ کے بعد ہی حتمی ہے۔
- کوئی مالی فارمولا، اسٹاک، رسید، PDF یا رپورٹ کی منطق نہیں بدلی؛ صرف **نمائش** اور ایک **display helper** (Core)۔
- ڈیٹا بیس/اسکیما میں کوئی تبدیلی نہیں؛ پرانی محفوظ شدہ کارٹس ویسے ہی کھلیں گی۔
- تین چارٹ کالم (Original/Discount/%) پہلے سے موجود ڈریگ ری آرڈر کو نہیں توڑتے (کوئی `DisplayIndex` پن نہیں)۔
