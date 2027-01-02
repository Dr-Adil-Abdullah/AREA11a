# Delete All Data — handover اور review prompt — 2026-12-18

> یہ documentation-only handover ہے۔ اس سے code، real shop data، original ProgramData، test یا main merge authorize نہیں ہوتا۔ Code صرف owner کے واضح “شروع کرو” کے بعد لکھا جائے؛ tests صرف dummy data اور الگ test copy پر ہوں۔

## مکمل گفتگو

نیچے owner کے موجودہ پیغام کی verbatim کاپی ہے۔ اسی کی ایک اور محفوظ کاپی `docs/OWNER-DELETE-ALL-DATA-REVIEW-2026-12-18.md` میں ہے۔

---

یہ ایک handover اور review prompt ہے۔

پہلے اس پوری بات کو project کی docs اور handover file میں save کرو۔

ابھی code نہ لکھو۔

پہلے ہماری بات کا موازنہ کرو اور بتاؤ کہ اس میں کوئی اصل نقص

یا اس سے بہتر حل ہے یا نہیں۔

اگر کوئی بہتر حل نہیں ہے تو صاف کہہ دو کہ یہ plan ٹھیک ہے۔

زبردستی کوئی نہ کوئی نقص یا بہتری نکالنا ضروری نہیں۔

اصل موضوع:

Settings میں Delete All Data کا نظام بنانا ہے۔

Delete سے پہلے مکمل backup لازم ہوگا۔

پھر owner کو ایک جملہ type کرنا ہوگا اور اپنا password ڈالنا ہوگا۔

اس کے بعد app کا سارا data delete ہو جائے گا

اور app بالکل نئی install جیسی ہو جائے گی۔

پیچھے صرف باہر save کیا ہوا backup بچے گا۔

پہلے agent نے یہ سوال پوچھے تھے:

1. Owner account اور password بھی delete ہوں یا نہیں؟

2. Delete کے بعد پہلی setup screen آئے گی یا نہیں؟

3. Backup میں کیا کیا آئے گا؟ Cache اور logs بھی یا نہیں؟

4. Backup کی شکل کیا ہوگی؟ Zip، manifest، checksum؟

   Restore کا الگ feature چاہیے یا نہیں؟

5. Type کرنے والا جملہ بالکل کیا ہوگا؟ Case-sensitive ہوگا؟

6. Password کون ڈالے گا؟ Manager یا staff کا کوئی راستہ ہوگا؟

7. Database، تصویریں، رسیدیں، logs اور settings کہاں پڑے ہیں؟

8. Backup کہاں save ہو سکے گا؟

9. ایک سے زیادہ shop، branch یا owner ہیں یا نہیں؟

10. Backup restore کی آزمائش کہاں اور کیسے ہوگی؟

Owner کے جواب یہ ہیں:

1. صرف main owner delete کر سکے گا۔

Main owner ایک ہی ہوتا ہے۔

Delete کا option صرف main owner کے account میں آئے گا۔

دوسرے owner، manager یا staff delete نہیں کر سکیں گے۔

2. Main owner login کرتے وقت اپنا نام نہیں لکھتا،

صرف password ڈالتا ہے۔

Delete کے وقت بھی صرف main owner کا password لگے گا،

نام لکھنے کی ضرورت نہیں ہوگی۔

اگر دوسرے owner ہوں تو انہیں اپنا نام لکھنا پڑتا ہے،

مگر delete کا حق انہیں بھی نہیں ہوگا۔

3. Delete کے بعد app بالکل نئی جیسی ہو جائے گی۔

جیسے پہلی دفعہ app install کرتے ہیں اور کوئی data نہیں ہوتا،

ایک default password آتا ہے،

اس سے owner login ہو جاتا ہے

اور بعد میں اندر سے password بدل سکتا ہے۔

وہی نظام delete کے بعد بھی ہوگا۔

یعنی پرانا owner account اور پرانا password بھی delete ہوگا۔

4. App میں دو الگ چیزیں ہیں، ان کو گڈمڈ نہ کرنا:

ایک Import/Export ہے۔

اس سے product import/export ہو سکتے ہیں،

ان کی تصویریں، stock، batch number اور خانوں کے number سمیت۔

Customer، supplier اور doctor بھی import/export ہو سکتے ہیں۔

دوسری چیز Backup ہے۔

Backup کا مطلب ہے پوری app کا backup۔

تمام product، تمام stock، customer، supplier، doctor،

staff کے account اور password، history، black box،

settings، تصویریں، رسیدیں، ہر چیز۔

خواہ backup file ایک GB کی بنے، دو GB کی یا دس GB کی،

جو کچھ اب تک ہوا ہے وہ سب backup میں آئے گا۔

5. Backup اس شکل میں ہو کہ دوبارہ app کے اندر کھل سکے۔

Owner کسی بھی computer پر یہی program کھولے،

backup file چنے، Restore پر click کرے

اور سارا data خود بخود اپنی جگہ پر آ جائے۔

Owner کو پہلے file extract نہ کرنی پڑے

اور نہ ہی الگ الگ چیزیں خود رکھنی پڑیں۔

اندر کی شکل zip ہو یا کچھ اور، یہ agent کا فیصلہ ہے،

مگر owner کے لیے restore ایک click کا کام ہو۔

6. Type کرنے والا جملہ ایسا ہو جس میں کچھ حرف بڑے

اور کچھ چھوٹے ہوں، تاکہ آدمی دھیان سے type کرے۔

مثال کے طور پر ALL پورا بڑا ہو۔

اس پر طے شدہ جملہ یہ رکھا گیا ہے:

Delete ALL Data

یہ بالکل اسی طرح type ہوگا، بڑے چھوٹے حرف سمیت۔

7. Backup computer میں کہیں بھی save ہو سکے،

Desktop پر، Documents میں یا جہاں owner چاہے۔

اصل شرط یہ ہے کہ backup بننا لازم ہے،

بغیر backup کے delete نہیں ہوگا۔

8. Backup کی آزمائش فی الحال testing mode میں ہوگی۔

Dummy data ڈال کر پہلے backup بنایا جائے گا،

پھر delete کر کے دیکھا جائے گا،

پھر اسی backup سے restore کر کے چیک کیا جائے گا

کہ سارا data واپس آیا یا نہیں۔

پہلے agent نے یہ بہتریاں بتائی تھیں:

- Delete All Data صرف main owner کو نظر آئے۔

- Popup میں warning کے ساتھ گنتی بھی نظر آئے:

  کتنے product، customer، supplier، sales اور purchases ہیں۔

- Backup لازم ہو اور app کے data folder میں save نہ ہو۔

- Backup بننے کے بعد app اسے verify کرے:

  file موجود ہے، size ٹھیک ہے، اندر کا data پڑھا جا سکتا ہے۔

- ہو سکے تو backup کا test restore الگ جگہ پر بھی ہو۔

  وہ fail ہو تو delete آگے نہ بڑھے۔

- جملہ type کرتے وقت copy paste بند ہو۔

- غلط جملہ یا غلط password ہو تو Delete والا button نہ چلے۔

- آخری button سرخ ہو اور اس پر Delete Everything لکھا ہو۔

- Delete سے پہلے آخری خلاصہ نظر آئے:

  کتنا data ہے اور backup کہاں save ہوا ہے۔

- Delete محفوظ طریقے سے ہو۔

  بیچ میں بجلی چلی جائے یا app بند ہو جائے

  تو app آدھی delete شدہ حالت میں نہ پھنسے۔

  دوبارہ کھلنے پر یا reset مکمل ہو

  یا صاف لکھا آئے کہ کیا ہوا۔

- App uninstall نہ ہو۔

  Delete کے بعد app بند ہو کر دوبارہ کھلے

  اور پہلی setup والی screen آئے۔

- چاہیں تو backup کے ساتھ ایک چھوٹی سی رسید بھی save ہو سکتی ہے

  جس میں لکھا ہو کہ delete کب ہوا اور backup کہاں ہے۔

  اس پر owner کا فیصلہ ابھی نہیں آیا۔

دوسرے مشیر کو یہ باتیں پسند آئیں:

- Backup لازم رکھنا، بغیر backup delete نہ ہونا۔

- جملہ type کروانا اور پھر owner password لینا۔

- صرف main owner کو delete کا حق دینا۔

- Import/Export اور مکمل Backup کا فرق صاف رکھنا۔

- Backup میں history اور black box سمیت ہر چیز رکھنا۔

- Restore کا ایک click میں ہونا، extract نہ کروانا۔

- Delete کے بعد app کا بالکل نئی جیسی ہو جانا۔

دوسرے مشیر کو یہ باتیں پسند نہیں آئیں یا ان پر فکر ہے:

- Delete کے بعد default password آنا خطرناک ہو سکتا ہے۔

  اگر default password سب کو پتہ ہو تو کوئی بھی owner بن کر

  app کھول سکتا ہے۔

  بہتر ہے کہ پہلی دفعہ login ہوتے ہی

  نیا password رکھنا لازم ہو جائے۔

  Owner نے کہا ہے کہ پہلی install والا ہی نظام ہو،

  اس لیے اس نکتے کو خاص طور پر دیکھو۔

- Backup computer میں کہیں بھی save ہونے کا مطلب

  یہ نہیں ہونا چاہیے کہ وہ app کے اپنے data folder میں save ہو۔

  وہاں save ہوا تو delete کے ساتھ وہ بھی اڑ جائے گا۔

  اس لیے app کے folder کے اندر backup روکنا چاہیے۔

- Backup میں staff کے password اور black box سمیت سب کچھ ہوگا،

  اس لیے backup file بہت حساس ہوگی۔

  جس کے ہاتھ یہ file لگ گئی وہ پوری دکان کا data

  کسی اور computer پر کھول سکتا ہے۔

  Password اصل شکل میں file میں نہ ہوں۔

  Backup کو محفوظ رکھنے کا کوئی طریقہ ہونا چاہیے یا نہیں،

  اس پر بھی غور کرو۔

- Backup بہت بڑا ہو سکتا ہے۔

  اس لیے backup شروع کرنے سے پہلے دیکھنا چاہیے

  کہ چنی ہوئی جگہ پر اتنی خالی جگہ ہے یا نہیں۔

  آدھا backup بن کر رہ جائے تو delete نہیں ہونا چاہیے۔

- Cache عارضی چیز ہے۔

  اسے backup میں رکھنے کی ضرورت نہیں،

  مگر delete میں وہ صاف ضرور ہو۔

  History اور black box backup میں ضرور آئیں۔

  اس فرق کو صاف رکھو۔

- آزمائش dummy data پر ہو، اصل دکان کے data پر نہیں۔

  Testing mode کا مطلب یہی سمجھا گیا ہے۔

Owner کے کام کرنے کا انداز یہ ہے، تاکہ تم اسے سمجھ سکو:

اس کی خوبی یہ ہے کہ وہ اصل دکان کے استعمال سے سوچتا ہے۔

اسے پتہ ہے کہ غلطی سے delete ہو جائے تو کتنا نقصان ہوگا،

اسی لیے اس نے backup لازم رکھا، جملہ type کروایا

اور صرف main owner کو حق دیا۔

وہ Import/Export اور مکمل Backup کا فرق بھی صاف سمجھتا ہے۔

وہ سیدھا جواب دیتا ہے اور بات کو گھماتا نہیں۔

وہ جگہیں جہاں agent کو خاص دھیان دینا ہے:

Owner کبھی کہہ دیتا ہے سب کچھ ہو، کہیں بھی ہو۔

اس سے اصل حد واضح نہیں ہوتی،

جیسے backup app کے folder میں بھی ہو سکتا ہے یا نہیں۔

Agent کو ایسی جگہ خود محفوظ حد لگانی چاہیے

اور owner کو بتا کر منظوری لینی چاہیے۔

Default password اور backup file کی حفاظت جیسے خطروں پر

owner کا دھیان کم جاتا ہے،

یہ دیکھنا agent کا کام ہے۔

Owner کو سادہ اردو میں سمجھانا پڑتا ہے،

مشکل technical لفظوں سے بات واضح نہیں ہوتی۔

Screen پر لکھائی English میں ہوگی۔

اب تمہارا کام یہ ہے:

ہماری اس پوری بات کا موازنہ کرو۔

پہلے agent کے سوال، owner کے جواب

اور دوسرے مشیر کی بہتریاں اور فکر، تینوں کو سامنے رکھو۔

پھر سادہ اردو میں یہ بتاؤ:

1. کیا یہ plan ٹھیک ہے یا اس میں کوئی اصل نقص ہے؟

2. اگر نقص ہے تو وہ کیا ہے، اس سے کیا خرابی ہو سکتی ہے،

   اور اس سے بہتر حل کیا ہے؟

3. Owner کے کون سے فیصلے ایسے ہیں جو بدلنے نہیں چاہئیں؟

4. ابھی کون سے سوال واقعی باقی ہیں؟

   صرف وہی پوچھو جن کے بغیر کام آگے نہیں بڑھ سکتا۔

5. آخر میں حتمی plan اور screen کی شکل بتاؤ۔

اگر کوئی اصل نقص یا بہتر حل نظر نہ آئے

تو صاف کہہ دو کہ یہ سب بہت بہتر اور ٹھیک ہے۔

ضروری نہیں کہ ہر حال میں کوئی نہ کوئی حل ڈھونڈا جائے۔

ابھی code نہ لکھو۔

Code تب لکھنا جب owner صاف کہے شروع کرو۔

Test صرف dummy data اور الگ آزمائشی copy پر ہوگا۔

اصل shop data اور اصل ProgramData کو ہاتھ نہ لگانا۔

---

## اگلے agent کے لیے ہدایات

1. پہلے agent کے 10 سوالات، owner کے جوابات، دوسرے مشیر کی بہتریاں اور خدشات تینوں کو الگ رکھ کر compare کریں۔
2. Owner requirement، assistant suggestion اور موجودہ implementation/spec کو گڈمڈ نہ کریں۔ Exact wording جہاں دی گئی ہے وہی استعمال کریں؛ جن باتوں پر owner نے فیصلہ نہیں کیا انہیں decision نہ سمجھیں۔
3. اگر actual defect یا بہتر solution ملے تو اس کا نقصان اور safer alternative سادہ Urdu میں بتائیں۔ Owner کے decision کو silently تبدیل نہ کریں؛ security/scope change کے لیے approval لیں۔
4. اگر کوئی actual defect یا بہتر solution نہ ملے تو زبردستی کچھ نہ ایجاد کریں؛ واضح لکھیں: “یہ سب بہت بہتر اور ٹھیک ہے।”
5. صرف blocking questions پوچھی جائیں۔ Exact confirmation phrase اب `Delete ALL Data` اور case-sensitive ہے؛ اسے دوبارہ question نہ بنائیں۔ Default password value اور backup format کو guess نہ کریں۔
6. Backup location، backup password/credential handling، default-password reset security اور crash-safe reset کو موجودہ spec/source کے ساتھ compare کریں، لیکن کوئی code change نہ کریں۔
7. Real shop data اور original ProgramData کو touch نہ کریں۔ Test صرف synthetic dummy data اور truly separate test copy پر ہو۔
8. Screen text English میں اور owner کو explanation simple Urdu میں دیں۔

---

# Delete All Data — review result — 2026-12-18

> Documentation/review only۔ اس سے code، real shop data، original ProgramData، test یا main merge authorize نہیں ہوتا۔

## 1. مجموعی فیصلہ

بنیادی plan درست اور owner کے استعمال کے مطابق ہے: mandatory backup، main-owner-only delete، exact typed confirmation، fresh-install state اور in-app restore کی سمت اچھی ہے۔ لیکن اس وقت اسے implementation-ready نہیں کہنا چاہیے۔ موجودہ project specification کے ساتھ کچھ اصل conflicts اور security gaps ہیں:

1. مکمل data/reset اور موجودہ immutable black-box/audit rule کا تصادم۔
2. reset کے بعد known default password کا security gap۔
3. backup میں accounts/credentials اور backup file کی حفاظت کی وضاحت۔
4. backup کی “کہیں بھی” location اور app کے اندر backup نہ ہونے کی حد۔
5. database، photos، receipts، logs اور settings کے ساتھ crash-safe reset کا mechanism۔

ان points کے بغیر code شروع نہیں ہونا چاہیے۔ باقی بیشتر safeguards پہلے agent نے اچھی طرح بتائی ہیں؛ انہیں owner کے decision کے طور پر بدلنے کی ضرورت نہیں۔

## 2. پہلے agent، owner اور دوسرے مشیر کا موازنہ

### اجازت اور login

- Owner: صرف main owner delete کرے گا؛ دیگر owner، manager اور staff نہیں۔ Main owner login/delete میں name نہیں لکھے گا، صرف password دے گا؛ دوسرے owners name لکھیں گے مگر delete نہیں کر سکیں گے۔
- Advisor: delete option صرف main owner کو نظر آئے اور warning کے ساتھ counts دکھیں۔
- جائزہ: دونوں aligned ہیں۔ Button چھپانا کافی نہیں؛ service/operation level پر بھی main-owner authorization check ہونا چاہیے۔ Exact phrase اب طے ہے: **`Delete ALL Data`**, case-sensitive۔ Copy/paste بند کرنا safety improvement ہو سکتا ہے، مگر owner کی نئی requirement نہیں۔

### Backup اور restore

- Owner: Import/Export اور full Backup الگ ہیں۔ Full backup میں products، stock، customers، suppliers، doctors، staff accounts/passwords، history، black box، settings، photos، receipts اور app کی ہر چیز شامل ہونی چاہیے؛ 1/2/10 GB بھی ہو سکتی ہے۔ Restore app کے اندر file چن کر ایک click میں ہو، manual extraction نہیں۔
- Advisor: backup لازمی، external location، free-space check، file/content verification، isolated test restore، partial backup fail ہونے پر delete نہیں۔
- جائزہ: principles aligned ہیں۔ Format agent کا فیصلہ ہے؛ project میں پہلے سے encrypted-backup design موجود ہے تو اسے reuse/verify کیا جائے، نیا غیر ضروری format نہ بنایا جائے۔ “Staff password” کا مطلب plaintext password ہرگز نہیں؛ account records اور protected password hashes کا معاملہ الگ واضح کرنا ہے۔

### Fresh state اور confirmation

- Owner: delete کے بعد app پہلی install جیسا ہوگا؛ پرانا owner account/password deleted ہوگا؛ default owner login اور بعد میں password change کا وہی نظام ہوگا۔
- Advisor: red **Delete Everything** button، final counts/backup path، wrong phrase/password پر button disabled، app uninstall نہیں اور restart کے بعد first setup screen۔
- جائزہ: UX اور safety steps درست ہیں۔ Default password کی security guard اس plan میں واضح نہیں؛ existing first-run password-change rule کے ساتھ reconcile کرنا ضروری ہے۔

### Location، scope اور testing

- Owner: backup computer میں کہیں بھی، Desktop/Documents/جہاں چاہے؛ بغیر backup delete نہیں۔
- Advisor: app کے data folder میں backup نہ ہو؛ cache backup میں لازم نہیں مگر delete میں clean ہو؛ history/black box backup میں ضرور ہوں؛ testing dummy data پر۔
- جائزہ: “کہیں بھی” میں app folder کا exclusion owner کو بتاکر approve کرنا ہوگا، کیونکہ اندر backup reset کے ساتھ ختم ہو سکتا ہے۔ Multiple shops/branches/shared database کا scope owner نے clear نہیں کیا۔ Testing کی حد درست اور لازم ہے۔

## 3. اصل نقص، نقصان اور بہتر حل

### A. Immutable black box بمقابلہ full deletion

موجودہ `docs/AREA11-MASTER-SPEC.md` کے Section 13 کے مطابق black-box audit کو delete/edit نہیں کیا جا سکتا۔ Owner اب full backup میں history/black box مانگتا ہے اور delete کے بعد app کو خالی/new حالت میں لانا چاہتا ہے۔ اگر live black box delete کیا تو existing rule ٹوٹے گی؛ اگر رکھا تو “no data/fresh install” کا مطلب واضح نہیں رہے گا۔

**بہتر حل:** owner کو explicit decision دینا ہوگا کہ reset ایک نئے shop/database identity بناتا ہے اور پرانا black box صرف encrypted external backup میں محفوظ رہے گا، یا live black box کو preserve کیا جائے گا (اس صورت میں full wipe نہیں ہوگا)۔ Silent choice نہ کریں۔

### B. Default password

Known default password کے ساتھ normal login کھلا رہنے سے کوئی بھی شخص owner بن کر app کھول سکتا ہے، خصوصاً backup میں پرانے accounts بھی موجود ہوں تو خطرہ بڑھتا ہے۔

**بہتر حل:** fresh-install screen اور default-password recovery flow برقرار رکھیں، مگر پہلے normal login پر نیا password دینا لازمی کریں یا default password ایک بار استعمال ہونے والا/ایک time guard ہو۔ Existing spec میں default password کو day one change کرنے کا rule پہلے سے موجود ہے؛ اسے reset flow سے جوڑیں۔ Owner نے “بعد میں change” کہا ہے، اس لیے forced-change safety change اس کی approval کے ساتھ ہو۔

### C. Backup confidentiality

Staff/owner accounts اور passwords backup میں ہوں تو file بہت حساس ہے۔ Plaintext passwords file میں رکھنا بڑا defect ہوگا؛ encrypted file کے بغیر whole shop data اور credentials leak ہو سکتے ہیں۔ Restore کرنے پر پرانے accounts بھی واپس آ سکتے ہیں۔

**بہتر حل:** plaintext passwords کبھی backup/log/manifest میں نہ ہوں۔ Full account restore درکار ہو تو salted password hashes کو protected backup میں include کیا جا سکتا ہے۔ پوری backup کو separate strong backup password سے encrypt کریں، restore/new PC پر original backup password درکار ہو، اور secret log/telemetry/manifest میں نہ جائے۔ Project کی encrypted-backup documentation کو basis بنا کر verify کریں؛ runtime/new-PC certification فرض نہ کریں۔

### D. Backup location

App کے data folder/ProgramData کے اندر backup save ہونے سے reset اسے بھی delete کر سکتا ہے، جو mandatory external backup کے مقصد کے خلاف ہے۔

**بہتر حل:** owner کو بتا کر approval لیں کہ “کہیں بھی” میں app install/data/ProgramData شامل نہیں۔ External destination enforce کریں، exact path دکھائیں اور delete کے بعد file دوبارہ verify کریں۔

### E. Crash-safe deletion

Database کے ساتھ photos، receipts، logs اور settings بھی ہیں۔ صرف SQLite transaction کافی نہیں؛ power loss/app close کے درمیان files اور database mismatch ہو سکتا ہے۔

**بہتر حل:** staged reset، recovery journal/state اور startup recovery ہو۔ یا تو reset مکمل ہو یا صاف rollback/error ہو؛ کبھی half-deleted state نہ رہے۔ External backup کو reset کبھی نہ چھوئے۔

## 4. Owner کے فیصلے جو نہیں بدلنے چاہئیں

- Delete کا حق صرف main/default owner کو؛ دیگر owner، manager اور staff کو نہیں۔
- Main owner login/delete میں name نہیں، صرف password؛ دوسرے owners name لکھیں مگر delete نہ کر سکیں۔
- Confirmation exact **`Delete ALL Data`**, case-sensitive؛ main owner password بھی لازم۔
- Delete سے پہلے complete backup لازمی؛ بغیر verified backup delete نہیں۔
- Import/Export اور full Backup الگ رہیں؛ full backup میں business data، history، black box، settings، photos اور receipts شامل ہوں۔
- Delete کے بعد app fresh-install جیسا اور old owner account/password ہٹا ہوا۔ App uninstall نہ کرنے اور restart کے بعد first setup screen کی بات advisor کی تجویز ہے؛ اسے final plan میں proposed رکھا گیا ہے، owner کا الگ explicit approval نہ سمجھیں۔
- Restore app کے اندر direct, one-click، another computer پر بھی، manual extraction کے بغیر؛ internal format agent کا فیصلہ۔
- Testing صرف dummy data اور truly separate test copy پر؛ real shop data/original ProgramData touch نہیں۔
- Optional delete receipt ابھی owner decision کے بغیر شامل نہ کریں۔

## 5. باقی صرف blocking سوالات

1. موجودہ immutable black box/history reset میں کیا ہوگا: live app سے نیا audit trail شروع ہوگا اور پرانا صرف backup میں رہے گا، یا live black box برقرار رہے گا؟
2. Reset کے بعد پہلے login پر نیا password لازم کیا جائے، یا owner کا “بعد میں change” والا flow ہی رہے گا؟ Security guard کی approval چاہیے۔
3. Backup میں owner/staff account records اور password hashes شامل ہوں اور restore پر پرانے accounts واپس آئیں؛ کیا separate backup password/encryption اس طرح approve ہے؟ Plaintext passwords نہیں ہوں گے۔
4. Delete All Data صرف ایک shop/data root کے لیے ہے یا multiple shops/branches/shared database بھی شامل ہوگی؟
5. “Backup کہیں بھی” میں app install/data/ProgramData کو خارج کرنا approve ہے؟

Cache/logs کی detailed list کو final backup manifest میں واضح کیا جائے؛ safe default یہ ہے کہ temporary cache exclude، persistent history/black box/required logs include، اور cache delete میں clean ہو۔ اگر owner “everything” literal رکھنا چاہے تو یہ بھی approval point بنے گا؛ اسے silently نہ بدلنا۔

## 6. حتمی proposed plan (approval کے بعد)

1. Settings → **Delete All Data** صرف main owner کو؛ operation level permission check بھی ہو۔
2. Shop work روکیں/معاونت سے consistent snapshot بنائیں؛ products، customers، suppliers، sales اور purchases کی counts دکھائیں۔
3. External backup location چنیں؛ app folder/ProgramData reject کریں؛ free space چیک کریں۔
4. Complete backup بنائیں؛ database، photos، receipts، history/black box، settings اور required persistent records شامل ہوں۔ Approved cache exclusion اور credential handling manifest میں واضح ہوں۔
5. Backup file atomic طور پر publish ہو؛ file، size، decryption/readability، checksum/authentication اور isolated test restore verify ہوں۔ Fail ہو تو delete نہیں ہوگا۔
6. Final summary: counts اور exact backup path۔ Owner exact **`Delete ALL Data`** اور اپنا password ڈالے؛ wrong value پر **Delete Everything** disabled رہے۔ Copy/paste safety restriction optional safety improvement ہو سکتا ہے۔
7. Red **Delete Everything** button کے بعد staged reset اور startup recovery چلائیں۔ App installed رہے؛ restart کے بعد first setup screen آئے۔ External backup باقی رہے؛ optional receipt صرف owner approval پر۔
8. New owner flow اور password guard owner approval کے مطابق ہو۔ Restore میں owner backup file چنے، مطلوبہ backup password/authorization دے، app validation اور pre-restore safety copy کے بعد خود restore کرے؛ manual extraction نہیں۔
9. Test صرف dummy data/separate copy: backup → delete → restore → records/photos/settings/history/black box compare؛ wrong phrase/password، non-owner denial، backup-inside-app rejection، disk-full/corrupt file اور power-loss recovery بھی test ہوں۔

## 7. Screen کی proposed شکل (English)

```text
Settings > Delete All Data

Warning: All shop data will be deleted after a verified backup.
Products: …  Customers: …  Suppliers: …
Sales: …  Purchases: …
Backup location: …
Backup verification: Passed

Type exactly: Delete ALL Data
Owner password: [Password]

[Cancel]    [Delete Everything]  (red; disabled until valid)
```

Delete کے بعد: **First Setup** screen اور، approved security flow کے مطابق، **Change Password** screen۔ Backup path/optional receipt صرف verification اور owner approval کے بعد دکھایا جائے۔
