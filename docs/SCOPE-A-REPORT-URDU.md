# Scope A — A1 تا A7 اردو رپورٹ

> یہ صرف رپورٹ اور handover کا pass ہے؛ اس میں نیا code نہیں لکھا گیا۔
> منظور شدہ درخواست کی محفوظ کاپی: [OWNER-REQUEST-AND-HANDOVER-2026-12-18.md](OWNER-REQUEST-AND-HANDOVER-2026-12-18.md)۔
> Branch: `arena/b6be4952-area11a`۔ `main` میں merge نہیں کیا گیا۔
> Handover: [../handover/SCOPE-A-HANDOVER-URDU.md](../handover/SCOPE-A-HANDOVER-URDU.md)

## حصہ C کے مطابق رپورٹ

### 1. کیا بن گیا

Scope A کے source changes اس branch میں موجود ہیں: selected product کی واضح styling، Product Edit اور right-click کے Close/Open Product راستے، Stock میں Cards/List، آزاد Filter اور Sort، پہلے سے موجود batch کی location assignment/transfer، اور چھوٹی width پر Products header کے buttons کا wrap ہونا۔ اس پاس میں صرف documentation اور handover شامل کیے گئے۔ اصل owner-PC پر عملی acceptance الگ ہے۔

### 2. selected product اب کیسے نظر آئے گا (A1)

- **List view** میں selected product کی پوری line پر رنگ، موٹی border اور **✓** کا نشان نظر آتا ہے۔
- **Cards view** میں پورا selected box واضح ہوتا ہے؛ صرف ایک چھوٹا نشان کافی نہیں سمجھا جاتا۔
- POS، Purchase اور Audit/location کے product pickers میں shared selection styling شامل کی گئی ہے، تاکہ selection کی پہچان ایک ہی اصول پر رہے۔
- یہ source/CI کا نتیجہ ہے؛ اصل owner-PC پر ہر screen کی visual جانچ ابھی باقی ہے۔

### 3. Close Product اب کہاں ملے گا (A2)

- Products header سے **Close Selected** button ہٹا دیا گیا ہے۔
- **Close Product (history kept)** / **Open Product (history kept)** **Product Edit** کے footer میں موجود ہیں۔
- Product پر **right-click** سے **Close Product** اور بند product کے لیے **Open Product** ملتا ہے۔
- owner-only principle برقرار ہے۔ Close سے پہلے active assigned bin quantities zero ہونی چاہئیں؛ reopen پر پرانی batches یا locations خود بخود active نہیں ہوتیں۔

### 4. Cards/List، Sort اور Filter کہاں ہیں (A4، A5، A6)

#### A4 — Cards اور List

- Stock میں **▦ Cards** اور **☰ List** buttons ہیں۔
- Cards میں product box شکل میں اور List میں ہر product ایک line میں نظر آتا ہے؛ دونوں ایک ہی products پر کام کرتے ہیں۔
- owner کی choice `stock.view` میں محفوظ ہوتی ہے۔ دونوں shapes میں selected product واضح ہے۔
- دیگر main screens میں shared selection approach رکھا گیا ہے؛ ہر screen کا الگ design نہیں بنایا گیا۔ دیگر screens پر Cards/List کے shared rollout کی الگ operational verification اس رپورٹ میں نہیں دی گئی۔

#### A5 — Sort by

پہلے owner field چنتا ہے، پھر direction چنتا ہے۔ دستیاب fields یہ ہیں:

- Name
- Date Added
- Price (retail)
- Margin %
- Stock Quantity
- Expiry Date (nearest batch)
- Last Sold Date
- Last Purchase Date
- Total Sold Quantity

Direction کے واضح labels استعمال ہوتے ہیں، مثلاً **A to Z / Z to A**، **Oldest First / Newest First**، **Nearest Expiry First / Farthest Expiry First**، **Low to High / High to Low**۔ جو product کبھی نہیں بکا اس پر **Never Sold** لکھا آتا ہے۔

#### A6 — Filter

Filter میں یہ choices ہیں:

- All Products
- In Stock
- Out of Stock
- Low Stock
- Near Expiry
- Expired
- Unassigned Location
- Never Sold
- Closed Products

Filter اور Sort ایک ساتھ آزادانہ چل سکتے ہیں؛ مثال کے طور پر **Near Expiry** filter کے ساتھ **Expiry Date → Nearest Expiry First** chosen ہو سکتا ہے۔ **Clear filter** button filter صاف کرتا ہے، جبکہ **Clear sort** **More** menu میں ہے۔ Low Stock اور Out of Stock صفر stock پر overlap کر سکتے ہیں؛ یہ موجودہ low-stock rule ہے، نیا rule نہیں بنایا گیا۔

### 5. پہلے سے پڑے batch کو خانہ assign کرنے کے اصل قدم (A7)

1. **Stock → Products** میں مطلوبہ product select کریں۔
2. product پر **right-click → Assign Location** کھولیں، یا **Edit product → Locations** tab استعمال کریں۔
3. اگر location line موجود نہیں تو **Add location line** دبائیں۔
4. پہلے سے موجود **Batch** dropdown سے batch منتخب کریں۔
5. **Cabinet** dropdown سے cabinet اور اسی cabinet کا **Bin** منتخب کریں۔
6. **Quantity** لکھیں۔ Quantity **Unassigned** stock سے جاتی ہے؛ **Total Stock نہیں بدلتا** اور screen پر Total Stock، Assigned اور Unassigned واضح رہتے ہیں۔
7. **Save product** دبائیں۔

اگر quantity پہلے کسی bin میں ہے تو saved row کا **Cabinet/Bin** بدل کر **Batch** unchanged رکھیں اور **Save product** کریں؛ یہ explicit same-batch location move ہے۔ **Manual unassign** صرف owner کے preview/confirmation کے بعد quantity Unassigned واپس کرتا ہے۔ یہ opening stock نہیں؛ موجودہ stock کی location بتائی یا بدلی جاتی ہے۔

### 6. چھوٹی screen پر buttons اب کیسے نظر آئیں گے (A3)

- Products header میں اہم actions سامنے رہتے ہیں اور secondary actions **More** میں ہیں۔
- Filters اور primary actions الگ WrapPanels میں ہیں، اس لیے narrow width پر الگ الگ wrap ہوتے ہیں؛ synthetic layout میں horizontal overflow نہیں پایا گیا۔
- WPF smoke نے **1100، 700، 480 اور 320 px** پر layout checks پاس کیے۔ اصل small اور بڑی screen پر owner-PC/manual test ابھی باقی ہے؛ اسے physical acceptance نہیں کہا جا رہا۔

### 7. کتنے tests pass ہوئے

- Static repository checks: **176 checks، کوئی problem نہیں**۔
- Windows CI run [52551342775](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/52551342775) برائے code commit `bca9b1a0`:
  - **5039 passed / 0 failed / 0 skipped**۔
  - Release build، repository checks اور WPF smoke pass۔
  - Products layout smoke میں narrow widths کی checks شامل ہیں۔
- یہ disposable synthetic CI evidence ہے۔ اس documentation commit میں code یا test count تبدیل نہیں ہوا؛ owner-PC/manual acceptance اور real-data rehearsal الگ ہیں۔

### 8. Next میں کون سے دو کام save کیے گئے ہیں

صرف **Next-only** کے طور پر save کیے گئے ہیں؛ اس pass میں ان کا code نہیں لکھا گیا:

1. **B1 — Purchase میں پرانی expiry:** آج سے پرانی expiry ڈالنے پر واضح warning اور owner کا confirmation path درکار ہے؛ warning کے باوجود خاموشی سے save نہیں ہونا چاہیے۔
2. **B2 — Purchase overpayment:** bill **Rs 750** اور payment **Rs 1,000** ہونے پر پہلے bill **OK** ہو، پھر واضح لکھا آئے کہ **Rs 250 واپس کرنے ہیں**۔ owner چنے کہ پیسے **واپس** کرنے ہیں یا **Add to Supplier Advance**؛ زیادہ پیسے خود بخود supplier کو نہ جائیں۔

## حدود اور اگلا قدم

- اصل owner-PC پر small/large screen، selection visuals، Cards/List preference، right-click/editor workflows اور A7 کے اصل steps کی manual acceptance باقی ہے۔
- دیگر main screens پر Cards/List کے shared rollout کی verification الگ سے باقی ہے۔
- PhysicalAudit کے legacy inline-assignment path کا الگ disposition اس report میں حل نہیں کیا گیا۔
- کوئی real shop data، `ProgramData` یا `main` branch چھوا نہیں گیا۔ B1/B2 صرف Next کے لیے محفوظ ہیں۔
