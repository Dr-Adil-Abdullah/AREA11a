# دس فیصلے، مشترک منصوبہ اور منتخب کارٹ قطار — پہلا محدود حصہ

> **تازہ داخلی مرجع:** پہلے [HANDOFF.md](../HANDOFF.md) پڑھیں؛موجودہ اجازت/برانچ/اگلاکام صرف وہاں سے۔ آئندہ ترتیب [۱۶حصوںکےمنصوبے](REMAINING-16-PORTIONS-URDU.md)،حالت/ثبوت [مخصوص رپورٹ](CURRENT-STATUS-AND-EVIDENCE-URDU.md)،فیصلے [رجسٹر۱۲۴](OWNER-DECISIONS.md#decision-d-124) میں ہیں۔ **نیچےپرانےورژن/دوسریبرانچ/next/UNRUN/ورکفلونہہونےکیعبارتاپنےتاریخیوقتکیہے،موجودہحکمنہیں۔** اصل تاریخ/متن برقرار؛غیرحل شدہ تضاد پر پہلے پوچھیں۔ اس دستاویزی حوالگی سے کوئی نیا حصہ شروع نہیں۔

## نئی اجازت کی حد

مالک نے دس واضح جوابات کا آزاد جائزہ،بہتر متبادل کی وضاحت،آڈٹ سے فرق اور مشترک ترتیب مانگی؛پلان کے بعد ایک محدود حصہ کر کے ٹیسٹ/لاگ بتا کر رکنا ہے۔ جواب پاکستانی اردو رسم الخط میں۔ پچھلے read-only آڈٹ میں کوئی فائل نہیں بدلی تھی۔ اس نئی درخواست میں محدود نفاذ کی اجازت ہے؛تمام دس کام مکمل یا باقی پالیسی مبہمات حل شدہ نہیں۔

گائیڈ کی سابق عمومی عملی قبولیت برقرار۔ نئی اجازت صرف نیچے چھوٹے اگلا/پچھلا اور breadcrumb right-click تک ہے؛اصل مواد/ڈیزائن/بائیں کلک یا خودکار آگے بڑھنے کا نیا عمل نہیں۔

## دس فیصلوں پر آزاد رائے اور کوڈ کا ثبوت

1. **مدت/رازداری:** اصول منظور؛صرف وارننگ سے بہتر الگ اندرونی/بیرونی document projection ہے۔ موجودہ CustomerLedgerService.Statement میں null month پر Lifetime purchases آتی ہے،CustomersViewModel.SendStatementOnWhatsApp غیرمحدود statement لیتا ہے۔ ممنوعہ قدریں output model میں سرے سے نہ آئیں۔ اصل رسید بمقابلہ statement،تمام پرافٹ بمقابلہ صرف lifetime profit کی حد جواب کے بغیر نافذ نہیں۔
2. **منتخب Remove:** متفق؛PosViewModel.RemoveLast واقعی آخری قطار ہٹاتا تھا۔ کوئی انتخاب/پرانی قطار ہو تو کوئی دوسری قطار نہ ہٹے۔ یہی اس checkpoint کا واحد application کام ہے۔
3. **مقدار:** متفق؛typed input کا عارضی blank صفر نہ بنے،commit پر quote،صفر پر confirmation،منفی/whole-unit fraction پر انکار۔ اعشاری unit کے +/− قدم کا فیصلہ باقی۔ موجودہ cart read-only،pricing editor مقدار کا editor نہیں۔
4. **پوری ایپ تھیم:** متفق؛چار آزمودہ palettes اور مشترک dynamic resources،layout اصل،receipt/PDF کا سفید کاغذ الگ۔ GuideView.Preferences کی موجودہ System/Light/Dark صرف guide ہے۔ نئی global theme اس حصے میں نہیں۔
5. **ہسٹری:** صرف column چھپانے کے بجائے stored UI values clear،correct column binding،current auth at output۔ ProductHistoryWindow کے موجودہ DataGridColumn ancestor binding اور one-time Load کی حد برقرار؛ابھی ٹھیک نہیں کی۔ مقامی event فوری ہو سکتا ہے،دوسرے PC کی تبدیلی تازہ read/notification کے بغیر فوری معلوم ہونے کی ضمانت نہیں۔
6. **گائیڈ دو بٹن:** متفق؛موجودہ structural Back الگ رہے،موضوع کی مقررہ ترتیب سے previous/next؛حدود/تلاش/focus جانچ۔ خودکار advancement منظور فرض نہیں۔
7. **راستے کا مینو:** متفق؛GuideView.BreadcrumbButton کا click اصل،الگ menu اور keyboard access،مقامی copy/paste محفوظ۔
8. **پرنٹ:** متفق؛thermal RAW اصل،ایک authorized/ranged document سے WPF A4/PDF/preview۔ PrinterService کا a4_list بھی اس وقت RAW ہے،اسے universal route نہیں کہیں گے۔
9. **ایک counter setup:** صارف کے لیے ایک صفحہ،مگر implementation الگ tested حصوں میں؛maximized/fullscreen اور Focus Guard lockdown الگ۔ Search/customer symbols،profile cards،cart columns اور subtle motion ایک workspace میں،مگر financial posting/keyboard محفوظ۔
10. **PDF/password/setup:** صرف datetime سے بہتر unique suffix اور atomic exclusive CreateNew؛نام کے تصادم پر overwrite نہیں۔ پہلی password change سے پہلے business shell بند،failure/cancel پر بھی راستہ بند۔ پہلے isolated installer acceptance،production نہیں۔ WhatsAppService.PreparePdf فی الحال same-name overwrite کرتا ہے؛SeedService کا default معلوم ہے اور login صرف warning دیتا ہے۔ اس checkpoint میں یہ راستے نہیں بدلے۔

## سابق آڈٹ کے باقی/باہر رہ جانے والے نکات

- خودکار guide advancement نئے دو بٹنوں کے فیصلے میں شامل نہیں۔
- CrashLog میں exception،computer اورfolder معلومات؛logs کی privacy/redaction الگ،مکمل account/password کبھی جانچ کے لاگ میں نہ ڈالیں۔
- Backup کا due-at-next-opportunity موجود،stored password/storage لازم؛حقیقی encrypted restore/new-PC proof الگ۔
- Local truth/cloud mirror،old cloud apply overwrites اورtest remote isolation؛multi-master conflict resolution کا دعویٰ نہیں۔
- Test-reset کی پرانی اجازت کے بعد v0.65.0 میں shipped test machinery ہٹانے کا فیصلہ اصل؛خاموش بحالی نہیں۔
- WhatsApp PDF manually attach/Send،app کھلنا delivery نہیں؛کوئی auto-send وعدہ نہیں۔
- Supplier filter Products workspace میں؛Purchase supplier selection خود picker کو supplier-only نہیں کرتی۔
- Customer/supplier/doctor کے یکساں photo/profile cards ابھی جزوی؛موجودہ account/gallery اصل رہیں۔
- Enter کے scanner/search/cart-specific معانی،F4 اصل completion؛new setup یہ input contract نہ توڑے۔
- حقیقی scanner/camera/printer/keyboard/startup/lock/DPI،نہ صرف C# suite۔
- Setup --enable-autostart سے initialization/DB migration چلا سکتا ہے؛دوسرا exe folder data isolation نہیں۔
- سابق34warnings،cross-page/restart/unknown-result duplicate safety کا جامع جائزہ؛نہ اس plan سے خودبخود مکمل،نہ نئے durable identity design کا خاموش نفاذ۔

## مشترک ترتیب اور مرکزی پسند

| ترتیب | کام | ایک مرکزی اندراج/حد |
|---|---|---|
|1|صرف منتخب cart row ہٹانا؛null/stale/busy/access refusal|نئی setting نہیں؛غلط قطار حذف کرنے کی واپسی کا switch نہیں|
|2|منفرد PDF/exclusive creation؛collision/concurrent/disk/access failure|موجودہ برآمدی فولڈر برقرار؛overwrite toggle نہیں|
|3|الگ internal/external projection،period+warning،no forbidden fields|شیئرنگ مدت؛ہر بار پوچھنا لازمی،scope کے جواب پہلے|
|4|history binding،mask/clear/regrant،current access|موجودہ پرافٹ کی رسائی؛متوازی نئی permission نہیں|
|5|A4/PDF/windows printer/preview،thermal اصل|دستاویز پرنٹر|
|6|first-password gate؛cancel/failure سے bypass نہیں|نئی setting نہیں؛حفاظت بند کرنے کا switch نہیں|
|7|quantity typed/+−،zero confirm،unit legality/requote|مقدار کا قدم؛اعشاری جواب پہلے|
|8|Light/Dark+چار آزمودہ palettes،contrast/open windows|ایپ کی شکل|
|9|واحدcounter setup؛fullscreen≠lockdown،columns/search/profile/motion|کاؤنٹر ترتیب؛ایک صفحے کے اندر اختیارات|
|10|صرفguide bottom previous/next،content/state/focus اصل|سبق کے بٹن|
|11|breadcrumb menu/keyboard،left-click اصل|راستے کا مینو|
|12|isolated setup/install/upgrade/uninstall/restore/data preservation|نئی setting نہیں؛acceptance record|

یہ setting names تجویز ہیں،ابھی بنائی نہیں گئیں۔ ہر bug/security rule کے لیےon/off بنانا نقصان دہ ہے؛موجودہ settings/permissions جہاں موجود ہوں وہی استعمال ہوں۔

ہر حصے میں محدود change،negative cases،static checks،Windows build/tests اورactual evidence؛failures کوskip/خاموش نہیں کرنا۔ اصل financial math،discount/return/stock policy،39 migrations،business history،units/salts،primary+tags،preferred+historical supplier اورsave path بلااجازت نہیں چھیڑنے۔ Guide content/accepted design اصل۔

## پہلا محدود نفاذ — ورژن 0.161.0

- PosView.xaml کا Remove اب CartGrid.SelectedItem کو named-element binding سے typed command میں دیتا ہے۔
- PosViewModel.RemoveSelected صرف اسی object کو cart سے ہٹاتا ہے؛null/foreign/stale row پر واضح status اورreturn۔ آخری row یاfirst row fallback نہیں۔
- موجودہ session/access check،blocked state اورsale-in-progress guard پہلے؛پھر remove،پھر اصل Recalculate/Quote۔ یہ unsaved cart edit ہے؛sale/draft/stock/payment writes نہیں۔
- نئی application setting نہیں۔ Quantity،guide،theme feature،privacy/history،printing/PDF/password/installer code نہیں بدلے۔ مقررہ release شناخت کے لیےversion/brand/icon/runners ہم آہنگ کیے؛یہ user-selectable global theme کا نفاذ نہیں۔
- تمام185 C# test files/4131 cases،81 services،39 SQL اصل۔ UI کا bounded fix الگ source/XML contract اور15 in-memory negative mutations سے جانچا؛اسے WPF interaction test نہیں کہیں گے۔ Existing Tests project Core-only ہے؛Desktop runtime interaction اس suite سے ثابت نہیں۔

## ابتدائی checker نتائج اور اصلاح

نئے negative checker میں Recalculate حذف کرنے والی mutation نے AssertionError کے بجائےValueError دیا؛اب پہلے واضح required-token assertion ہے۔ ابتدائی static binding checker نے implicit-path ElementName binding کوVM property سمجھا؛valid explicit ElementName-first/Path syntax اختیار کی،checker کی binding حفاظت کمزور نہیں کی۔ Version table میں نئی row سے پہلے blank line اورعارضی missing-report link بھی پکڑا گیا؛table/link درست کیے۔ یہ local development-check نتائج ہیں،نہ Windows app crashes۔ اصل code/Windows نتیجہ اگلے تصدیقی اندراج میں آئے گا۔

## باقی لازمی وضاحت

1. مدت صرف statements/history/reports پر یاہر اصلsingle invoice/receipt پر بھی؟
2. باہرتمام مدت کاprofit ممنوع یاصرفlifetime profit؟ CSV/Excel پر بھی یہی رازداری یاصرفمذکورہoutput؟
3. اعشاریunit کے +/− پرowner-definedstep یاایک منتخبunit،باقیfraction typing سے؟

ان جوابات کےبغیرمتعلقہحصہشروعنہیں۔ اس checkpoint کےبعدرکناہے؛اگلاحصہخودسےشروعنہیں۔


## اصل تصدیقی نتیجہ — پہلا حصہ، مزید کام شروع نہیں ہوا

✅ مقامی مکمل151 static checks کامیاب؛یہ compile/runtime کا بدل نہیں۔ تمام135 Python regression/source/SQLite checkers کامیاب،جن میں15 نئی in-memory negative mutations شامل؛isolated git archive کے1062 files کےSHA256 بعد میں بھی وہی۔ Native guide checker اپنے git-history dependency کی وجہ سے اصل checkout پر read-only چلا؛وہ بھی کامیاب۔

✅ اسی code کے Windows Release validation کی دو اصل runs کامیاب۔ آخری tested HEAD `4464dd2a241eeb2fd50592cd28c45dc796cae0ce`،run [46375735074](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46375735074)،job141704377384: Core/Tests/Desktop build **0 errors،34 warnings،22.39seconds**؛**4131 passed،0 failed،0 skipped،1m39s**۔ Check API کی اصل annotations سے تعداد لی؛نہ پرانا4131 اس تبدیلی کا ثبوت بنایا،نہwarnings چھپائیں۔ پہلی run46375696119 بھی کامیاب:0errors34warnings31.36s،4131PASS2m21s۔ آخری documentation checkpoint نے application code نہیں بدلا۔

⏳ Windows پر اصل WPF row interaction ابھی الگ قبولیت ہے: کم ازکم تین rows میں پہلی/درمیانی/آخری select کرکےRemove،کوئی انتخاب نہیں،Ctrl/Shift selection،empty cart،price/discount totals،blocked/revoked session اورbusy state۔ اس suite کے4131 cases کوان نئے UI clicks کےtests نہیں کہیں گے۔ Printer/installer/live shop نہ چلائے،نہبنائے۔

رپورٹ پررک گئے؛اگلا منصوبہ منفردPDF ہے،مگرخودسےشروعنہیںکیا۔

### حصہ ۵ / فیصلہ ۳ — کارٹ مقدار (v0.171.0 Poppy)

۳۰ نومبر ۲۰۲۶ — مالک کے «نیکسٹ» پر حصہ ۵ پر حملہ (کارٹ مقدار ترمیم) شروع ہو کر مکمل ہوا:

- ٹائپ شدہ **اعشاری کوئی بھی قبول** (خالی/ادھورا/منفی خانہ کبھی صفر نہیں بنتا)؛
- **+ / − صرف منتخب اکائی کے طے شدہ قدم** سے (managed `units.qty_step`؛ migration 041؛ **ڈیفالٹ 0.25**؛ whole-only یونٹ 1)؛
- **صفر پر تصدیق لازم** — ٹائپ «0» Enter یا − سے صفر تک اترنا، دونوں پر «Remove from the cart?» (Yes ⇒ سطر ہٹتی ہے، No ⇒ مقدار اصل)؛ حد سے focus ہٹنے پر دیالوگ نہیں کھلتا؛
- **مقدار کبھی دستیاب base اسٹاک سے زیادہ نہیں** — اسی پروڈکٹ کی تمام سطروں کی اجتماعی طلب کا حساب؛ ناکامی پر بچی ہوئی مقدار پیغام میں؛
- **whole-only یونٹ کی بیس طلب پوری** لازمی (0.5 box ⇒ 5 injections ✓؛ 0.5 strip ⇒ منسوخ)؛
- Manage units میں نیا خانہ «Quantity step» — مالک ہماری ضرورت کے مطابق قدم بدلتا ہے (Finite، > 0، ≤ ۱ ارب؛ whole-only ⇒ پوری عدد ≥ 1)۔

**نئے 17 public cases** (`QuantityStepTests.cs`)؛ **کل 4368** (4351 + 17؛ CI رن 46683906821 سبز)۔ مالی فارمولے/quote/posting/تاریخی بل غیر متاثر۔ **Windows قبولیت کھلی** — [فیصلہ۱۲۵](OWNER-DECISIONS.md#decision-d-125) · [رپورٹ](CART-QUANTITY-EDIT-URDU.md) · نسخہ ۵ کا تقاضا: [حصہ ۵ عہدہ](REMAINING-16-PORTIONS-URDU.md#L50)

