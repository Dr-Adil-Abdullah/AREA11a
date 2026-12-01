# PT-94 — Open، AddFound اور Cancel کی محدود اصلاح

> **تازہ PT-95:** اگلے `next` پر [Apply intent/read-reset کا صرف جائزہ](STOCKTAKE-APPLY-INTENT-REVIEW-URDU.md)؛30 محدود Python SQL plans،production code/tests/version نہیں بدلے۔ اگلی اجازت پر اس کی bounded implementation؛نیچے PT-94 کی اصل implementation/evidence تاریخی طور پر برقرار۔

**⏳ v0.152.0 Periwinkle،2026-11-10؛حصہ5 کے اندر۔** مالک کے `next` سے [PT-93 کے جائزے](STOCKTAKE-SESSION-MUTATORS-REVIEW-URDU.md) کے بعد صرف ان تین writers کی implementation کی اجازت ملی۔ یہ پوری StockTake،حصہ1تا5 یا Windows تکمیل نہیں۔ D-120/A پہلے سے طے ہے؛دوبارہ سوال یا rebaseline نہیں۔

## ⏳ سورس میں کیا بدلا

- **نتیجہ الگ:** تینوں writers اب اپنے `TransactionOutcome` کے ساتھ `Database.Tx` استعمال کرتے ہیں۔ صرف معلوم قبلِwrite refusal یا ثابت pre-COMMIT rollback کو `NoCommitConfirmed` کہتے ہیں۔ COMMIT کی کوشش کے بعد exception نامعلوم نتیجہ ہے؛دوبارہ Save کی اجازت یا inferred success نہیں۔ موجودہ friendly errors/logging برقرار۔
- **موجودہ اختیار:** Open کا اندرونی current account/session/module check برقرار۔ AddFound میں بھی اسی write transaction کے اندر stored active actor،role/session اور current StockTake grant لازم۔ Cancel میں supplied اور stored active management role،same role kind اور authenticated-host session لازم؛اس پر نیا StockTake module کاروباری قاعدہ نہیں لگایا۔ `LoadCancelEdit` سے module کے بغیر مجاز manager کو masked session metadata ملتا ہے،sheet یا money نہیں۔
- **دیکھی ہوئی حالت:** `LoadSessionEdit` ایک authorized coherent snapshot سے session،sheet اور local token دیتا ہے۔ Cancel token پوری raw session اور ordered sheet کو باندھتا ہے؛نئی گنتی،Clear،found row یا status change پر پرانا cancel refuse ہوتا ہے۔ Count/Clear revision کی وجہ سے count→clear ABA بھی پرانا جائزہ نہیں بنتا۔ یہ durable request identity نہیں۔
- **Found selection:** `NotOnSheet` اب snapshot میں product token دیتا ہے؛اس میں session ID/پورا reviewed set،product ID/name/active/base unit/pack/cost/pack revision اور stock revision evidence شامل ہے۔ Add کے وقت same database instance/scope/ID/fingerprint لازمی۔ دوسرے session،DB،scope،بدلی pack/cost/stock یا دہرائے token کو write سے پہلے روکتا ہے۔ retail-only/no-op pack edits کو بےوجہ نیا frozen cost نہیں بناتا۔ Found eligibility کی وسیع پالیسی اس حصے میں نہیں بدلی۔
- **اصل محفوظ رسید:** `StockTakeSessionEditForm` defensive session/line copies،اگلا local token اور Add کا exact `SavedLineId` رکھتا ہے۔ receipt اسی write transaction میں اصل stored rows سے بنتا اور current cost policy سے mask ہوتا ہے؛cost-hidden summary صفر/unknown اور line value NULL۔ Open کا returned ID اختیار ہے،نیا ترین session نہیں؛Add کا stored line ID اختیار ہے،product-name matching نہیں۔ Closed Cancel sheet میں counts برقرار،count editor نہیں۔
- **Desktop ترتیب:** تینوں مشترکہ `RunPosting` میں؛typed scope/note،selected product/token یا displayed session/reason call سے پہلے pin ہوتے ہیں۔ کامیابی پر پہلے acknowledgement،پھر validated receipt field میں retain،پھر صرف متعلقہ backing inputs consume،پھر collection/property callbacks۔ successful receipt کے بدلے `Load/ReloadSheet` نہیں۔ Photos کی الگ display-only enrichment برقرار؛یہ write کا ثبوت یا CAS نہیں۔
- **نامعلوم یا SAVED-handoff failure:** retained guard Refresh/filter/review/discard اور دوسرے page writers کو روکتا ہے؛callbacks کی خرابی کو دوبارہ write کی اجازت نہیں بناتا۔ پہلے سے pinned typed count ان تینوں session actions کو روکتا ہے۔ Cancel reason کا session ID الگ رکھا گیا ہے،تاکہ read failure کے بعد refresh اسے نئے session پر خاموش نہ لگائے؛نیا session کھولنے سے پرانی cancellation reason consume نہیں ہوتی۔

## ✅ محدود جانچ؛⏳ اصل execution نہیں

- نیا source gate صرف lexical/order tripwires ہے؛اس کے deliberate negative mutations اور extracted-SQL Python plans کے نتائج نیچے checkpoint میں درج ہیں۔ exact source bytes restore کرنا لازم ہے۔
- نیا `StockTakeSessionMutationTests.cs`: **40 additive public-path cases**؛پرانے tests میں تبدیلی نہیں۔ receipts/defensive copies،multiple sessions،scope/current actors،known rollback،exact Add→Count→Apply،replay/stale product/stock/pack ABA،wrong DB/scope/session،count-set cancel،module-free manager،authenticated host،revoked grant اور deferred-COMMIT fault شامل۔ **تمام40 اور مجموعی3858 suite UNRUN ہیں۔**
- Python SQLite evidence actual extracted SQL اور39 اصل migrations پر synthetic WAL/DELETE DB استعمال کرتا ہے؛Python خود guard encoding،transactions اور numbering چلاتا ہے۔ یہ C#،actual authorization،Microsoft.Data.Sqlite COMMIT behavior،WPF callbacks،power-loss یا durable identity کا ثبوت نہیں۔ کوئی live shop/customer/money استعمال نہیں۔
- مالک کا v0.138.0 Windows/.NET10 نتیجہ **3418PASS/0FAIL/0skip،6m50s** ثابت تاریخی نتیجہ ہے،pending نہیں؛اسے نئے3858 یا نئےUI کا ثبوت نہیں کہا گیا۔ پرانی30warnings بھی خودبخود ختم نہیں ہوئیں۔ یہاں .NET SDK/Windows نہیں۔

## ⏳ باقی حد اور اگلا الگ اجازت والا کام

1. Count/Clear کے بعد session cancel token جان بوجھ کر پرانا ہو سکتا ہے؛Cancel کے لیے واضح Refresh/review درکار ہے۔ یہ خودکار retry یا rebaseline نہیں۔ Read/reset behavior کی پوری audit ابھی باقی ہے۔
2. Apply کا displayed session/count-set intent،باقی broader read/reset/found eligibility/legacy callers کا مکمل جائزہ باقی۔ Sessions-disabled پرانی automation کے optional null token routes compatibility ہیں،Desktop guarantee نہیں؛checked entrypoints null token کو ہمیشہ refuse کرتے ہیں۔ Open کی متعدد sessions والی پالیسی برقرار۔
3. Settings/Backup/Sync کے باقی runtime راستے،نئی guide UI کا actual Windows استعمال،نئے3858 tests اور نئی Desktop build/WPF handoff/visual acceptance ابھی کھلے ہیں۔
4. D-120/A: متعلقہ frozen stock بدلنے پر پورا Apply refuse،پرانی sheet محفوظ؛cancel/new/recount۔ نہ stock rebase،نہ business math،نہ migration40،نہ عالمی lock policy شامل ہوئی۔ **حصہ6،durable identity اور installer شروع نہیں۔**

### Windows پر بعد کی جانچ

`tools\\RUN-TESTS.cmd` میں v0.152.0/3858 اور Failed:0 درکار؛یہ ابھی نتیجہ نہیں۔ الگ Desktop build/run میں exact returned session/line selection،دو یکساں نام کی ادویات،دوسرے actor کی نئی Count کے بعد Cancel refusal،hidden-cost receipt،photos،typed-count blocker،reason/session pin اور نامعلوم/SAVED callback failure پر تمام guard paths جانچیں۔ اصل provider fault injection اور WPF interaction کو Python/source سے بدل نہ دیں۔

### تازہ checkpoint evidence

- ✅ `tools/check_repo.py`:142 static gates؛483 C# files کا grammar parse،5040 static calls اور11085 member references کی resolution میں کوئی issue نہیں۔ یہ compiler نہیں۔
- ✅ `check_stocktake_session_source_negative.py`:63 deliberate lexical mutations reject،exact source restoration؛سب49 source-negative scripts بھی PASS۔
- ✅ `check_stocktake_session_sqlite.py`:39 اصل migrations پر44 extracted-SQL/revision/rollback/deferred-COMMIT plans،WAL+DELETE؛سب56 SQLite scripts بھی PASS۔
- ✅ Native-guide3156 اورnavigation309 source/data assertions؛نئے Windows guide UI کا ثبوت نہیں۔
- ✅ PT-93 base `197fec7e059842577d56220ff814a14e5ac62a40` کے970 tracked paths میں سے948 checkout-filtered byte-equivalent برقرار؛صرف22 منظورشدہ existing files بدلیں،5 نئی فائلیں شامل۔173 پرانی C# test files اور39 migrations اصل bytes میں برقرار۔ `.gitattributes` کے Windows CRLF filters کو نظرانداز کر کے غلط raw-blob فرق نہیں گنا۔
- ✅ `git diff --check` صاف؛guide data/generated native content نہیں بدلا۔ Version/theme/icon اور تین launch/report runners مربوط؛checklist `make_checklist.py --date 2026-11-10` سے اسی release date پر دوبارہ بنا۔
- اسی branch `arena/b4b7bf7b-area11a` پر checkpoint commit/push؛آخری publication کی الگ actual remote ref/commit/tree/content verification لازمی ہے۔ verification سے پہلے اسے remote success نہ سمجھیں؛final جواب صرف اس کے بعد دیا جائے گا۔ نئے code/tests کے لیے Windows دعویٰ نہیں۔


## پچھلے تین checkpoints کی مختصر تفصیلی رپورٹ

|حصہ|کیا ہوا|ثبوت اور باقی حد|
|---|---|---|
|PT-92 / v0.151.0|Count/Clear current authorization،row/pack/unit CAS،exact receipt اور pinned Desktop guard؛migration039|73 lexical mutations/44 Python plans محدود؛40 نئے C# cases اور3818 suite UNRUN|
|PT-93 / v0.151.0 برقرار|Open/AddFound/Cancel کا صرف جائزہ،عملی code نہیں|16 محدود synthetic plans؛اسی review کی implementation اب PT-94 ہے|
|PT-94 / v0.152.0|ان تین writers کی bounded implementation؛نیا migration نہیں|63 lexical mutations/44 Python plans،142 static؛40 مزید public cases/3858 suite UNRUN|

تین checkpoints سے پوری StockTake یا حصہ1تا5 بند نہیں ہوئے۔ اگلا الگ اجازت والا bounded کام Apply کے displayed-intent/read-reset جائزے سے طے ہو سکتا ہے؛اس turn میں اس کی implementation نہیں۔ Windows/provider/WPF،Settings/Backup/Sync اور guide visual acceptance کی باقی تصدیق کا بدل کوئی source report نہیں۔
