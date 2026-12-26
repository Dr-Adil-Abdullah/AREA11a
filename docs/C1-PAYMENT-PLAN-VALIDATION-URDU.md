# C1 — مشترک PaymentPlan validation

## حالت اور حد

- نیا pure Core model/validator، read-only row report اور 26 xUnit cases شامل ہیں.
- clean `cadb7bd` tree پر `tools/check_repo.py`: **176 checks OK**.
- Windows CI [51714063040](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/51714063040) پر Release build، **4,877/4,877 synthetic tests (0 failed, 0 skipped)** اور WPF renderer smoke پاس ہوئے۔ اصل shop UI اور real database کی acceptance اب بھی **جانچی نہیں** ہے。
- C1 موجود `SaleService` یا `PurchaseService` کے writers کو wire نہیں کرتا؛ C2 میں POS/purchase کا vertical slice ہوگا.
- کوئی schema migration، production write، data reset یا پرانا code/feature حذف نہیں کیا گیا.

## فائلیں

- `dotnet/Area11.Core/Models/PaymentPlanModels.cs` — route identifiers، plan/part models اور reserved C4 purpose field.
- `dotnet/Area11.Core/Services/PaymentPlanValidator.cs` — pure validation اور `RequireValid` guard.
- `dotnet/Area11.Core/Services/PaymentPlanValidationReport.cs` — already-read rows کا read-only report اور Markdown output.
- `dotnet/Area11.Tests/PaymentPlanValidatorTests.cs` — 13 facts + 13 theory rows = 26 cases.
- `tools/RUN-TESTS.cmd` — clean tree میں expected count 4,851 → 4,877；dirty hybrid workspace میں اس tree کے مطابق 4,876.

## اصول

1. Direct `cash`، `online` اور `credit` کے لیے Parts خالی ہیں؛ validator ایک logical part بناتا ہے، input plan mutate نہیں کرتا.
2. Direct online میں `WalletId` لازمی ہے；کوئی default wallet نہیں.
3. `split` کے لیے explicit parts لازمی ہیں；ہر part صرف `cash`، `online` یا `credit` ہو سکتا ہے,nested split نہیں.
4. Split parts کا مجموعہ حتمی bill total کے برابر ہونا چاہیے；short/over/zero/negative amounts قبول نہیں۔
5. Short remainder کو cash میں نہیں ڈالا جاتا；online part کا wallet ہر part پر الگ لازم ہے.
6. Unknown/blank/route `card` یا `cheque` صاف انکار ہیں；cash fallback نہیں.
7. Optional active-wallet catalog دینے پر unknown wallet بھی reject ہوتا ہے；catalog نہ دینے پر C1 صرف non-blank selection چیک کرتا ہے,actual wallet existence C2 کی database guard ہوگی.
8. `Purpose` صرف C4 کے لیے reserved ہے；C1 میں purpose، COGS، asset، owner یا profit semantics نافذ نہیں کیے گئے.

## عددوں والی مثال

Rs 5,000 بل = **500,000 paisa**:

| Part | Route | Amount |
|---|---|---:|
| 1 | cash | 200,000 paisa (Rs 2,000) |
| 2 | online | 200,000 paisa (Rs 2,000), wallet `easypaisa` |
| 3 | credit | 100,000 paisa (Rs 1,000) |

Expected: valid；parts total = 500,000 paisa；remaining = 0.

Negative example: صرف Rs 2,000 online part ہو تو parts total = 200,000,remaining = 300,000 paisa；validation invalid ہوگی اور remainder cash میں نہیں ڈالا جائے گا.

## Read-only report

`PaymentPlanValidationReport.Build(rows)` پہلے سے پڑھے گئے `PaymentPlanValidationRecord` rows پر validator چلاتا ہے اور invalid sources کی فہرست/Markdown دیتا ہے.یہ طریقہ database connection، migration یا posting نہیں کرتا.C2 کے read-only query adapter کے لیے یہی rule layer استعمال ہوگا.

## مالک کے فیصلے / آئندہ رکنے کی جگہ

- ابھی ڈمی ڈیٹا کا دور ہے۔ اصل دکان کا حساب ابھی ایپ میں نہیں ہے۔ اصل ڈیٹا کا دور صرف اونر کے کہنے پر شروع ہوگا۔ اس دن کے بعد پرانے ڈیٹا کو متاثر کرنے والا کوئی کام نہیں کیا جائے گا۔
- D کی تعریف: دراز اور ایکسپائری پر روک + مالک کا PIN.E کی پہلے سے طے شدہ تعریف: ادھار کی limit zero کا معنی；C1 میں کوئی نیا rule نہیں بنایا.
- F اور G ابھی طے نہیں ہوئے；asset کا کام C4 میں ہے، D میں دوبارہ نہیں ہوگا.
- C3 سے پہلے supplier payment,customer collection,return,no-bill return,supplier return اور doctor payment کے credit/split rules کی اسکرین وار فہرست پر(owner کی) منظوری لازم ہے.
- C1 report کے بعد C2؛ C مکمل ہونے پر رکنا اور D صرف مالک کے حکم پر.
