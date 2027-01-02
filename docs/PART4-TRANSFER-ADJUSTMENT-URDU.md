# Part 4 — Transfer اور Adjustment (اردو guide)

**تاریخ:** 2026-12-18  
**دائرہ:** صرف physical-audit bin details سے bin-to-bin **Transfer** اور owner-only recount **Adjustment**۔ Part 5 اس guide میں شامل نہیں ہے۔

> **محفوظی حد:** یہ implementation اور اس کے tests صرف disposable synthetic database کے لیے ہیں۔ اصل shop data، اصل `area11.db` یا `C:\ProgramData\Area11` کو test کے لیے نہ کھولیں؛ کوئی screenshot deliverable درکار نہیں ہے۔ اصل owner-PC/WPF test اور owner acceptance ابھی باقی ہیں۔

## 1. Popup کیوں استعمال ہوتا ہے؟

1. **Stock → Audit** میں current board کھولیں اور مطلوبہ bin پر **double-click** کریں؛ large bin-details popup کھلے گا۔
2. اس popup میں **Transfer stock…** یا **Adjustment (owner)…** دبائیں۔ یہ الگ modal popup ہے، اس لیے main map صاف رہتا ہے۔
3. **Preview** صرف before/after دکھاتا ہے؛ اس سے database میں کچھ نہیں لکھا جاتا۔
4. **Cancel / Close** صرف draft بند کرتا ہے اور service write نہیں کرتا۔ **Save/Send** کامیاب ہونے کے بعد details popup بند ہو کر main screen اسی cabinet/bin پر refresh ہوتا ہے۔
5. اگر کوئی cabinet audit open ہے تو **Transfer اور Adjustment دونوں disabled** ہیں۔ واضح ہدایت یہ ہے: **پہلے audit مکمل یا بند کریں**۔ historical run read-only رہتا ہے؛ موجودہ permissions اور owner-only Layout/name rules ویسے ہی رہتے ہیں۔

## 2. Transfer — ایک bin سے دوسرے bin

1. source bin details میں **Transfer stock…** کھولیں۔ source bin پہلے سے بھرا ہوا ہے۔
2. **Destination cabinet** اور **Destination bin** کے dropdowns سے active choices منتخب کریں۔ cabinet/bin کا نام manually نہیں لکھنا؛ service بھی closed cabinet/bin کو reject کرتا ہے۔ source اور destination ایک ہی bin نہیں ہو سکتے۔
3. source میں موجود batches میں سے ایک یا زیادہ select کریں۔ ہر batch کی **Transfer quantity** علیحدہ لکھیں؛ partial یا full quantity دونوں جائز ہیں۔
4. **Preview transfer** دبائیں۔ ہر row میں source کی کمی اور destination کا اضافہ نظر آئے گا؛ **Total Stock اور Unassigned unchanged** رہنا چاہیے۔
5. values درست ہوں تو **Send transfer** دبائیں۔ multiple batches ایک ہی transaction میں محفوظ ہوتے ہیں؛ کسی error پر سارا transaction rollback ہوتا ہے۔ destination میں اسی batch کی quantity merge ہوتی ہے، مگر مختلف batches الگ lines رہتی ہیں۔
6. Transfer کی history میں actor، time، source، destination، batch اور quantity محفوظ ہوتی ہے۔ **Cancel** سے کوئی quantity/history change نہیں ہوتی۔

## 3. Adjustment — recount difference سے owner-only correction

1. owner account سے bin details میں **Adjustment (owner)…** کھولیں۔ غیر-owner کے لیے recount/correction save نہیں ہو سکتا۔
2. مطلوبہ **batch ضرور منتخب کریں** اور physical recount کی quantity لکھیں۔
3. **Save recount only (no stock change)** دبائیں۔ یہ صرف recount/count fields محفوظ کرتا ہے؛ bin quantity، `batches.qty_base` / Total Stock، Unassigned اور stock movement نہیں بدلتا۔
4. **Preview Adjustment** سے difference اور before/after دیکھیں۔ mandatory **reason** لکھیں؛ reason کے بغیر Save Adjustment نہیں ہو گا۔
5. **Save Adjustment (owner)** دبائیں۔ bin quantity اور Total Stock ایک ہی transaction میں صحیح direction میں ساتھ بدلتے ہیں۔ صفر سے کم stock، غائب batch، zero difference یا اسی recount difference کی دوبارہ adjustment refused ہوتی ہے۔
6. پرانا count/quantity اور الگ adjustment record محفوظ رہتا ہے؛ record میں actor، time، reason، old quantity اور new quantity ہوتے ہیں۔ **Cancel** سے کچھ write نہیں ہوتا؛ کامیاب Save کے بعد main screen اسی bin پر refresh ہوتا ہے۔

## 4. Synthetic acceptance checks

- Transfer کے بعد Total Stock اور Unassigned unchanged؛ multiple batches، same-batch merge اور distinct batch lines درست۔
- over-quantity، same-source/destination bin اور closed destination rejected؛ Preview/Cancel سے no write۔
- recount-only کوئی stock change نہیں کرتا؛ Adjustment میں bin اور Total Stock ایک ساتھ بدلتے ہیں۔
- duplicate difference، negative stock، missing batch/reason اور non-owner action refused۔
- کسی open cabinet audit کے دوران Transfer اور Adjustment دونوں blocked؛ actor/time/source/destination/batch/quantity اور adjustment history بنتی ہے۔

## 5. اب بھی باقی

✅ commit `3e59ce73` پر Windows CI run [52303109956](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/52303109956) **success** ہے: repository checks اور Release build، **4,999/4,999 synthetic tests** (0 failed/0 skipped)، TEST DATA settings، general WPF اور Physical Audit WPF renderer/screenshot smoke پاس ہوئے۔ یہ صرف disposable synthetic evidence ہے۔

اصل owner-PC پر physical popup/WPF interaction، actual startup/lockdown/fullscreen behavior، explicit isolated migration-upgrade rehearsal، isolated real-data/backup rehearsal (اگر الگ approved ہو) اور owner sign-off اب بھی باقی ہیں۔ اصل shop data پر ان اقدامات کا test نہ کریں۔
