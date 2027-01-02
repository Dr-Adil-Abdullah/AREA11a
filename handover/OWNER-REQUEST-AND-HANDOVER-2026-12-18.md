> Handover copy — project document: `docs/OWNER-REQUEST-AND-HANDOVER-2026-12-18.md`

# Owner request اور handover record — 2026-12-18

> یہ owner کے تازہ پیغام کی محفوظ کاپی ہے۔ اس دستاویز سے کوئی code change، real-shop write، `ProgramData` change، `main` merge یا Next-only feature کی implementation authorize نہیں ہوتی۔ موجودہ workspace کی پہلے سے موجود uncommitted تبدیلیاں الگ رہیں گی۔

## محفوظ کرنے کا حکم اور موجودہ حدود

1. owner کی یہ ساری باتیں project docs اور handover file میں محفوظ کی جائیں، تاکہ گم نہ ہوں۔
2. موجودہ Stock اور product screens پہلے دیکھنا ہے۔ Box/List view، Sort یا Filter پہلے سے موجود ہو تو نیا duplicate نہیں بنانا؛ اسی موجودہ control کو ٹھیک اور واضح کرنا ہے۔
3. **Next-only، explicit:** Purchase میں پرانی expiry کی warning اور supplier کے زیادہ پیسوں والا work صرف Next کی فہرست میں save کرنا ہے۔ اس کا code ابھی نہیں لکھنا۔
4. کام کے بعد test، اسی current branch پر Git push، اور simple Urdu report درکار ہے۔ `main` میں merge نہیں کرنا۔ اصل shop data اور `ProgramData` کو ہاتھ نہیں لگانا۔

## حصہ A — Stock/product screens کے owner requirements

### A1. Selected product واضح نظر آئے

- جہاں بھی product select ہو، خاص طور پر Stock میں، selected product کا رنگ بدلے، موٹی border آئے اور tick کا نشان نظر آئے۔
- List view میں پوری selected line واضح ہو؛ Box/Cards view میں پورا selected box واضح ہو۔
- یہی اصول POS، Purchase، Audit اور Locations میں بھی لاگو ہو جہاں product select ہوتا ہے۔

### A2. Close Selected اوپر سے ہٹانا

- اوپر والا **Close Selected** button ہٹانا ہے۔
- **Close Product** Product Edit کے اندر ہو۔
- Product پر right click سے بھی **Close Product** ملے۔
- بند product کو دوبارہ کھولنے کا راستہ بھی اسی جگہ/وہی workflow میں ہو۔
- Owner-only principle ویسا ہی رہے؛ stock موجود ہو تو پہلے والا close rule بھی نہ بدلے۔
- پہلے نیا راستہ بنا کر test کرنا ہے، پھر اوپر والا button ہٹانا ہے تاکہ درمیان میں سہولت غائب نہ ہو جائے۔

### A3. چھوٹی screen پر important buttons غائب نہ ہوں

- چھوٹی screen پر اوپر والے important buttons نظر آنا بند نہ ہوں۔
- اہم buttons سامنے رہیں؛ باقی buttons **More** کے اندر جائیں۔
- User کو چھپے ہوئے button ڈھونڈنے کے لیے screen کو ادھر ادھر horizontally scroll/nudge نہ کرنا پڑے۔
- چھوٹی اور بڑی، دونوں screen sizes پر test کرنا ہے۔

### A4. Box/Cards اور List view

- Stock میں چھوٹا سا **Cards** اور **List** button ہو۔
- Cards میں product box شکل میں نظر آئے؛ List میں ہر product ایک خط میں نظر آئے۔
- Owner جو شکل چنے، app اسے یاد رکھے۔
- دونوں shapes میں selected product واضح ہو۔
- یہی طریقہ دوسری main screens میں بھی use ہو جہاں product list آتی ہے، مگر ہر screen کا الگ design نہ بنایا جائے۔

### A5. Sort by

Sort by میں یہ fields ہوں:

- Name
- Date Added
- Price — **retail price**
- Margin — app میں پہلے سے موجود margin؛ label واضح کرے کہ **Margin %** ہے یا margin کے روپے
- Stock Quantity
- Expiry Date — product کے سب سے قریب والے batch کی expiry
- Last Sold Date
- Last Purchase Date
- Total Sold Quantity

ترتیب کا اصول:

1. پہلے owner چنے کہ کس field سے sort کرنا ہے۔
2. پھر نیچے ترتیب چنے۔
3. صرف `Ascending`/`Descending` نہیں؛ واضح labels ہوں، جیسے `Low to High`، `High to Low`، `Newest First`، `Oldest First`، `Nearest Expiry First`، `Farthest Expiry First`۔
4. جو product کبھی بکا ہی نہیں اس پر **Never Sold** لکھا آئے۔

### A6. Filter — Sort سے الگ

Filter میں یہ choices ہوں:

- All Products
- In Stock
- Out of Stock
- Low Stock
- Near Expiry
- Expired
- Unassigned Location
- Never Sold
- Closed Products

Filter اور Sort ایک ساتھ چل سکیں۔ مثال: صرف **Near Expiry** products اور ان میں سب سے قریب expiry والا سب سے اوپر۔ Filter صاف کرنے کے لیے **Clear** button ہو۔

### A7. پہلے سے پڑے batch کو Cabinet/Bin assign کرنا

- جو product اور batch پہلے سے app میں موجود stock ہے اسے الماری/Cabinet اور خانہ/Bin assign کرنے کا اصل طریقہ report میں screen کے اصل names کے ساتھ قدم بہ قدم لکھنا ہے۔
- اگر طریقہ پہلے سے موجود ہے تو اسی کو document کرنا ہے؛ اگر نہیں یا بہت چھپا ہوا ہے تو اسے آسان بنانا ہے۔
- مطلوبہ آسان راستہ:
  1. Stock میں product select کرنا۔
  2. right click میں **Assign Location** ملنا۔
  3. Product Edit کے **Locations** tab میں بھی یہی کام ہونا۔
  4. پہلے سے موجود batch dropdown سے batch چنا جائے۔
  5. پھر Cabinet اور Bin dropdowns سے انتخاب کیا جائے۔
  6. پھر quantity لکھی جائے۔
- Quantity **Unassigned** stock سے جائے اور **total stock نہ بدلے**؛ screen پر کتنا Unassigned بچا ہے واضح نظر آئے۔
- اگر quantity پہلے کسی خانے میں ہے تو دوسرے خانے میں **transfer** ہو۔
- یہ **opening stock نہیں ہے**؛ موجودہ stock کی location بتائی/بدلی جاتی ہے۔

## حصہ B — Next کی فہرست میں صرف save کرنا، code نہیں

### B1. Purchase میں پرانی expiry

- Purchase میں آج سے پرانی expiry ڈالی جائے تو warning آئے۔
- warning کے باوجود خاموشی سے save نہ ہو؛ owner کو واضح warning/confirmation path درکار ہے۔
- **Next-only:** اس کا code ابھی نہیں لکھنا۔

### B2. Purchase overpayment — bill Rs 750، payment Rs 1,000

- پہلے bill **OK** ہو، پھر واضح لکھا آئے کہ **Rs 250 واپس کرنے ہیں**۔
- پھر owner چنے کہ پیسے **واپس** کرنے ہیں یا **Add to Supplier Advance** کرنا ہے۔
- زیادہ پیسے خود بخود supplier کو نہ چلے جائیں۔
- **Next-only:** اس کا code ابھی نہیں لکھنا۔

## حصہ C — completion report کا مطلوبہ فارمیٹ

آخر میں simple Urdu report میں یہ لکھنا ہے:

1. کیا بن گیا۔
2. selected product اب کیسے نظر آئے گا۔
3. Close Product اب کہاں ملے گا۔
4. Cards/List، Sort اور Filter کہاں ہیں۔
5. پہلے سے پڑے batch کو خانہ assign کرنے کے اصل قدم کیا ہیں۔
6. چھوٹی screen پر buttons اب کیسے نظر آئیں گے۔
7. کتنے tests pass ہوئے۔
8. Next میں کون سے دو کام save کیے گئے ہیں۔

## Status at capture

- یہ entry owner کی ہدایات محفوظ کرنے کے لیے ہے؛ implementation status یا test result اس entry سے infer نہیں کیا جائے گا۔
- Next-only B1/B2 پر code لکھنا منع ہے۔
- Real shop database/data، `ProgramData` اور `main` branch کو touch نہیں کرنا۔

## Owner clarification after capture

- Owner approved scope A: implement request items 1–7 after saving docs; defer only the two Purchase behaviours (B1/B2) to Next. Test and push only this branch; give a simple-Urdu report.
