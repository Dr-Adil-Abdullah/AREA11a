# گائیڈ کا ڈیزائن — چھ خاکے اور اگلے مراحل

**صرف ڈیزائن بنایا ہے؛ ایپ کا کوڈ، گائیڈ کا اصل مواد اور کاروباری settings نہیں بدلے۔** یہ تصاویر ہیں، فعال prototype یا WPF screenshots نہیں۔ ان سے Windows یا DPI testing ثابت نہیں ہوتی۔

## چھ خاکے

### 1۔ ہوم — بڑی جگہ
![ہوم، بڑی جگہ](01-home-wide.png)

تین کالم، چھ کارڈ اور بند sidebar۔ ہر کارڈ میں ایک سادہ آئیکن، الگ English عنوان، الگ اردو نام اور مختصر مقصد ہے۔ ترتیب دائیں سے شروع ہوتی ہے۔

### 2۔ ہوم — چھوٹی جگہ
![ہوم، چھوٹی جگہ](02-home-small.png)

دو کالم؛ آخری دو کارڈ scroll کرنے پر ملیں گے، حذف نہیں ہوں گے۔ کم جگہ میں فونٹ چھوٹا کرکے سب کچھ زبردستی نہیں بھرا جائے گا۔ سرچ کا نشان اسی guide search کو کھولے گا۔

### 3۔ Fields — بڑی جگہ، sidebar پن کرنے کے بعد
![Fields، بڑی جگہ](03-fields-wide.png)

یہ صارف کے Pin کرنے کے بعد کی حالت ہے، ابتدائی حالت نہیں۔ بائیں فہرست اپنی جگہ لے گی۔ System → Settings → Fields → Built-in Fields کے الگ clickable ڈبے؛ موجودہ موضوع نمایاں ہوگا۔ مضمون میں عنوانات کے links اور صاف table دکھائی گئی ہے۔

### 4۔ Fields — چھوٹی جگہ
![Fields، چھوٹی جگہ](04-fields-small.png)

Sidebar بند ہے، اس کے لیے خالی جگہ نہیں چھوڑی۔ راستہ دو قطاروں میں ہے۔ اس سے زیادہ لمبے راستے کے درمیانی درجے «مزید راستہ…» میں آئیں گے؛ موجودہ موضوع اور قریبی parent واضح رہیں گے۔ یہ overflow menu اس تصویر میں درکار نہیں، اس لیے دکھایا نہیں۔

### 5۔ لمبا مضمون — بڑی جگہ
![مضمون، بڑی جگہ](05-article-wide.png)

پڑھنے کی محدود، آرام دہ چوڑائی؛ اوپر متعلقہ headings کے links، پھر متن، table، طریقہ اور احتیاط۔ مضمون ایک reading scroll میں جاری رہے گا۔ Heading پر جانا نیا navigation درجہ نہیں بنائے گا۔

### 6۔ لمبا مضمون — چھوٹی جگہ، overlay کھلا ہوا
![مضمون، چھوٹی جگہ پر overlay](06-article-small-overlay.png)

یہ `>>` دبانے کے بعد کی مثال ہے۔ بائیں فہرست مضمون کے اوپر آئی ہے؛ نیچے مضمون کی اصل چوڑائی اور پوزیشن نہیں بدلی۔ اسی لیے کچھ English عنوان بھی اس کے پیچھے ہے۔ Header کھلا رہتا ہے۔ باہر click یا `>>` سے فہرست بند کرکے پورا مضمون پڑھا جا سکے گا۔ ہر نئی opening پر sidebar بند ہی ہوگا۔

## تمام مثالوں میں مشترک فیصلے

- دائیں سے بائیں: **× واپس کام پر — اضافی فاصلہ — گول Home — Back**؛ `>>` سب سے بائیں۔ Home میں گھر کا نشان ہے، خالی دائرہ نہیں۔ RTL سے اس ترتیب کو الٹنے نہیں دیں گے۔
- Guide کا اپنا ایک close control۔ اصل ایپ یا Windows کی title bar الگ برقرار رہ سکتی ہے؛ custom chrome اس کام کا حصہ نہیں۔
- Home پر Back یا Esc گائیڈ بند کرے گا۔ دوسرے موضوع پر Back اصل parent کھولے گا؛ arbitrary visit history نہیں۔ Text editing میں Backspace محفوظ رہے گا۔ اصل typed کام اور focus واپس ملیں گے، business Save/Cancel/Refresh نہیں چلیں گے۔
- ایک ہی monoline icon family، نرم off-white سطحیں اور ایک accent؛ ہر سطر پر آئیکن یا رنگین tiles نہیں۔ یہاں teal صرف خاکے کا accent ہے، نئی release کا رنگ نہیں۔
- چھ home roots برقرار؛ directories میں compact rows۔ اضافی بنیادی مواد چھٹے حصے کے اندر، نیا ساتواں root نہیں۔
- Pin سے جگہ مختص ہوگی؛ اس حالت میں home کے زیادہ سے زیادہ دو کالم۔ کم جگہ میں عارضی overlay ہوگا مگر Pin کی پسند محفوظ رہے گی۔ بند sidebar کسی چوڑائی پر قابض نہیں ہوگا۔
- پسند اسی PC پر ہر AREA11 login کے لیے الگ، stable identity سے؛ display name سے نہیں۔ کاروباری settings الگ رہیں گی۔ قابلِ اعتماد identity نہ ملے تو پہلے منظور شدہ PC fallback/default پالیسی، کوئی فرضی مستقل user identity نہیں۔

**پیمائش کا نوٹ:** بڑی مثال 1366×768 اور چھوٹی 760×500 logical guide viewport ہے؛ باہر caption اور margin اضافی ہیں۔ یہ outer Windows window dimensions نہیں۔ اصل client area، title bar، بڑے فونٹ اور DPI کے ساتھ فِٹ الگ جانچنا ہوگا۔ تصویروں کا مختصر متن layout دکھانے کے لیے ہے؛ اصل guide source کی جگہ نہیں لیتا۔

## قدم وار کوڈنگ منصوبہ — ابھی نافذ نہیں کیا

1. **Header اور navigation:** تازہ ترتیب، واضح close label، round Home، structural Back اور home پر close۔ اصل app chrome، typed work اور focus محفوظ۔ پہلے اسی محدود تبدیلی کی جانچ۔
2. **ہوم اور directories:** چھ bilingual cards، ایک local vector icon family، compact child rows۔ اصل topic IDs، parent ترتیب اور تمام authored content برقرار؛ unknown metadata کے لیے محفوظ fallback۔
3. **راستے کے clickable ڈبے:** ancestor navigation، current highlight، measured دو-row wrapping، پھر middle-level overflow۔ Tab/Enter اور طویل عنوان جانچیں؛ heading jump کو navigation level نہ بنائیں۔
4. **جگہ کے مطابق layout:** اصل دستیاب چوڑائی، اونچائی اور فونٹ ناپ کر Auto/2/3 کالم۔ preferred اور effective حالت الگ؛ Pin پر max2 اور ضرورت پر1۔ Overlay پر نیچے content نہ ہلے؛ چھوٹی جگہ سے saved preference overwrite نہ ہو۔
5. **مضمون کی reading surface:** اردو typography، headings، tables، steps، احتیاط اور related links ایک reading scroll میں۔ پوری اصل عبارت دستیاب؛ duplicate headings کے الگ targets اور لمبی table کی جانچ۔
6. **سرچ اور keyboard:** header/sidebar کی ایک query اور results state؛ کم جگہ میں اسی سرچ کا مختصر control۔ Ctrl+K صرف کھلے guide کے اندر؛ native editing، Copy/Paste، arrows اور اصل app کے shortcuts محفوظ۔
7. **فی-login مقامی preferences:** stable user اور متعلقہ business/install scope کا جائزہ، validated settings، خراب فائل کا محفوظ fallback، write failure کی واضح خبر، صرف guide کا Reset۔ ہر opening پر sidebar بند رکھنے کی شرط سب سے اوپر۔
8. **Windows قبولیت اور checkpoint:** موجودہ 1020×740 window، چھوٹا client area، بڑی screen، 100/125/150% DPI، بڑا فونٹ، keyboard focus اور missing data کی جانچ۔ Core/Tests کے ساتھ Desktop build بھی؛ اصل کاروباری کام میں مداخلت نہ ہو۔

ہر مرحلے کے بعد متعلقہ tests، content parity اور regression جانچ ہوگی؛ پھر اگلا مرحلہ۔ Python/static checks کو Windows/WPF PASS نہیں کہیں گے۔ Application code کی اجازت ملنے پر ہی standing version، colour، docs اور اسی branch کے publication اصول کے مطابق code checkpoint بنے گا۔ ان خاکوں کے لیے نئی app build نہیں بنائی۔

**موجودہ حد:** یہ چھ بصری خاکے اور منصوبہ ہیں؛ controls فعال نہیں، preferences نافذ نہیں، اور نئے runtime/DPI نتائج حاصل نہیں ہوئے۔ اگلا قدم آپ کا ڈیزائن پر جائزہ ہے، خودکار implementation نہیں۔
