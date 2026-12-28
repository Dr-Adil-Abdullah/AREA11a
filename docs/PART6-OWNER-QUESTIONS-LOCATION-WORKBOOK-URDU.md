# Part 6 — Location workbook: مالک کے علیحدہ سوالات

**تاریخ:** 2026-12-18
**حالت:** draft implementation اور synthetic validation؛ ان سوالات کا جواب آنے تک ان decisions کو final owner approval نہ سمجھیں۔

## جواب درکار

1. **Instructions sheet:** five requested data sheets (Cabinets، Bins، Products، Batches، Locations) کے ساتھ الگ **Instructions** guidance sheet رکھنا منظور ہے، یا صرف بالکل پانچ sheets چاہئیں؟ موجودہ draft میں Instructions read-only ہدایات ہیں اور data write نہیں کرتی۔
2. **Closed/inactive evidence:** unchanged closed یا inactive rows preview میں **Skipped** رہیں اور صرف ان کی quantity edit refused ہو، یہ rule منظور ہے؟ active duplicate، open count، stale snapshot اور quantity mismatch بدستور whole-import block رہیں گے۔
3. **Historical row reactivation:** نئی Excel line سے `Location Id = 0`، blank snapshot اور `Original Quantity = 0` کے ساتھ پرانی inactive bin/batch row deliberately reactivate کرنا منظور ہے؟ active row دوبارہ insert نہیں ہوگی۔
4. **Real acceptance:** Windows CI اور isolated synthetic evidence کے بعد original owner PC پر WPF + Excel export/edit/preview/apply اور isolated backup/restore کا عملی test کب اور کس approved copy پر کریں؟

## مالک کا جواب

ہر نمبر کے سامنے **منظور / تبدیل / موقوف** اور کوئی شرط لکھیں۔ جب تک explicit answer نہ ہو، یہ list implementation کو approval نہیں دیتی۔
