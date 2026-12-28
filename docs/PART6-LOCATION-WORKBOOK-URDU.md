# Part 6 — Location stock Excel workbook (اردو)

**تاریخ:** 2026-12-18
**دائرہ:** صرف active owner کے لیے cabinet/bin/batch location quantities کا الگ Excel راستہ۔ یہ عام product/customer import یا opening-stock correction نہیں ہے۔

## 1. کہاں ملے گا؟

Area11 میں **Excel / CSV → Location stock** tab کھولیں۔ عام **Import** اور **Bulk update** tabs اسی location workbook کو نہیں لکھتے۔ غیر-owner user کے لیے service export، preview اور apply تینوں جگہ current owner check کرتی ہے؛ صرف UI دیکھنا اجازت نہیں ہے۔

## 2. Export اور sheets

**Export location workbook** دبائیں۔ فائل میں یہ data sheets ہیں:

- **Cabinets** — cabinet IDs، names، order اور active evidence۔
- **Bins** — bin، cabinet، row/column اور active evidence۔
- **Products** — product IDs اور catalogue evidence۔
- **Batches** — batch IDs، expiry اور **Total Stock** evidence۔
- **Locations** — ہر bin quantity اور ہر batch کی explicit **Unassigned** quantity۔

**Instructions** sheet صرف ہدایات کے لیے ہے؛ یہ چھٹا data sheet نہیں اور اس میں shop record نہیں بدلا جاتا۔ Cabinets، Bins، Products اور Batches read-only evidence ہیں۔ exported Locations row میں صرف **Quantity** بدلیں؛ IDs، names، snapshots، Original Quantity اور Batch Total Stock نہ بدلیں۔

## 3. Unassigned اور Total Stock کا حساب

ہر batch کے لیے:

> تمام physical bins کی quantities + اسی batch کی **Unassigned** quantity = موجودہ **Batch Total Stock**۔

Import `batches.qty_base` / Total Stock کو نہیں بدلتا۔ Unassigned کا کوئی physical location row نہیں بنتا؛ یہ quantity explicitly workbook میں لکھی جاتی ہے۔ Quantity صفر یا زیادہ ہونی چاہیے؛ پرانے legacy negative batch کا unchanged negative Unassigned snapshot صرف evidence رہے گا اور اسے edit نہیں کیا جا سکتا۔

## 4. نیا bin اور پرانی inactive row

موجودہ active bin استعمال کرنے کے لیے exported row کی Quantity بدل سکتی ہے۔ کسی اور موجودہ bin میں allocation کے لیے Locations sheet میں نئی row شامل کریں:

1. **Location Id = 0**، blank **Snapshot** اور **Original Quantity = 0** رکھیں۔
2. درست **Batch Id / Product Id / Bin Id / Cabinet Id** اور بالکل وہی exported names/labels لکھیں۔
3. نئی bin quantity اور اس کے مطابق **Unassigned** درست کریں؛ batch کا total sum یہی رہنا چاہیے۔
4. اگر اسی batch/bin کی پرانی inactive evidence row موجود ہو تو نئی line اسے deliberately reactivate کر سکتی ہے؛ active duplicate refused ہوگا۔ Database کی unique bin/batch row دوبارہ insert نہیں کی جائے گی۔

## 5. Preview — فائل لکھنے سے پہلے

**Choose edited workbook…** دبائیں۔ preview ہر Excel line کا number، sheet، key، state اور before → after quantity دکھاتا ہے:

- **Change** — apply کے لیے تیار تبدیلی۔
- **Same** — unchanged line۔
- **Skipped** — unchanged inactive/closed/zero evidence؛ write نہیں ہوگا۔
- **Error** — غلط line؛ اس کی line number اور reason پڑھیں۔

**کسی بھی Error line پر پورا apply block ہوگا**؛ partial import نہیں ہوگا۔ duplicate batch/bin، missing exported row، changed snapshot/ID/name، stale quantity، invalid/negative quantity اور bin + Unassigned sum mismatch refuse ہوں گے۔ Open physical-audit count preview اور apply دونوں روکے گا۔ Unchanged closed/inactive evidence skipped رہے گا، لیکن اس کی quantity بدلنے کی کوشش clear error دے گی۔

## 6. Apply اور audit

صرف جب preview میں کم از کم ایک **Change** ہو اور کوئی **Error** نہ ہو، **Apply location changes** دبائیں۔ Apply current owner، open-count، exact reviewed plan اور current database quantities کو ایک write transaction میں دوبارہ چیک کرتا ہے۔ کامیابی پر changed location rows اور append-only location history + audit row commit ہوتے ہیں؛ Total Stock نہیں بدلتا۔ کامیاب apply کے بعد workbook دوبارہ export کریں؛ پرانا preview replay نہیں کرنا ہے۔ Unconfirmed/SAVED refresh failure پر verify history کریں، اندھا retry نہ کریں۔

## 7. محفوظ جانچ اور حدود

- اصل shop database پر تجربہ نہ کریں؛ الگ approved isolated TEST DATA copy استعمال کریں۔
- پہلے encrypted backup لیں اور الگ isolated restore rehearsal کریں؛ physical audit tables، count/run history اور movements کے fingerprints compare کریں۔
- synthetic benchmark صرف disposable database کے POS search، cabinet screen اور count screen کے elapsed milliseconds رپورٹ کرتا ہے؛ یہ owner PC/WPF speed یا physical Excel acceptance کا دعوی نہیں۔
- real PC پر WPF/Excel interaction، actual backup/restore اور owner sign-off الگ ضروری ہیں۔

## 8. علیحدہ مالک کے سوالات اور final report

- final status اور validation evidence: [PART6-FINAL-REPORT-URDU.md](PART6-FINAL-REPORT-URDU.md)
- Location workbook کے design decisions: [PART6-OWNER-QUESTIONS-LOCATION-WORKBOOK-URDU.md](PART6-OWNER-QUESTIONS-LOCATION-WORKBOOK-URDU.md)
- Opening-stock اور saved-purchase corrections: [PART6-OWNER-QUESTIONS-STOCK-CORRECTIONS-URDU.md](PART6-OWNER-QUESTIONS-STOCK-CORRECTIONS-URDU.md)

**Opening-stock یا پہلے سے saved purchase کی correction اس guide/code میں شامل نہیں کی گئی۔** ان کے لیے علیحدہ explicit owner approval اور workflow decision ضروری ہے۔
