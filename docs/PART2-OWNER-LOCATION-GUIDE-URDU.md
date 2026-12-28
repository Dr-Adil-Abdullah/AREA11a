# Part 2 — مالک کی ہدایات: locations اور نام

**تاریخ:** 2026-12-18

**اس دستاویز میں screenshots شامل نہیں ہیں۔**

## حالت اور حد

- ✅ **source:** Audit screen کے naming controls اور usability کو واضح کیا گیا ہے؛ نیچے بالکل بتایا گیا ہے کہ کیا بدلا۔
- ⏳ **runtime:** owner کے PC/Windows پر physical interaction test ابھی باقی ہے۔ Windows CI synthetic database پر ہے، اس لیے یہ owner-PC acceptance نہیں ہے۔
- ❌ **real shop data:** اس کام میں اصل `area11.db` نہیں پڑھی/لکھی گئی اور کوئی real migration یا production write نہیں کیا گیا۔

## 1. Column کا نام بدلنے کے قدم

1. Owner account سے Area11 میں sign in کریں۔
2. بائیں مینو میں **Stock → Audit** کھولیں۔ یہ visual cabinets والا Audit صفحہ ہے؛ پرانا Audit history/black-box صفحہ نہیں۔
3. **Owner cabinet layout** والے card میں **Edit Column / Row Names** button دبائیں۔ اب button نیچے والے name editor تک scroll/focus کرے گا۔
4. **Cabinet** dropdown سے وہ cabinet منتخب کریں جس کا column نام بدلنا ہے۔
5. نیچے **Columns — custom column name** والے حصے میں جائیں۔ مطلوبہ `Column #` والی row ڈھونڈیں اور اسی row کے **Custom column name** textbox میں نیا نام لکھیں۔
6. grid کے نیچے **preview** میں بدلتا ہوا label دیکھیں، جیسے `A-3` یا `CA-11`۔
7. چاہیں تو **Reason (optional)** اور **Document reference (optional)** بھی لکھیں۔
8. editor کے نیچے **Save row / column names** button دبائیں۔ یہ **Save layout** button نہیں ہے؛ Save layout cabinet کی rows/columns کی layout بدلنے کے لیے ہے۔

مثال: default column-first setting میں row 3 اور column 1 پر column کا custom name `A` ہو تو preview `A-3` بنتا ہے؛ row 11 اور column 1 پر `CA` ہو تو `CA-11` بنتا ہے۔ خالی custom name numeric coordinate کو automatic label کے طور پر برقرار رکھتا ہے، row/column حذف نہیں کرتا۔

## 2. Row کا نام بدلنے کے قدم

1. وہی **Stock → Audit** صفحہ کھولیں اور **Owner cabinet layout** میں **Edit Column / Row Names** دبائیں۔
2. Cabinet dropdown سے مطلوبہ cabinet منتخب کریں۔
3. **Rows — custom row name** والے حصے میں مطلوبہ `Row #` والی row ڈھونڈیں۔
4. اسی row کے **Custom row name** textbox میں نیا نام لکھیں۔
5. grid کے نیچے preview دیکھیں۔ column-first اور row-first setting کے مطابق label کی ترتیب بدل سکتی ہے؛ preview ہی حتمی display label دکھاتا ہے۔
6. optional reason/document reference لکھ سکتے ہیں۔
7. **Save row / column names** دبائیں۔ خالی name numeric row number کو automatic نام کے طور پر واپس لاتا ہے؛ row کی stable identity یا پرانی audit history نہیں بدلتی۔

## 3. خانے (bin) کا خاص نام اور Clear to Auto

### خاص نام رکھنا

1. **Stock → Audit** میں cabinet grid سے مطلوبہ bin cell پر click کریں۔
2. نیچے **Rename Bin** card کھلے گا۔ اگر bin پر right-click کریں تو **Rename Bin** بھی منتخب کر سکتے ہیں۔
3. **Custom bin name (blank = automatic)** textbox میں خاص نام لکھیں، مثلاً `Loading`۔
4. **Bin preview** میں cabinet اور نیا label دیکھیں۔
5. **Rename Bin** button دبائیں۔

### Clear to Auto

1. وہی bin منتخب کریں۔
2. **Rename Bin** button کے ساتھ **Clear to Auto** button دبائیں، یا bin پر right-click کر کے **Clear to Auto** منتخب کریں۔
3. custom bin name خالی ہو جائے گا اور automatic label (`A-3`، `CA-11` وغیرہ) واپس آئے گا۔

Clear to Auto صرف custom name ہٹاتا ہے؛ bin کا stable ID، quantity، checked state اور پرانی audit/location history برقرار رہتی ہے۔ اس کے لیے الگ **Save layout** button دبانے کی ضرورت نہیں؛ Clear to Auto خود save/refresh کرتا ہے۔

## 4. کیا نام بدلنے والی screen آسان کی گئی؟

✅ **source میں تبدیلی:** پہلے سے موجود `Edit Column / Row Names` button، ہر row/column کے custom-name textbox، preview اور `Rename Bin` / `Clear to Auto` controls کو برقرار رکھتے ہوئے usability بہتر کی گئی:

- button اب name editor تک scroll/focus کرتا ہے؛
- preview کے نیچے `A-3` اور `CA-11` کی مثال اور blank-name rule واضح لکھا گیا؛
- bin پر click/right-click کی ہدایت cabinet grid کے اوپر لکھی گئی؛
- bin منتخب ہوتے ہی **Rename Bin** panel scroll/focus ہوگا؛
- Product Editor میں Rack/Room fallback کا متن درست کیا گیا، کیونکہ code میں واقعی fallback موجود ہے۔

⏳ ان تبدیلیوں کی physical Windows/WPF owner-PC acceptance ابھی باقی ہے؛ screenshots بطور ثبوت شامل نہیں کیے۔

## 5. Migration 901 اور پرانی 040–072 migrations

- `072_physical_audit.sql` physical-audit tables کی بنیاد ہے۔
- `900_part1_locations.sql` Part 1 کا naming/assigned-quantity/history checkpoint ہے۔
- `901_product_locations.sql` Part 2 کا appended checkpoint ہے، جو current product-location rows کو `active` flag کے ساتھ soft-deactivate/reactivate کرنے کی سہولت دیتا ہے۔

900/901 کو Part 1 اور Part 2 کے checkpoint migrations ایک دوسرے سے الگ اور موجودہ migration list کے آخر میں رکھنے کے لیے استعمال کیا گیا؛ یہ پرانی 040–072 migrations کو replace یا renumber نہیں کرتے۔ صاف branch میں 001–072 اور 900/901 سب موجود/tracked ہیں۔

**مگر “untracked 040–072 آئیں تو کوئی مسئلہ نہیں” کہنا درست نہیں ہوگا۔** `MigrationRunner` migration folder کے تمام `*.sql` files کو filename کے ordinal order میں پڑھتا ہے۔ `_migrations` میں وہ ID پہلے سے موجود ہو تو file skip ہوتی ہے؛ pending ID ہو تو وہ 900/901 سے پہلے چل سکتی ہے۔ Full filename بدون `.sql` ledger ID ہے، اس لیے نام بدلی ہوئی پرانی file کو بھی applied نہیں سمجھا جا سکتا۔ Build project کے `Data/Migrations/*.sql` wildcard اور output `Migrations` folder بھی untracked files کو include/load کر سکتے ہیں۔

اس لیے پرانے PC کے dirty source/output folder پر test نہ کریں۔ fresh clone اور clean build استعمال کریں؛ unexpected SQL files نظر آئیں تو رک کر inspect کریں، اصل data folder میں files delete/rename نہ کریں۔ اس checkpoint میں real shop migration نہیں چلائی گئی، صرف synthetic CI/rehearsal ہوا۔

## 6. موجودہ locations اور Assigned > Total Stock کی تعداد

✅ **handover میں اب یہ حد واضح لکھ دی گئی ہے:** اصل shop database تک رسائی نہیں تھی، اس لیے اصل locations کی تعداد اور over-assigned جگہوں کی تعداد کا کوئی عدد اندازے سے نہیں لکھا گیا۔ پچھلی handover میں یہ دونوں numbers موجود نہیں تھے۔

⏳ اصل numbers صرف owner کی approved, isolated/read-only database copy سے معلوم ہوں گے۔ `physical_audit_locations` کی active assignment rows اور `physical_audit_bins` کے physical bins ایک ہی count نہیں ہیں؛ دونوں الگ لکھنے چاہئیں۔

مندرجہ ذیل technical query **صرف isolated test copy** پر، migration 900/901 کے بعد، app بند ہونے کے بعد چلانا ہے—اصل `area11.db` پر نہ چلائیں:

```sql
-- current assignment rows, not the number of physical bins
SELECT COUNT(*) AS active_location_rows
FROM physical_audit_locations
WHERE active=1;

-- physical bins in the active cabinet/row/column grid (a different count)
SELECT COUNT(*) AS active_physical_bins
FROM physical_audit_bins bin
JOIN physical_audit_cabinets c ON c.id=bin.cabinet_id AND c.active=1
JOIN physical_audit_rows r ON r.id=bin.row_id AND r.active=1
JOIN physical_audit_columns col ON col.id=bin.column_id AND col.active=1;

-- batches whose combined active Assigned exceeds their Total Stock
WITH batch_totals AS (
    SELECT b.id, b.batch_no, b.qty_base AS total_stock,
           COALESCE(SUM(l.assigned_qty_base), 0) AS assigned
    FROM batches b
    LEFT JOIN physical_audit_locations l
      ON l.batch_id=b.id AND l.active=1
    WHERE b.active=1
    GROUP BY b.id, b.batch_no, b.qty_base
)
SELECT
    (SELECT COUNT(*)
     FROM physical_audit_locations l
     JOIN batches b ON b.id=l.batch_id
     WHERE l.active=1 AND b.active=1
       AND l.assigned_qty_base > b.qty_base + 0.0005) AS rows_over_own_batch_total,
    (SELECT COUNT(*)
     FROM batch_totals
     WHERE assigned > total_stock + 0.0005) AS batches_over_total;
```

`rows_over_own_batch_total` ایک location row کا own batch total سے زیادہ ہونا گنتا ہے؛ `batches_over_total` تمام bins میں مل کر assigned کا total stock سے زیادہ ہونا گنتا ہے۔ دونوں الگ meanings ہیں، اس لیے handover میں ایک کو دوسرے کی جگہ نہیں لکھنا چاہیے۔

## 7. Owner کے PC پر سادہ check list

### A. نام بدلنا

- اوپر sections 1–3 کے steps کے مطابق column، row اور bin کا نام بدلیں؛ preview اور Save/Rename Bin button چیک کریں۔
- خالی name/Clear to Auto کے بعد automatic label واپس آنا چاہیے۔

### B. Products میں Locations tab اور dropdown

1. **Stock → Products** میں مطلوبہ product کا **Edit** کھولیں۔
2. **Locations** tab منتخب کریں۔
3. **Add location line** دبائیں۔
4. پہلے **Cabinet** dropdown، پھر اسی cabinet کا **Bin (this cabinet)** dropdown، اور آخر میں **Batch** dropdown منتخب کریں۔
5. **Quantity** لکھیں اور line preview دیکھیں۔

### C. quantity لگا کر save کرنا

1. quantity لکھنے کے بعد window کے نیچے/right side **Save product** دبائیں۔
2. صرف close/cancel نہ کریں؛ product اور تمام location lines ایک transaction میں save ہونی چاہئیں۔
3. success message کے بعد editor دوبارہ کھول کر منتخب Cabinet → Bin → Batch اور quantity verify کریں۔

### D. POS پر `A-3` سے تلاش

1. وہ product منتخب کریں جس کا active location preview `A-3` ہے۔
2. **POS** کے medicine search box میں `A-3` لکھیں۔
3. متوقع نتیجہ: اسی active cabinet/bin assignment والا product نظر آئے۔
4. اگر نظر نہ آئے تو label کی exact spelling، row/column custom names، bin custom name اور assignment کی active status check کریں؛ اسے physical test کا نتیجہ مانے بغیر report کریں۔

### E. نئی جگہ نہ لگی ہو تو پرانا Rack نظر آنا

1. وہ product کھولیں جس کا old `rack_no`/`room` موجود ہو مگر کوئی active cabinet/bin assignment نہ ہو۔
2. Products list، Product Detail اور POS میں location کے طور پر پرانا `Rack ...`/`Room` compatibility fallback نظر آنا چاہیے۔
3. یہ fallback current cabinet/bin location نہیں بنتا؛ نئی assignment ہونے پر current location display ہوگی۔

## اصل PC پر محفوظ test طریقہ — قدم بہ قدم

**اہم:** `git pull` بذات خود migration نہیں چلاتی، لیکن Area11 کھولنے پر `AppServices.Create()` → `MigrationRunner.ApplyPending()` login سے پہلے چلتا ہے۔ لہذا branch pull کر کے app کھولنا اصل shop database پر pending migrations چلا سکتا ہے۔ `C:\ProgramData\Area11` کو test کے لیے ہاتھ نہیں لگانا چاہیے۔

موجودہ app میں `--demo` یا general data-folder redirect switch موجود نہیں ہے، اس لیے اسی اصل PC پر صرف `area11.db` copy کر کے app کھولنا محفوظ test نہیں ہے۔ `shop.ini` کو اصل folder میں بدل کر test کرنا بھی اس ہدایت کے خلاف ہے۔

1. اصل PC پر Area11 بند رکھیں اور اس کا `C:\ProgramData\Area11` folder نہ کھولیں، نہ copy/rename/delete کریں؛ branch pull/build/install بھی نہ کریں۔
2. exact branch کا **fresh clone** ایک الگ test Windows PC یا VM پر بنائیں۔ پرانا `bin`/`obj`/output `Migrations` folder reuse نہ کریں؛ clean build کریں تاکہ untracked SQL files شامل نہ ہوں۔
3. صرف UI test کے لیے test environment میں **نیا empty synthetic database** بنائیں؛ اصل shop data استعمال نہ کریں۔
4. اگر real-data rehearsal ضروری ہو تو وہ صرف الگ سے approved، isolated VM/spare PC پر کریں: live app بند ہونے کے بعد app/SQLite backup سے proper backup/restore copy بنائیں (چلتی app کی ordinary file copy نہ کریں)، اسے VM کے اپنے isolated data folder میں رکھیں، اور کوئی LAN/دوسرا counter اسی copy سے نہ جڑے۔
5. test environment کا data path verify کریں، پھر وہاں app کھولیں۔ startup پر pending migrations اسی isolated copy پر چل سکتے ہیں؛ یہ intended test ہے، اصل PC کا data نہیں۔ startup log میں `Database ready at ...` path ضرور دیکھیں۔
6. اوپر 1–7 کے manual checks test environment میں کریں۔ بعد میں test app بند کریں اور VM snapshot/test copy ڈسکارڈ کریں؛ اصل folder کو چھونا نہیں ہے۔
7. اگر isolated Windows test environment میسر نہ ہو تو صرف synthetic CI/xUnit tests چلائیں؛ updated app کو اصل shop PC پر کھول کر manual test نہ کریں۔

## اگلا قدم

Owner اپنے isolated test environment میں یہ checks کر لے اور پھر صریح طور پر کہے کہ **Part 3 شروع کرو**۔ اس دستاویز سے Part 3 کا plan دوبارہ نہیں مانگا جائے گا؛ Part 3 اس ہدایت سے شروع نہیں ہوا۔
