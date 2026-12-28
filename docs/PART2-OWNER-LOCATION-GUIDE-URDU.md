# Part 2 — مالک کی ہدایات: cabinets، rows، columns اور bins

**تاریخ:** 2026-12-18

**سکوپ:**Physical Audit کے owner-only popup editors اور الگ synthetic TEST DATA طریقہ۔

## حالت اور حد

- ✅ **source/static:** popup editors، stable bin IDs، soft removal، migration 073 اور TEST DATA guards نافذ ہیں۔ repository کا static checker **176 checks OK** ہے۔
- ✅ **Windows synthetic CI:** commit `9c29fa4c` پر run [52254089403](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/52254089403) پاس ہوا؛ Release build **0 errors/73 warnings**، **4,989/4,989 xUnit tests**، launcher test، isolated TEST DATA settings smoke، general WPF smoke اور Physical Audit WPF smoke سب پاس۔
- ✅ **isolated migration/settings proof:** disposable `MigrationRunner` نے fresh 75-file schema، 072→073/900/901 upgrade، pre-900 upgrade اور 900→901 upgrade کے synthetic cases چیک کیے۔ TEST DATA process نے path redirection، atomic Settings refusal اور session/focus refusal ثابت کیا؛ یہ real Windows registry/startup یا physical UI acceptance نہیں ہے۔
- ❌ **real shop data:** اس کام میں اصل `area11.db` نہیں کھولی گئی، نہ `C:\ProgramData\Area11` کو test folder بنایا گیا، اور کوئی production migration/cloud request نہیں کیا گیا۔
- ⏳ **owner acceptance:** اصل PC پر physical popup/WPF interaction، actual startup/lockdown/fullscreen verification اور owner sign-off باقی ہے۔ Part 3 اس دستاویز سے authorized نہیں ہے۔

## 1. Cabinet بنانا اور اس کا نام بدلنا

1. Owner account سے Area11 میں sign in کریں اور **Stock → Audit** کھولیں۔ یہ visual physical-audit board ہے، پرانا black-box Audit صفحہ نہیں۔
2. **Owner cabinet layout** card میں **Add Cabinet** دبائیں۔ ایک modal **Add Cabinet** window کھلے گا؛ opening یا Cancel سے کچھ write نہیں ہوتا۔
3. cabinet name اور ابتدائی rows/columns لکھیں، preview/summary پڑھیں، پھر **Save cabinet** دبائیں۔
4. موجودہ cabinet کے لیے **Cabinet Settings** کھولیں۔ نام بدلنے کے لیے **Save cabinet** دبائیں۔ rows/columns بدلنے کے لیے اس window کے بجائے **Edit Columns & Rows** استعمال کریں۔
5. **Remove cabinet** صرف current board سے cabinet ہٹاتا ہے؛ bins، quantities، ticks اور historical snapshots delete نہیں ہوتے۔ ہٹائے گئے cabinet کو selector میں **(removed)** کے ساتھ دیکھا جا سکتا ہے؛ **Cabinet Settings → Restore cabinet** سے بحال کریں۔

اگر audit run ابھی open ہے تو layout/name changes locked ہیں۔ پہلے run مکمل یا بند کریں۔ historical run کے bins read-only ہیں۔

## 2. Edit Columns & Rows popup

1. cabinet selector سے مطلوبہ active cabinet منتخب کریں اور **Edit Columns & Rows** دبائیں۔
2. **Add Row** یا **Add Column** سے draft dimension شامل کریں۔ نیا coordinate ہمیشہ append ہوتا ہے؛ skipped number بھرنا نہیں ہے۔
3. ہر row/column کا **Custom name** لکھیں یا خالی رکھیں۔ preview میں label دیکھیں۔
4. **Up/Down** سے display order بدلیں؛ stable numeric coordinate اور bin ID نہیں بدلتے۔
5. **Delete** draft سے dimension ہٹاتا ہے؛ **Save** کے بعد existing dimension soft-deactivated ہوتی ہے، record delete نہیں ہوتا۔ **Cancel** سارا draft discard کرتا ہے۔
6. **Save** دبائیں۔ stable bin IDs، quantities، ticks، dates اور old run labels برقرار رہتے ہیں۔

نام کا rule: English letters/numbers فقط، زیادہ سے زیادہ **8 characters**، dash یا space نہیں؛ cabinet کے اندر case-insensitive uniqueness ہے (A اور a ایک ہی نام ہیں)۔ blank name numeric coordinate کا automatic label استعمال کرتا ہے۔ default column-first label مثلاً `A-3` یا `CA-11` ہو سکتا ہے؛ row-first setting میں ترتیب بدل سکتی ہے۔ mockup کے `C01-K02-R03` جیسے labels لازمی mapping نہیں ہیں۔

## 3. Bin کا نام اور Clear to Auto

1. current board میں bin cell پر click کریں یا right-click → **Rename Bin** منتخب کریں۔
2. blank cell پہلے persistent bin میں materialize ہوتا ہے؛ اس کے بعد **Rename Bin** popup کھلتا ہے۔ missing row/column خود نہیں بنتا۔
3. **Custom bin name** لکھیں، preview دیکھیں، optional reason/document reference دیں اور **Rename Bin** دبائیں۔
4. **Clear to Auto** custom name خالی کر کے automatic row/column label واپس لاتا ہے۔ یہ الگ save نہیں مانگتا؛ explicit action save/refresh کرتا ہے۔

.bin کا `Id = 0` transient blank cell ہے؛ `Id > 0` persistent bin ہے۔ rename/clear stable ID اور پرانی location/run history نہیں مٹاتا۔

## 4. Removal اور open-audit protections

- row/column/cabinet removal soft ہے؛ existing bins اور history retained ہیں۔
- stock، location evidence، tick/note یا audit/run history والے dimension کو remove کرنے سے پہلے refuse کیا جاتا ہے۔ empty, never-used dimension ہی safely remove ہو سکتا ہے۔
- open audit کے دوران cabinet creation/rename/resize، row/column naming/removal، bin rename اور blank-bin preparation locked ہیں۔
- assignment/count/tick to an already-snapshotted bin ایک الگ counting operation ہے؛ layout editor اس سے confuse نہیں ہونا چاہیے۔

## 5. Migrations: 073، 900 اور 901

- `072_physical_audit.sql` physical-audit tables کی بنیاد ہے۔
- `073_audit_layout_popup.sql` display `sort_order` شامل کرتا ہے؛ existing row/column coordinate order backfill کرتا ہے۔
- `900_part1_locations.sql` naming، assigned quantity اور location history checkpoint ہے۔
- `901_product_locations.sql` current product-location rows کے active/soft-deactivate/reactivate checkpoint ہے۔

`MigrationRunner` files کو filename کے **ordinal order** میں پڑھتا ہے، اس لیے pending `073`، `900` اور `901` سے پہلے آتا ہے۔ `_migrations` ledger ID full filename کے بغیر ہے۔ پرانے PC کے dirty source/output folder پر test نہ کریں؛ unexpected SQL file نظر آئے تو رک کر inspect کریں، اصل data folder میں delete/rename نہ کریں۔

**Disposable migration result:** Windows CI نے fresh 75-file `MigrationRunner` schema، 072 سے 073/900/901 تک pending upgrade، pre-900 upgrade اور 900→901 upgrade کے synthetic cases پاس کیے؛ stable bin IDs، coordinates، book/assigned/counted quantities اور old run labels برقرار رہے۔ پہلے ہوئے raw-SQL rehearsals اس synthetic evidence کے ساتھ ہیں؛ owner-PC real migration proof نہیں۔ اصل shop migration نہیں چلائی گئی۔

## 6. محفوظ TEST DATA طریقہ (isolated Windows PC/VM)

**اہم:** اصل Area11 بند رکھیں اور `C:\ProgramData\Area11`، اصل `shop.ini`، اصل logs/backups یا real cloud/account کو test کے لیے نہ کھولیں۔ branch pull کر کے اصل app کھولنا pending migration چلا سکتا ہے؛ اسی لیے یہ طریقہ صرف isolated test environment کے لیے ہے۔

1. isolated Windows PC/VM پر exact branch کا **fresh clone** اور clean build بنائیں؛ پرانا `bin`/`obj`/output `Migrations` reuse نہ کریں۔
2. PowerShell میں repository کے `tools\TEST-DATA\New-Test-Data.ps1` چلا کر **نیا local folder** دیں۔ script صرف دو sentinel files بناتی ہے؛ `shop.ini` یا `area11.db` نہیں بناتی۔
3. app کو test folder کے ساتھ launch کریں، مثلاً:

   ```powershell
   & .\Area11.exe --test-data "C:\Area11-Test\Session01" --seed-test-data
   ```

   script کا `-Launch -ExePath ...` option بھی اسی arguments کے ساتھ launch کرتا ہے۔ `--seed-test-data` صرف synthetic fixture ڈالتا ہے؛ normal shop launch میں یہ mode فعال نہیں ہوتا۔
4. ہر session کے لیے **نया folder** استعمال کریں۔ folder میں `area11.db` یا کوئی دوسری extra file ہو تو app refuse کرتی ہے؛ existing database کبھی نہیں کھولتی۔ two sentinels کے علاوہ empty fresh folder درکار ہے۔
5. startup log میں `Database ready at ...` path test folder کے تحتverify کریں۔ synthetic product/cabinet صرف test database میں ہیں۔
6. TEST DATA mode cloud requests، NTP/time-server probe، WhatsApp launch، AppRestart، Windows Run entries، taskbar changes، focus/session telemetry اور shared single-instance lock کو isolate/refuse کرتا ہے۔ دوسرے owner-requested Windows helpers (جیسے Explorer/camera) اسی طرح disabled نہیں کیے جاتے؛ ان سے بچنے کے لیے انہیں استعمال نہ کریں۔ `--install-check` یا `--enable-autostart` کے ساتھ test mode combine نہیں ہو سکتا۔
7. test مکمل ہونے پر app بند کریں اور isolated test copy/VM snapshot ڈسکارڈ کریں؛ اصل folder کو نہ چھونا۔

 اگر real-data rehearsal ضروری ہو تو وہ الگ approved isolated VM/spare PC پر، app بند کر کے proper backup/restore copy سے کریں۔ running app کی ordinary file copy نہ کریں؛ LAN/دوسرا counter اسی copy سے نہ جڑے۔ TEST DATA folder میں پہلے سے موجود database ڈال کر guard bypass نہ کریں۔

## 7. Owner کے PC پر check list

### A. popup workflow

- Add Cabinet → Save cabinet؛ existing cabinet → Cabinet Settings → rename؛ removed cabinet → Restore۔
- Edit Columns & Rows میں Add Row/Add Column، custom names، Up/Down، Delete اور Cancel/Save چیک کریں۔
- bin پر Rename Bin، blank-name automatic label اور Clear to Auto چیک کریں؛ stable ID اور old history remain۔
- open audit کے دوران layout controls locked ہونے چاہئیں؛ historical run read-only ہونا چاہیے۔

### B. Products میں Locations tab

1. **Stock → Products** میں product کا **Edit** کھولیں اور **Locations** tab منتخب کریں۔
2. **Add location line** → Cabinet → اسی cabinet کا Bin → Batch منتخب کریں اور Quantity لکھیں۔
3. **Save product** دبائیں؛ success کے بعد editor دوبارہ کھول کر values verify کریں۔

### C. POS label search

1. active location preview والا product منتخب کریں، مثلاً `A-3`۔
2. POS medicine search میں exact label لکھیں؛ اسی active assignment والا product نظر آنا چاہیے۔
3. اگر نہ آئے تو spelling، custom names، assignment active status اور physical test result الگ report کریں۔

### D. پرانا Rack fallback

1. old `rack_no`/`room` والا product کھولیں جس کی کوئی active cabinet/bin assignment نہ ہو۔
2. Products list/detail اور POS میں old Rack/Room compatibility fallback نظر آنا چاہیے؛ نئی assignment آنے پر current location غالب ہوگی۔

### E. TEST DATA isolation اور Windows runtime

1. launcher سے نیا empty folder بنائیں؛ صرف دو sentinels ہوں، پھر `--test-data` کے ساتھ isolated app کھولیں اور log میں `Database ready at` کا path test folder کے تحت دیکھیں۔
2. Settings میں startup، screen-lock اور fullscreen تبدیلی کرنے کی کوشش کریں؛ refusal آئے، ordinary setting کا partial save نہ ہو اور پرانی values باقی رہیں۔ session telemetry بھی نہ لکھا جائے۔
3. اصل Windows startup entries، taskbar، focus/lock behavior اور cloud/NTP/WhatsApp/restart سرگرمی الگ چیک کریں؛ synthetic CI ان physical اثرات کا ثبوت نہیں ہے۔

## اگلا قدم

Owner isolated Windows environment میں ان checks کے بعد صریح طور پر کہے کہ **Part 3 شروع کرو**۔ اس دستاویز سے Part 3 شروع نہیں ہوا اور Parts 3–4 ابھی unauthorized ہیں۔
