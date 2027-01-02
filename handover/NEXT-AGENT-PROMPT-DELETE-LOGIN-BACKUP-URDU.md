# Next-agent prompt — owner delete/login/backup answer

> **بعد کی consolidated conversation:** اس file کے بعض نکات historical ہیں۔ تازہ handover `handover/DELETE-ALL-DATA-HANDOVER-REVIEW-2026-12-18.md` پڑھیں؛ خاص طور پر exact confirmation phrase اب **`Delete ALL Data`**, case-sensitive ہے۔ اس file کو موجودہ owner decision کے طور پر نہ استعمال کریں۔
>
> یہ review اور handover prompt ہے؛ اس سے code، data، test یا `main` merge authorize نہیں ہوتا۔

## پہلے یہ files/conversation پڑھیں

1. `docs/OWNER-REPLY-DELETE-LOGIN-BACKUP-2026-12-18.md` — owner کے پیغام کی verbatim کاپی۔
2. پچھلی Scope-A report/handover اور متعلقہ previous conversation۔
3. پچھلے assistant کے questions کی exact wording previous conversation سے نکالیں؛ اسے اس message سے infer نہ کریں۔

## کیا پوچھا گیا تھا اور owner نے کیا جواب دیا

پچھلے assistant نے owner سے مندرجہ ذیل **topics** پر questions پوچھے تھے؛ نیچے لکھے سوالات verbatim نہیں بلکہ مفہوم ہیں:

- main owner کے login میں name لازم ہے یا صرف password؟
- delete option کس account پر اور کس password سے available ہوگا؟
- delete کے بعد app پہلے installation جیسا empty/new state میں جائے گا یا نہیں؟
- import/export اور full backup میں فرق کیا ہے؟
- full backup میں products، stock، customers/suppliers/doctors، staff passwords، history، black box، photos اور locations شامل ہوں گے یا نہیں؟
- backup file کا format کیا ہوگا اور کسی بھی computer پر app کے اندر direct restore ہوگا یا manual extraction درکار ہوگی؟
- delete confirmation text میں capitalization/how careful typing ہو اور password کس کا ہوگا؟
- backup testing mode میں پہلے restore کرکے بعد میں check کرنے کا sequence کیا ہوگا؟

**نوٹ:** ان questions کی exact wording اس محفوظ message میں موجود نہیں ہے؛ اگلا ایجنٹ previous conversation سے compare کرے، verbatim questions گھڑے نہ جائے۔

Owner کے جواب کا خلاصہ:

- صرف **ایک main/default owner** ہے؛ اس کے login میں صرف password ہوگا، name typing نہیں۔ دوسرے owners ہوں تو انہیں name لکھنا ہوگا۔
- Delete option صرف main default owner کے account پر ہوگا اور اس کے owner password سے ہوگا۔
- Delete کے بعد app پہلے install جیسا empty/new state میں جائے گا؛ default password سے owner login ہوگا اور بعد میں password change کیا جا سکے گا۔ Exact default password value اس answer میں نہیں دی گئی؛ اسے existing first-run flow سے verify کریں، guess نہ کریں۔
- Import/export products اور customers/suppliers/doctors کے لیے الگ ہے۔ Owner کے مطابق product import/export میں photos، stock، batch numbers، row/column location numbers اور purchase/sale information بھی شامل ہے۔
- Full backup پورے app کا होगा: products، stock، parties، staff passwords، history، black box اور app میں موجود ہر چیز؛ file 1 GB، 2 GB یا 10 GB بھی ہو سکتی ہے۔
- Backup file کسی بھی computer پر app کے اندر direct restore ہونی چاہیے؛ automatic extraction/placement ہو، manual extraction کی ضرورت نہ ہو۔ File desktop، documents یا computer پر کہیں بھی رکھی جا سکتی ہے۔
- Delete all data confirmation میں capital/uppercase words استعمال کرنے کی بات کی گئی ہے تاکہ typing careful ہو؛ exact confirmation phrase owner نے نہیں دیا۔
- Testing mode میں پہلے data restore کریں پھر چیک کریں۔

## میری طرف سے پسندیدہ نقاط

- Owner-only delete/login کا اصول واضح ہے اور main owner کا password-only login سادہ ہے۔
- Import/export اور full backup کا فرق واضح کرنے کی کوشش ہے۔
- Full backup/restore کو app کے اندر direct and automatic بنانے کی owner کی خواہش سمجھ میں آتی ہے؛ file location کی flexibility بھی واضح ہے۔
- Testing mode میں restore کے بعد verification کا طریقہ real data چھونے سے پہلے safety کا راستہ دیتا ہے۔

## خامیاں، ambiguities اور review points

درج ذیل نقاط **نئے requirements نہیں**؛ اگلا ایجنٹ انہیں previous conversation/current code کے ساتھ compare کرے:

- Backup میں staff passwords شامل ہونے کی بات security-sensitive ہے؛ plaintext credentials، encryption، password handling اور backup access پر واضح rule درکار ہے۔
- Direct automatic restore میں corrupt/malicious archive، path traversal، zip bomb، overwrite of current data، pre-restore safety backup، rollback اور schema/new-PC compatibility کے faults دیکھنے ہوں گے۔
- Delete all data destructive operation ہے؛ صرف capitalization کافی نہیں۔ Exact confirmation text، owner password، safety backup، audit اور failure/rollback behavior واضح کریں۔
- “ایک main owner” اور multiple owners کے موجودہ authentication/role model میں possible conflict ہے؛ اسے existing code/docs سے verify کریں۔
- Product import/export میں photos، locations اور purchase/sale history شامل کرنے کی بات current Excel/format سے بڑی scope ہو سکتی ہے؛ format، permissions اور validation الگ واضح کریں۔
- 1/2/10 GB files کے لیے size limits، streaming، storage اور failure handling درکار ہے۔
- Testing mode کو isolated synthetic data تک محدود رکھیں؛ real shop data یا `ProgramData` نہ چھوا جائے۔

## اگلے agent کو ہدایت

1. Owner کے verbatim message اور پچھلی conversation/current source/docs کو compare کریں؛ owner requirement، assistant suggestion اور current implementation کو الگ رکھیں۔
2. اگر actual نقص یا بہتر حل نظر آئے تو اسے clearly بتائیں اور propose کریں؛ code خود سے نہ لکھیں۔
3. اگر کوئی نقص یا بہتر حل نہیں نظر آتا تو زبردستی کچھ ایجاد نہ کریں؛ واضح لکھیں: **“یہ سب کچھ بہت بہتر اور اوکے ہے۔”**
4. Genuine ambiguity ہو تو focused سوال پوچھیں؛ default password، exact delete confirmation phrase اور backup format کو guess نہ کریں۔
5. بغیر نئی explicit approval کے code، real shop data، `ProgramData` یا `main` merge نہ کریں۔
