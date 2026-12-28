# Part 6 — final simple-Urdu report

**تاریخ:** 2026-12-18
**حالت:** implementation اور isolated synthetic Windows validation مکمل؛ owner decisions اور original-PC عملی acceptance ابھی باقی ہیں۔

## 1. کیا بنایا گیا؟

- **Excel / CSV → Location stock** الگ tab ہے اور صرف active owner کے لیے ہے۔ عام Import یا Bulk update اس location workbook کو نہیں لکھتے۔
- workbook میں **Cabinets، Bins، Products، Batches اور Locations** data sheets ہیں؛ **Instructions** الگ read-only guidance sheet ہے۔ اس sheet کے بارے میں owner کا علیحدہ فیصلہ زیرِ التوا ہے۔
- **Locations** میں ہر batch کی physical bin quantities کے ساتھ explicit **Unassigned** quantity بھی ہے۔ Unassigned کا physical location row نہیں بنتا۔
- preview ہر Excel line number، state، وجہ اور before → after quantity دکھاتا ہے۔ کوئی Error line پورا apply روکتا ہے۔
- apply ایک write transaction میں ہوتا ہے اور `batches.qty_base` / Total Stock نہیں بدلتا۔ location history اور audit record بھی اسی transaction میں لکھے جاتے ہیں۔
- duplicate، stale، closed/inactive، open-count، invalid ID/quantity اور sum-mismatch guards شامل ہیں۔ unchanged closed/inactive evidence صرف skipped رہتا ہے۔
- malformed new-row ID، nonnumeric original quantity، closed batch اور numeric-flag conservation bypass کے لیے علیحدہ regression tests شامل ہیں۔

## 2. جانچ کا ثبوت

- code commit: `1e3981c38b18e26d16cb9b3137c16439653549ed`
- [Windows CI run 52375707410](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/52375707410): **success**۔
- synthetic tests: **5035/5035 passed، failed=0**۔
- Release build، TEST DATA settings isolation، WPF page-renderer smoke اور Physical Audit WPF/screenshot smoke steps pass ہوئے۔
- isolated synthetic backup/restore test pass ہوا؛ source اور separate target database کے required tables، location history، audit run/movements اور allocation evidence compare کیے گئے۔
- repository static checks: **176 checks passed**؛ native guide parity: **6 roots / 96 populated topics / 3199 assertions passed**۔ یہ static checks runtime/WPF proof نہیں ہیں۔
- synthetic benchmark (100 cabinets، 1000 bins، 1000 products/batches/locations): **POS search 224.819 ms**، **cabinet screen 73.886 ms**، **count screen 49.042 ms**۔ یہ صرف disposable isolated TestDatabase کا result ہے، owner PC/WPF speed یا real Excel acceptance کا ثبوت نہیں۔

## 3. اب بھی باقی

- [Location workbook کے owner questions](PART6-OWNER-QUESTIONS-LOCATION-WORKBOOK-URDU.md) کے چاروں answers ابھی explicit نہیں ہیں۔
- [Opening-stock اور saved-purchase correction questions](PART6-OWNER-QUESTIONS-STOCK-CORRECTIONS-URDU.md) **question-only** ہیں۔ ان کے لیے workflow code شامل نہیں کیا گیا اور explicit owner approval درکار ہے۔
- اصل owner PC پر WPF + Excel export/edit/preview/apply اور واقعی الگ approved copy پر backup/restore rehearsal ابھی کرنا باقی ہے۔
- اصل shop database، real shop data یا `ProgramData` تک رسائی نہیں کی گئی۔

## 4. مالک کے لیے اگلا قدم

1. دونوں علیحدہ question lists پڑھیں اور ہر سوال کے سامنے **منظور / تبدیل / موقوف** لکھیں۔
2. real-data rehearsal سے پہلے الگ approved isolated copy اور backup/restore plan دیں۔
3. ان answers کے بغیر اس report کو owner approval یا merge decision نہ سمجھیں۔

تفصیلی steps: [Part 6 Location stock guide](PART6-LOCATION-WORKBOOK-URDU.md)۔
