# Project Alpha Delete — handover

## مقصد

پورا backup، restore اور Delete All Data۔

## موجودہ حالت

- plan کا مرحلہ ہے۔
- code شروع نہیں ہوا۔
- پرانا plan revised نہیں ہے اور approve نہیں ہوا۔

## موجودہ app کی حقیقت

- backup پر size اور فائلوں کی حد ہے۔
- factory recovery word ہے۔
- DPAPI میں password محفوظ ہے۔
- Delete All Data ابھی نہیں بنا۔

## Branch اور test

- Branch `arena/b6be4952-area11a` میں `main` سے الگ **79 commits** ہیں۔
- Owner کے کمپیوٹر پر test باقی ہے۔
- Code merge کا فیصلہ الگ ہوگا۔

## باقی کام

- Purchase میں پرانی expiry کی warning۔
- Supplier کو زیادہ رقم واپس کرنا یا advance میں ڈالنا۔
- Opening stock اور پرانی purchase درست کرنے کا فیصلہ۔

## نئی branch

نئی branch کا نام `feature/project-alpha-delete` ہوگا اور وہ تازہ `main` سے بنے گی، لیکن ابھی نہ بنائی جائے گی۔

## نئے agent کا پہلا کام

revised plan دینا ہوگا، code نہیں۔

## Owner کے 92 فیصلے — لفظ بہ لفظ

1. Manual، auto، delete سے پہلے اور restore سے پہلے والا backup ایک ہی پورے طریقے سے بنے گا۔
2. Products، stock، batches، expiry، cabinets اور locations شامل ہوں گے۔
3. Customers، suppliers، doctors اور staff شامل ہوں گے۔
4. Sales، purchases، returns، accounts، credit اور advance شامل ہوں گے۔
5. Counts، audit، black box، settings، theme اور colors شامل ہوں گے۔
6. Images، receipts اور drafts شامل ہوں گے۔
7. صرف database یا صرف photos والا backup مکمل نہیں کہلائے گا۔
8. Custom backup location app کے folder سے باہر ہوگی۔
9. نام میں date، shop، owner کا رکھا نام، shop code اور backup ID ہوگی۔
10. ایک جیسا نام ہو تو الگ suffix لگے گا، پرانی فائل کبھی overwrite نہیں ہوگی۔
11. نام بدل جائے تو پہچان فائل کے اندر والی ID سے ہوگی۔
12. Desktop، Documents، Downloads اور default folders کا scan صرف امیدوار دکھائے گا۔
13. USB سے restore میں فائل owner خود چنے گا۔
14. غلط shop یا خراب فائل جانچ کے بغیر restore نہیں ہوگی۔
15. App کی طرف سے backup کے size کی کوئی حد نہیں ہوگی۔
16. فائلوں، products یا photos کی تعداد کی کوئی حد نہیں ہوگی، چھ لاکھ بھی ہوں تو app منع نہیں کرے گی۔
17. جگہ، drive، لکھنے کی اجازت اور FAT32 کی 4 GB حد backup شروع ہونے سے پہلے جانچی جائے گی۔
18. اصل مجبوری آئے تو وجہ صاف لکھی آئے گی اور آدھا backup نہیں بنے گا۔
19. بڑی فائل آہستہ آہستہ پڑھی اور لکھی جائے گی، حفاظت والی جانچیں ختم نہیں ہوں گی۔
20. Backup پہلے ادھوری فائل بنے گا، جانچ پوری ہونے پر ہی مکمل کہلائے گا۔
21. Archive، database، schema، گنتی اور file hashes جانچے جائیں گے۔
22. بنی ہوئی فائل دوبارہ پڑھ کر اور کھول کر جانچی جائے گی۔
23. کامیابی پر tick والا popup آئے گا جس میں نام، جگہ، size اور وقت ہوگا۔
24. ناکامی پر cross والا popup وجہ اور اگلے قدم کے ساتھ آئے گا، چپ چاپ ناکامی نہیں ہوگی۔
25. Settings میں tick سے اجازت والا کوئی بھی manual backup بنا سکے گا، cashier اور manager بھی۔
26. Manual backup بناتے وقت owner کا password نہیں مانگا جائے گا۔
27. Backup کا وقت، بنانے والا، جگہ اور قسم black box میں لکھے جائیں گے۔
28. Password یا چابی کبھی black box میں نہیں لکھی جائے گی۔
29. Shop code لمبا اور الگ ہوگا، اصل پہچان backup کے اندر والی ID سے ہوگی۔
30. جس فائل کے بارے میں شک ہو وہ delete نہیں ہوگی، warning آئے گی۔
31. Restore میں پرانا اور نیا data ملایا نہیں جائے گا، پورا backup ویسے کا ویسا آئے گا، black box سمیت۔
32. Restore سے پہلے password یا recovery code سے فائل کی جانچ ہوگی۔
33. Restore میں آخری تصدیق لازم ہوگی، صرف ایک click پر restore نہیں ہوگا۔
34. Restore اور delete کی warning میں data کی گنتی نظر آئے گی۔
35. App میں data ہو تو restore سے پہلے موجودہ حالت کا جانچا ہوا پورا backup لازم ہوگا۔
36. بالکل خالی app میں یہ لازم نہیں ہوگا۔ خالی کا مطلب ہے کوئی product، customer، sale اور owner کے علاوہ کوئی staff نہ ہو۔ Default settings اس سے نہیں روکیں گی۔
37. Database خراب ہو تو خراب فائلیں الگ محفوظ ہوں گی، warning اور تصدیق کے بعد ہی restore ہوگا۔ وہ نقل بھی نہ بن سکے تو restore نہیں ہوگا۔
38. بجلی جائے یا app بند ہو جائے تو آدھی حالت نہیں رہے گی، دوبارہ کھلنے پر کام مکمل ہوگا یا پرانی حالت واپس آئے گی۔
39. Data الگ الگ drive پر ہو سکتا ہے، سارا data ایک ہی drive پر رکھنے کی مجبوری نہیں ہوگی۔
40. نئی app کے setup میں Restore Backup کا راستہ نظر آئے گا۔
41. Restore کے بعد پرانے owner اور staff accounts واپس آئیں گے اور عارضی default نظام ختم ہو جائے گا۔
42. Black box backup والا آئے گا اور اس کے بعد صرف ایک event لکھا جائے گا کہ restore کب ہوا اور کون سا backup لگا۔
43. Restore کے بعد settings، theme اور colors بھی واپس آئیں گے۔
44. پرانے backups محفوظ رہیں گے، چپ چاپ delete یا کمزور نہیں کیے جائیں گے۔
45. پرانے طریقے کی فائل نئے طریقے میں owner کی اجازت سے آئے گی اور پہلے جانچا ہوا backup ہوگا۔
46. تبدیلی ناکام ہو تو اصل فائل محفوظ رہے گی اور owner کو رپورٹ ملے گی۔
47. پرانا یا جانچا نہ ہوا format چپ چاپ قبول نہیں ہوگا، اس کا الگ صاف راستہ ہوگا۔
48. Main owner صرف ایک ہوگا، اس کا نام نہیں ہوگا، وہ password سے داخل ہوگا اور اس کی پہچان پکی ID سے ہوگی۔
49. Owner والے اصول صرف screen پر نہیں، اندر کے نظام میں بھی لاگو ہوں گے۔
50. جو main owner نہیں، اسے delete سے screen پر بھی روکا جائے گا اور اندر سے بھی۔
51. Backup اسی password سے کھلے گا جو backup بننے کے وقت main owner کا تھا۔
52. Recovery code owner خود بنائے گا۔
53. تین دفعہ غلط password لگے تو recovery code والا خانہ آئے گا۔ Backup اور restore میں کوششوں کی حد نہیں ہوگی۔
54. داخل ہونے یعنی login کی روک الگ رہے گی اور owner کی اجازت کے بغیر کمزور نہیں ہوگی۔
55. Password یا code بدلنے سے پرانے backups بدلے نہیں جائیں گے۔
56. Recovery code ہٹا دیا جائے تو نئے backups میں وہ شامل نہیں ہوگا۔
57. Delete All Data صرف main owner کر سکے گا۔
58. Delete سے پہلے تازہ اور جانچا ہوا backup app کے folder سے باہر لازم ہوگا۔ اندر پڑا backup کافی نہیں ہوگا۔
59. Delete کے لیے Delete ALL Data لکھنا اور owner کا password لگانا لازم ہوگا۔
60. صرف اسی computer اور shop کی پکی جگہیں مٹیں گی، باہر پڑے backups نہیں مٹیں گے۔
61. App کے اندر پرانے backups کی فہرست اور انہیں باہر لے جانے کا راستہ ہوگا۔
62. جس جگہ کے بارے میں پکا پتہ نہ ہو کہ اسی shop کی ہے، وہاں delete سے انکار ہوگا۔
63. خودکار backup کا وقت آ جائے تو app کھلنے کے 5 سے 10 منٹ کے اندر شروع ہوگا، owner موجود ہو یا نہ ہو۔
64. مقررہ وقت سے پہلے app کھلے تو backup مقررہ وقت پر ہوگا۔ وقت گزر چکا ہو اور آج کا backup نہ ہوا ہو تو app کھلنے کے 5 سے 10 منٹ بعد ہوگا۔
65. خودکار backup کا وقت اور default جگہ Settings میں چنی جائے گی۔
66. خودکار backup نہ ہو سکے تو سرخ نشان اور اطلاع آئے گی، چپ چاپ دوسری جگہ نہیں بنے گا۔
67. خودکار backup ایک ہی وقت میں دو دفعہ نہیں چلے گا۔
68. Backup صرف main owner کے password یا recovery code سے کھلے گا۔ Windows account یا DPAPI اکیلا کافی نہیں ہوگا۔
69. خودکار backup owner کی غیر موجودگی میں public key سے بنے گا۔
70. کھولنے والی private key کھلی حالت میں کبھی محفوظ نہیں ہوگی۔
71. ہر backup کے لیے نئی بے ترتیب چابی بنے گی۔
72. Password اور recovery code سے بند لفافے ہر نئے backup کے اندر ہوں گے۔
73. بند لفافوں کا نمونہ بند ہی رہے گا اور DPAPI سے نہیں کھلے گا۔ وہ گم یا خراب ہو تو خودکار backup رکے گا اور cross والا popup آئے گا۔ ایسا backup کبھی نہیں بنے گا جو بعد میں کھلے ہی نہ۔
74. Password بدلے، recovery code بدلے یا ہٹایا جائے تو نئی چابیوں کا جوڑا بنے گا۔
75. پرانا password یا پرانا code صرف پرانے backups کھولے گا، نئے نہیں، چاہے پرانے backup سے پرانی چابی نکل آئے۔
76. چابی بدلنے کا dummy test لازم ہوگا۔
77. تالا لگانے والی public key app کے پاس ہوگی اور کھولنے والی private key بند لفافوں میں ہوگی۔
78. Password اور recovery code دونوں بھول جائیں تو کوئی تیسرا راستہ نہیں ہوگا۔
79. چوری شدہ backup پر بار بار code آزمانا مشکل اور سست بنایا جائے گا۔ اس سے app کتنی سست ہوگی، ناپ کر پہلے بتایا جائے گا۔
80. Default یا recovery password بدلے بغیر shift اور لین دین شروع نہیں ہوگا۔ Setup میں Restore Backup اس سے الگ ہوگا۔
81. Recovery code سے restore کے بعد نیا main owner password رکھنا لازم ہوگا۔
82. Delete کے بعد محفوظ passwords اور چابیاں صاف ہوں گی اور نئے shop code اور چابیاں بنیں گی۔
83. Settings میں Auto Backup اسی tab میں ہوگا۔
84. Backup اور restore میں فیصد، bar اور اندازے کا باقی وقت نظر آئے گا۔
85. Backup کے دوران sale والی screen بند نہیں ہوگی اور آدھی فروخت محفوظ رہے گی۔ Sale، product اور cart کا کام آخر میں آئے گا۔
86. پہلے رفتار ناپی جائے گی۔ App بہت سست ہوتی ہو تو رک کر owner کو بتایا جائے گا۔
87. Recovery code کم از کم 6 حرف یا ہندسوں کا ہوگا اور ان میں کم از کم ایک حرف لازم ہوگا۔ 12 صرف مشورہ ہوگا، مجبوری نہیں۔
88. ہر manual اور خودکار backup کی کامیابی پر tick اور ناکامی پر cross والا popup لازم ہوگا۔
89. ہر shop کی آخری 3 خودکار نقلیں رہیں گی۔ چوتھی تب مٹے گی جب نئی بن کر جانچ میں پوری اتر جائے۔ Manual، delete سے پہلے، restore سے پہلے اور USB والے backups اس اصول میں نہیں مٹیں گے۔
90. Factory recovery word ختم ہوگا اور یہ تبدیلی پرانے نظام سے نئے نظام میں آنے کے ساتھ ہوگی۔
91. صرف پکی پہچان والی خودکار فائل ہی مٹے گی، شک ہو تو فائل رہے گی اور warning آئے گی۔
92. Recovery صرف اسی computer پر ہوگی، Google یا cloud سے recovery نہیں ہوگی۔

## نئے agent کے اصول

1. رپورٹ اردو رسم الخط میں، آسان لفظوں میں اور نمبروں میں ہو۔
2. اہم فیصلہ خود نہ کرے، وجہ سمیت ساری طرفیں بتائے، فیصلہ owner کرے گا۔
3. Owner کے شروع کریں کہنے سے پہلے code، test، backup، restore یا delete نہ چلائے۔
4. Test صرف dummy data پر ہو۔
5. جو سوال اوپر کے فیصلوں میں طے ہو چکا ہے، وہ دوبارہ نہ پوچھے۔
