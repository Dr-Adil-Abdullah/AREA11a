# PT-102 — D-122/A: Apply کے وقت دوا active اور محفوظ دائرے میں ہو

**⏳ v0.156.0 Zinnia — 2026-11-10۔** مالک نے PT-101 کے واضح A/B سوال پر **a یعنی A** منتخب کیا۔ اس حصے میں صرف اسی فیصلے کی محدود source implementation،additive public tests اور متعلقہ رہنمائی شامل ہے؛یہ پوری StockTake یا Windows/WPF کی تکمیل نہیں۔

## 1. کیا نافذ ہوا

- `ApplyInside` کے **پورے counted set** پر پہلے اصل D-120 frozen-stock preflight،پھر اصل D-121 no-batch Found preflight؛اب ان کے بعد نیا پورا `RequireCurrentScope` pass۔ یہ pass پہلی batch/GINTI،movement،session status یا posting audit write،اور counted-zero skip سے **پہلے** ہے۔ پہلی ordinary row درست اور بعد کی row غلط ہو تو پہلی stock write بھی نہیں ہوگی۔
- نئی private assertion اسی write transaction کی پابندی مانگتی ہے۔ Query product کے موجودہ `active=1` کو اسی `sessionId` کے **محفوظ** `stock_takes.room/category_id` سے ملاتی ہے۔ NULL scope dimension wildcard ہے؛non-NULL room وہی `IFNULL(p.room,'')` equality،category وہی exact ID۔ موجودہ UI selector،Products کی tag/child search یا نیا فرضی scope استعمال نہیں ہوا۔
- شرط **ہر counted ordinary اور Found row** پر ہے؛`counted_qty_base IS NOT NULL` کے اصل selection کی وجہ سے **counted zero بھی** لازماً جانچا جاتا ہے۔ Uncounted row ابھی بھی skip ہے،خود zero یا پورے کاروبار کی lock نہیں۔
- invalid membership پر English friendly error: دوا inactive یا session کے room/category سے باہر ہے،“Nothing was applied”،پرانی sheet رکھیں،Cancel،“NEW session” اور physical recount۔ موجودہ observed transaction catch/rollback پر known refusal کی `NoCommitConfirmed=true` semantics اصل ہیں۔ کسی UI callback،typed note/count یا selection کو service خود صاف نہیں کرتی؛Desktop code نہیں بدلا۔
- checked Desktop Apply اور sessions-disabled legacy unversioned Apply اسی shared path سے گزرتے ہیں۔ Sessions-enabled proof/current Owner/permissions،same-DB intent CAS،exact stored receipt،retained Desktop guard اور unknown-COMMIT classification اصل ہیں۔ یہ legacy کے ہر دوسرے writer کی certification نہیں۔

## 2. کیا نہیں بدلا

- D-120/A اور D-121/A کی ترتیب/guards،فروزن book/cost،Count/Clear،AddFound/Open eligibility،Count conversion/whole policy،Apply کے stock/financial formulas اور SQL بےتبدیلی۔ کوئی rebaseline،نئی migration،business row deletion یا automatic repair نہیں۔
- تازہ Refresh **غلط current membership کو جائز نہیں بناتا**۔ صرف productactive change پر پرانا CAS پہلے refuse کرسکتا ہے؛fresh CAS کے بعد بھی نئی business assertion لازم ہے۔ room/category fingerprint میں شامل نہیں کیے،کیونکہ current write-Tx assertion ان کی Apply-time eligibility خود جانچتی ہے۔
- یہ **موجودہ state** کی شرط ہے،ہر درمیان کی classification تبدیلی کا دائمی ثبوت نہیں۔ Product room/category/active دوبارہ درست ہوں تو تازہ review اور باقی D-120/D-121 checks پاس کرنے پر Apply ہوسکتا ہے؛نہ سابقہ stock change معاف ہوتی ہے،نہ پرانی stock baseline تازہ ہوتی ہے۔ مصنوعی طور پر product واپس بدل کر Apply کرنا تجویز نہیں؛محفوظ مشتبہ-sheet راستہ Cancel/new/physical recount ہے۔
- پہلے سے Applied sheet پر product بعد میں inactive یا باہر جائے تو readable history/receipt کو retroactively reject،NULL Found batch_id backfill یا totals rewrite نہیں کیا۔ Open-status/once-only check پہلے ہے۔
- category/room catalogue active flags،category trees/tags،raw SQL corruption/deleted-product forensic guarantees،durable operation identity اور installer اس حصے میں شامل نہیں۔

## 3. ⏳ نئے public C# tests

`StockTakeScopeApplyTests.cs` کے **36 additive cases**؛اصل **177 C# test files اور39 migrations** محفوظ۔ پوری **4007 suite اور نئے36 cases UNRUN**؛sandbox میں .NET SDK/Windows نہیں۔ Tests صرف public service/Database APIs سے synthetic fixture بناتے ہیں،internal helper/reflection یا copied production Apply subject نہیں۔

- Ordinary/Found × room/category/inactive × positive/zero: fresh checked اور disabled-host legacy دونوں پر exact no-write state۔
- پرانے token پر room/category کی نئی refusal اور productactive کی پرانی CAS priority؛authenticated Owner کے تازہ review پر بھی refusal۔
- uncounted invalid row unchanged/skipped؛NULL room یا category wildcard کی درست acceptance؛membership restore+fresh review control۔
- پہلی ordinary update پر trap کے ساتھ بعد کی invalid Found row پوری Apply کو پہلے روک دے؛inactive row review میں رہے مگر CountEdit نہ بنے؛Clear/recount scope کو نہ دھوئے۔
- membership درست ہونے کے باوجود بدلی quantity کا D-120 refusal؛valid BEFORE/AFTER statement-fault rollback/same-review retry؛deferred COMMIT unknown؛product کے بعد میں باہر جانے پر Applied history readable۔

## 4. محدود executable ثبوت — اصل runtime کے متبادل نہیں

- نیا static/source-order gate پورے counted-set current predicate،D-120/D-121 کے بعد مگر تمام writes/zero skip سے پہلے placement،public routes اور36 case shapes کو دیکھتا ہے۔ یہ compilation نہیں۔
- `tools/check_stocktake_scope_apply_source_negative.py`: **23 lexical mutations reject**،جیسے active/scope شرط یا call ہٹانا،صرف positive/Found rows پر چلانا،غلط comparison اور preflight کو posting timestamp کے بعد کرنا۔ ہر mutation کے بعد source عین بحال۔
- `tools/check_stocktake_scope_apply_sqlite.py`: **39 اصل migrations،166 synthetic SQL plans** یعنی83 فی WAL/DELETE۔ ان میں96 سابقہ lifecycle matrix cases اب نئی policy کے تحت؛مزید countedzero/uncounted،NULL dimensions،current-state restore،mixed whole-set first-write trap،throwing scope-read،statement rollback/retry اور deferred COMMIT controls۔ اصل source سے scope/count/stock/intent/posting SQL extract ہوتا ہے؛Python اپنا auth assumption،JSON encoding،guard comparison،integer-only math اور transaction orchestration چلاتا ہے۔ **C#/Microsoft.Data.Sqlite/receipts/WPF نہیں۔**
- PT-100 کا موجودہ runnable `check_stocktake_found_apply_sqlite.py` بھی نئی extracted scope assertion چلاتا ہے؛اس کے56 plans میں old out-of-scope/inactive controls اب no-write refusal ہیں۔ تاریخی PT-101/99 evidence اپنی سابقہ source SHA کے ساتھ تاریخی ہی ہے،اسے نئے code کا PASS نہیں بنایا۔

### ✅ آخری محدود جانچ اور تحفظ

- **146 static checks PASS**؛488 C# grammar files،5068 calls/11292 member references،0 static issues۔ یہ .NET compilation نہیں۔
- تمام **53 source-negative scripts اور60 SQLite scripts PASS**؛ہر script کےبعد تمام C# source اور checker کے SHA256 عین بحال۔ نئے23 mutations/166 plans ان میں شامل ہیں؛انہیں C# suite کی execution نہیں کہا۔
- **3162 native-guide static/data +309 navigation assertions PASS**؛6 sections/96 topics اصل۔ Authored guide **R6/2026-11-10** سے nativeJSON/offlinebook دوبارہ بنے؛legacy Urdu MD/HTML lesson بھی ہم آہنگ۔ یہ browser/WPF appearance،double-click یا focus execution کا ثبوت نہیں۔
- **تحفظ:** PT-101 کے995 tracked paths میں **965 بےتبدیلی،30 متعلقہ existing paths،4 نئے paths**۔ کوئی delete/rename نہیں۔ تمام177پرانے C# test files اور39 migrations filtered bytes میں اصل؛نئے36 cases الگ file میں۔
- Service میں صرف shared whole-set call اور private current-membership assertion کی **دو additions**؛ان کو نکالنے پر پوری PT-101 service عین بحال۔ اس لیے تمام پرانی stock/financial math،posting SQL،authorization/intent/receipt/readers/Count/Clear/Cancel متن اصل۔ پرانے source gates بھی byte-for-byte اصل،نیا gate additive۔ Desktop View/ViewModel posting code نہیں بدلا۔
- D-122 کی **ایک** نئی canonical entry اور anchor،باقی تمام پرانے decision headings اصل؛index میں122 decisions اور نئی entry کا link۔ پرانے تاریخی فیصلے یا ان کے متن حذف نہیں کیے۔
- BuildInfo/sharedprops/theme/icon/launchers/test expectation/release row ایک version **v0.156.0 Zinnia /4007** پر؛brand `#69536D`،dark `#4B3B4E`،soft `#F6F1F7`۔ Featureboard کے57 statuses سب partial اصل،completion count نہیں بڑھایا؛checklist regenerated،rules matrix up-to-date،`git diff --check` صاف۔
- اسی branch پر commit/push اور actual remote ref/commit/tree/blobs کی آزاد جانچ کے بعد publication کی chat تصدیق؛یہ پیرا بذات خود remote proof نہیں۔

## 5. اصل Windows پر ابھی مطلوب

1. v0.156.0 build/4007 suite،نئے36 tests اوراصل Microsoft.Data.Sqlite transaction/fault classification۔ مالک کا v0.138.0 **3418 PASS** ثابت تاریخی نتیجہ ہے،نئی suite کا نتیجہ نہیں؛پرانے30 warnings unresolved الگ ہیں۔
2. محفوظ synthetic test copy میں changed room/category/inactive کے بعد fresh/old review،zero/uncounted،دو counters،mixed sheet پر کوئی partial stock write نہ ہونا؛live-shop experiments نہیں۔
3. refused Apply کے بعد typed input/selection/note برقرار،normal review/Cancel-new-recount؛unknown COMMIT یا saved-receipt callback failure پر retained guard اور history،نہ خودکار retry۔ Source/Python کو WPF callback/focus proof نہ کہیں۔

## 6. گزشتہ تین checkpoints اور اگلا محدود حصہ

- **PT-100:** پرانی counted Found row پر کسی بھی batch record کی whole-set Apply assertion؛28 نئے C# cases UNRUN۔
- **PT-101:** صرف scope/active lifecycle review؛96 current/historical SQL plans اور ایک نیا policy سوال،کوئی code change نہیں۔
- **PT-102:** مالک کا D-122/A جواب،اب current counted membership کی bounded implementation؛36 نئے C# cases UNRUN۔ ان تینوں سے پوری StockTake/Windows مکمل نہیں۔

اگلی اجازت پر صرف **StockTake کے باقی public sheet/history read اور refusal/reset راستوں کا bounded review**؛کیا failed read verified empty بنتی ہے،closed history یا محفوظ input پر کیا اثر ہے،اور پہلے سے checked Desktop راستہ حقیقتاً کون سا ہے۔ D-120/A،D-121/A یاD-122/A دوبارہ نہیں پوچھنے؛نئی policy یا code خود سے نہیں بدلنا۔ باقی1تا5/Settings-BackupSync/guideUI کی عملی تصدیق کھلی؛❌حصہ6/durable identity/installer شروع نہیں۔
