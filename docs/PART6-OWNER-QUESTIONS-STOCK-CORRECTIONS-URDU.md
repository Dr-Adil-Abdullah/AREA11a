# Part 6 — Opening-stock اور saved-purchase corrections: علیحدہ مالک سوالات

**تاریخ:** 2026-12-18
**حالت:** **question-only — workflow code شامل نہیں کیا گیا۔** Part 6 location workbook سے ان corrections کو الگ رکھنا ضروری ہے۔

## A. Opening-stock correction

1. کیا پہلے سے موجود stock کو opening-stock import کے ذریعے redistribute/reconcile کرنا منظور ہے، یا صرف future/new opening-stock records تک محدود رہنا ہے؟
2. correction کا source of truth کیا ہو: current `batches.qty_base`، approved physical count، یا owner کی علیحدہ signed quantity list؟
3. کیا existing bin assignments اور Unassigned کو preserve کرنا ہے، اور correction کا preview/audit/backup/restore rule کیا ہو؟
4. explicit approval ملنے سے پہلے کوئی opening-stock workflow code نہیں بنے گا۔

## B. Saved-purchase correction

1. کیا saved purchase کے بعد اس کی quantity، batch یا selected Cabinet/Bin correct کرنا منظور ہے، یا saved document immutable رہے گا؟
2. correction نیا document/reversal بنائے یا original saved purchase line میں controlled edit کرے؟ original purchase، stock movement اور audit history کیسے preserve ہوں گے؟
3. کیا location-only correction اور purchase quantity/rate correction الگ approvals ہوں؟
4. explicit approval اور transactional design کے بغیر saved-purchase correction workflow code نہیں بنے گا۔

## مالک کا جواب

A اور B کے ہر سوال کے سامنے علیحدہ **منظور / تبدیل / موقوف** لکھیں۔ کوئی ایک جواب دوسرے کو خودکار approval نہیں بناتا۔
