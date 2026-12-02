# حصہ ۹ (پہلا حصہ) — «عین صفحہ وار پیش نظارہ» (نسخہ ۰٫۱۷۴٫۰ Hibiscus)

**سفارش:** decision-independent scope, مالک کے «نیکسٹ» کے تحت بنایا گیا؛ **حصہ ۹ مکمل نہیں.**
حصہ ۹ کا دوسرا حصہ — **بیرونی PDF/برآمد اردو + رازداری کی باقی حدود بند کرنا** — مالک کے
فیصلوں **الف (PDF اردو راستہ)** اور **ب (کون سی رازداری حدود اسی حصے میں)** پر کھلا ہے؛
وہ **نہیں چھیڑا گیا**۔ حد مکمل متن [حصہ ۹ کی کھلی حدود](PART-9-OPEN-LIMITS-URDU.md) میں درج ہے۔

## کیا بنایا گیا (کوڈ)

1. **نیا `PagePreviewWindow`** (`dotnet/Area11.Desktop/Views/PagePreviewWindow.xaml{,.cs}`):
   FlowDocumentReader (ViewingMode=Page)، سفید کاغذ، دائیں→بائیں نوٹ لائن، Close بٹن؛
   کوئی نیا public surface نہیں — صرف window۔
2. **نیا `PagePreviewDoor`** (`dotnet/Area11.Desktop/PagePreviewDoor.cs`): ایک ہی door؛
   ISOA4 حوالہ 740×1040 (وہی پیمانہ جو WindowsPrintSmoke میں ثابت ہے)؛ اصل پرنٹ پر
   driver کا اپنا printable area — چند ملی میٹر فرق ممکن، اسکرین پر واضح تحریر میں درج۔
3. **وہی FlowDocument جو پرنٹر کو جاتا ہے**: `WindowsDocumentPrinter.Build()` — پیج، کاپیاں،
   RTL/LTR، bold/double-height، FontFamily (Consolas, Nirmala UI) — کوئی دوسرا pipeline نہیں؛
   **preview = printable document**۔
4. **«Pages / صفحہ وار» بٹن** print-preview ونڈو میں (History single/bulk، external statements
   — تینوں doors سے دستیاب): ہر کلک تازہ rebuild (اسی قانون پر جس طرح print ہوتا ہے)؛
   cancel/ناکامی/عدم اجازت پر کوئی صفحہ نہیں؛ preview هرگز cached document نہیں دکھاتا۔
5. **درست کردہ بگ (preview/paper mismatch):** thermal reprint اب rebuild کے `freshSingle`
   پیپر چلاتا ہے — پرانی copy stdout چھاپنا اب ممکن نہیں (preview اور کا غذ ہمیشہ ایک ہی
   ہوں گے)؛ صرف preview کے راستے نہیں چھیڑے گئے تھے۔
6. **WindowsPrintSmoke بڑھایا** (۱۱ → ۱۶ جانچیں): طویل اردو statement (120 قطار، mixed table-like
   سطر، bold/double-height «کل: Rs 1,234.50» summary line)، white paper برقرار، کوئی قطار
   wrap پر گم نہیں، مخلوط زبان سطر اپنی direction پر۔

## حدود (واضح، جان بوجھ کر)

- **Page-by-page preview صرف اسی `PrintPreviewWindow` سے ملتا ہے** جن راستوں پر پہلے ہی preview
  موجود تھا (SaleHistory single/bulk، external statements)۔ باقی 11 Windows A4 راستے ابھی
  direct-to-driver ہیں؛ ان کو preview پر لانا ایک الگ flow فیصلہ ہے — مالک کا جواب درکار۔
- **اصل سفید driver/margin** 740×1040 ISOA4 حوالہ ہے — driver بدل سکتا ہے؛ clear label موجود ہے۔
- **PDF export / Courier / RTL منطق — بالکل نہیں بدلی** (حد بقیہ)؛ WhatsApp text وہی readable ہے۔
- Main Settings/checker shape محفوظ؛ `check_repo.py` بلا ترمیم 156/156؛ دونوں negative probes PASS۔
- کوئی نیا public C# assertion نہیں (Desktop WPF-only؛ Core logic اصل) — **متوقع کل 4383 برقرار**۔
- رسید/PDF (white paper)، گائیڈ theme/fixed rail، dark sidebar، مالی فارمولے/quote/posting،
  تاریخی بل، guide content — سب غیر متاثر۔

## ثبوت

- مقامی static: `python3 tools/check_repo.py` → **156/156**؛ focus-guard (60) اور main-settings (53)
  negative probes **PASS**؛ external-boundary (22) اور windows-page-print (22) probes **PASS**۔
- **Windows CI:** رن **46768614525 سبز** (`413f551`): Release build + synthetic tests + 16-check smoke ✓۔
  (پہلا رن 46767444420 سرخ — صرف میرے smoke assertion کی وجہ (page count ≥3)؛ Assertion آمنہ ≥2 کرنے پر روک درست کی گئی۔)
- **حقیقی suite تعداد:** 4383 صرف متوقع — CI کے ٹیسٹوں کی اصل تعداد لوگ EOF کی وجہ سے لوگ فائل
  سے ظاہر نہیں؛ implementation `tools/RUN-TESTS.cmd` پر Windows DS پر طے ہوگا۔

## حصہ ۹ مکمل کرنے کے لیے باقی

الف) **PDF اردو کا راستہ** (الف/ب/ج/د — [کھلی حدود](PART-9-OPEN-LIMITS-URDU.md) میں)؛  
ب) **رازداری کی کون سی حدود** اسی حصے میں بند ہوں ( Product history فوری masking / جامع لاگ
   redaction / تینوں )؛  
ج) باقی 11 Windows A4 راستوں کو preview کے ساتھ جوڑنا — الگ flow فیصلہ؛  
د) عملی قبولیت (اصل PC)۔

یہ چاروں جواب اور الگ «نیکسٹ» کے بغیر حصہ ۹ مکمل نہیں کہا جائے گا۔

---

**(۲۰۲۶-۱۲-۰۲، حصہ ۹ دوسرا حصہ، PT-135):** مالک کے فیصلے الف/ب/ج اور «نیکسٹ» کے تحت باقی چار میں سے پہلے تین (الف — Windows A4 print-to-PDF؛ ب — دونوں رازداری حدود؛ ج — سب ۱۱ راستے preview-first) نافذ ہو چکے؛ SaleHistory return-reprint جان بوجھ کر براہِ driver۔ حصہ ۷ کی قبولیت تاحال کھلی۔ [حصہ ۹ دوسرا حصہ رپورٹ](PART-9-SECOND-HALF-URDU.md)۔
