# PT-97 — Found picker،service eligibility اور legacy حدود کا جائزہ

> **PT-98 follow-up:** مالک نے **A** منتخب کیا؛[D-121/A](OWNER-DECISIONS.md#decision-d-121) درج اور[محدود source implementation/ثبوت/باقی](STOCKTAKE-FOUND-ELIGIBILITY-OUTCOME-URDU.md)۔ نیچے unanswered/no-D-121/no-code جملے PT-97 کے تاریخی جائزے کی حالت ہیں،موجودہpendingسوالنہیں۔ پرانیineligibleFoundrowsکیretroactiverepairابھیاسfixکادعویٰنہیں۔

**⏳ صرف جائزہ؛v0.153.0 Clematis / 3905 written C# cases برقرار۔** مالک کے `next` پر [PT-96 کے اگلے محدود کام](STOCKTAKE-APPLY-INTENT-OUTCOME-URDU.md) کا جائزہ؛production code،tests،tools،39 migrations،version،رنگ،runners یا مالی حساب نہیں بدلے۔ یہ اصلاح،نئی release یا Windows منظوری نہیں۔

## ✅ کیا ثابت ہوا،⏳ کیا نہیں

- موجودہ source paths اور اصل migrations/extracted SQL کے **36 synthetic plans،WAL اور DELETE** کا محدود جائزہ مکمل۔ [ثبوت،طریقہ اور حدود](STOCKTAKE-FOUND-ELIGIBILITY-EVIDENCE.md)۔ یہ C#،Microsoft.Data.Sqlite،authentication،receipt یا WPF execution نہیں۔
- **⏳ حقیقی خلا:** picker میں دوا کا sheet پر نہ ہونا،اس کے book میں کبھی موجود نہ ہونے کے برابر سمجھا جا رہا ہے۔ تازہ معتبر Found token بھی business eligibility کا متبادل نہیں۔
- **⏳ فیصلہ درکار:** پرانی inactive batch history والی دوا دوبارہ Found بن سکتی ہے یا نہیں؟ موجودہ spec،UI wording اور predicates ایک صاف مشترک تعریف نہیں دیتے۔ اس سوال کو D-120/A سے الگ رکھیں؛اس کا جواب ابھی نہیں آیا،**D-121 مختص/منتخب نہیں کیا**۔
- تمام **3905 C# cases اور Windows/WPF نئی تصدیق UNRUN**؛مالک کا پرانا v0.138.0 **3418 PASS** ثابت تاریخی نتیجہ ہے،pending rerun نہیں۔ پرانی30 warnings بند ہونے کا نیا ثبوت نہیں۔

## 1 — اصل contract کہاں مختلف ہے؟

| راستہ | موجودہ قاعدہ | حد |
|---|---|---|
| Spec §19.2.1–3 | frozen scope؛ہر active batch کی count؛book میں غائب دوا کو GINTI | inactive historical batch کی eligibility صاف نہیں |
| `StockTakeView.xaml` Found hint | “A medicine the shop never received…” | historical batches کو مسترد کرنے کا UI دعویٰ،مگر query ایسا نہیں کرتی |
| `StockTakeService` class/AddFound comments | “no batch at all”،“book has never seen” | اصل service predicate اس شرط کو enforce نہیں کرتا |
| `OpenInside` | active product کے active batches،room/category filter؛zero-qty active batch بھی شامل | no-batch product sheet میں نہیں؛inactive batches نہیں؛scope سے باہر دوا بھی نہیں |
| `NotOnSheet` | active product،نام،اس session کی **کسی بھی row** میں product نہ ہو؛limit40 | existing batches،session room/category،session existence/open status کی شرط نہیں |
| `AddFound` | current authorized writer،Found CAS،existing open session،active product؛صرف **NULL-batch row** duplicate refuse | ordinary batch row پہلے sheet پر ہو تب بھی legacy direct call NULL row بنا سکتا ہے؛batch absence/scope check نہیں |
| `FoundEditFingerprint` | same DB/scope/product/session+sheet؛name/active/base-unit/pack/cost/revision + product stock revision/batches | consistent current evidence ضرور،مگر evidence میں existing batch ہونا خود rejection نہیں؛product room/category نہ fingerprint میں،نہ pack revision trigger میں |

**اہم فرق:** picker کے “any sheet row” اور service کے “NULL-batch row” predicates واقعی مختلف ہیں،لیکن عام Desktop picker پہلے سے sheet والی دوا کے لیے token دیتا ہی نہیں۔ اسے ہر Desktop صارف کے لیے پہلے سے موجود100 کو200 بنانے کا براہِ راست راستہ کہنا غلط ہوگا۔ اصل checked Desktop candidate risk الگ ہے: batch **session freeze کے بعد مگر تازہ Found search سے پہلے** آئے تو product ابھی sheet میں نہیں،اور تازہ token اسے قبول کر لیتا ہے۔

## 2 — قابلِ رسائی مثال اور D-120 کی صحیح حد

Synthetic product8 ابتدا میں active ہے مگر batch نہیں؛scope میں دوسری دوا کے active batches سے session کھلتا ہے۔ پھر:

1. session کھلنے کے **بعد** product8 کا10 units کا active batch آتا ہے۔ اسے پرانی frozen sheet میں خودکار نہیں ڈالا جاتا۔
2. اب نئی Found search ہوتی ہے؛product8 ابھی sheet میں نہیں،اس لیے picker اسے معتبر stock-bound Found token کے ساتھ دیتا ہے۔
3. checked AddFound اسی تازہ context پر NULL-batch row،book0 اور تازہ stock_guard لکھتا ہے۔ یہ نیا guard10 موجودہ units کو baseline evidence مانتا ہے،eligibility check نہیں کرتا۔
4. اگر مالک12 کو **پوری دوا کی shelf count** سمجھ کر لکھے تو fresh reviewed Apply token اور unchanged AddFound stock baseline دونوں pass ہو سکتے ہیں۔ Apply پر نئی GINTI batch12 بنتی ہے؛پہلا batch10 الگ رہتا ہے؛active total **22**۔

**مالی خطرہ:** اس تعبیر میں shelf12 کے مقابلے book22 اور frozen variance میں زائد12 units کی قیمت آ سکتی ہے،حالانکہ موجودہ10 کے مقابلے فرق2 ہوتا۔ یہ conditional risk ہے: اگر12 واقعی الگ اضافی غیر درج units ہوں تو22 بذاتِ خود غلط total نہیں؛موجودہ UI/service میں اس فرق کا الگ واضح workflow نہیں۔ Python مثال arithmetic/SQL دکھاتی ہے،live purchase service یا owner کی اصل نیت ثابت نہیں کرتی۔

### D-120/A کو کمزور یا دوبارہ منتخب نہیں کیا

| تبدیلی کا وقت | موجودہ حفاظت/نتیجہ |
|---|---|
| Found search **سے پہلے** نئی batch | تازہ Found fingerprint اس batch کو قبول کرتا ہے؛eligibility gap برقرار |
| Found search کے **بعد،Add سے پہلے** نئی batch | پرانا Found token stale؛Add refuse،synthetic state unchanged |
| Add کے **بعد،Apply سے پہلے** نئی batch | D-120 whole-counted-set preflight refuse؛پوری sheet برقرار |
| دو open sessions میں وہی no-batch دوا | دونوں میں Add ممکن؛پہلے Apply کی stock change پر دوسرے کا D-120 refuse؛multiple sessions بند نہیں کیے |
| active zero-qty batch پہلے سے scope sheet پر | picker سے خارج؛zero book کا مطلب “never received” نہیں |
| product room/category search کے بعد بدلے | موجودہ Found token اسے نہیں دیکھتا؛scoped eligibility مستقل نہیں |
| product pack search کے بعد بدلے | revision/token stale؛Add refuse |

یہ نتائج D-120/A کی failure نہیں بلکہ اس کی مقررہ حد ہیں: Found کا frozen stock baseline **AddFound پر** بنتا ہے،session Open پر اس غائب row کا baseline تھا ہی نہیں۔ حل میں موجودہ10 کو خاموشی سے overwrite/subtract،Count/Refresh سے rebase یا D-120 کے alternative B کی واپسی مجاز نہیں۔

## 3 — legacy public paths: کیا واقعی Desktop bypass ہے؟

- `AppServices` database بناتے ہی `Database.Sessions.Enable()` کرتا ہے؛اس کے بعد disable/reset API نہیں۔ `AuthenticatedSessionService` same-instance proof اور current account/credential stamp مانگتی ہے۔ `SnapshotReadAccess.Require` current active/same-role/module بھی چیک کرتا ہے۔
- Desktop writes اب `OpenChecked`،`AddFoundChecked`،`CountChecked`،`ClearCountChecked`،`ApplyChecked` اور `CancelChecked` استعمال کرتی ہیں۔ Found read اب بھی پرانی `NotOnSheet` list API ہے۔
- `AddFoundChecked` null token **ہر mode میں** refuse کرتا ہے۔ ordinary `AddFound(expected:null)` صرف **sessions-disabled legacy host** میں CAS کے بغیر چل سکتا ہے؛sessions-enabled میں null token refuse۔ Apply/Count/Cancel کے متعلقہ optional-null compatibility rules الگ موجود ہیں۔
- Disabled host میں identity proof نہیں،مگر AddFound کا current stored active/same-role/module read اور open-session/active-product/NULL-duplicate checks پھر بھی موجود ہیں۔ اسے “بغیر کسی authorization کے ہر جگہ کھلا” کہنا درست نہیں۔ یہ hostile in-process code/raw SQL کا security boundary بھی نہیں۔
- Synthetic legacy direct AddFound میں پہلے سے sheet پر product1 کا100-unit ordinary batch ہوتے ہوئے ایک نئی found row100 شامل کرنا اور صرف اسے count کرنا ممکن دکھایا گیا؛SQL Apply کے بعد total200۔ **یہ unversioned disabled-host branch simulation ہے،Desktop exploit یا C# execution نہیں۔**
- Existing public tests میں no-batch GINTI،wrong DB/scope/session،stale token/ABA،current grant/actor،enabled-host null refusal اور deferred-COMMIT cases ملے۔ ان tests کا source ہونا runtime PASS نہیں؛ان میں inactive-history/scope/new-batch-before-search کی مکمل eligibility policy طے نہیں۔

**اگلی implementation کے لیے تجویز:** compatibility signature اور disabled-host null-CAS allowance کو خود سے ختم نہ کریں؛مگر منتخب eligibility rule،open status،active product،scope اور any-sheet duplicate کی business validation **ہر public AddFound route** میں ایک جیسی ہو۔ Enabled-host session/auth checks یا receipts کمزور نہ ہوں۔ Write-time check لازمی؛صرف picker filter کافی نہیں۔

## 4 — picker read failure،scope اور cost

- `NotOnSheet` session وجود/open status نہیں پڑھتا؛missing ID کے لیے بھی products+token بن سکتے ہیں،closed sheet پر بھی unrelated products ملتے ہیں۔ AddFound اس کے بعد missing/closed session refuse کرتا ہے؛اس سے stock write bypass ثابت نہیں۔
- Desktop `SearchFound` verified review مانگتا ہے لیکن `_session.IsOpen` نہیں؛closed receipt/history review کے بعد بھی search path code میں موجود ہے۔ XAML Found controls پر الگ open-state restriction نہیں۔ یہ source reachability ہے،Windows button-click proof نہیں۔
- Validation/auth failure پر empty list،DB failure پر log+empty list؛Desktop دونوں کو **“No other medicine matches that name.”** کہتا ہے۔ یعنی permission/read failure اور genuine zero نتائج ایک جیسے دکھتے ہیں۔ پورے40 candidates میں کسی ایک کی revision evidence غائب ہونے سے بھی پوری list fail-empty ہو سکتی ہے۔
- تجویز: checked coherent read result میں verified empty،failure،session ID/open status واضح؛failure پر candidate tokens invalidate،typed search/count/note محفوظ اور visible English warning۔ stale list کو دوبارہ Add کا baseline نہ سمجھیں؛silent read failure کو successful no-results نہ کہیں۔ Legacy list wrapper compatibility الگ محدود رہے،Desktop result-bearing API استعمال کرے۔
- room/category scope ابھی `OpenInside` میں enforce ہے،Found read/write میں نہیں۔ اگلی اصلاح میں session کا stored scope استعمال ہو،UI کا بعد میں بدلا Open room نہیں؛scope mismatch کو دوسری session/stock transfer میں خاموش تبدیل نہ کیا جائے۔ product scope mutation کے لیے current write-time validation اور متعلقہ intent evidence درکار؛نیا migration/revision model ابھی تجویز کی حد میں ہے۔
- cost read ابھی `CostPolicy` سے mask ہوتا ہے؛raw Found cost صفر/known flag اور margin hidden۔ داخلی AddFound frozen cost اصل product cost سے؛variance اسی frozen cost پر۔ نئی GINTI batch کے cost/retail کا Apply-time product lookup **پرانا الگ رویہ** ہے،اس جائزے میں تبدیل نہیں کیا۔ نئے picker میں hidden cost permission سے product eligibility یا frozen accounting نہ بدلے،نہ مالی data leak ہو۔
- empty-stock/no-active-batch-only shop میں Open ابھی zero frozen rows کی وجہ سے refuse کرتا ہے۔ اسے اس fix میں خود سے empty session کھولنے کی اجازت نہ دیں؛review fixtures میں پہلے سے دوسری دوا کا active stock ہے۔

## 5 — سوال / Question: پرانی inactive batch والی دوا؟

سادہ مطلب: دوا کا پرانا batch record محفوظ ہے مگر `active=0` ہے۔ اسے “کبھی book میں نہیں آئی” کہنا درست نہیں،لیکن موجودہ picker اسے دکھا سکتی ہے۔ **دونوں اختیارات میں** active batch والی،already-on-sheet،inactive product یا selected scope سے باہر دوا کو نئی Found row نہیں ملے گی؛موجودہ stock overwrite یا خاموش rebase نہیں ہوگا۔

### ممکنہ حل / Possible Options

- **A — صرف بالکل بے بیچ دوا (تجویز):** product کے لیے کوئی batch record موجود نہ ہو،حتیٰ کہ پرانا inactive/zero batch بھی نہیں۔ UI کے “never received / no batch at all” مطلب سے میل؛old-history دوا کے لیے نئی Found GINTI نہیں۔ ایسی دوا کی الگ audited reconciliation ضرورت اس حصے میں خود سے ایجاد نہیں ہوگی۔
- **B — پرانے inactive batches والی بھی:** کوئی **active** batch نہ ہو تو پرانی inactive history کے باوجود Found کی اجازت؛UI صاف کہے “no active book batch”،نئی GINTI صرف موجودہ physical active stock کی count ہو۔ پرانی inactive quantities/history نہ بدلیں؛ان کا کوئی مثبت balance ہو تو وہ inactive ہی رہے گا،اسے count میں خودکار جمع/منفی نہ کریں۔ یہ A سے وسیع business eligibility ہے،لہٰذا مالک کی صریح پسند چاہیے۔

**⏳ جواب باقی۔** موجودہ code یا tests کو کسی ایک option کے مطابق نہیں بدلا؛یہ نیا D-121 فیصلہ نہیں۔ ایک ہی سوال کافی ہے؛D-120/A،Focus A یاStartup C دوبارہ نہیں پوچھے جائیں گے۔ جواب اور الگ اگلے حصے کی اجازت سے bounded implementation ہوگی۔

## 6 — اس documentation checkpoint کی جانچ

- **✅143 static checks**؛485 C# grammar files،5048 calls/11155 member references،0 static issues۔ Grammar یا member resolution compilation نہیں۔ `build_rules_matrix.py --check` up to date؛feature completion map نہیں بدلا۔
- **✅3156 native-guide static/data +309 navigation assertions** اور6 roots/96 topics کی native/offline exact source parity؛نئی guide UI کا runtime ثبوت نہیں۔ الگ browser checker `check_guide_book.cjs` شروع نہیں ہوا: Node میں `playwright` module موجود نہیں؛اسے browser PASS نہیں لکھا گیا،اس docs-only review کے لیے dependencies بدلیں نہیں۔
- **✅36 extracted-SQL plans**؛ثبوت والی Markdown سے Python block دوبارہ نکال کر چلایا،وہی output ملا۔ Source SHA اورSQL hashes evidence میں؛scratch fixture کو production/tools میں شامل نہیں کیا۔ نئی source-negative suite نہیں چلائی،کیونکہ تمام production/tool source bytes اصل ہیں؛PT-96 کے50/57 script results تاریخی ہی ہیں۔
- **✅ تحفظ:** PT-96 کے981 tracked paths میں972 بےتبدیلی؛صرف9 موجودہ Markdown میں additive notes اور2 نئی Markdown files۔ تمام175 C# test files،39 migrations،تمام production/tools/runners/assets کے filtered bytes baseline جیسے؛کوئی file حذف نہیں۔ Checklist دوبارہ generate کی مگر دونوں outputs بےتبدیلی؛version/color/suite3905 اصل۔ `git diff --check` صاف۔
- Publication کے لیے اسی branch پر docs commit/push اور actual remote ref/commit/tree/blobs کی الگ جانچ لازم؛chat میں نتیجہ صرف کامیاب verification کے بعد بتایا جائے گا۔ یہ paragraph خود remote verification کا دعویٰ نہیں۔

## 7 — اگلا bounded منصوبہ،اس حصے کی تکمیل نہیں

1. منتخب A/B eligibility کے لیے ایک مشترک Core predicate: session موجود/open،active product،stored room/category match،any-sheet product exclusion اور batch-history شرط۔ coherent picker snapshot اور AddFound write transaction دونوں اسی معنی پر ہوں۔
2. Found token میں scoped context/current revision evidence کی مناسب بندش؛checked read failure الگ،Desktop typed input/status/selection/retained guard محفوظ۔ Found search write نہیں بنے گی۔
3. Additive public tests: valid no-batch،chosen inactive-history policy،active zero/positive،scope،ordinary-sheet duplicate،delivery-before-search اور search→Add / Add→Apply races،two sessions،enabled+disabled compatibility،hidden cost،read failure/closed/missing،rollback/unknown outcomes۔ پرانے tests/39 migrations خاموشی سے تبدیل نہیں ہوں گے؛migration واقعی لازم ہو تو الگ جائزہ/append-only۔
4. اصل C#/Microsoft.Data.Sqlite اور Windows/WPF rerun درکار؛اس sandbox میں SDK نہیں۔ یہ 36 Python plans نہ suite count میں شامل ہیں،نہ C# PASS۔

**باقی:** یہی Found اصلاح/فیصلہ،وسیع StockTake legacy paths،Settings runtime کی باقی حدود،نئی guide UI کی اصل Windows جانچ،حصہ1تا5 کا باقی audit۔ **❌ اس turn میں implementation شروع نہیں؛نہ حصہ6،نہ durable operation identity،نہ installer/live-shop experiment۔** PT-96 implementation مکمل source checkpoint ہے،اسے دوبارہ unfinished implementation نہ لکھیں؛اس کے runtime نتائج الگ باقی ہیں۔
