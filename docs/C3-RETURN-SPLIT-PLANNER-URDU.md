# C3 مرحلہ 1 — Return split planner

## حالت

- ✅ **Core کا محدود حصہ مکمل:** return payment plan کا خالص model اور validator بنایا گیا۔
- ⏳ **Returns screen اور transaction سے جوڑنا باقی:** ابھی کوئی financial write, stock write, migration یا real-data change نہیں کیا گیا۔
- ❌ **دیگر پانچ C3 اسکرینیں اور اگلا بڑا مرحلہ شروع نہیں ہوا:** Supplier payment, Customer collection, No-bill return, Supplier return اور Doctor payment۔
- ویشن metadata **16 (Chai Naan)** کر دی گئی ہے؛ Chai Naan کا visible wordmark اور brand اسی internal stage پر برقرار ہیں۔ نیا installer/package نہیں بنایا گیا۔

## کیے گئے اصول

1. Split کے حصے: **Cash, Online, Credit اور Goods**۔ Goods کو الگ payment method نہیں بنایا گیا۔
2. Cash, Online اور Goods دستی رہیں گے؛ صرف **Credit** باقی رقم خود بھرے گا۔
3. Online ہونے پر Wallet لازمی ہے؛ ایک split میں ایک ہی Wallet ہوگا اور اضافی تفصیل Note میں رہے گی۔
4. Split کا مجموعہ return total کے برابر ہونا چاہیے؛short یا over split کو cash یا Advance میں چھپا نہیں کر دیا جائے گا۔
5. Credit اور Advance ایک ساتھ نہیں ہوں گے؛ Advance کو split part کے طور پر داخل نہیں کیا جائے گا۔
6. Zero-value return کے لیے خالی plan جائز رہے گا؛ unknown route کو cash میں convert نہیں کیا جائے گا۔

### عددوں والی مثال

Rs 5,000 کی return = **500,000 paisa**:

- Cash = Rs 2,000 = 200,000 paisa
- Goods = Rs 2,000 = 200,000 paisa
- Credit خود بھرے گا = Rs 1,000 = 100,000 paisa
- کل = 500,000 paisa؛ باقی = 0

## فائلیں

- `dotnet/Area11.Core/Models/ReturnPaymentPlanModels.cs`
- `dotnet/Area11.Core/Services/ReturnPaymentPlanValidator.cs`
- `dotnet/Area11.Tests/ReturnPaymentPlanValidatorTests.cs` — **17 نئے written cases**
- `tools/RUN-TESTS.cmd` — expected inventory **4898**

## جانچ اور حدود

- مقامی `tools/check_repo.py` **176 OK** اور real C# grammar pass ہوا؛ `tools/build_rules_matrix.py --check` اور `git diff --check` بھی پاس ہوئے۔
- Windows CI [51766054365](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/51766054365) commit `47521dd` پر کامیاب رہی: Release build **0 errors / 65 warnings**، xUnit **4,898/4,898** (0 failed, 0 skipped) اور WPF renderer smoke pass۔
- installer، physical-shop اور real-database validation اب بھی **UNRUN** ہے؛ کوئی real shop data یا production write نہیں کیا گیا۔
- کوئی real shop data, backup, migration یا production write نہیں کیا گیا۔

## باقی اور اجازت

- Returns screen/UI اور transactional service میں اس planner کو جوڑنا اگلا محدود مرحلہ ہے؛ اس کے لیے موجودہ C3 authorization کافی ہے، لیکن runtime acceptance الگ رہے گی۔
- Manager return-split Settings/Permission، customer/supplier/doctor credit-limit paths اور دیگر پانچ اسکرینوں کے write paths ابھی باقی ہیں۔
- C0.01 code, Money Flow, C4 implementation, real-data changes اور دیگر stages کے لیے الگ owner permission درکار ہے۔ Q6 کے موجودہ الفاظ تبدیل نہیں کیے گئے اور Q6 دوبارہ نہیں پوچھا گیا۔
