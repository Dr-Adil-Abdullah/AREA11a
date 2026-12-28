# Owner location guide — Part 2، Part 3 اور Part 4

**تاریخ:** 2026-12-18

**سکوپ:**Physical Audit کے owner-only layout/name editors، Part 3 bin details/quantity relocation، Part 4 Transfer/Adjustment، اور الگ synthetic TEST DATA طریقہ۔ اسی ایک guide میں سب owner steps ہیں؛ علیحدہ Part 3 guide نہیں بنائی گئی۔

## حالت اور حد

- ✅ **source/static:** popup editors، stable bin IDs، soft removal، migration 073 اور TEST DATA guards نافذ ہیں۔ repository کا static checker **176 checks OK** ہے۔
- ✅ **Windows synthetic CI:** commit `9c29fa4c` پر run [52254089403](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/52254089403) پاس ہوا؛ Release build **0 errors/73 warnings**، **4,989/4,989 xUnit tests**، launcher test، isolated TEST DATA settings smoke، general WPF smoke اور Physical Audit WPF smoke سب پاس۔
- ✅ **isolated migration/settings proof:** disposable `MigrationRunner` نے fresh 75-file schema، 072→073/900/901 upgrade، pre-900 upgrade اور 900→901 upgrade کے synthetic cases چیک کیے۔ TEST DATA process نے path redirection، atomic Settings refusal اور session/focus refusal ثابت کیا؛ یہ real Windows registry/startup یا physical UI acceptance نہیں ہے۔
- ❌ **real shop data:** اس کام میں اصل `area11.db` نہیں کھولی گئی، نہ `C:\ProgramData\Area11` کو test folder بنایا گیا، اور کوئی production migration/cloud request نہیں کیا گیا۔
- ✅ **Part 3 synthetic Windows CI:** commit `d8a4ab76` پر run [52265608044](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/52265608044) pass ہوا: Release build، **4,993/4,993 synthetic tests**، TEST DATA settings، general WPF اور Physical Audit WPF smoke سب pass۔
- ✅ **Part 4 synthetic Windows CI:** commit `3e59ce73` پر run [52303109956](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/52303109956) pass ہوا: repository checks اور Release build، **4,999/4,999 synthetic tests**، TEST DATA settings، general WPF اور Physical Audit WPF renderer/screenshot smoke سب pass۔ یہ صرف disposable synthetic evidence ہے۔
- ⏳ **owner acceptance:** اصل PC پر physical popup/WPF interaction، actual startup/lockdown/fullscreen verification، explicit isolated migration-upgrade rehearsal اور owner sign-off اب بھی باقی ہے۔ CI synthetic ہے؛ operational acceptance الگ ہے۔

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

1. current board میں bin cell پر **single-click** صرف selection کرتا ہے؛ **double-click** large details popup کھولتا ہے۔ **right-click → Rename Bin** سے نام بدلنے کا popup کھولیں۔
2. blank cell پہلے persistent bin میں materialize ہوتا ہے؛ rename کے لیے existing inline detail استعمال کریں۔ missing row/column خود نہیں بنتا۔
3. **Custom bin name** لکھیں، preview دیکھیں، optional reason/document reference دیں اور **Rename Bin** دبائیں۔
4. **Clear to Auto** custom name خالی کر کے automatic row/column label واپس لاتا ہے۔ یہ الگ save نہیں مانگتا؛ explicit action save/refresh کرتا ہے۔

.bin کا `Id = 0` transient blank cell ہے؛ `Id > 0` persistent bin ہے۔ rename/clear stable ID اور پرانی location/run history نہیں مٹاتا۔

## 4. Removal اور open-audit protections

- row/column/cabinet removal soft ہے؛ existing bins اور history retained ہیں۔
- stock، location evidence، tick/note یا audit/run history والے dimension کو remove کرنے سے پہلے refuse کیا جاتا ہے۔ empty, never-used dimension ہی safely remove ہو سکتا ہے۔
- open audit کے دوران cabinet creation/rename/resize، row/column naming/removal، bin rename، blank-bin preparation اور **bin quantity add/remove** locked ہیں۔ quantity controls کے لیے واضح پیغام ہے: پہلے audit مکمل یا بند کریں۔
- physical count/tick to an already-snapshotted bin الگ counting operation ہے؛ یہ quantity relocation نہیں ہے اور layout editor سے confuse نہیں ہونا چاہیے۔ historical bin details read-only رہتے ہیں۔

## 5. Migrations: 073، 900 اور 901

- `072_physical_audit.sql` physical-audit tables کی بنیاد ہے۔
- `073_audit_layout_popup.sql` display `sort_order` شامل کرتا ہے؛ existing row/column coordinate order backfill کرتا ہے۔
- `900_part1_locations.sql` naming، assigned quantity اور location history checkpoint ہے۔
- `901_product_locations.sql` current product-location rows کے active/soft-deactivate/reactivate checkpoint ہے۔
- `074_part4_stock_operations.sql` Part 4 adjustment evidence، duplicate-difference guard اور immutable history کا checkpoint ہے؛ Transfer خود Total Stock نہیں بدلتا۔

`MigrationRunner` files کو filename کے **ordinal order** میں پڑھتا ہے، اس لیے pending `073`، `074`، `900` اور `901` اپنی numerical/ordinal ترتیب میں آتے ہیں۔ `_migrations` ledger ID full filename کے بغیر ہے۔ پرانے PC کے dirty source/output folder پر test نہ کریں؛ unexpected SQL file نظر آئے تو رک کر inspect کریں، اصل data folder میں delete/rename نہ کریں۔

**Disposable migration result:** Windows CI نے fresh 75-file `MigrationRunner` schema، 072 سے 073/900/901 تک pending upgrade، pre-900 upgrade اور 900→901 upgrade کے synthetic cases پاس کیے؛ stable bin IDs، coordinates، book/assigned/counted quantities اور old run labels برقرار رہے۔ پہلے ہوئے raw-SQL rehearsals اس synthetic evidence کے ساتھ ہیں؛ owner-PC real migration proof نہیں۔ اصل shop migration نہیں چلائی گئی۔

## 6. Part 3 — bin details اور quantity relocation

> Part 3 صرف synthetic implementation/CI checkpoint ہے۔ real data پر quantity change کرنے سے پہلے owner کا علیحدہ approval، isolated backup/restore rehearsal اور original-PC test ضروری ہیں۔ **Total Stock کبھی نہیں بڑھتا یا گھٹتا؛ quantity صرف Unassigned اور منتخب bin کے درمیان حرکت کرتی ہے۔** Part 4 کے الگ Transfer/Adjustment steps نیچے دیے گئے ہیں۔

### A. bin کھولنا اور صرف پڑھنا

1. **Stock → Audit** میں current board کھولیں اور مطلوبہ bin پر **single-click** کریں۔
2. **double-click** کریں؛ large bin-details popup کھلے گا جس میں product، batch، expiry، Total Stock، Unassigned اور bin quantity دکھائی دیں گے۔
3. historical run کھولنے پر details اور history read-only رہیں گی۔ open audit یا location-quantity permission کے بغیر بھی quantity editing بند رہے گی؛ وجہ popup میں لکھی ہوگی۔
4. اجازت نہ ہو تو **Cancel** دبائیں۔ اس سے کوئی write نہیں ہوتا۔

### B. existing product/batch سے ایک یا زیادہ draft rows بنانا

1. authorized user کے لیے popup میں **Product search** میں موجود active product کا نام لکھیں؛ matches خودبخود refresh ہوں گی۔
2. product منتخب کریں تو اس کے active batches فوری ملیں گے۔ batch search سے مزید تلاش کریں؛ expired batch کا واضح warning رہے گا۔
3. ہر منتخب batch کی Quantity لکھیں اور explicit **expired confirmation** tick کریں جب batch expired ہو۔
4. **Add selected batches** دبائیں۔ کئی batches ایک ہی draft میں آسکتی ہیں؛ ہر row کی quantity علیحدہ ہوگی۔ ابھی database میں کچھ نہیں لکھا گیا۔
5. غلطی ہو یا duplicate row ہو تو اصلاح کریں یا **Cancel** سے سارا draft discard کریں۔

### C. موجودہ bin quantity بدلنا اور transactional Save

1. existing row کی Quantity تبدیل کریں، یا **Remove** سے zero/removal draft بنائیں۔ new draft row کو remove کرنے سے صرف draft row ہٹتا ہے۔
2. Reason/document reference دیں اور **Save** دبائیں۔ service تمام rows validate کرتی ہے، پھر ایک transaction میں writes کرتی ہے؛ کسی error پر سارا save rollback ہوتا ہے۔
3. positive delta Unassigned سے bin میں آتا ہے؛ negative delta bin سے Unassigned واپس جاتا ہے۔ `batches.qty_base` کو کسی صورت update نہیں کیا جاتا۔
4. expired batch میں اضافہ صرف explicit confirmation کے بعد ہوتا ہے، بغیر confirmation کے rejection ہو گا۔
5. **Cancel** service call نہیں کرتا؛ draft لکھے بغیر popup بند ہوتا ہے۔ Save/refresh کے بعد اسی bin کو دوبارہ کھول کر values verify کریں۔

### D. Part 3 owner-PC acceptance checklist

1. isolated synthetic test folder میں موجود product کے لیے existing batch منتخب کریں؛ multiple draft rows اور expired confirmation tick/cancel کی behavior چیک کریں۔
2. bin میں quantity بڑھائیں اور بعد میں کم کریں؛ Unassigned اور Total Stock دونوں verify کریں کہ Total Stock بالکل نہیں بدلا۔
3. expired batch بغیر confirmation refused ہو؛ tick کے بعد صرف authorized increase ہو۔
4. open audit کے دوران add/remove/save refused ہوں؛ historical اور unauthorized details read-only رہیں۔
5. draft edit کے بعد Cancel کریں؛ database میں کوئی تبدیلی نہ ہو۔ Save کے بعد اسی bin پر refresh کریں اور saved values compare کریں۔
6. failure case میں one invalid row کے ساتھ complete draft save کریں؛ کوئی partial write نہ ہو۔ اصل shop data میں یہ tests نہ کریں؛ صرف approved isolated copy پر کریں۔

## 6A. Part 4 — Transfer اور Adjustment

تفصیلی اردو steps: [PART4-TRANSFER-ADJUSTMENT-URDU.md](PART4-TRANSFER-ADJUSTMENT-URDU.md)۔

### A. Transfer

1. current board میں source bin پر **double-click** کریں اور bin details سے **Transfer stock…** کھولیں؛ source پہلے سے بھرا ہوتا ہے۔
2. **Destination cabinet** اور **Destination bin** dropdowns سے active choices منتخب کریں؛ نام manually نہیں لکھنا۔ same bin یا closed cabinet/bin refused ہوتا ہے۔
3. ایک یا زیادہ source batches select کریں اور ہر batch کی partial/full **Transfer quantity** علیحدہ لکھیں۔
4. **Preview transfer** سے source decrease اور destination increase دیکھیں؛ **Total Stock اور Unassigned unchanged** رہنا چاہیے۔ Preview کوئی write نہیں کرتا۔
5. **Send transfer** سے ایک transaction میں save کریں؛ same batch destination میں merge ہوتی ہے، مختلف batches الگ lines رہتی ہیں۔ history میں actor، time، source، destination، batch اور quantity محفوظ ہوتی ہے۔
6. **Cancel** سے draft بغیر write بند ہوتا ہے؛ کامیاب Save کے بعد main screen اسی source cabinet/bin پر refresh ہوتا ہے۔ over-quantity، same bin، closed destination اور open audit سب rejected ہیں۔

### B. Adjustment

1. صرف owner **Adjustment (owner)…** کھول سکتا ہے؛ مطلوبہ batch منتخب کریں اور physical recount لکھیں۔
2. **Save recount only (no stock change)** صرف count fields محفوظ کرتا ہے؛ bin quantity، Total Stock، Unassigned اور stock movement نہیں بدلتا۔
3. mandatory **reason** لکھ کر **Preview Adjustment** دیکھیں، پھر **Save Adjustment (owner)** دبائیں۔ bin quantity اور Total Stock ایک ہی transaction میں صحیح direction میں ساتھ بدلتے ہیں۔
4. missing batch/reason، negative stock، zero difference اور duplicate difference adjustment refused ہیں۔ پرانا count/quantity اور الگ record میں actor، time، reason، old quantity اور new quantity محفوظ رہتے ہیں۔
5. **Cancel** کوئی write نہیں کرتا؛ کامیاب Save کے بعد same-bin refresh ہوتا ہے۔ کسی open cabinet audit میں Transfer اور Adjustment دونوں disabled ہیں؛ پہلے audit مکمل یا بند کریں۔

## 7. محفوظ TEST DATA طریقہ (isolated Windows PC/VM)

**اہم:** اصل Area11 بند رکھیں اور `C:\ProgramData\Area11`، اصل `shop.ini`، اصل logs/backups یا real cloud/account کو test کے لیے نہ کھولیں۔ branch pull کر کے اصل app کھولنا pending migration چلا سکتا ہے؛ اسی لیے یہ طریقہ صرف isolated test environment کے لیے ہے۔

1. isolated Windows PC/VM پر exact branch کا **fresh clone** اور clean build بنائیں؛ پرانا `bin`/`obj`/output `Migrations` reuse نہ کریں۔
2. PowerShell میں repository کے `tools\TEST-DATA\New-Test-Data.ps1` چلا کر **نیا local folder** دیں۔ script صرف دو sentinel files بناتی ہے؛ `shop.ini` یا `area11.db` نہیں بناتی۔
3. app کو test folder کے ساتھ launch کریں، مثلاً:

   ```powershell
   & .\Area11.exe --test-data "C:\Area11-Test\Session01" --seed-test-data
   ```

   script کا `-Launch -ExePath ...` option بھی اسی arguments کے ساتھ launch کرتا ہے۔ `--seed-test-data` صرف synthetic fixture ڈالتا ہے؛ normal shop launch میں یہ mode فعال نہیں ہوتا۔
4. ہر session کے لیے **نیا folder** استعمال کریں۔ folder میں `area11.db` یا کوئی دوسری extra file ہو تو app refuse کرتی ہے؛ existing database کبھی نہیں کھولتی۔ two sentinels کے علاوہ empty fresh folder درکار ہے۔
5. startup log میں `Database ready at ...` path test folder کے تحت verify کریں۔ synthetic product/cabinet صرف test database میں ہیں۔
6. TEST DATA mode cloud requests، NTP/time-server probe، WhatsApp launch، AppRestart، Windows Run entries، taskbar changes، focus/session telemetry اور shared single-instance lock کو isolate/refuse کرتا ہے۔ دوسرے owner-requested Windows helpers (جیسے Explorer/camera) اسی طرح disabled نہیں کیے جاتے؛ ان سے بچنے کے لیے انہیں استعمال نہ کریں۔ `--install-check` یا `--enable-autostart` کے ساتھ test mode combine نہیں ہو سکتا۔
7. **safe stop:** test مکمل ہونے پر isolated app کو normal طریقے سے بند کریں (File → Exit یا window کا close button)۔ Task Manager/PowerShell میں `Get-Process Area11 | Select-Object Id,Path` چلا کر تصدیق کریں کہ test copy کا process بند ہو گیا ہے۔ اگر دوسرا Area11 process اصل shop کا ہے تو اسے بند یا kill نہ کریں؛ صرف isolated test process کو normal طریقے سے close کریں۔
8. **safe verification:** startup log میں آخری `Database ready at` path دوبارہ دیکھیں کہ وہی isolated test folder ہے، اور `C:\ProgramData\Area11`، اصل `shop.ini`، اصل logs/backups یا cloud account میں کوئی تبدیلی نہیں ہوئی۔ صرف تب isolated test copy/VM snapshot ڈسکارڈ کریں؛ اصل test folder یا real data folder delete/rename نہ کریں۔

 اگر real-data rehearsal ضروری ہو تو وہ الگ approved isolated VM/spare PC پر، app بند کر کے proper backup/restore copy سے کریں۔ running app کی ordinary file copy نہ کریں؛ LAN/دوسرا counter اسی copy سے نہ جڑے۔ TEST DATA folder میں پہلے سے موجود database ڈال کر guard bypass نہ کریں۔

## 8. Owner کے PC پر check list

### A. popup workflow

- Add Cabinet → Save cabinet؛ existing cabinet → Cabinet Settings → rename؛ removed cabinet → Restore۔
- Edit Columns & Rows میں Add Row/Add Column، custom names، Up/Down، Delete اور Cancel/Save چیک کریں۔
- bin پر Rename Bin، blank-name automatic label اور Clear to Auto چیک کریں؛ stable ID اور old history remain۔
- open audit کے دوران layout controls locked ہونے چاہئیں؛ historical run read-only ہونا چاہیے۔

### B. Products میں Locations tab

1. **Stock → Products** میں product کا **Edit** کھولیں اور **Locations** tab منتخب کریں۔
2. اگر product کا پہلا batch نہیں ہے تو پہلے **Receive in Purchase** سے batch، quantity اور rate داخل کریں؛ Locations خود stock یا batch نہیں بناتا۔
3. **Add location line** دبائیں۔ Cabinet dropdown اسی location line کے اندر ہے؛ ابتدا میں line کے بغیر dropdown نظر نہیں آئے گا۔ Cabinet list خالی ہو تو پہلے **Stock → Audit → Add Cabinet** اور اس کا bin تیار کریں۔
4. Cabinet سے موجودہ cabinet، اسی cabinet کا Bin اور Batch منتخب کریں اور Quantity لکھیں۔ Cabinet بدلنے پر پرانا Bin خود صاف ہو جاتا ہے۔
5. **Save product** دبائیں؛ success کے بعد editor دوبارہ کھول کر values verify کریں۔

Product tab میں پرانے Rack/Room کے editable controls نہیں ہیں؛ ان کی old values database/backup compatibility کے طور پر محفوظ رہتی ہیں۔ Cabinet/Bin dropdowns نئے اور پرانے (inactive) records کو stable ID کے ساتھ دکھاتے ہیں؛ inactive choice کو active assignment بنانے کے لیے existing restore/move rule ہی لاگو ہوتا ہے۔

**Purchases سے نیا product:** **+ New product** سے product بنا کر Save product کریں، پھر اسی purchase line پر واپس جائیں۔ Cabinet اور اسی cabinet کا Bin منتخب کریں؛ quantity/rates اور پہلے منتخب location محفوظ رہتے ہیں۔ **Unassigned** کا مطلب ہے Cabinet/Bin منتخب نہیں ہوا، اس لیے خریداری کی مقدار unassigned stock رہے گی اور اس batch کی location row نہیں بنے گی۔ Save purchase سے پہلے delivery line کے Location سے bin منتخب کیا جا سکتا ہے۔

**Product close/reopen — صرف Owner:**

- Manager کے Products list اور editor کے close/reopen بٹن disabled ہیں؛ service بھی manager کی close/reopen درخواست رد کرتا ہے۔ پرانا `Deactivate` نام اب manager route نہیں ہے، صرف owner caller کے لیے وہی owner-only rule استعمال کرتا ہے۔
- Close سے پہلے active assigned bin کی ہر quantity بالکل zero ہونی چاہیے۔ History اور پرانی assignments محفوظ رہتی ہیں؛ stock کو خودکار Unassigned میں نہیں بھیجا جاتا اور Total Stock نہیں بدلتا۔
- Owner Products list میں **Close selected / Reopen selected** یا editor میں **Close selected (history kept)** استعمال کریں۔ Reopen پر پرانی batches/assignments خود active نہیں ہوتیں؛ انہیں علیحدہ deliberately assign کرنا ہوتا ہے۔
- ان steps کو اصل shop data پر نہیں، صرف approved isolated TEST DATA میں آزمائیں۔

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
4. **safe stop/verification دوبارہ:** isolated test app کو normal طریقے سے بند کریں، process/path چیک کریں، اور آخری `Database ready at` isolated folder ہی دکھائے؛ real data folder/cloud میں کوئی write نہ ہو۔

### F. Part 3 bin details/relocation

- single-click selection اور double-click large popup؛ existing product search، multiple batch draft rows اور expired confirmation چیک کریں۔
- Unassigned ↔ selected bin movement verify کریں؛ **Total Stock unchanged** رہنا ضروری ہے۔ Cancel سے no write، Save کے بعد same-bin refresh verify کریں۔
- open audit، historical run اور unauthorized user پر quantity editing read-only/refused ہونی چاہیے؛ failed multi-row save پر partial write نہ ہو۔

### G. Part 4 Transfer/Adjustment — owner-PC acceptance (باقی)

- isolated TEST DATA میں multiple batches کے ساتھ Transfer preview/send، same-bin/over-quantity/closed-destination rejection، Cancel no-write اور same-bin refresh چیک کریں؛ Total Stock اور Unassigned unchanged رہیں۔
- owner-only Adjustment میں recount-only، mandatory reason، positive/negative atomic correction، duplicate/negative rejection اور separate history چیک کریں۔
- open cabinet audit میں دونوں آپریشنز disabled اور واضح instruction موجود ہو؛ historical/unauthorized rules اور owner-only Layout/name rules برقرار رہیں۔ اصل shop data پر یہ tests نہ کریں۔

## 9. موجودہ locations اور Assigned > Total Stock کی تعداد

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

## اگلا قدم

Part 2/Part 3 acceptance اور isolated real-data/backup rehearsal کے لیے owner کا علیحدہ decision ضروری ہے۔ Part 3 source implementation کا synthetic Windows CI (run `52265608044`) اور Part 4 Transfer/Adjustment کا synthetic Windows CI (commit `3e59ce73`، run `52303109956`) green ہیں؛ original-PC interaction، explicit isolated migration-upgrade rehearsal اور owner acceptance اب بھی علیحدہ باقی ہیں۔ Part 5 اس scope میں شامل نہیں ہے۔

## 10. Part 6 — الگ Location stock Excel workbook

**Excel / CSV → Location stock** صرف active owner کے لیے ہے؛ عام Import/Bulk update اسی file کو write نہیں کرتے۔ Export میں Cabinets، Bins، Products، Batches اور Locations data sheets کے ساتھ Instructions guidance sheet ہے۔ Locations میں صرف exported row کی **Quantity** بدلیں؛ ہر batch میں bins + explicit **Unassigned** = موجودہ **Total Stock**، اور `batches.qty_base` نہیں بدلے گا۔

Preview ہر Excel line number/reason اور before → after دکھاتا ہے۔ duplicate، stale، mismatch، open count اور quantity edit پر closed/inactive location refuse ہوتا ہے؛ unchanged closed/inactive evidence skipped رہتا ہے۔ کسی Error پر سارا apply block ہوتا ہے۔ Apply ایک transaction میں location history اور audit لکھتا ہے؛ کامیاب apply کے بعد workbook دوبارہ export کریں۔

تفصیلی اردو steps: [PART6 Location stock workbook](PART6-LOCATION-WORKBOOK-URDU.md)؛ [final status report](PART6-FINAL-REPORT-URDU.md)۔ Location workbook کے decisions: [علیحدہ owner questions](PART6-OWNER-QUESTIONS-LOCATION-WORKBOOK-URDU.md)۔ **Opening-stock اور saved-purchase corrections اس scope میں شامل نہیں**؛ ان کے لیے علیحدہ explicit approval درکار ہے: [stock correction questions](PART6-OWNER-QUESTIONS-STOCK-CORRECTIONS-URDU.md)۔
