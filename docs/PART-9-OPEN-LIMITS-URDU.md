# حصہ ۹ سے پہلے — بیرونی پی ڈی ایف/برآمد کی اردو اور رازداری کی کھلی حدود (فہرست)

**حالت:** ۲۰۲۶-۱۲-۰۲ (دوسرا حصہ، PT-135): حدود ۱–۵، ۷ اور ج (۱۱ راستے) نیچے درج طریقے سے نمٹائی گئیں؛ حد ۶ اور ۸–۱۰ ابھی کھلی ہیں؛ حد ۱–۴ کا اندراج تاریخ کے طور پر برقرار۔ تفصیل: [دوسرا حصہ رپورٹ](PART-9-SECOND-HALF-URDU.md)۔ فیصلہ سے پہلے کا مواد — حصہ ۹ شروع نہیں ہوا، کوئی کوڈ نہیں بدلا گیا۔ [منصوبے کی حد](REMAINING-16-PORTIONS-URDU.md#L86): «اسی قابلِ پرنٹ دستاویز کا صفحہ وار پیش نظارہ؛ طویل اردو، مخلوط متن، جدول، مجموعے؛ بیرونی پی ڈی ایف/برآمد کی اردو اور رازداری کی باقی حدود بند کرنا»؛ «نہیں چھیڑیں گے: خام تھرمل، منفرد فائل نظام، مدت کا منظور شدہ حساب، مالی پوسٹنگ»۔

## ا- پی ڈی ایف/برآمد — کھلی حدود (شواہد کے ساتھ)

1. ~~**Courier-only، اکیلا monospace**~~ (2026-12-02: WhatsApp کے راستے سے Courier ہٹا؛ Windows print-to-PDF door — [دوسرا حصہ](PART-9-SECOND-HALF-URDU.md))۔ قدیم صورت: **Courier-only، اکیلا monospace** (`PdfWriter.cs:7-18, 75`): A4 پر 9pt، کوئی bold/لوگو/خانے نہیں — دانستہ، دستاویزی، مگر کھلا۔
2. ~~**Courier میں اردو glyphs نہیں**~~ (اسی دن: Urdu اب A4 PDF میں ٹھیک رینڈر ہو گی؛ Courier صرف اندرونی/storage)۔ قدیم صورت: **Courier میں اردو glyphs نہیں** (`PdfWriter.cs:11, 154`): Windows code page سے باہر کا ہر حرف برآمدی PDF میں `?` ہو جاتا ہے۔ صارف کا اردو نام بھی گم؛ صرف WhatsApp پیغام کا متن محفوظ رہتا ہے ("PDF is the file copy")۔
3. **کوئی RTL/BiDi ہینڈلنگ نہیں**: ترتیبی ترتیب، مخلوط انگریزی-اردو، 95 ستونوں پر اندھی wrapping؛ جدول کی صارف-تعریف صف بندی برقرار نہیں۔
4. **نام mismatch**: برآمد قصراً short filename + UTC + GUID فیحصہ ۲ برقرار؛ Urdu-aware کمزوری صرف glyphs کی۔

## ب- رازداری — باقی حدود (شواہد کے ساتھ)

5. **نمٹ گیا (2026-12-02)** — فوری ایونٹ+۱s poll+collections scrubbing پہلے سے موجود؛ اس حصے میں پورے DataGridColumn audit اور مدل-سطح `ProductSaleRow.ProfitKnown` («hidden») شامل کیے گئے؛ اب raw profit اسکرین/کیش میں نہیں۔ مستقل دعویٰ: open cell فوری چھپتے ہیں (sync notify path)؛ remote SQL تبدیلی ≤۱s گارنٹی نہیں۔ قدیم متن: **Product history کی کھلی اسکرین پر فوری permission-change masking نہیں** (حصہ ۳ نے خود الگ مرحلہ قرار دیا، [EXTERNAL-DOCUMENTS-PART3-URDU.md](EXTERNAL-DOCUMENTS-PART3-URDU.md#L70)): منسوخ کرتے ہی کھلا DataGridCell values فوری چھپتی ہیں نہیں؛ DataGridColumn binding-audit الگ۔
6. **تمام کھلی اندرونی windows کی فوری masking کا دعویٰ نہیں کیا گیا** (حصہ ۳ کی حد) — صرف بیرونی راستے تازی اجازت + profit-free ہیں؛ اندرونی کھلی windows کے لیے "فوری چھپ" وادعانہ (immediate) نہیں ہے۔
7. **نمٹ گیا (2026-12-02)** — `LogService.Write` (ہر سطر + پوری exception dump)، `BindingWatch.Append` اور `Program.Main` کی account-name سطر تک redaction پھیلائی گئی؛ trail/crash/header پہلے سے redact تھے — اب کوئی sink باقی نہیں۔ `LanService` audit (machine name، LAN خصوصیت) اور Installer report غیر لاگ ہونے کی وجہ سے برقرار۔ قدیم متن: **مکمل لاگ رازداری (جامع redaction) نہیں** ([CURRENT-STATUS سطر 76](CURRENT-STATUS-AND-EVIDENCE-URDU.md#L76)): `CrashLog.cs:119` computer/folder path، `AppServices.cs:246` user profile path، `SyncTests.cs:608` کلید تامیم؛ حصہ ۲ کا `LogRedactor` محدود (trail/crash/header + معروف secret pairs) — جامع redaction نہیں؛ جھوٹا/نامکمل راستے باہر جا سکتے ہیں۔
8. **مکمل editable workbook / backup / cloud mirror** نئے bounded DTO میں نہیں (جان بجھ کر) — الگ admin grants پر چلتے ہیں؛ بیرونی statement کے سودہ اصول لاگو نہیں۔ اگر ان پر بھی بیرونی اصول چاہیے تو نیا فیصلہ درکار۔
9. **Blackbox/BookCheck براؤزر/پرووائیڈر جانچ** الگ — نہیں چلائی گئی؛ اس کا ذکر صرف حد کے طور پر ہے۔
10. **WhatsApp ہاتھ سے attach** — PDF آتا ہے، متن correct؛ صارف واٹس ایپ میں خود پیوست کرتا ہے؛ in-app بھیجنا by design موجود نہیں — نام نہاد "حد" نہیں، مگر حصہ ۹ کی توقع واضح کی جاتی ہے۔

## پ- مالک سے فیصلے مل گئے (۲۰۲۶-۱۲-۰۲)

- **PDF اردو کا طریقہ → الف:** Windows A4 print-to-PDF route (Courier صرف اندرونی/storage) — نافذ۔
- **حصہ ۹ کی حد → ب (both):** Products history فوری masking (audit + مدل سختی) + جامع لاگ redaction — نافذ۔
- **صفحہ وار پیش نظارے کی شکل → حصہ ۹ کا pre-decided door برقرار** (FlowDocument preview + PrintPreview/Pages) — نافذ؛ یہی door WhatsApp PDF کے لیے بھی۔
- **کون سے راستے → ج:** سب ۱۱ (owner فہرست؛ SaleHistory return-reprint استثنیٰ — audit-after-print) — نافذ۔

## پ- حصہ ۹ میں مالک سے درکار فیصلے (اصل متن، تاریخی)

- **PDF اردو کا طریقہ:** (الف) Courier-with-`?` برقرار + WhatsApp متن ہی readable؛ (ب) WhatsApp-فائل PDF کے لیے embed شدہ اردو-جاننے والا TTF (یا) آپ کی ترجیحی فونٹ؛ سائز/لایسنس/determinism کا مظاہرہ CI پر لازم؛ (ج) Windows A4 "print to PDF" راستہ ہی بیرونی فائل کی خاطر — Courier writer صرف storage copy رہ جائے؛ (د) کچھ اور جو آپ تجویز کریں۔
- **حصہ ۹ کی حد:** حدود 5-7 اسی حصے میں بند کریں یا ہر ایک الگ الگ زیر-حصے؟ (حصہ ۳ نے 5 کو الگ مرحلہ کہا تھا؛ 7 حالیہ حص ۲ کا متمم ہو سکتا ہے)
- **صفحہ وار پیش نظارے کی شکل:** (الف) اپنی print-accurate FlowDocument page simulation (app کے اندر ہی، بھیجنے سے پہلے دکھائے) سب 12 پرنٹ راستوں میں؛ (ب) صرف منتخب ۲-۳ راستوں میں پہلے pilot؛ (ج) اصل Windows PrintPreview/PrintTo PDF driver کی طرف واسطہ۔
- **کون سے راستے:** وہ 12 ونڈوز راستے جو حصہ ۵ میں ہیں، یا صرف statement/bulk-export جیسی بیرونی چیز؟

**نتیجہ:** حصہ ۹ پلان کے مطابق — خام تھرمل، منفرد فائل نظام ( حصہ ۲ محفوظ)، مدت کا منظور شدہ حساب (حصہ ۳ محفوظ) اور مالی پوسٹنگ — **نہیں چھیڑیں گے**۔ اجرا صرف مالک کے جواب اور الگ «نیکسٹ» پر۔
