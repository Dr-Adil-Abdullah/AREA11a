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
