# حصہ ۱ — آن لائن پیسہ: بنیاد (D-154)

**تاریخ:** 2026-12-06 · **حالت:** کوڈ لکھا جا چکا، ٹیسٹ لکھے جا چکے، **Windows پر چلانا باقی**
**ٹیسٹ:** 4540 → **4556** (+16) · **گیٹ:** 174 → **174 OK** · **CI:** ✅ `47603751719` — 4556/4556

---

## کیا بنا (اور کیا نہیں)

**بنا:** صرف **ڈھانچہ، سیٹنگ اور پرمیشن** — کوئی حساب نہیں بدلا، کوئی پرانا نمبر نہیں چھیڑا۔

| کیا | کہاں |
|---|---|
| `online_entries` میز (آن لائن کا واحد گھر، **بلینس کالم نہیں**) | migration 050 |
| `payments.online_entry_id` (آئینہ) | migration 050 |
| `sale_returns.online_refund_paisa` + `refund_method` | migration 050 |
| `expenses.paid_method` + `owner_drawings.paid_method` | migration 050 |
| `customers.is_owner` (مالک کا کھاتہ، **VIP نہیں**) | migration 050 |
| نیا `shift_difference_settlements` + `shift_notes` | migration 051 / 050 |
| `shift_handover_acceptances.transfer_in_paisa/transfer_out_paisa` | migration 051 |
| `credit.blockOverLimit` ڈیفالٹ **true** | `SettingsService.cs` |
| `reconcile.cashLimit=500` + `reconcile.onlineLimit=500` (الگ) | `SettingsService.cs` |
| ۴ نئی پرمیشنز + پورا متن + نیا «Online money» حصہ | `PermissionService.cs`، `PermissionDocumentation.cs`، `SettingsView.xaml` |

**نہیں بنا (حصہ ۲ اور آگے):** کوئی رقم دینا/لینا، کوئی ٹرانسفر، کوئی واپسی، کوئی شفٹ حساب، کوئی نوٹیفکیشن۔

---

## فزیکلی کہاں دیکھیں (PC پر)

### 1. نئی میز اور کالم — ڈیٹا بیس میں
```
dotnet\Area11.Core\Data\Migrations\050_online_money_foundation.sql
dotnet\Area11.Core\Data\Migrations\051_shift_difference_settlements.sql
```
دونوں فائلیں کھول کر پڑھیں — ہر کالم کے ساتھ تبصرے میں **آپ کا نکتہ نمبر** لکھا ہے، اور
051 کی شروعات میں وہ وجہ لکھی ہے جو CI نے پکڑی۔

DB Browser for SQLite سے `area11.db` کھولیں:
- **Browse Data → online_entries** → نئی میز (خالی)
- **Browse Data → shifts** → پہلے جیسا
- **Execute SQL** → `PRAGMA table_info(online_entries);` → کالم دیکھیں

### 2. سیٹنگز — اسکرین پر
**Settings → Staff** → کسی غیر مالک شخص کو منتخب کریں → نیا حصہ:
> **Online money**
> Settling a money difference · Revealing a whole number · Downloading the black box · Raise or lower a credit limit

ہر ٹک پر **ماؤس رکھیں** → پوری تفصیل آئے گی (آپ کا نکتہ ۷۔۸)۔
**Details…** دبائیں → کون کون یہ ٹک رکھتا ہے، دکھے گا۔

### 3. کریڈٹ بلاک — سیٹنگز میں
**Settings → Credit** → `Block over credit limit` **اب ✔ ٹکا ہوا** (پہلے خالی تھا)۔

### 4. ری کنسائل کی حد — سیٹنگز میں
`reconcile.cashLimit = 500` اور `reconcile.onlineLimit = 500` — **الگ الگ**۔
(عمال: یہ ابھی صرف سیٹنگ میں ہیں؛ اسکرین پر خانہ **حصہ ۶** میں آئے گا)

### 5. ٹیسٹ — اپنی آنکھ سے
```
tools\RUN-TESTS.cmd
```
**4556** لکھا آنا چاہیے (پہلے 4540)۔ پاس ہونے پر:
```
Passed! - Failed: 0, Passed: 4556, Skipped: 0, Total: 4556
```

صرف نیا حصہ چلانا ہو تو:
```
dotnet test dotnet\Area11.Tests --filter "FullyQualifiedName~OnlineMoneyFoundationTests"
```
**۱۶ ٹیسٹ** چلیں گے۔ ہر ٹیسٹ کا نام = ایک فیصلہ۔

---

## پندرہ ٹیسٹ — کون سا فیصلہ ثابت کرتا ہے

| ٹیسٹ | آپ کا فیصلہ |
|---|---|
| `OnlineBook_IsTheSingleHomeAndStoresNoBalance` | نکہ ۵ — بیلنس محفوظ نہیں ہوتا |
| `OnlineBook_KeepsTheTwoHalvesOfATagTransferTogetherWithTheFeeApart` | نکہ ۶ — دو حصے، ایک `transfer_id`، فیس الگ |
| `OnlineBook_MirrorsIntoPaymentsWithOneLink` | نکہ ۵ — آئینہ + ربط |
| `DifferenceContract_StillRefusesAZeroDifference` | نکہ ۲۰ — پرانا CHECK نہیں ٹوٹا |
| `DifferenceContract_KeepsTheReasonAndTheArithmetic` | نکہ ۸ — حساب اور وجہ اب بھی لازمی |
| `SettlementKinds_AreTheirOwnRecordSo030IsUntouched` | نکہ ۸، ۲۰ — الگ جدول، 030 اچھوتا |
| `ShiftNotes_AcceptTheZeroDifferenceThatTheMoneyTableCannotHold` | نکہ ۲۰ — صفر فرق کا گواہ |
| `SpendingMethod_IsNewAndTheOldDrawingTypeIsUntouched` | نکہ ۷ — پرانا `type` نہیں چھیڑا |
| `RefundMethod_IsNewAndTheDrawerAmountIsUntouched` | نکہ ۷ — `cash_refund_paisa` نہیں چھیڑا |
| `OwnerMark_IsSeparateFromVipSoThePriceNeverMoves` | نکہ ۱۲، ۱۶ — مالک VIP نہیں |
| `Settings_StartAtTheOwnersValues` | نکہ ۸ — بلاک true، دونوں حد ۵۰۰ |
| `Settings_AreKnownKeysSoAnOldShopGetsThemWithoutATypedNumber` | حد بنائے بغیر کھلا نہ ہو |
| `BlockOverLimit_ChangedOnlyTheDefaultNotTheManagerSwitch` | ڈیفالٹ بدلا، باقی ویسا |
| `NewPermissions_HaveWordsAndAreNeverHandedOutByRank` | نکہ ۸، ۱۵ — الفاظ + عہدے سے نہیں |
| `NewPermissions_AreListedAndGroupedForTheStaffPage` | اسٹاف کے چار ٹک، الگ گروپ |
| `NewPermissions_AreNotFinancialVisibility` | آن لائن پیسہ ≠ منافع/لاگت |

---

## جو بدلا (فائلیں)

```
نئی:    dotnet/Area11.Core/Data/Migrations/050_online_money_foundation.sql
نئی:    dotnet/Area11.Core/Data/Migrations/051_shift_difference_settlements.sql
نئی:    dotnet/Area11.Tests/OnlineMoneyFoundationTests.cs
نئی:    docs/PHASE-01-ONLINE-FOUNDATION-URDU.md   ← یہی فائل

بدلی:   Area11.Core/Services/PermissionService.cs        (۴ پرمیشنز، RoleDefault، Label، OnlineMoney گروپ)
بدلی:   Area11.Core/Services/PermissionDocumentation.cs  (ہر نئی پرمیشن کا summary/scope/prerequisites/note)
بدلی:   Area11.Core/Services/SettingsService.cs          (بلاک true، دو حد ۵۰۰)
بدلی:   Area11.Desktop/ViewModels/SettingsViewModel.cs   (OnlineMoneyPermissions فہرست)
بدلی:   Area11.Desktop/Views/SettingsView.xaml           (نیا «Online money» حصہ)
بدلی:   Area11.Tests/SplitPaymentTests.cs                (تبصرہ: بلاک اب ڈیفالٹ آن ہے)
بدلی:   tools/RUN-TESTS.cmd                              (4540 → 4556)
بدلی:   docs/OWNER-DECISIONS.md                          (D-154)
```

**نہیں چھیڑا:** `shift_discrepancies` کی جدول اور اس کا CHECK · `cash_refund_paisa` · `owner_drawings.type` · `ShiftService` کی ۷ رقم · P1/P4/P5 · table 049 · کوئی پرانا حساب۔

---

## اگلا قدم — حصہ ۲

`WriteOnlineEntry`: ایک ہی ٹرانزیکشن میں `online_entries` + `payments` آئینہ، BookCheck کا نیا ربط چیک، Sync میں نیا میز، اور «وقت درستی» کے لیے `TimeCorrectionService` کی ہم آہنگی۔

**حصہ ۲ شروع کرنے سے پہلے:** یہاں کے **۳ PC چیک** (اوپر ۱، ۲، ۳، ۵) اور **`dotnet test` کا 4556** چاہیے —
کیونکہ آپ کا اصول ہے: «گرین کا دعویٰ Windows CI + PC کے بغیر نہیں»۔
