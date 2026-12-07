# ڈیش بورڈ کے لے آؤٹ اور مدت کے اعداد

## مسئلہ کیوں آیا؟

`Settings` کا main Save ہمیشہ `stock.view` بھی محفوظ کرتا ہے، مگر Settings کھلتے وقت یہ key concurrency-check والے `FormKeys` میں شامل نہیں تھی۔ Save service ہر لکھی جانے والی key کا وہی پہلے پڑھا ہوا baseline مانگتی ہے؛ `stock.view` کا baseline موجود نہ ہونے پر پورا Save محفوظ طریقے سے رد ہو جاتا تھا۔ اسی لیے `dashboard.layout` کی نئی پسند بھی DB میں نہیں پہنچی اور ڈیش بورڈ پر پرانا لے آؤٹ برقرار رہا۔ `09 — Minimum` خود درست انتخاب ہے؛ اس کا DataTemplate موجود تھا۔

**اصلاح:** `stock.view` کو Settings کے loaded keys میں شامل کیا، تاکہ Save موجودہ قدر بھی پڑھے اور اس کی تبدیلی کو compare کر سکے۔ Atomic save اور stale-edit protection برقرار ہیں؛ protection کو ہٹایا یا کمزور نہیں کیا۔ Static check اب main Save میں لکھی ہر literal setting key کو checked load list سے ملاتا ہے، تاکہ آئندہ کوئی key پھر رہ نہ جائے۔

## توسیع شدہ مدت کے اعداد

`Extend` کے بعد `LAST 7 DAYS` اور `THIS MONTH` کی قطاریں آج کے چار کالموں کی اسی ترتیب میں آتی ہیں: **Profit، Bills، Sales، Expenses**۔ مدت کی قطار میں یہ الفاظ دوبارہ نہیں لکھے جاتے؛ صرف انہی کے نیچے اعداد آتے ہیں۔ مثال: منافع `Rs 500`، ۵ بل `5`، فروخت `Rs 1,250`، خرچ `Rs 75`۔ بل کی گنتی کے ساتھ `Bills` یا `bills` نہیں آتا۔ Profit کی اجازت نہ رکھنے والے صارف کو یہ کالم نہیں دکھتا، اور باقی کالم اپنی جگہ رہتے ہیں۔ اگر مدت کا حساب پڑھنے میں ناکام ہو تو error جملہ دکھتا ہے، خالی اعداد کو کامیابی ظاہر نہیں کیا جاتا۔

## خودکار جانچ

- `DashboardLayoutTests` اب 01، 03 اور 09 ہر پسند کو `dashboard.layout` اور Settings main form کی `stock.view` دونوں کے ساتھ محفوظ کر کے دوبارہ پڑھتا ہے۔
- Windows WPF smoke تینوں اصل Dashboard templates میں ہفتہ/ماہ کے Rs فارمیٹ، صرف ہندسوں والی بل گنتی، مقررہ کالم اور profit permission کی چھپائی دیکھتا ہے۔
- `tools/check_repo.py` Save کی literal keys اور baseline والے load keys کا فرق پکڑتا ہے۔

**خودکار تصدیق:** [Windows رن 47885006649](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/47885006649) کامیاب — ۴۶۸۹ ٹیسٹ پاس، صفر ناکام/چھوڑے گئے؛ WPF میں CleanGrid 01، Segmented 03 اور Minimum 09 تینوں کے مدت والے خانے بھی پاس ہوئے۔

## مالک کے PC پر آخری عملی چیک

صرف ٹیسٹ دکان میں:

1. Settings کھولیں، Dashboard layout میں `09 — Minimum` چنیں اور `Save settings` کریں۔ اب stale-settings والا error نہیں آنا چاہیے؛ کامیابی کا پیغام پڑھیں۔ ڈیش بورڈ پر `Minimum` لے آؤٹ دیکھیں۔
2. Settings دوبارہ کھول کر تصدیق کریں کہ `09` اب بھی منتخب ہے۔ پھر ایپ بند/کھول کر دوبارہ دیکھیں۔ آخر میں `03 — Segmented` اور `01 — Clean grid` بھی محفوظ کر کے دیکھیں کہ ہر انتخاب کے بعد صحیح لے آؤٹ کھلتا ہے۔
3. `01 — Clean grid` پر واپس آ کر `Extend` دبائیں۔ `Last 7 days` اور `This month` میں ہر عدد Profit/Bills/Sales/Expenses کے اسی کالم میں ہو؛ بل صرف عدد ہو، رقم `Rs` کے ساتھ ہو، اور کسی کالم میں `Profit`, `Bills`, `Sales` یا `Expenses` کی تکرار نہ ہو۔ Profit نہ دیکھ سکنے والے test user سے بھی تصدیق کریں کہ profit چھپا ہے مگر باقی کالم اپنی جگہ ہیں۔

یہ انسانی PC چیک automated Windows smoke سے الگ ہیں؛ انہیں اصل UI پر مکمل کرنا باقی ہے۔
