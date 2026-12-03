# AREA11 — مالک کے فیصلے (ایک ہی فائل میں تمام معلومات)

> موجودہ اختیار/حتمی حدود: [فیصلہ۱۴۴](#decision-d-144) (تازہ ترین — **پوائنٹ B مکمل؛ ترتیب کے آٹھوں نقطے ہو گئے**)؛ پوائنٹ G: [فیصلہ۱۴۳](#decision-d-143) · پوائنٹ F: [فیصلہ۱۴۲](#decision-d-142) · پوائنٹ E: [فیصلہ۱۴۱](#decision-d-141) · پوائنٹ D: [فیصلہ۱۴۰](#decision-d-140) · پوائنٹ C: [فیصلہ۱۳۹](#decision-d-139) · پوائنٹ ۳: [فیصلہ۱۳۶](#decision-d-136) · B3: [فیصلہ۱۳۵](#decision-d-135) · پوائنٹ A: [فیصلہ۱۳۷](#decision-d-137)؛ واحد تازہ داخلی دروازہ [ہینڈ آف](../HANDOFF.md)۔ نیچے سابق نتائج اپنے وقت کے ہیں؛ تازہ فیصلے کو ان سے منسوخ نہ سمجھیں۔

> **D-144 (2026-12-03) — پوائنٹ B: کمپنی کی اپنی شیٹ — ریپ اور ڈاکٹر اسی Companies ٹیب میں (PT-150؛ کوئی نئی ریلیز نہیں — v0.174.0 Hibiscus برقرار؛ نئی مائیگریشن **047**):** مالک: «Catalogues کے Companies ٹیب میں کمپنی کے ڈاکٹر اور ریپ کی الگ فہرستیں؛ ہر ریپ کا دن اور ہر ہفتہ/دوسرا/تیسرا؛ Doctors صفحہ ویسا ہی؛ ایک ہی دن دو کا ہو تو اجازت مگر انتباہ «دونوں کا دن ایک ہے»؛ ہٹانے پر کوئی حذف نہ ہو۔» **پیمائش پہلے (اندازہ نہیں):** Companies ٹیب میں صرف Name/Order/New/Save/Put away تھا — کوئی ریپ/ڈاکٹر نہیں؛ اور ٹیب کا جملہ «Phone, notes, medical-representative details and visit day stay on this row» ایک ایسی چیز کا دعویٰ کرتا تھا جسے **لکھنے کا کوئی خانہ نہیں** تھا۔ ڈاکٹر صرف `customers.category='doctor'` تھا — کون سی کمپنی کی دوائیں لکھتا ہے، یہ کہیں لکھا ہی نہیں جا سکتا تھا ⇒ نئی جدول لازم تھی۔ **اصلاح:** (۱) `047_company_doctors.sql` — `company_doctors(id, company_id, doctor_id, visit_day, note, active, created_at)` + دو index؛ **UNIQUE index جان بوجھ کر نہیں** (آپ کی درآمد شدہ فائل میں ایک ڈاکٹر دو بار ہو تو ڈیٹابیس کھلنے سے انکار نہ کرے؛ ایک سطر کا اصول سروس میں)؛ (۲) `CompanyDoctorModels.cs` — `CompanyDoctorRow`، `CompanyDoctorOption` (ڈراپ)، `SameDayWords.ForRep/ForDoctor` — ایک ہی جملہ، ایک نام پر «Both come on…»، کئی ناموں پر «All of them come on…»؛ کبھی «Both» تین لوگوں کے لیے نہیں؛ (۳) `RepService` — `ListCompanyDoctors` / `SaveCompanyDoctor` / `RemoveCompanyDoctor` (وہی نام = ایک سطر کی اصلاح؛ ہٹانا = `active=0`؛ audits `company_doctor_update/remove`؛ ڈاکٹر ہونے کی شرط Core میں: «Make him a Doctor on the Customers page first»؛ **کسٹمر کی سطر کو ہاتھ نہیں**) + دو static انتباہ؛ (۴) `CatalogWindowViewModel`/`CatalogWindow.xaml` — Companies ٹیب میں ریپس (DayOptions/WeekOptions، وہی B3 `SaveCompanyRep`/`RemoveCompanyRep`) اور ڈاکٹر (ڈراپ صرف قسم Doctor، دن + نوٹ، `SaveCompanyDoctor`/`RemoveCompanyDoctor`)؛ انتباہ لکھتے وقت اور سیو کے بعد دونوں دکھتا ہے اور **سیو کبھی نہیں روکتا**؛ فہرست ہر کمپنی بدلنے پر صاف سے لوڈ، منتخب ریپ سیو کے بعد برقرار؛ ڈاکٹر موجود نہ ہو تو «Customers page» کی ہدایت؛ (۵) **Doctors کا صفحہ/ViewModel نہیں چھیڑے** (گیٹ پکڑتا ہے)۔ **تین اصل سقم، تین سبق:** **47203066339 سرخ** — `_selectedCompanySheetDoctor` کی قسم `CompanyRepRow?` تھی (نام نہیں، **قسم** دیکھنی تھی)؛ **47204020734 سرخ** — بالکل وہی غلطی دوسری جگہ (`SelectedDoctorToAdd`)، اب پوری ٹری پر سکین کر کے ثابت کیا کہ ہر `SetProperty` کا فیلڈ اور خاصیت ایک قسم کے ہیں؛ **47204865655 سرخ** — کمپائل صاف، میرے ہی ٹیسٹ کی توقع غلط (دونوں ڈاکٹر منگل پر؛ پہلے کا جملہ دوسرے کا نام لازماً لے گا) — اب کیس **دونوں طرف کی سچائی** + واقعی اکیلا ڈاکٹر جانچتا ہے۔ **حدود:** نسخہ نہیں بڑھایا؛ پیسہ/بل/خرید/رسید/پرنٹ/اسٹاک نہیں چھیڑا؛ کوئی حذف نہیں؛ `check_repo.py` **171/171** (+`check_company_sheet_point_b`؛ دو منفی probes سرخ)؛ ۱۰ نئے کیس، **متوقع 4507**؛ **CI ہری: run 47205942436 (6d58222) — 4507/4507، 0 فیل، 0 اسکیپ**۔ [رپورٹ](PART-B-COMPANY-SHEET-URDU.md)۔ **یہ مالک کی ترتیب کا آخری نقطہ (A,H,C,D,E,F,G,B) تھا — سب آٹھ مکمل۔**

> **D-143 (2026-12-03) — پوائنٹ G: کئی تصاویر ایک چناؤ میں، اور تینوں کارڈوں کی مکمل تدوین (PT-149؛ کوئی نئی ریلیز نہیں — v0.174.0 Hibiscus برقرار؛ کوئی نئی مائیگریشن نہیں):** مالک: «کئی تصاویر؛ پروڈکٹ/کسٹمر/سپلائر سب مکمل ترمیم ہو سکیں؛ پرانے ریکارڈ کبھی نہ جائیں۔» **پیمائش پہلے (اندازہ نہیں):** (۱) گیلری ایک بار میں ایک ہی فائل لیتی تھی (`Multiselect = false`)؛ (۲) کسٹمر کا نوٹ نئے کارڈ پر لکھا جا سکتا تھا مگر **واپس پڑھا ہی نہیں جاتا تھا** (تدوین کی query میں `notes` نہیں تھا)؛ (۳) `suppliers.address` کالم پہلی مائیگریشن سے موجود، CSV درآمد بھر سکتا تھا، مگر **کسی صفحے نے نہ دکھایا**؛ (۴) `products.track_expiry` پیچ میں لکھا جا سکتا تھا مگر **کسی فارم میں ٹک نہیں تھا**۔ **اصلاح:** (۱) `MultiPhotoSaveModels.cs` — `PhotoSavePlan` + `MultiPhotoAdd.Run` ایک Core اصول: مالک کی ترتیب، حد پر رکنا، **باقیوں کی گنتی بھی** (خاموش دم نہیں)، درمیان کی خراب فائل باقیوں کو نہیں روکتی، اور تین صورتوں کے تین جملے؛ `PhotoService.LimitMessage`/`IsLimitMessage` ایک ہی جملہ بناتے اور پہچانتے ہیں (دہرایا نہیں)؛ گیلری میں **«Add several…»** + `AddFiles` (ٹیسٹ کے لیے دروازہ) وہی `_addNeedsVerification` لیچ؛ (۲) کسٹمر: `Customer.Notes` + `CustomerEditInput.Notes` (null = چھیڑو نہیں، خالی = صاف)، Edit کارڈ پر Note + «مزید»، آڈٹ پرانا→نیا؛ (۳) سپلائر: `Supplier.Address` + `SupplierEditInput.Address`، نئے اور Edit کارڈ دونوں پر، آڈٹ؛ `CreateSupplier` میں اختیاری `address`؛ (۴) دوائی: `TrackExpiry` ٹک پروڈکٹ ایڈیٹر پر (ڈیفالٹ آن)، صرف وہی جھنڈا بدلتا ہے۔ **اسی کام میں پکڑی گئی اصل خرابی:** نئے کسٹمر کا علاقہ ڈراپ خالی حالت میں «کچھ نہیں چنا» نہ رکھنے سے پچھلے کسٹمر کا علاقہ بیٹھ جاتا — `PlaceWords.NoPlace` («— no place —»، id 0) اب کارڈ کھلتے، فہرست لوڈ ہوتے اور سیو کے بعد۔ **ایک سرخ CI اور اس کا سبق:** **47198118995** — «Repository checks»؛ مقامی طور پر tree-sitter غائب تھا سو میرا متن تلاش کرنے والا گیٹ پاس ہو گیا تھا، اصل گرامر نے تین نقص پکڑے (nested type کا const نہیں ملتا؛ `Run` کا غیر استعمال شدہ پیرامیٹر بمقابلہ 3-دلیل کالر؛ ٹیسٹ کی کال)۔ `5b088ab` میں درست + مقامی طور پر tree-sitter نصب کر کے گیٹ دوبارہ چلایا (5762 کال، 0 مسئلہ)۔ ایک عارضی `tmp-diag` برانچ صرف diagnostic کے لیے بنی اور **مٹا دی گئی** (workflow فائل اصلی ہے)۔ **حدود:** نسخہ نہیں بڑھایا؛ کوئی مائیگریشن نہیں؛ پیسہ/بل/خرید/رسید/پرنٹ/اسٹاک نہیں چھیڑا؛ کوئی حذف نہیں (`DELETE FROM photos` نہیں — گیٹ پکڑتا ہے)؛ `check_repo.py` **170/170** (+`check_multi_photo_and_edit_point_g`؛ **آٹھ** منفی probes سرخ)؛ ۹ نئے کیس، **متوقع 4497**؛ **CI ہری: run 47199988429 (4232063) — 4497/4497، 0 فیل، 0 اسکیپ**۔ [رپورٹ](PART-G-MULTI-PHOTO-AND-EDIT-URDU.md)۔

> **D-142 (2026-12-03) — پوائنٹ F: سپلائر کا شہر — فہرست بھری، دونوں صفحوں پر، «پرانا نام منتخب» (PT-148؛ کوئی نئی ریلیز نہیں — v0.174.0 Hibiscus برقرار):** مالک: «سپلائر کا شہر ڈراپ ڈاؤن سے، جس میں Sargodha/Faisalabad/Lahore/Kot Momin جیسے نام پہلے سے ہوں؛ پرانا نام منتخب ہو نہ کہ نئی ہجے؛ لمبا ہو تو رپورٹ کر کے رکو۔» **پہلے کھوٹ:** پوائنٹ E کا ڈراپ ڈاؤن **خالی** تھا (کوئی نام سیڈ نہیں) اور **خریداری کے صفحے** سے بھی سپلائر بنتا ہے جہاں شہر کا خانہ ہی نہیں تھا۔ **پیمائش پہلے:** ~75 سطریں، کوئی نئی جدول/سروس نہیں — یعنی «لمبا» نہیں، مکمل کیا۔ **اصلاح:** (۱) مائیگریشن **046** — مالک کے بتائے چار شہر + دکان کا شہر (Gujranwala)، عام `places` سطریں؛ **`INSERT ... WHERE NOT EXISTS`** (نہ کہ `INSERT OR IGNORE`) تاکہ مالک کا ہٹایا ہوا نام دوبارہ چلنے پر **واپس نہ آئے** (آزمایا)؛ (۲) خریداری صفحے پر اسی کھلنے والے خانے میں ڈراپ ڈاؤن + لکھنے کا خانہ + Add، اور `CreateSupplier` کو `placeId` بھیجا جاتا ہے؛ (۳) دونوں صفحے ایک ہی Core اصول `PlaceService.Ensure` — کسی بھی صفحے کا نام اُسی سطر پر؛ (۴) پرانا نام دوبارہ استعمال ہو تو خریداری صفحے پر **«پرانا نام منتخب: …»** لکھا آتا ہے؛ (۵) دونوں ڈراپ صرف `supplier` قسم — کسٹمر علاقے کبھی نہیں۔ **ایک حقیقی سقم جو CI نے پکڑا:** **47192496662 سرخ** — `AnEmptyShop_StampsNothingToSend`؛ پانچ شہروں نے `places` کو غیر خالی کر دیا، تو کلاؤڈ سِنک نے خالی دکان کو بھی بھیجنا شروع کر دیا۔ **اصلاح:** `places` کو `SyncTables.Seeds` میں ڈالا (شہر دکان کا «کام» نہیں؛ پہلی اصل push کے ساتھ جائیں گے، خود push نہیں بنائیں گے) + گیٹ گارڈ۔ **حدود:** نسخہ نہیں بڑھایا؛ کوئی مالی/بل/خرید منطق نہیں بدلی؛ `check_repo.py` **169/169** (+`check_supplier_city_point_f`؛ **چار** منفی probes سرخ)؛ ۶ نئے کیس، **متوقع 4488**؛ **CI ہری: run 47193893112 (38a4e36) — 4488/4488**۔ [رپورٹ](PART-F-SUPPLIER-CITY-URDU.md)۔

> **D-141 (2026-12-03) — پوائنٹ E: سپلائر کا شہر، لِمیٹ، نوٹ، اور ترمیم کا نیا دروازہ (PT-147؛ کوئی نئی ریلیز نہیں — v0.174.0 Hibiscus برقرار):** مالک: «نیا سپلائر: نام/فون/ایجنسی/جگہ/تصاویر/نوٹ/لِمیٹ؛ واپسی خود returns سے؛ **بعد میں ترمیم** ہو سکے۔» **اصل خلا:** `PartnerService` میں **`UpdateSupplier` ہی نہیں تھا** — سپلائر بن کر کبھی درست نہیں ہو سکتا تھا؛ جگہ/لِمیٹ کا کالم بھی نہیں۔ **اصلاح:** (۱) مائیگریشن **045** — `suppliers.place_id` (وہی مشترکہ `places`، قسم supplier) + `credit_limit_paisa`؛ (۲) `UpdateSupplier` **نیا** — اجازت (Suppliers + CanManage)، سیشن، دو کاؤنٹروں کا موازنہ، جگہ کی جانچ، UPDATE، پرانی→نئی آڈٹ سطر اور اضافی خانے **ایک ہی ٹرانزیکشن** میں؛ `balance_paisa`/`opening_balance_paisa` کو چھو ہی نہیں سکتا؛ (۳) null = چھیڑو نہیں، 0 = صاف — فون کی اصلاح شہر/لِمیٹ نہیں مٹاتی؛ `EditConcurrency` میں نیا `supplier` scope (بیلنس کو نظر انداز کرتا ہے تاکہ ادائیگی کھلا فارم stale نہ کرے)؛ (۴) `CreateSupplier` میں اختیاری placeId/limit/notes؛ (۵) صفحے پر **Edit** کارڈ (نام/فون/ایجنسی/شہر/لِمیٹ/نوٹ+مزید/اضافی خانے/Save/Cancel) جو اکاؤنٹ پینل کو ہٹا دیتا ہے؛ (۶) فہرست اور پرسن کارڈ پر شہر («Place not set» پرانے ریکارڈ پر)؛ (۷) سپلائر کی تصاویر کی حد **6** ہی رہی (کسٹمر کی 3 یہاں نہیں لگائی)۔ **دو حقیقی سقم جو CI نے پکڑے (میں نے لکھے، میں نے درست کیے):** (الف) نام پر UNIQUE index — 45 فکسچر اور **آپ کی اصل ڈیٹابیس** کی مائیگریشن تک روک دیتا؛ ہٹایا، وجہ migration 045 میں لکھی، اصول اب **انتباہ** ہے پابندی نہیں (دو ڈپو ایک ہی ایجنسی کے جائز ہیں)؛ (ب) میرے ہی ٹیسٹ کی توقع غلط تھی — دو سطروں پر ایک نام ہو تو انتباہ درست ہے۔ **حدود:** نسخہ نہیں بڑھایا؛ واپسی/خرابی کا راستہ نہیں چھیڑا؛ کوئی مالی/بل/خرید منطق نہیں بدلی؛ `check_repo.py` **168/168** (+`check_supplier_edit_point_e`؛ **چار** منفی probes سرخ)؛ ۸ نئے کیس، **متوقع 4482**؛ **CI ہری: run 47188423443 (9d1c85f) — 4482/4482**۔ [رپورٹ](PART-E-SUPPLIER-EDIT-URDU.md)۔

> **D-140 (2026-12-03) — پوائنٹ D: نئے کسٹمر کی جگہ (فہرست)، انتباہ والی لِمیٹ، ۳ تصاویر، نوٹ + «مزید» (PT-146؛ کوئی نئی ریلیز نہیں — v0.174.0 Hibiscus برقرار):** مالک: «جگہ فہرست سے منتخب ہو، وہیں نئی شامل بھی ہو سکے؛ کسٹمر کا علاقہ سپلائر کے شہر سے الگ؛ لِمیٹ صرف انتباہ؛ تصاویر ۳ سے زیادہ نہیں مگر پرانی کبھی نہ ہٹیں؛ نوٹ + مزید»۔ **پہلے:** کسٹمر میں جگہ کا کوئی تصور نہیں تھا، نہ تخلیق کے فارم پر لِمیٹ/نوٹ، اور تصویروں کی حد سب کے لیے ۶۔ **اصلاح:** (۱) مائیگریشن **044** — نئی جدول `places` (نام/قسم/فعال) + `customers.place_id`؛ ایک جزوی unique index تاکہ ایک نام ایک ہی بار؛ (۲) `PlaceService.Ensure` — ایک ہی اصول: موجود نام **دوبارہ استعمال** (case/سپیس نظر انداز)، ہٹایا گیا نام **واپس** (نقل نہیں)، دوسری فہرست کا نام **دونوں** کے لیے کھل جاتا ہے (مالک کا «پرانا نام منتخب»)؛ کوئی حذف نہیں — استعمال میں ہو تو ہٹانے سے انکار اور گنتی بتاتی ہے؛ (۳) نیا کسٹمر کارڈ: ڈراپ ڈاؤن + نام لکھ کر **Add** (اسی فارم میں)، لِمیٹ (صرف مالک/مینیجر، F-11)، نوٹ + **«مزید»**؛ (۴) `CreateCustomer` میں اختیاری `placeId`/`creditLimitPaisa`/`notes` — کاؤنٹر صفحہ جیسا کا تیسا؛ جگہ id ٹرانزیکشن کے اندر جانچی جاتی ہے؛ (۵) `UpdateCustomer` جگہ صرف اُس وقت لکھتا ہے جب بھیجا جائے (null = چھیڑو نہیں، 0 = صاف) — فون کی اصلاح جگہ نہیں مٹا سکتی؛ (۶) فہرست میں علاقہ یا «Place not set»؛ (۷) `PhotoService.LimitFor` — کسٹمر ۳، دوائی ۶، پرانی تصاویر **نہیں** ہٹتیں؛ (۸) `CreditLimitWords` — اُدھار سے کم حد پر «saved as typed … still enforce it»؛ (۹) `places` کلاؤڈ پے لوڈ میں کسٹمرز سے **پہلے**۔ **حدود:** نسخہ نہیں بڑھایا؛ سپلائر `place_id` **نہیں** (وہ پوائنٹ F)؛ کوئی مالی فارمولا نہیں بدلا؛ `check_repo.py` **167/167** (+`check_customer_place_point_d`؛ **پانچ** منفی probes سرخ)؛ ۱۴ نئے کیس، **متوقع 4474**؛ **دو اصل نقص:** گیٹ نے `suppliers.place_id` (غیر موجود کالم) پکڑا؛ پہلی CI **47181770105 سرخ** — تدوین `Customer.PlaceId` مانگتا تھا جو صرف فہرست ماڈل میں تھا (اس سے جگہ صفر ہو جاتی)، `a2dec56` میں درست + دونوں query + گیٹ گارڈ؛ **CI ہری: run 47182598149 (a2dec56) — 4474/4474**۔ [رپورٹ](PART-D-CUSTOMER-PLACE-URDU.md)۔

> **D-139 (2026-12-03) — پوائنٹ C: ایک ہی New بٹن سرے پر، ریفریش بائیں، دوسرا بٹن صرف خالی فہرست پر (PT-145؛ کوئی نئی ریلیز نہیں — v0.174.0 Hibiscus برقرار):** مالک: «ہر فہرست والے صفحے پر ایک ہی New، قطار کے آخری سرے پر؛ اُس کے بائیں Refresh؛ نیچے والا بڑا بٹن صرف اُس وقت جب فہرست بالکل خالی ہو۔» **پہلے:** Customers پر عنوان اور فہرست کے ڈبے میں دو «+ New customer»، Suppliers پر دو «+ Add supplier» — یعنی چار بڑے دروازے، دو ہمیشہ نظر آتے۔ **اصلاح:** (۱) عنوان کی قطار میں Refresh **پہلے** اور New **آخر** — دائیں سے بائیں قطار کا آخری بٹن اصل میں سب سے دائیں (سرے) پر آتا ہے، اس لیے New سرے پر اور Refresh اُس کے بائیں؛ (۲) دوسرا بٹن `ShowEmptyListDoor` سے جڑا — صرف **واقعی خالی** فہرست پر (Customers کا فہرست-ڈبہ، Suppliers کی فہرست کے اوپر)؛ (۳) اصول Core میں ایک جگہ `OneNewButton.OnlyWhenNothingMatches(rows, narrowed)` — «تلاش سے کچھ نہ ملا» یا «صرف اُدھار/صرف واجب» ٹک دوسرا بٹن **واپس نہیں لاتے**؛ (۴) دونوں ViewModel `Load()` کے فوراً بعد اطلاع دیتے ہیں (اور تلاش بدلنے پر بھی)؛ کیشیئر کو سپلائر کا بٹن بدستور نظر نہیں آتا۔ **گیٹ کی تبدیلی:** پرانا B2 اصول («کم از کم دو New بٹن ہوں») ہٹا کر نئے اصول سے بدلا گیا — دو مستقل دروازے ہی وہ چیز تھی جو مالک نے مسترد کی۔ **حدود:** نسخہ نہیں بڑھایا؛ صرف دونوں فہرست صفحے بدلے، کوئی مالی/اسٹاک/رسید/پرنٹ منطق نہیں؛ `check_repo.py` **166/166** (+`check_one_new_button_point_c`؛ **تین** منفی probes سرخ — اور تیسرا probe پہلے سرخ نہ ہوا تو گیٹ سخت کیا گیا کہ اطلاع لازماً `Load()` میں ہو)؛ ۴ نئے کیس، **متوقع 4460**؛ **CI ہری: run 47067427169 (43ed4e7) — 4460/4460**۔ [رپورٹ](PART-C-ONE-NEW-BUTTON-URDU.md)۔

> **D-138 (2026-12-03) — پوائنٹ H: تاریخ والی ونڈو کے تین پیغام، تین ڈیفالٹ، اور جھوٹی غلطی کا خاتمہ (PT-144؛ کوئی نئی ریلیز نہیں — v0.174.0 Hibiscus برقرار):** مالک: «اپنی مدت سے واپس ایک دن/ہفتہ پر آتے ہی "دونوں درست تاریخیں منتخب کریں" آ جاتا ہے، حالانکہ تاریخیں درست ہیں»۔ **اصل وجہ:** شروع کی تاریخ کا ڈبہ ایک دن/سات دن کے لیے **بند (disabled)** رہتا تھا اور تصدیق اسی بند ڈبے کا **پرانا متن** پڑھ لیتی تھی — اپنی مدت کے بعد واپس آنے پر پرانی تاریخ پڑھ کر درست مدت بھی رد ہو جاتی تھی؛ اور خالی ڈبہ، اُلٹی ترتیب اور آج کے بعد کی تاریخ — تینوں پر **ایک ہی جملہ** آتا تھا۔ **اصلاح:** (۱) شروع کا ڈبہ اب **کبھی بند نہیں**؛ ایک دن — وہی دن، سات دن — چھ دن پہلے، ہر بار اختتام سے **دوبارہ لکھا** جاتا ہے، پرانا متن بچ ہی نہیں سکتا؛ (۲) تین صورتوں کے **تین الگ جملے** — `ExternalPeriodWords.ChooseBothDates` / `LastBeforeFirst` / `AfterToday` (ایک ہی جگہ Core میں، ونڈو اپنی نقل نہیں رکھتی)؛ (۳) ڈیفالٹ مالک کے — ایک دن = آج، سات دن = آج سمیت آخری سات دن، مہینہ = اس مہینے کی ۱ تاریخ سے آج تک (ونڈو میں الگ بٹن، چناؤ "اپنی مدت" پر رہتا ہے اور دونوں تاریخیں بدلی جا سکتی ہیں)؛ (۴) **خالی مدت کوئی تاریخ کی غلطی نہیں** — سپلائر کے کھاتے پر «اس مدت میں کوئی پرچیز نہیں۔»، کسٹمر پر «اس مدت میں کوئی سیل نہیں۔» (`NothingInPeriod`؛ پرانا انگریزی «No entries in this period.» اِس دستاویز سے ہٹا)؛ دوائی کی تاریخ والی دستاویز کا اپنا متن برقرار۔ **جگہ:** ہر تاریخ کا فیصلہ Core میں — `ExternalDocumentPeriod.FromBoxes`/`Defaults`/`MonthDefaults` — تاکہ ونڈو اور ٹیسٹ ایک ہی حساب استعمال کریں۔ **حدود:** نسخہ نہیں بڑھایا؛ کوئی مالی/اسٹاک/پرنٹ/رسید راستہ نہیں چھیڑا؛ `check_repo.py` **165/165** (+`check_external_period_point_h`؛ چار منفی probes سرخ — بند ڈبہ، پرانا انگریزی خالی متن، مہینے کا بٹن، `using` غائب)؛ ۷ نئے کیس، **متوقع 4454**؛ پہلی CI **47052103992 سرخ** (`DatePicker` کے لیے `using System.Windows.Controls;` غائب — حقیقی تعمیری نقص، باقی فہرست شدہ `!` سطریں دوسری فائلوں کے پرانے warnings)، `908b45f` میں درست + گیٹ گارڈ؛ **CI ہری: run 47052579253 (908b45f) — 4454/4454**۔ [رپورٹ](PART-H-STATEMENT-DATES-URDU.md)۔

> **D-137 (2026-12-03) — پوائنٹ A کا آخری حصہ: «اس قیمت کو مستقل سیو کریں؟» (PT-143؛ کوئی نئی ریلیز نہیں — v0.174.0 Hibiscus برقرار):** مالک: «لائن پرائسنگ ونڈو میں نیا آپشن ہو، **پہلے سے بند** رہے، ٹک پر ہی ماسٹر ریٹ بدلے… کارٹ کی تبدیلی صرف اس بل کی ہو۔» **اصلاح:** (۱) `LinePricingWindow` میں CheckBox «Save this price permanently?» — `LinePricingViewModel.SavePermanently` **ڈیفالٹ false**، ساتھ جملہ کہ ٹک بند/کھلا ہونے پر کیا ہو گا؛ (۲) نئی Core ریاضی `LineMoneyDisplay.ShelfPriceFromUnitRate` — منتخب اکائی کا ریٹ ÷ پیک سائز = فی بیس یونٹ شیلف ریٹ، پیک نامعلوم ہو تو **انکار نہ کہ صفر**؛ (۳) `ProductService.SetRetailPrice` صرف `retail_paisa` لکھتا ہے، Tx کے اندر `RequireProductWriter`، اور وہی `product_edit` + `price_change` آڈٹ (cost/پیک/ریک/زمرہ غیر متاثر)؛ (۴) `PosViewModel.EditCartLine`: `canSaveShelf = _user.CanManage && CurrentAllowance.EditRate`، `PerUnit = Packs.PerUnit(...)`، اور **پہلے شیلف سیو — کامیابی پر ہی کارٹ لائن** (ناکامی پر بل بھی نہیں بدلتا)۔ **چار خانے** ڈائیلاگ میں الگ الگ سطروں پر: Original price / Discount / Discount % / Final price — Original ہمیشہ `SavedRatePaisa`۔ **حدود:** نسخہ نہیں بڑھایا؛ مالی فارمولا/ڈسکاؤنٹ رول/پرافٹ میتھڈ/بل راستہ/تاریخی بل نہیں چھیڑے؛ `check_repo.py` **164/164** (+`check_shelf_price_save_part_a`؛ تین منفی probes سرخ)؛ ۷ نئے کیس، **متوقع 4447**؛ **CI ہری: run 47033905982 (01244a3) — 4447/4447**۔ [رپورٹ](PART-A-SHELF-PRICE-SAVE-URDU.md)۔

> **D-136 (2026-12-02) — پوائنٹ ۳ / حصہ ۳: کاؤنٹر بِل کی مستقل شناخت (PT-142؛ کوئی نئی ریلیز نہیں — v0.174.0 Hibiscus برقرار):** مالک: «پوائنٹ ۳»۔ منصوبہ: «درخواست کی مستقل شناخت … محفوظ نتیجہ، نامعلوم انجام … مالی فارمولے/تاریخی بل نہ چھیڑیں۔» **پہلے سے موجود:** `operation_identity` (040) + `OperationIdentityService`، اور چھ راستے جڑے (پروڈکٹ، واپسی، وصولی، سپلائر ادائیگی، خرچ، مال نکلنا)؛ **کاؤنٹر بِل نہیں جڑا تھا**۔ **اصلاح:** (۱) نیا عمل `sale.create` + سوال «کیا یہ بل بلوں کی تاریخ میں درج ہے؟»؛ (۲) `SaleService.Create(input, user, operationId = null)` — شناخت **مواد** سے (tendered شامل نہیں)؛ Tx A pending، Tx B میں **بل + committed ایک ہی ٹرانزیکشن**؛ وہی شناخت = **وہی بل نمبر** + وارننگ، نیا بل نہیں؛ مواد بدلا = انکار؛ interrupted = مالک کی تصدیق تک انکار؛ (۳) `DraftService.PostSale` بِل کی شناخت اپنے **ٹرمینل draft** سے بناتا ہے (`sale.post.<draftId>`) — صفحے کو کچھ یاد نہیں رکھنا، اور «ایک draft = زیادہ سے زیادہ ایک بل»؛ (۴) **پرانی چوکیاں جوں کی توں** (دراز، Tx کے اندر اجازت، Save-link-post، draft CAS) — اسی لیے شناخت `Save` کے اندر مکمل ہوتی ہے۔ **حدود:** نسخہ نہیں بڑھایا؛ پوائنٹ ۶ نہیں چھیڑا؛ کوئی مالی فارمولہ/نمبرنگ/CAS نہیں بدلا؛ کوئی نئی مائیگریشن نہیں؛ `check_repo.py` **163/163** (+`check_sale_identity_portion3`؛ دو منفی probes سرخ)؛ پہلی CI نے دو حقیقی نقص پکڑے (**پرانی pending سطر ہر اگلا بل بند کر دیتی** → اب دوبارہ اپنائی جاتی ہے؛ **دو بل ایک ساتھ** → اب `Interlocked` سے دوسرا صاف انکار)؛ Conflict کا پیغام الگ، اور ہر ناکامی پر سطر بند (کوئی بل ہمیشہ «جاری» نہ رہے)؛ ۶ نئے کیس، **متوقع 4440**؛ **CI ہری: run 47023177629 (af8154b) — 4440/4440**؛ خریداری/اسٹاک گنتی کی persistent شناخت **اگلے حصے** میں۔ [رپورٹ](PART-P3-BILL-IDENTITY-URDU.md)۔

> **D-135 (2026-12-02) — پوائنٹ B3: ایک کمپنی کے کئی REPs، ہر ایک کا اپنا دن اور اپنا ہفتہ (PT-141؛ کوئی نئی ریلیز نہیں — v0.174.0 Hibiscus برقرار):** مالک: «کمپنی کے دو REPs بھی ہو سکتے ہیں — ایک ہی دن یا مختلف ہفتے/دن؛ ریکارڈ اور شڈول کا طریقہ ہونا چاہیے۔» **جانچ:** ڈاکٹر **پہلے سے موجود** تھے (کسٹمر + قسم doctor، بل پر ڈاکٹر)، مگر REP صرف تین کالموں میں = **ایک کمپنی، ایک REP، ایک دن**۔ **اصلاح:** (۱) نئی جدول `company_reps` (مائیگریشن `043`): `company_id`/`name`/`phone`/`visit_day`/**`visit_weeks`**/`note`/`active`؛ (۲) `RepWeeks` — ۱ ہر ہفتہ، ۲ ہر دوسرا، ۳ ہر تیسرا، «طے نہیں» صاف جملہ؛ (۳) `ListCompanyReps`/`SaveCompanyRep`/`RemoveCompanyRep` — وہی نام دوبارہ = اُسی سطر کی اصلاح (جڑواں نہیں)، نیا نام = دوسرا REP، ہٹانا = **غیر فعال، حذف نہیں**؛ (۴) پرانا `SaveRep` اور تینوں پرانے کالم **بدستور** (Excel/CSV درآمد + پروڈکٹس صفحہ نہ ٹوٹے)؛ (۵) Doctors صفحہ: «All reps of this company» فہرست (نام·نوٹ·شڈول·فون)، ہٹانے کا بٹن، اور نیا چھوٹا فارم (نام/فون/نوٹ + **Visits on** + **How often**)؛ دایاں کالم اسکرول + ۴۰۰ چوڑا۔ **مالک کی مثال:** GSK — Imran «Monday · every week» + Zubair «Thursday · every 2nd week»۔ **حدود:** نسخہ نہیں بڑھایا؛ پوائنٹ ۳/۶ شروع نہیں؛ کوئی مالی/اسٹاک/رسید منطق نہیں؛ `check_repo.py` **162/162** (+`check_company_multi_reps_b3`؛ دو منفی probes سرخ — DELETE اور ہفتہ-picker)؛ ۶ نئے کیس، **متوقع 4434**؛ پہلی CI **47016724573 سرخ** (نئے REP پر audit سطر غائب — میرے نئے ٹیسٹ نے پکڑا)، `50a2e86` میں درست؛ **CI 47017613381 سبز** (Repository checks + Release build + 4434 synthetic کیس + page smoke)۔ [رپورٹ](PART-B3-MULTI-REPS-URDU.md)۔

> **D-134 (2026-12-02) — پوائنٹ B1/B2: سپلائرز میں بڑا «+ Add supplier» اور کسٹمر کا بڑا «New customer» (PT-140؛ کوئی نئی ریلیز نہیں — v0.174.0 Hibiscus برقرار):** مالک نے پوائنٹ A کے ساتھ دو اور کہے۔ **B1:** «سپلائرز میں داخل ہوتے ہی add-new-supplier کا بٹن ہونا چاہیے… ورنہ ایک بڑا واضح «+»/«Add Supplier» بٹن لگاؤ۔» **کوڈ کی جانچ:** سپلائر صفحے پر کوئی بٹن/فارم **نہیں** تھا؛ بنانے کا فارم صرف `PurchasesView` کی گھنی سطر میں چھوٹا «Ghost» بٹن تھا۔ **اصلاح:** (۱) سرے پر «+  Add supplier» (FontSize 15/Primary/Padding 18,8) اور فہرست کے خانے میں دوسرا ایسا ہی بٹن؛ (۲) نیا «New supplier» کارڈ (Name/Phone/Agency + مالک کے اضافی سوالات + Add/Cancel)؛ (۳) کھلتے ہی کھاتہ اور SR کا حصہ چھپتے ہیں؛ (۴) محفوظ کرنا پرانے راستے سے: `Partners.CreateSupplier` + `PostingAttemptGuard` (کوئی نیا اصول نہیں)؛ (۵) `CanAddSupplier => _user.CanManage && CanWork` — بٹن کیشیئر کو **نظر ہی نہیں آتا**؛ (۶) کامیابی پر تلاش خالی کر کے نیا نام منتخب۔ **B2:** «کسٹمر کا New بڑا اور نمایاں ہو — کھاتہ کے عنوان پر یا اوپر۔» «+  New customer» (FontSize 15) کھاتہ کے عنوان پر، اور فہرست کا بٹن 11→**14**۔ **حدود:** نسخہ نہیں بڑھایا؛ پوائنٹ ۳/۶ شروع نہیں؛ کوئی مالی/اسٹاک/رسید منطق یا اسکیما نہیں؛ کوئی نیا C# کیس نہیں (WPF دکھاوٹ — ٹیسٹ صرف Core دیکھتے ہیں)، متوقع **4428** برقرار؛ `check_repo.py` **161/161** (+`check_add_supplier_and_customer_buttons`؛ دو منفی probes سرخ ثابت)؛ **Windows CI 47014631104 سبز** (`c35f262`؛ Repository checks + Release build + synthetic suite + page smoke)۔ **B3 (کئی REPs + الگ دن/ہفتے) باقی — نئی جدول درکار۔** [رپورٹ](PART-B-SUPPLIER-CUSTOMER-BUTTONS-URDU.md)۔

> **D-133 (2026-12-02) — پوائنٹ A: ترمیم شدہ ریٹ پر «اصل قیمت» نہ بدلے، ڈسکاؤنٹ Rs/% اور فائنل نظر آئے (PT-139؛ کوئی نئی ریلیز نہیں — v0.174.0 Hibiscus برقرار):** مالک: «دوا ۵ گرام، اصل قیمت ۳۰۰، ڈبل کلک کر کے ریٹ ۲۵۰ کر دوں تو Original Price ۵۰۰ دکھاتا ہے؛ اصل ۳۰۰ ہی رہے، Discount Rs، Discount % اور Final Price بھی دکھے۔» **جڑ:** `Recalculate` تینوں خانے `SaleLinePricing.GrossPaisa` سے بھرتا تھا، اور Core اُسے ترمیم شدہ ریٹ × مقدار سے بناتا ہے (۲۵۰×۲=۵۰۰)۔ **اصلاح:** (۱) لائن اپنا **شیلف ریٹ** `PosCartLine.SavedRatePaisa` میں لینے کے وقت ہی کاپی کرتی ہے (held/whole-cart restore دونوں راستے، دوا کیٹلاگ سے نکل جائے تو park شدہ ریٹ fallback)؛ (۲) سارا حساب نئے `Core/Utils/LineMoneyDisplay` میں — `OriginalPaisa(مقدار، شیلف ریٹ)`، `DiscountPaisa = Original − Final` (منفی کبھی نہیں)، `DiscountPercentText` ایک اعشاریہ؛ (۳) `SetLineAmounts(original, final)` جہاں Final = Core کا `NetPaisa`؛ (۴) گرڈ میں نیا **Discount %** کالم، پرانا ڈریگ آرڈر بدستور؛ (۵) ایڈٹ ڈائلاگ Apply سے **پہلے** وہی چار نمبر دکھاتا ہے؛ (۶) بِل پر «Below shelf price: −Rs N» صرف تب جب کچھ ٹائپ ڈاؤن ہوا ہو (بِل کا Discount خانہ ۰ ہی رہتا ہے کیونکہ ٹائپ شدہ ریٹ بِل ڈسکاؤنٹ نہیں)۔ **نتیجہ (مالک کی مثال):** Original 300 · Discount −50 · 16.7% · Final 250۔ **حدود:** نسخہ نہیں بڑھایا؛ پوائنٹ ۳/۶ شروع نہیں؛ کوئی مالی/اسٹاک/رسید/PDF منطق نہیں بدلی؛ کوئی اسکیما/مائیگریشن نہیں؛ `check_repo.py` **160/160** (+`check_pos_original_price_part_a`؛ منفی probe: پرانی `priced.GrossPaisa` واپس لگائیں تو گیٹ سرخ)؛ ۶ نئے کیس، **متوقع 4428**؛ **Windows CI 46964274656 سبز** (`cdce23f`؛ Release build + مکمل synthetic suite + page smoke، تمام ۱۴ مرحلے)۔ [رپورٹ](PART-A-ORIGINAL-PRICE-URDU.md)۔

> **D-132 (2026-12-02) — پوائنٹ ۲ کی تین اصلاحیں، PT-138 (کوئی نئی ریلیز نہیں — v0.174.0 Hibiscus برقرار):** مالک نے پوائنٹ ۲ قبول نہیں کیا اور تین اصلاحیں دیں؛ تینوں نافذ۔ **(۱) اکٹھی لائن:** «اگر ایک انتباہ میں کئی دوائیں ہوں … پروڈکٹس صفحہ اس انتباہ کی ساری دواؤں کے ساتھ کھلے۔ سب سے خراب والی سب سے اوپر نمایاں ہو۔ صرف ایک دوا مت دکھاؤ» — `AlertItem.ProductIds` (ترتیب استفسار والی: کم ترین اسٹاک/قریب ترین میعاد پہلے)، `AlertService.Distinct` تین اکٹھی لائنوں پر، `AlertRow.ProductIds`، `ShellViewModel.GoToAlertedProduct → FocusProductGroup`؛ گروپ `Items.Move` سے اوپر، سب سے خراب منتخب، باقی فہرست نیچے، کوئی حذف نہیں۔ **(۲) مینو:** «رائٹ کلک مینو سے «یاد دہانی ہٹائیں» والا خانہ ہٹا دو۔ صرف «ختم کریں، وجہ کے ساتھ» رہے گا۔ نیچے «مالک نے ختم کیے» والی فہرست میں «واپس لائیں» ویسا ہی رہے گا» — `BuildRowMenu` میں صرف ایک `MenuItem` (End)؛ «Put this reminder away»/«Open this alert» نکلے؛ `EndedMenu` بدستور؛ کھولنا ڈبل کلک + دائیں پین «Open the picked alert» بٹن۔ **(۳) بلیک باکس:** «پہلے سے آخری ۳۰ دن دکھاؤ، مگر اوپر تاریخ کی حد نظر آئے اور اسے بدلنے کا خانہ بھی ہو، تاکہ ۷ دن یا اپنی تاریخ بھی دیکھی جا سکے» — `AuditViewModel` ڈیفالٹ `Last30`، `RangeLabel` (جملہ)، `DateTime? FromDate/ToDate` (خالی = اُس طرف حد نہیں)، `ApplyDatesCommand` + «Show these dates»/Enter، چاروں پرانے بٹن اُنہی خانوں کو بھرتے ہیں، الٹی تاریخیں صرف صاف جملہ اور کوئی پڑھائی نہیں؛ `ShowCashShiftLines` بھی وہی ۳۰ دن + خانے۔ **حدود:** نسخہ نہیں بڑھایا؛ پوائنٹ ۳ اور ۶ شروع نہیں؛ کوئی مالی/اسٹاک/رسید/PDF منطق نہیں بدلی؛ `check_repo.py` **159/159** (+`check_alert_point2_corrections`، تین negative probes)؛ ۴ نئے کیس، **متوقع 4422**؛ **Windows CI 46958511185 سبز (4422/4422، 0 فیل، 33 پرانی وارننگ)**؛ **پوائنٹ ۲ مالک کی فزیکل قبولیت کے بعد ہی بند ہو گا**۔ [رپورٹ](POINT-2-CORRECTIONS-URDU.md)۔

> **D-131 (2026-12-02) — POS سرچ لے آؤٹ تین (PT-137)، v0.174.0 Hibiscus برقرار (مالک نے ورژن نہیں بڑھایا):** مالک کا فرمان: «سیل پی او ایس کے تینوں لے آؤٹ بنانے ہیں، ایک نہیں چننا… سیٹنگ میں جا کر جو لے آؤٹ چاہوں وہ چن سکوں۔» نفاذ: `pos.searchLayout` (side|dropdown|fullscreen) — side=موجودہ reserved pane (ڈیفالٹ)، dropdown=فل کارٹ+ٹاپ سرچ میں 50% اونچائی تفصیلی لسٹ، fullscreen=فل کارٹ+ٹاپ سرچ میں مکمل اسکرین فوٹو-کارڈ گرڈ (300×252)؛ Settings→App name & icon→«POS layout» owner-only ComboBox، appearance picker کا ہی preview pattern (بدلتے ہی open counter فوری؛ Save=ہمیشہ کے لیے؛ reopen=saved)؛ غیر مالک save dictionary میں key travel نہیں کرتی (owner-gate SettingsService میں بھی)؛ corrupt/missing ⇒ side؛ migration `042`؛ پورا cart rebuild نہیں — صرف column width+visibility، in-flight bill محفوظ؛ پرافٹ میتھڈ/ڈسکاؤنٹ حساب/کارٹ کالم reorder/رسید·PDF **برقرار**؛ ہر لے آؤٹ میں photo/نام/Generic/strength/pack/موجودہ اسٹاک (کم اسٹاک WarningBrush — ReorderLevel پر)/ریٹ/فارمولا/کارٹ نظر آتے ہیں؛ `check_repo.py` **157/157** (1 additive pin؛ کوئی weaken نہیں)؛ کوئی نیا public C# assertion نہیں — **متوقع کل 4383 برقرار**؛ **Windows CI رن 46805982782 سبز** (`26c3081`: Release build + synthetic suite + WPF page smoke)؛ عملی قبولیت کھلی۔ [رپورٹ](POS-SEARCH-LAYOUTS-URDU.md)۔

> **⏳ PT-135 / D-129 — حصہ ۹ (دوسرا حصہ): Windows print-to-PDF (الف) + دونوں رازداری حدود (ب) + سب ۱۱ راستے preview-first (ج)؛ v0.174.0 Hibiscus؛ عملی قبولیت کھلی:** مالک کے چار جوابات (2026-12-02: **الف** = Windows A4 print-to-PDF — WhatsApp attach والا PDF اسی راستے سے، تاکہ اردو ٹھیک نظر آئے؛ Courier صرف اندرونی/storage؛ printer-selection+preview کا پہلے سے طے شدہ door برقرار؛ layout/pages/business logic/receipt-PDF رویہ کچھ نہیں چھیڑا؛ **ب** = «both» — (1) Product history کھلی اسکرین پر permission منسوخی فوراً چھپے + DataGridColumn audit + مدل-سطح `ProfitKnown` («hidden»)، (2) جامع لاگ redaction — `LogService.Write` (ہر سطر + پوری exception dump)، `BindingWatch`، `Program.Main` account-name سطر؛ (3) **ج** = «all_preview» — سب ۱۱ Windows A4 راستے (Reorder, Recovery, Shift, StockTake, Expenses, Returns, Provisional, Purchases, Customers + WindowsExternalDoor Sales/Product) preview-then-print؛ **حصہ ۷ کی عملی قبولیت تاحال کھلی**) کے بعد «نیکسٹ» پر نافذ۔ **SaleHistory کا «Print return to Windows…»** مالک کی ۱۱ فہرست میں نہیں — reprint-audit اصل پرنٹ کے ساتھ منسلک رکھنے کی وجہ سے جان بوجھ کر براہِ driver؛ Reports/ProductHistory کے status کا جھوٹا «Submitted…» ٹیکسٹ بھی بدل کر «Print preview closed.» کیا گیا۔ **متوقع کل 4383 برقرار** (کوئی نیا public C# assertion نہیں؛ `RUN-TESTS.cmd EXPECTED=4383`)؛ `check_repo.py` **156/156**؛ grammar pass: 539 فائلیں error-node پاک، 5,577 static calls + 12,125 member references resolved؛ direct-windows probe اب preview-first shape پِن کرتا ہے (22→35 mutations) اور pdf-export probe WhatsAppFlow پر Courier نہ ہونے کے pins رکھتا ہے (17→20)। **Windows CI رن 46793372823 سبز** (`3074afc`: Release build + synthetic tests + WPF page smoke؛ پچھلا سبز رن 46768614525)۔ کچھ نہیں چھیڑا گیا: خام تھرمل، منفرد فائل نظام (حصہ ۲)، مدت کا حساب، مالی پوسٹنگ، رسید/PDF سفید کاغذ، guide theme/fixed rail، رہائی رنگ Poppy، XAML layout۔ [حصہ ۹ دوسرا حصہ رپورٹ](PART-9-SECOND-HALF-URDU.md)؛[حصہ ۹ رپورٹ](PART-9-PAGE-PREVIEW-URDU.md)؛[حد فہرست](PART-9-OPEN-LIMITS-URDU.md)۔
>
> **⏳ PT-134 / D-128 — حصہ ۹ (پہلا حصہ): «عین صفحہ وار پیش نظارہ»، v0.174.0 Hibiscus؛ فیصلہ-آزاد حصہ، حصہ مکمل نہیں:** مالک کے «نیکسٹ» (اصل «next» جس میں حصہ ۹ کی اجازت سمجھی گئی) کے تحت صرف فیصلہ-آزاد صفحہ وار preview نافذ — نیا `PagePreviewWindow` (FlowDocumentReader) = وہی FlowDocument جو Windows driver کو جاتا ہے (ISOA4 حوالہ 740×1040)؛ «Pages / صفحہ وار» print-preview میں؛ ہر کلک fresh rebuild؛ cached fallback نہیں؛ thermal stale-copy بگ درست؛ WindowsPrintSmoke ۱۱→۱۶؛ کوئی مالی/رسید/PDF/رہائی رنگ تبدیلی نہیں؛ **متوقع کل 4383** (4381+۲ پرانی برقرار)؛ `check_repo.py` 156/156؛ probes سب PASS۔ **حصہ ۹ مکمل نہیں — باقی:** (الف) PDF اردو کا راستہ (Courier retained / embedded Urdu TTF / Windows print-to-PDF route)، (ب) رازداری کی کون سی حدود اسی حصے میں بند ہوں (Product history فوری masking / جامع لاگ redaction / تینوں / الگ حصے)، (ج) باقی 11 Windows A4 راستوں کو preview میں لانا — الگ flow فیصلہ، (د) عملی قبولیت۔ **Windows CI 46768614525 سبز** (`413f551`)؛ پہلا رن 46767444420 سرخ (smoke assertion) تدارک بر سر — عملی قبولیت کھلی۔ [حصہ ۹ رپورٹ](PART-9-PAGE-PREVIEW-URDU.md)؛[حد فہرست](PART-9-OPEN-LIMITS-URDU.md)۔
>
> **⏳ PT-133 / D-127 — حصہ ۷ (کاؤنٹر/پروفائل/چھانٹی/کاروباری تاریخ)، v0.173.0 Lantana؛خودکار static جانچ کامیاب، Windows CI اور عملی قبولیت کھلی:** مالک کے «نیکسٹ» اور اس کے جوابات (کاروباری تاریخ = ہمیشہ مقامی موجودہ تاریخ — local_only؛ Full screen = **نیا الگ Settings ٹک**، صرف maximize + taskbar hide، Focus Guard سے بالکل الگ؛ ہر بٹن پر ہلکی press reaction — shared styles سے؛ POS = کارٹ کے منظور شدہ کالم (Item/Unit/Qty/Rate/Pricing — **پہلے سے موجود، تبدیل نہیں ہوئے**) + تلاش خانے پر **clear (×)**؛ خرید سپلائر = **متعلقہ پہلے (ترجیحی، پھر genuine history)، کوئی سپلائر چھپتا نہیں**، «Add supplier» راستہ وہی؛ یکساں person card گاہک/سپلائر/ڈاکٹر پر — **Edit/Photos بٹن پرانی جگہوں پر، کارڈ سے باہر** — اور دوسرے سوال-جواب کے بعد تصریح: card تینوں صفحوں پر، actions باہر؛ buttons reaction = پہلا انتخاب، ہلکا، کوئی glow/tick/shake نہیں؛ کامیابی/ناکامی = status text) پر حصہ ۷ نافذ — Settings میں نیا **«Full screen»** ٹک (`lockdown.fullscreen`، ڈیفالٹ off، صرف مالک، audited path، `SetUiOnly`بند)؛ window maximized + minimize بکس gone + taskbar hide only؛ **کوئی away detection/prompts/telemetry نہیں**؛ کھلنا/Settings Save پر فوراً لاگو؛ صرف full-screen+minimize پر فریم واپس (کوئی episode نہیں)؛ نیا shared **`PersonCardView`** (تصویر/initials + نام + ۳ ہلکی لائنیں + دائیں metric) Customers/Suppliers/Doctors پر؛ Doctors پر صرف قطار منتخب ہونے پر (نئی grid row)؛ POS × تلاش خانے پر؛ خرید picker ordering (directory متعلقہ اوپر، باقی name order — filter نہیں)؛ ہر button style میں IsPressed (0.96 scale + opacity dip)؛ نیا Core `GetSupplierDirectoryRanks` + model `SupplierDirectoryRank`؛ **متوقع کل 4383** (4381 + 2 نئے assertions؛ RUN-TESTS EXPECTED=4383)؛ `tools/check_repo.py` **156/156**؛ `check_focus_guard_source_negative.py` (60) اور `check_main_settings_source_negative.py` (53) PASS۔ **حدود:** مالی فارمولے/quote/posting/رسید/پی ڈی ایف (white paper)/گائیڈ theme/fixed dark rail/لی آؤٹ/تاریخی بل اصل؛ poppy رہائی رنگ برقرار؛ **Windows CI 46711014159 سبز — تاہم حقیقی تعداد لوگ EOF کی وجہ سے ظاہر نہیں (4383 صرف متوقع)؛ مالک کا اصل PC قبولیت کھلی۔** **(2026-12-01 کا تازہ حکم، ہر حصہ ۷ جواب سے): (۱) `tools/check_repo.py` کی PersonCardView DependencyProperty-aware ایڈیٹ **باقی رکھنے کی صریح اجازت**؛ (۲) حصہ ۹ سے پہلے **حصہ ۷ کی عملی قبولیت پہلے** — [قبولیت چیک لسٹ](PART-7-ACCEPTANCE-URDU.md)؛ (۳) حصہ ۹ سے پہلے **کھلی حدود کی فہرست** دیکھی جائے — [حد فہرست](PART-9-OPEN-LIMITS-URDU.md)۔ حصہ ۹ ابھی شروع نہیں ہوا۔** [رپورٹ](PART-7-COUNTER-PROFILE-URDU.md)۔

> **⏳ PT-132 / D-126 — حصہ ۶ (پوری ایپ تھیم)، v0.172.0 Poppy؛خودکار اور static جانچ کامیاب، عملی قبولیت کھلی:** مالک کے «نیکسٹ» اور اس کے چار جوابات (چار palette + سب کا Light/Dark؛ ترجیح صرف مالک، کاروباری DB میں محفوظ؛ scope: spec جیسا + تمام گرڈ/ہیڈر/منتخب قطار تک؛ **2026-12-01 کے سوال پر: رہائی رنگ اور ڈیفالٹ Poppy برقرار، Marigold/Neem/Neel نئے اضافی انتخاب؛ نام یہی رہنے دیے؛ rail مستقل dark**) پر ایپلication پوری تھیم بدلتی ہے — Settings → **Appearance** میں Poppy (ڈیفالٹ/release colour)، Marigold، Neem، Neel؛ ہر ایک Light/Dark (۸ انتخاب)؛ انتخاب فوراً تمام کھلی ونڈوز/گرڈ/ڈائیلاگ پر لاگو؛ Save پر مالک-صرف audited path `appearance.theme` (settings) میں؛ corrupt/گم row ⇒ خاموش Poppy Light، **row read پر کبھی rewrite نہیں**؛ رسید/PDF (white paper)، گائیڈ کی اپنی تھیم، fixed dark sidebar rail غیر متاثر؛ تمام page hexes theme tokens میں بدل دیے گئے (گرڈ/ہیڈر/سیلیکٹڈ قطار/field/hover/scrim)؛ WCAG AA (≥4.5) har pair پر test-pinned۔ اصل Windows run46694795608: صفر خرابیاں/۳۲ انتباہات؛**4381 کامیاب، صفر ناکام/چھوڑے گئے**، ۲ منٹ ۲۲ سیکنڈ۔ نیا Core projection `AppTheme` + 13 نئے public cases؛ کل 4381 (4368 + 13)؛ 156Python/156 static جانچیں۔ **حدود:** مالی فارمولے/quote/posting/تاریخی بل اصل؛ installer Phase 6 غیر مجاز؛ قبل از خود حصہ ۷ شروع نہیں — [رپورٹ](THEME-APPEARANCE-URDU.md)۔

> موجودہ اختیار/حتمی حدود: [فیصلہ۱۲۵](#decision-d-125) (تازہ ترین؛ حصہ ۵ — کارٹ مقدار کا قدم) اور اس سے پہلے [فیصلہ۱۲۴](#decision-d-124)؛واحد تازہ داخلی دروازہ [ہینڈ آف](../HANDOFF.md)۔ نیچے سابق نتائج اپنے وقت کے ہیں؛تازہ فیصلے کو ان سے منسوخ نہ سمجھیں۔
> **⏳ PT-131 / D-125 — حصہ ۵ کا محدود پہلا مرحلہ، v0.171.0 Poppy؛خودکار اور static جانچ کامیاب، عملی قبولیت کھلی:** مالک کے «حصہ ۵» اور «ہر یونٹ کا اپنا قدم؛ ضرورت نہ ہو تو ڈیفالٹ 0.25؛ ٹائپ سے کوئی اعشاری؛ +/− صرف طے شدہ قدم؛ قدم منفی/صفر نہیں؛ مقدار کبھی اسٹاک سے زیادہ نہیں» پر کاؤنٹر کارٹ میں مقدار بِل کے بغیر بدلی: ٹائپ شدہ اعشاری کوئی بھی قبول (صفر/خالی/غلط خانہ صفر نہیں بنتا)، +/− بٹن منتخب اکائی کے طے شدہ قدم سے (managed `units.qty_step`، migration 041؛ ڈیفالٹ 0.25؛ whole-only 1)، صفر پر تصدیق کے بعد ہی سطر ہٹتی ہے، base یونٹ کی پورے اکائی طلب لازمی، اسٹاک سے زیادہ مقدار روکی گئی، Manage units میں قدم کا خانہ۔ 17 نئے public cases؛ متوقع کل 4368 (4351 + 17)۔ **حدود:** مالی فارمولے/quote/posting راستے، رسید کی شکل اور تاریخی بل بالکل اصل؛ صرف Windows compile/run/WPF acceptance باقی — [رپورٹ](CART-QUANTITY-EDIT-URDU.md)۔ نہ حصہ ۶، نہ عالمی تھیم، نہ installer؛ قبل از خود کوئی نیا حصہ شروع نہیں۔


> **✅ حصہ۵ کے نئے براہِ راست راستوں کی خودکار تصدیق — نسخہ۰٫۱۶۶٫۰:** بارہ الگ ونڈوز/اے فور اعمال،منتخب شناختیں محفوظ،ڈائیلاگ کے بعد تازہ اجازت/ریڈر؛رپورٹ/ہسٹری میں لازمی بیرونی مدت+انتباہ۔ اصل ونڈوز رن۴۶۴۵۴۳۴۴۱۰۶: صفر خرابیاں/۳۲ انتباہات؛۴۲۹۳ کامیاب،صفر ناکام/چھوڑے گئے،۲ منٹ۱۵ سیکنڈ؛الگ۱۱جانچوں والا صفحہ ساز قدم کامیاب۔ ۱۴۱پائتھن/۱۵۶سورس جانچیں،۳۲نئی منفی تبدیلیاں مسترد۔ [اصل ثبوت،فہرست اورحدود](WINDOWS-DIRECT-PRINT-PART5-CONTINUATION-URDU.md)۔ ⏳ اصل بٹن/پرنٹر/ڈرائیور کی عملی قبولیت باقی؛پرانے۳۱۵سروس/ٹیسٹ/SQL اور۲۰۲ڈیسک ٹاپ طریقے اصل؛تھرمل/مالی حساب محفوظ۔ اس قدم کے بعد رک گئے؛حصہ۶/مقدار/انسٹالرنہیں۔


> **⏳ حصہ ۵ کا محدود پہلا قدم — نسخہ ۰٫۱۶۵٫۰؛خودکار جانچ کامیاب:** موجودہ بل/کھاتے کے پیش نظارے میں ونڈوز/اے فور،اجتماعی اے فور کا حقیقی ڈرائیور راستہ،ڈائیلاگ کے بعد تازہ اجازت/دستاویز؛تھرمل اصل۔ حتمی اصل ونڈوز رن۴۶۴۴۹۸۳۲۲۰۷: صفر خرابیاں/۳۲ انتباہات؛۴۲۶۵ کامیاب،صفر ناکام/چھوڑے گئے،۱ منٹ۵۲ سیکنڈ؛الگ۱۱جانچوں والا اصل ونڈوز صفحہ ساز قدم بھی کامیاب۔ ۱۴۰ پائتھن/۱۵۵ سورس جانچیں کامیاب۔ [ثبوت اورکھلی حدود](WINDOWS-PAGE-PRINT-PART5-URDU.md)۔ باقی براہِ راست صفحات اوراصل پرنٹر قبولیت ابھی کھلے؛پورا حصہ۵مکمل نہیں،حصہ۶/انسٹالرشروعنہیں۔ اس محدود قدم کے بعد رک گئے۔


> **✅ حصہ ۴ کی خودکار تصدیق — نسخہ ۰٫۱۶۴٫۰:** کھلی ہسٹری میں موجودہ اجازت/سیشن کے مطابق لاگت،منافع اور مجموعوں کا کیش صاف؛کالم کی بائنڈنگ درست۔ اصل حتمی ونڈوز رن۴۶۴۰۸۶۶۷۰۰۷: صفر خرابیاں/۳۴ انتباہات؛۴۲۴۲ کامیاب،صفر ناکام/چھوڑے گئے،۲ منٹ۲۰ سیکنڈ۔ ۱۳۹ پائتھن،۱۵۴ سورس جانچیں؛۲۷ نئی منفی تبدیلیاں مسترد۔ [اصل لاگ،ابتدائی فکسچر ناکامی اورحدود](PRODUCT-HISTORY-LIVE-MASK-PART4-URDU.md)۔ ⏳ اصل ونڈوز/دوسرے کاؤنٹر کی دستی قبولیت باقی؛دوسرے کاؤنٹر کی جانچ ایک سیکنڈ کے وقفے سے،صفر تاخیر کی ضمانت نہیں۔ پہلے تین حصے،اصل مالی حساب،گائیڈ اورانسٹالر محفوظ؛اس حصے کے بعد رک گئے۔


> **✅ PT-123 — حصہ۳ کی خودکار تصدیق، v0.163.0 Hoya:** بیرونی ڈیٹا الگ،profit/lifetime fields نہیں؛پہلے کا بقایا صرف عدد،منتخب مدت کی مکمل انٹریز/اشیا اورالگ مجموعے،بعد سےآج تک صرف خالص تبدیلی کا عدد۔ ہرaccount/report/historyoutputپر مدت+وارننگ؛singlebillاصل،مدت نہیں۔ اصل Windows run46404867029: صفرخرابیاں/۳۴انتباہات،۴۲۰۳کامیاب/صفرناکام/صفرچھوڑے گئے،۱منٹ۴۱سیکنڈ؛نئے۴۴casesشامل۔ ۱۳۸Python اور۱۵۳staticجانچیں کامیاب۔ [اصل لاگ،ابتدائیcompilerدرستگی اورحدود](EXTERNAL-DOCUMENTS-PART3-URDU.md)۔ ⏳ اصلWindowsUI/پرنٹرعملیقبولیت الگ باقی۔ پہلےدوحصےاورتمامپرانےtests/services/SQL/گائیڈاصل۔ فوری کھلیhistorymaskingاگلاالگکام؛اسحصےکےبعدرکگئے۔


> **✅ PT-122 — صرف حصہ۲ کی خودکار تصدیق:** v0.162.0 Peperomia،منفرد پی ڈی ایف نام،exclusive عارضی فائل اورمکمل بند ہونے کے بعد no-replace حتمی نام۔ اصل Windows run46383370656: صفرخرابیاں/۳۴انتباہات؛۴۱۵۹کامیاب/صفرناکام/صفرچھوڑے گئے،۱منٹ۴۷سیکنڈ۔ ۱۳۶Python جانچیں اور۱۵۲static checks کامیاب۔ [نفاذ،لاگ اورحدود](PDF-UNIQUE-EXPORT-PART2-URDU.md)۔ پہلاcartحصہ قبول،بالکل اصل؛حصہ۳شروعنہیں کیا۔ باہرprofit/lifetime خریداری نہیں،singlebillپرمدت نہیں،کھاتےپرہربارمدت+warning؛مقدارکاقدم۱اورtypeddecimal کی تازہ ہدایات رپورٹ میں درج،ابھینافذ نہیں۔ اس حصے کے بعد رک گئے؛اگلاحصہ خودسےشروعنہ کریں۔


> **⏳ PT-121 — مالک کے دس فیصلوں کا مشترک منصوبہ؛صرف پہلا محدود حصہ:** v0.161.0 Fittonia میں Remove صرف منتخب cart row ہٹاتا ہے؛null/stale/busy/current-access پر انکار،اصل quote اورتمام185 C# testfiles/4131cases/39SQL/81services محفوظ۔ [رائے،ترتیب،باقی سوال اورجانچ](TEN-DECISIONS-PLAN-AND-CART-REMOVE-URDU.md)۔ Guide content/design اصل؛نیا Next/Previous/right-click صرف آئندہ محدود اجازت،ابھی نہیں بنایا۔ ✅ نئی Windows run46375735074 کامیاب:0errors/34warnings،4131PASS/0FAIL/0SKIP؛135Python checks کامیاب۔ ⏳ اصل WPF row-click قبولیت الگ باقی۔ اس حصےکےبعدرکیں،باقیحصےخودسےشروعنہکریں۔


> **✅ PT-120 — نئی اصل Windows Release build/tests کامیاب:** 0 errors/34 warnings؛4131 PASS/0 FAIL/0 SKIP،2m17s؛run46370028069۔ مالک کی گائیڈ قبولیت برقرار؛134 Python scripts بھی کامیاب۔ [نتیجہ،باقی جامع کام اور403 کی وضاحت](COMPLETION-AND-403-CLARIFICATION-URDU.md)۔ Settings endpoint کا403 workflow چلانے کی رکاوٹ نہیں؛⏳ پوری ایپ کی آخری تکمیل/عملی قبولیت اورinstaller ابھی باقی۔


> **✅ PT-119 — مالک نے گائیڈ مکمل آزما کر منظور کر دی؛ مزید گائیڈ تبدیلی نہیں چاہیے۔** v0.160.1 کے 4131/4131 Windows tests بھی PASS ہیں۔ [قبولیت اور ٹیسٹ انسٹالر کی حیثیت](GUIDE-ACCEPTED-INSTALLER-READINESS-URDU.md)۔ ⏳ یہاں Windows/.NET/Inno دستیاب نہیں اور کوئی فعال build workflow نہیں؛ Setup.exe نہیں بنی۔ باقی ایپ کی جانچ اور production launch الگ ہیں۔ صرف documentation بدلی ہے۔


> **✅ PT-118 — مالک کا اصل Windows v0.160.1 Calathea:4131 PASS/0 FAIL/0 SKIP/4131،7m35s؛ALL GREEN۔** [اصل نتیجہ اور باقی حدود](GUIDE-CALATHEA-WINDOWS-VERIFIED-URDU.md)؛چھ پرانی GuidePreference failures اب اس suite میں باقی نہیں،4131 کو UNRUN نہ کہیں۔ ⏳ نئی Desktop/UI theme-switch crash/DPI قبولیت،34 سابق warnings اور binding review الگ باقی؛یہ پورے app/installer کی منظوری نہیں۔ صرف docs؛code/tests/version اصل،نیا feature یاportion6/installer نہیں۔


> **⏳ PT-117 — اصل Windows v0.160.0:4125PASS/6FAIL/4131،7m30s؛Core/Tests/Desktop build کامیاب،34 warnings/0 errors:** چھ failures صرفGuidePreferenceTests،الگ اصلtheme-switch frozen-brush crash؛v0.160.1 Calathea میںIsValid پرJsonIgnore،Read میںexplicit InvalidDataException catch اورguide-local brush replacement/live DynamicResource consumers۔ [وجہ،اصل نتیجہ،محدود اصلاح،rerun](GUIDE-PREFERENCES-WINDOWS-FIX-URDU.md)؛تمام185 testfiles/4131cases/39SQL/81 business services/layout اصل۔ نیاWindows rerun UNRUN،warnings/UI-DPI قبولیت باقی؛نہ نئےfeatures/portion6/installer۔


> **⏳ PT-116 — v0.160.0 Maranta، منظور شدہ guide حصہ2:** «next» پر clickable measured path/دو قطاریں+مزید راستہ،بائیں overlay/pin،article title+outline اسی scroll میں،صرف guide کی PC-local per-login پسند (columns/text/theme/reset)۔ [نفاذ،identity کی حد،Windows قبولیت](GUIDE-APPROVED-PART2-URDU.md)؛183 پرانے testfiles/39SQL/81 business services/اصل guide محفوظ،32 additive public cases،4131 متوقع UNRUN۔ Window1020×740 اصل؛260/sidebar اورheader/DPI fit ابھی Windows پر ناپنا باقی۔ دونوں code حصوں کے بعد رکے؛نہ portion6/durable identity/installer،نہ نیا runtimePASS۔


> **⏳ PT-115 — v0.159.0 Myosotis، منظور شدہ guide حصہ1:** تازہ اجازت کے مطابق صرف compact LTR toolbar، الگ X/label–gap–Home–Back اور بائیں`>>`؛چھ bilingual icon cards،actual desired-width columns/max2 pinned۔ [نفاذ،عبوری فرق،Windows قبولیت](GUIDE-APPROVED-PART1-URDU.md)؛182 پرانے testfiles/39SQL/guide/business source اصل،20 additive public cases،4099 متوقع UNRUN۔ Windows/WPF/DPI measurements باقی؛حصہ2 (clickable path/left sidebar/article/preferences) شروع نہیں،منظوری پر رکے۔ پچھلاWindows4038PASS/21FAIL تاریخی نتیجہ برقرار،نیاPASSنہیں۔


> **⏳ PT-114 — v0.158.4 Lunaria،Startup recovery source blocker:** «next» پر receipt verification میںReadسےRequireEditکےwrite-Txguardکاتضادملا؛صرفMatchesStartupRecoveryمیںTx،generalguard/اصلreceipt/DB-firstmanual+audit/Windowsbest-effort/replaypolicyاصل۔ [وجہ/محدودثبوت/باقی](STARTUP-RECOVERY-TRANSACTION-URDU.md)؛پرانیغلطstaticReadexpectationدرست،نہbypass۔ تمام182C#testfiles/39SQL/StartupService/Database/Desktopاصل،4079casesبرقرارUNRUN۔ اصلWindowsv0.158.1نتیجہ4038PASS/21FAIL/4059ہی؛نئےfixسے20Startupfailuresحلشدہنہیںکہے،Windowsrerun/fullerrorsدرکار۔ Guidegridروکا،نہ6/installer۔

> **⏳ PT-113 — اصل Windows v0.158.1 Primula:4038PASS/21FAIL/0skip/4059،7m50s:** یہنیاactualنتیجہہے،نہfullgreen؛commit/SDK/Desktopproofنہیں۔ GuideاگلاgridقدمروککرصرفProvisionalMoneytestکیgappedfixtureدرست:001–023پھر024–039،اصل4INSERTs/مالیassertionsبرقرار؛productionSQL/runner/startup/guideاصل۔ [وجہ/ثبوت/باقی](PROVISIONAL-MIGRATION-FIXTURE-URDU.md)؛نیاv0.158.3Nerine/4079casesبرقرار،WindowsrerunUNRUN۔ StartupRecovery19+StartupClose1ابھیکھلے؛اگلےboundedreviewکیلئےاصلErrorMessage/stackیاfulltest.logدرکار،نہاندازےسےpolicyfix،نہ6/installer۔

> **⏳ PT-112 / D-123 — v0.158.2 Scilla،guide Step3:** «next» پر sidebar ہر نئی view میں بند،arrow سے zero-reservation overlay،Pin سے260+16 جگہ؛کم width/height پر temporary overlay،جگہ واپس تو Pin بحال،Unpin overlay۔ Search/tree state اصل؛Step1/2 برقرار۔ Shell کی صرف guide-entry focus call بدلی تاکہ hidden search sidebar نہ کھولے؛Docs Loaded بھی visible entry۔ [نفاذ/ثبوت/Windows باقی](GUIDE-REDESIGN-STEP3-URDU.md)؛20 نئے public tests،4079 متوقع **UNRUN**،181 پرانے testfiles/39 migrations/guide content اصل۔ Measured Auto/2/3 grid/preferences/themes/search/resume بعد کےsteps؛نہ WPF/runtime PASS،نہ پرانےfailuresحل،نہ6/installer۔

> **⏳ PT-111 / D-123 — v0.158.1 Primula،guide Step2:** «next» پر چھ homecards برقرار،الگ compact direct-child directory اور مکمل article کے اوپر clickable heading outline سورس میں؛heading jump نیا Back درجہ نہیں۔ Directory کے تمام authored blocks/tables «اس حصے کی مکمل رہنمائی» سے دستیاب،ایک main scroll؛Step1 Back/Esc/directClose/breadcrumb برقرار۔ [نفاذ/جانچ/Windows باقی](GUIDE-REDESIGN-STEP2-URDU.md)؛14 نئے public tests،4059 متوقع **UNRUN**،180 پرانے testfiles/39 migrations/guide content اصل۔ Sidebar overlay/pin،measured grid،preferences/themes/search/resume بعد کے steps؛نہ full WPF/Windows PASS،نہ پرانے failures حل،نہ6/installer۔

> **⏳ PT-110 / D-123 — v0.158.0 Freesia،guide Step1:** مالکنےپورانقشہاورقدم وارcodeمنظورکیا؛ابصرفstructuralBack/Esc،homeسےclose،بڑاگولdirectCloseاورdisplay-onlybreadcrumbسورس میں؛thirdHomebuttonنہیں۔ [حتمیفیصلے/نفاذ/باقی](GUIDE-REDESIGN-STEP1-URDU.md)؛12نئےpublictests،4045متوقع،نیاWindows/WPFUNRUN۔ تمام179پرانےtestfiles/39migrationsاصل۔ چھبڑےحصے،scrollکمکرنا،فیloginlocalpreferencesاورباقیhybrid/overlay/pin/grid/theme/search/resumeآئندہقدموںمیں؛ابھیمکملنہیں۔ نئیصریحguideاجازتپچھلےProvisionalMoneyاگلےکامکیترجیحبدلتیہے،ناکامیاںحلنہیںہوئیں؛6/installerنہیں۔


> **⏳ PT-109 — v0.157.4 Nigella:** صرفCatalogmigrationtestکیgappedlegacyfixtureدرست:001–025پھر026–039؛پہلے031–039بھیچلنےسے039کوunitsنہیںملتاتھا۔ [اصلوجہ/محدودثبوت/حدود](CATALOG-MIGRATION-FIXTURE-URDU.md)؛اصلcompany/link/unitassertionsبرقرار،exactledger/idempotency/integrityاضافی؛39productionmigrations/servicesاصل،4033casesبرقرار۔ Ownerv157.1اصل4009PASS/24FAIL؛نیاWindowsrerunباقی۔ اگلیاجازتپرفقطProvisionalMoneymigrationfailure؛Startup19+Close1کھلے،6/installerنہیں۔


> **⏳ PT-108 — v0.157.3 Ixia:** صرف GuideLibrary opening test کی staleR3expectation کوreviewedR7کیا؛چھroots/date/samplecontentبرقراراورexactIDs/orderاضافی۔ مرکزیguide/nativeJSON/offlinebookاورservice/migrationsاصل؛4033casesبرقرار۔ [اصلثبوت/محدودجانچ/باقی](GUIDE-R7-TEST-EXPECTATION-URDU.md)؛v157.1مالکنتیجہ4009PASS/24FAILہے،v157.2/v157.3Windowsrerunباقی۔ اگلیاجازتپرفقطCatalogmigrationmissingunitsfailure؛Startup19+Close1اورProvisionalmigrationبھیکھلے،6/installerنہیں۔


> **⏳ PT-107 — اصل Windows v0.157.1 نتیجہ:** Core/Tests build ہوئی؛**4009 PASS/24 FAIL/0 SKIP/4033 total،7m37s**،نہUNRUNنہfullgreen۔ v0.157.2 Salvia میں صرف پہلے CustomDefinition Move test کی early revoked-session expectation درست،owner-denial/state/receipt assertions برقرار اور revoked replay coverage اضافی؛service/policy/migrations اصل۔ [اصل24failures/محدوداصلاح/حدود](WINDOWS-V1571-TEST-FAILURES-URDU.md)؛نیاWindowsrerunباقی۔ اگلی اجازت پر صرف GuideLibrary R3/R7 failure؛Startup19+Close1 اورmigration2 کھلے،6/installerنہیں۔


> **⏳ PT-106 — v0.157.1 Lobelia source patch:** مالککااصلv0.157.0Windowsbuild **FAIL:1CS7036/3Corewarnings/30.07s**؛CaptureCountEditکیReadSheetcallمیںلازمیتیسراargumentغائب،ابexplicit`false`۔ [اصلثبوت/اصلاح/حدود](WINDOWS-V1570-BUILD-FAILURE-URDU.md)؛پچھلاsourceauditcompilerنہیںتھااورarityغلطیچھوٹگئی۔ تمام179C#testfiles/4033cases/39migrationsاصل؛148staticاور7نئیin-memorymutationsصرفمحدودثبوت،نیاWindowsbuild/testsUNRUN۔ 3دکھائیwarningsحلنہیںہوئیں؛3418PASSتاریخیثابت،6/installerنہیں۔ اگلاقدمv0.157.1کااصلrerun،نہنیاpolicyسوال۔

> **⏳ PT-105 — StockTake source audit،runtime closure نہیں:** ✅22 public routes/6 observed writers/12 Desktop call-sites کی inventory،37 محدود source assertions؛کوئی نیا bounded-source blocker نہیں ملا۔ [مجموعی audit/باقی](STOCKTAKE-SOURCE-CLOSURE-AUDIT-URDU.md)؛[Windows acceptance checklist](STOCKTAKE-WINDOWS-ACCEPTANCE-URDU.md)۔ v0.157.0/4033 C#/Windows-WPF-printer UNRUN؛9 StockTake files کے305 cases اسیsuiteکاحصہ،PASSنہیں۔ Code/tests/39 migrations/version/guide اصل؛3418 PASS تاریخی ثابت۔ اگلاblocker مالککےcurrentWindowslogs،نہنیاMCQ/جعلیsourcefix؛D-120/A/D-121/A/D-122/Aبرقرار،باقی1تا5کھلے،6/installerنہیں۔

> **⏳ PT-104 — v0.157.0 Cosmos:** StockTake print auth/cost/sheet کی ایک read snapshot،verified-empty-only hint اور pinned local Print read guard سورس میں؛input/stock posting guard اصل۔ ✅147 static،38 نئی lexical mutations/24 نئے Python SQL plans محدود؛⏳26 نئے public C# cases/4033 suite/Windows-WPF-printer UNRUN،3418 PASS تاریخی ثابت۔ [نفاذ/ثبوت/حدود](STOCKTAKE-PRINT-READ-OUTCOME-URDU.md)؛D-120/A،D-121/A،D-122/A اور39 migrations برقرار۔ اگلی اجازت پر صرف StockTake source closure audit/Windows checklist reconciliation،نیاpolicyسوالیا6/installerنہیں۔ نیچے PT-103 کے unimplemented خلا اب تاریخی review ہیں۔

> **⏳ PT-103 — صرف read/print/reset جائزہ:** checked Desktop failure کو verified empty نہیں بناتا،مگر print auth/cost/data کی shared snapshot اور پہلی read failure کے empty hint میں خلا باقی۔ ✅14 current SQL probes +2 الگ DESIGN-ONLY snapshot controls؛[اصل حد/ثبوت/اگلا محدود منصوبہ](STOCKTAKE-READ-PRINT-RESET-REVIEW-URDU.md)۔ Code/tests/39 migrations/version اصل،v0.156.0/4007 C#/Windows UNRUN،3418 PASS تاریخی ثابت۔ اگلی اجازت پر صرف print-snapshot/verified-empty-hint/local-read-guard اصلاح؛D-120/A،D-121/A،D-122/A برقرار،نیاD-123سوالیا6/installerنہیں۔

> **⏳ PT-102 — v0.156.0 Zinnia / D-122-A:** مالک نے A منتخب کیا؛ہر counted ordinary/Found دوا کے لیے current active/stored scope کی whole-set Apply preflight،zero شامل،uncounted/history/math اصل۔ ✅146 static،23 نئی lexical mutations اور166 نئے Python plans صرف محدود ثبوت؛⏳36 نئے public C# cases/4007 suite/Windows UNRUN،3418 PASS تاریخی ثابت۔ [نفاذ/فیصلہ/ثبوت/باقی](STOCKTAKE-SCOPE-APPLY-OUTCOME-URDU.md)؛D-120/A،D-121/A،39 migrations برقرار؛اگلی اجازت پر باقی StockTake sheet/history read/refusal-reset review،6/installer نہیں۔ نیچے PT-101 کا جوابباقی اور اسguardکاunimplemented ہونا اب تاریخی ہے۔

> **⏳ PT-101 — صرف scope/active lifecycle جائزہ:** ✅96محدودcurrentSQLplans؛room/categoryبدلنےسےoldApplytokenنہیںبدلتا،productinactiveپرoldtokenرکتامگرفریشreviewکےبعدApplyممکن۔ [اصلحد/ثبوت/ایکA-Bسوال](STOCKTAKE-SCOPE-ACTIVE-LIFECYCLE-REVIEW-URDU.md)؛D-122ابھیمنتخبنہیں،Aکیcurrentcountedmembershipشرطصرفتجویز۔ Code/version/tests/39migrationsاصل؛v0.155.0/3971C#/WindowsUNRUN،3418PASSتاریخیثابت۔ اگلاعملجواباورنئیاجازتکےبعد؛D-120/AاورD-121/Aبرقرار،6/installerنہیں۔

> **⏳ PT-100 — v0.155.0 Aster:** savedcountedFoundکیany-batch(inactive/zeroبھی)preflight،اصلD-120کےبعداورپہلیpostingwriteسےپہلےsharedApplyمیں؛zeroشامل،uncounted/history/مالیحساباصل۔ ✅145static،19نئیlexicalmutations/56نئےPythonplansمحدود؛⏳28نئےC#cases/3971suite/WindowsWPFUNRUN،3418PASSتاریخیثابت۔ [نفاذ/ثبوت/حدود](STOCKTAKE-FOUND-APPLY-PREFLIGHT-OUTCOME-URDU.md)۔ D-120/A/D-121/A/39migrationsبرقرار؛اگلیاجازتپرscope/active-lifecyclereview،باقی1تا5کھلے،نیاD-122یا6/installerنہیں۔ نیچےPT-99کاunimplementedguardابصرفتاریخیجائزہہے۔

> **⏳ PT-98 — v0.154.0 Dahlia / D-121-A:** مالک نےAمنتخبکیا؛نئیFoundrowsکیلئےsharedno-batch(inactive/zeroبھیمنع)/storedscope/any-sheetpredicate،currentwrite-Txrecheck،checkedsearchfailure≠emptyاورguardedDesktoplistسورس میں۔ ✅144static،40نئیlexicalmutations/68نئےPythonplansصرفمحدودثبوت؛⏳38نئےC#cases/3943suite/WindowsWPFUNRUN،مالککا3418PASSثابت۔ [تفصیل/گزشتہتینcheckpoints/باقی](STOCKTAKE-FOUND-ELIGIBILITY-OUTCOME-URDU.md)۔ D-120/A/39migrations/مالیحساباصل؛پرانیغلط-eligibleFoundrowsخوددرستنہیںہوئیں،اگلیاجازتپرانکیlegacyApplyreview؛باقی1تا5کھلے،6/installerنہیں۔ نیچےPT-97کاجوابباقیابصرفتاریخیہے۔

> **⏳ موجودہ5 — v0.150.0 Hyacinth/D-120-A:** مالکنےAمنتخبکیا؛متعلقہcountedstockبدلےتوپوراApplyقبلstockwriteروک،پرانیsheetمحفوظ/cancel/new/recount۔ migration038کیstockrevisionevidenceاورOpen/AddFoundbaseline؛legacyunknownبھیrefuse،Count/Refreshسےrebaseنہیں۔ ✅140static/47source-negative scripts/41نئیlexicalmutations/44نئےPythonplansمحدود؛⏳30نئےC#cases/3778suite/WindowsproviderWPFباقی،مالککا3418PASSثابت۔ [PT-90/حدود](STOCKTAKE-STOCK-GUARD-URDU.md)؛staleCount/Clear/باقیStockTakeاورSettingsruntime/guideUIکھلے،6/durableoperationidentity/installerنہیں۔ نیچےPT-89کاجوابباقی/historicalcountsاباسفیصلےسےمتروکہیں۔


> **⏳ موجودہ5.1 — v0.148.0 Harebell:** مالککاD-119/Cفیصلہ:startupmodeکیcurrentreadخرابہوتوعارضیmanual+warning،محفوظmode/الگFocusGuardنہیںبدلتے؛loginownedkioskواپس،currentclose/verifiedShift۔ CompatibilitySetModeمیںcheckeddispatch/exactDBreceipt/retainedguard؛legacybridgeمیںno-guessed-restore،partialWindowsنتیجہاورDB-onlyno-changewording۔ ✅138static/45source-negative scripts/65نئیlexicalmutationsمحدود؛⏳47نئےC#cases/3717suiteاوراصلWindows/provider/WPFباقی۔ مالککا3418PASSثابت،pendingنہیں۔ [PT-87/حدود](STARTUP-RUNTIME-COMPATIBILITY-URDU.md)؛legacyboolexactness/installer/telemetry/StockTake/guideUIعملیجانچکھلی،6شروعنہیں۔ نیچےپرانےcountsتاریخیہیں۔


> **⏳ موجودہ5.1 — v0.146.0 Meadowsweet:** مالککاD-118/Aفیصلہ:FocusGuardکیcurrentDBread؛خرابیپرآخریverifiedOn/Off،ابتدائیunknownپرOnاورvisiblewarning۔ Login/shellevents+تقریباً5schecks/cleanup،savedchromeکاeventقبلproperty/statuscallbacks،Shift/telemetryکیhonestlimits۔ ✅136static/43source-negative scripts/60نئیlexicalmutationsمحدود؛⏳31نئےC#cases/3643suiteاوراصلWindows/provider/nativeWPFباقی۔ مالککا3418PASSثابت،pendingنہیں۔ [PT-85/حدوداورگزشتہتینحصوںکیرپورٹ](FOCUS-GUARD-READ-OUTCOME-URDU.md)؛legacyStartup/telemetry/StockTake/guideUIعملیجانچکھلی،6/installerنہیں۔ نیچےپرانےcountsتاریخیہیں۔


> **⏳ تازہ5.1 — v0.136.0 Comfrey:** CustomFieldOn/OffکاcheckedobservedTx،Owner/entityCASقبلno-op،exactdefensiveentityreceipt؛Update/OnOffکاوہیsharedpersistentguard،pinneddisplayedintent،ackقبلinputconsumption/callbacks،normalblankeditorشامل۔ [PT-78/حدود](CUSTOM-DEFINITION-ACTIVE-OUTCOME-URDU.md)؛[پچھلاUpdate/PT-77](CUSTOM-DEFINITION-UPDATE-OUTCOME-URDU.md)۔24نئےC#cases/3397suiteUNRUN؛128static/37نئیlexical/32PythonSQLplansمحدود،اصلWindows/provider/WPFنہیں۔ CustomAdd/Move،imperativeSettings/registry/StockTakeباقی؛v0.134.0اصلbuildFAIL/CS0411fixکاrerunاور3warningsابھیباقی؛1تا5بندہونےسےپہلے6/installerنہیں۔ نیچےپرانےcheckpointاعداد/pauseاپنےوقتکےتاریخیہیں۔

> **⏳ تازہ اصل build blocker — v0.134.1 Borage source fix:** مالک کےv0.134.0WindowsrunمیںCorecompileFAIL،1CS0411/3warnings،36.79s؛tests/appنہیںچلے۔ Product.UpdateکےobservedTxمیںexplicitobject?اورno-op/finalreturnnullکی3محدوداصلاحات؛[اصلثبوت/وجہ/حدود](WINDOWS-V1340-BUILD-FAILURE-URDU.md)۔126static/3نئیlexicalregressionsمحدود؛3347C#suiteاوراصلWindowsrerunابھیباقی۔ CustomFieldimplementationpaused؛پہلےیہblocker،پھر1تا5باقی؛6/installerنہیں۔ نیچےv0.134.0/docs-onlyاورپرانےنتائجتاریخیہیں۔

> **⏳ D-117 — موجودہ مکمل حالت پہلے یہاں پڑھیں:** [ہوا/باقی کام،دیر اور عارضی اندازہ](COMPLETE-STATUS-AND-DECISIONS-URDU.md)؛[تمام117 فیصلے + پانچ بنیادی اصول](DECISION-REGISTER-INDEX-URDU.md)؛[اگلا CustomField Update جائزہ شروع](CUSTOM-FIELD-NEXT-SCOPE-URDU.md)۔ Code v0.134.0/3347suiteUNRUN؛اس documentation turn میں production code نہیں بدلا۔ نیچے پرانے checkpoint کے نتائج اور “شروع نہیں” والے جملے اپنے وقت کے تاریخی ہیں،موجودہ منظوری/نتیجہ نہیں؛پہلے1تا5 بند،پھر6۔

<a id="decision-d-130"></a>

> **D-130 (2026-12-02) — سیل کاؤنٹر پوائنٹس ۴ و ۵، PT-136 (کوئی نئی ریلیز نہیں — v0.174.0 Hibiscus برقرار):** مالک کے براہِ راست دو نمبر والے پوائنٹس (منصوبہ بندی کے «حصے» نہیں)۔ **(پوائنٹ ۴)** سنگل آئٹم پر ڈبل کلک → Percent/Rate خانے میں ٹائپ کرنے پر کچھ نہ بدلنا — بنیادی خرابی `LinePricingWindow` میں ثابت ہوئی: `RatePaisa` صرف `Mode == "manual"` پر اور `DiscountPercent` صرف `Mode == "discount"` پر بھری جاتی تھی؛ اگر مالک/کیشئر ٹائپ کے بعد Mode dropdown «normal» پر چھوڑ دیتا تو ٹائپ کی گئی رقم/پرسنٹیج **ڈائیلاگ خاموشی سے بے اثر** کر دیتا تھا — یہ حساب (Core) کا باگ نہیں تھا۔ **درستگی:** Rate میں مثبت رقم ⇒ Mode خود `manual`؛ Percent میں مثبت نمبر ⇒ Mode خود `discount`؛ Preview اب ہمیشہ واضح «Saved as: …» سطر دکھاتا ہے؛ Reset بدستور «normal» پر۔ Core پرافٹ میتھڈ/allowed-basis/below-cost guard/manual و discount پر bill discount لاگو نہ ہونے کے رولز **برقرار**۔ **(پوائنٹ ۵)** کارٹ میں Qty کے بعد تین نئے کالمز: **Original Rs** (لائن qty×rate؛ `SubtotalPaisa` = Gross مجموعہ سے مستقل)، **Discount Rs** (فی لائن `Gross−Net`، منفی علامت؛ نارمل لائنوں پر **بل ڈسکاؤنٹ کا حصہ شامل**، discount mode میں آئٹم ٪، manual میں 0)، **Final Rs** (Original−Discount، کٹوتیوں/Extra Discount سے پہلے)। مالک کے 2026-12-02 جوابات: **فی سطر کل (2×100=200 → 12% پر 24 ڈسکاؤنٹ → 176 فائنل؛ Final کالموں کا مجموعہ = سب ٹوٹل، کٹوتیوں/راؤنڈ سے پہلے)** اور **نارمل لائنوں پر بل ڈسکاؤنٹ کا فی لائن حصہ دکھانا: ہاں**۔ فوری اپڈیٹ `Recalculate()` میں Cart ترتیب ↔ quote `Lines` سے cross-wired (single/item ٪ بدلے، ریٹ بدلے، یا بل ٪ لگے — تینوں فوری)؛ counter-access loss/quote fail/empty cart پر «—» mask؛ **کالمز دائیں-بائیں drag (DataGrid default reorder) برقرار — کسی کالم پر DisplayIndex pin نہیں**؛ رسید/PDF/کاروباری منطق غیر متاثر؛ ورژن نہیں بڑھایا گیا (مالک نے نہیں کہا)؛ `check_repo.py` 156/156؛ کوئی نیا public C# assertion نہیں — **متوقع کل 4383 برقرار**؛ **Windows CI رن 46796505484 سبز** (`4862043`)؛ **عملی قبولیت کھلی**۔ [رپورٹ](CART-ITEM-PRICING-COLUMNS-URDU.md)۔

<a id="decision-d-129"></a>

> **D-129 (2026-12-02) — حصہ ۹ (دوسرا حصہ)، v0.174.0 Hibiscus (PT-135):** مالک کے جوابات موصول: **(الف)** «دوسرا والا چنتا ہوں: Windows A4 print-to-PDF route» — بیرونی فائل (WhatsApp attach) اسی راستے سے؛ Courier صرف اندرونی لاگ/storage؛ «پرنٹر کا انتخاب اور پیش نظارہ والا پہلے سے طے شدہ راستہ ہی استعمال ہوگا»؛ layout/pages/business logic/رسید-PDF رویہ کچھ نہیں چھیڑنا۔ **(ب)** «both» — (1) Product history فوری masking (DataGridColumn audit + اب مدل-سطح `ProductSaleRow.ProfitKnown`؛ `Clear()` پر نمونے صفر)، (2) جامع لاگ redaction (`LogService.Write` سطر+exception، `BindingWatch.Append`، `Program.Main` سے `Environment.UserName` سطر ہٹا — portion 2 کے دعوے کی اصل تکمیل)۔ **(ج)** «all_preview» — سب ۱۱ راستے preview-first (9 صفحے + WindowsExternalDoor ×2)؛ ہر پرنٹ کلک fresh rebuild؛ صفحہ بٹن اب کبھی "Submitted…" کا جھوٹا دعویٰ نہیں۔ ** حصہ ۷ کی عملی قبولیت «تاحال کھلی»** — اس حصے سے ملحق نہیں سمجھیں گے۔ اجرا: WhatsAppFlow سے Courier مکمل ہٹا — share پر وہی `ReceiptDocument` preview میں کھلتا ہے؛ owner «Windows / A4…» → Microsoft Print to PDF → attach by hand؛ پیغام کا متن/لنک وہی؛ opening ≠ delivery برقرار۔ **SaleHistory return-reprint استثنیٰ** (مالک کی ۱۱ فہرست میں نہیں؛ audit-after-print)؛ checker کی طاقت برقرار رکھ کر ہی shape منتقل (22→35 / 17→20 mutations؛ product-history live 28)۔ **متوقع کل 4383 برقرار**؛ `check_repo.py` 156/156 (mechanically re-derived pin for Phase4 raw-profit literal only)؛ grammar pass سبز۔ **Windows CI رن 46793372823 سبز** (`3074afc`)؛ عملی قبولیت (حصہ ۷ اور حصہ ۹ دونوں) کھلی۔ [رپورٹ](PART-9-SECOND-HALF-URDU.md)۔

<a id="decision-d-128"></a>

> **D-128 (2026-12-01) — حصہ ۹ (پہلا حصہ)، v0.174.0 Hibiscus (PT-134):** مالک کے «next» (2026-12-01) پر صرف فیصلہ-آزاد حدوداً عین صفحہ وار پیش نظارہ نافذ — دونوں جوابات (PDF اردو راستہ، رازداری حدود کی حد) ابھی غیر معلوم ہیں، اس لیے پورا حصہ ۹ **بند ہے**۔ نیا shared `PagePreviewWindow` (FlowDocumentReader, ViewingMode=Page) — وہی MediaDocuments/WindowsDocumentPrinter.Build کا FlowDocument جو driver کو تیار کیا جاتا ہے (ISOA4 حوالہ 740×1040)؛ print-preview میں «Pages / صفحہ وار» بٹن؛ ہر کلک fresh rebuild (cancel/عدم اجازت پر کچھ نہیں)؛ thermal stale-copy بگ درست (اب freshSingle)؛ WindowsPrintSmoke ۱۱→۱۶؛ کوئی مالی فارمولہ، رسید/PDF سفید کاغذ، گائیڈ theme، fixed rail، رہائی رنگ Poppy، تاریخی بل — نہیں چھیڑے گئے۔ **متوقع کل 4383 برقرار** (کوئی نیا public C# assertion نہیں)؛ `check_repo.py` 156/156؛ دونوں والت probes + external-boundary (22) + windows-page-print (22) PASS۔ **باقی حصہ ۹:** (الف) PDF اردو کا راستہ — Courier with-`?` / embedded Urdu font / Windows print-to-PDF route؛ (ب) رازداری کی کون سی حدود اسی حصے میں (Product history فوری masking + buffer permission leak؛ جامع LogRedactor)؛ (ج) باقی 11 Windows A4 راستوں کو preview میں لانا — flow فیصلہ؛ (د) حصہ ۷ کی عملی قبولیت + حصہ ۹ کی عملی قبولیت۔ **Windows CI رن 46768614525 سبز** (`413f551`)؛ عملی قبولیت کھلی۔ [حصہ ۹ رپورٹ](PART-9-PAGE-PREVIEW-URDU.md)؛[حدود فہرست](PART-9-OPEN-LIMITS-URDU.md)؛[اصل حصہ ۷](PART-7-COUNTER-PROFILE-URDU.md)۔

<a id="decision-d-127"></a>

## D-127 — حصہ ۷: الگ Full screen، یکساں person card، خرید سپلائر ترتیب، بٹن ردِعمل، کاروباری تاریخ (مقامی آج)

2026-12-01؛ مالک نے «نیکسٹ» پر حصہ ۷ منتخب کیا اور دو راؤنڈ میں رولنگ دی (پہلا: چار حصے؛ دوسرا: خرید picker کی تشریح + card کی shape + button reaction کا انتخاب):

1. **کاروباری تاریخ (local_only):** موجودہ کاروباری تاریخ **ہمیشہ مقامی موجودہ تاریخ** ہے — اصل `Clock.Today()` (`TimeSource.Now`، Spec 5.1.3)؛ انٹرنیٹ ملے تو وقت سرور سے درست ہو کر (D-92 کی ±30 دن سرحد؛ غلط جواب رد)، نہ ملے تو کمپیوٹر کی اپنی گھڑی۔ **کوئی owner-settable durable business date نہیں، کسی override کی کوئی key نہیں** — تصدیق شدہ کہ ایسی کوئی key موجود نہیں۔ TimeSource/Clock/بلوں کی مہر — صفر چھیڑ۔
2. **Full screen — نیا الگ Settings ٹک:** `lockdown.fullscreen` — **ڈیفالٹ off**؛ **صرف مالک**؛ audited `SaveEditForm` راستہ (receipt-verified)، cashier/manager refusal، `SetUiOnly` بند، RequiresOwner رجسٹر میں درج — اسی contract پر جو Focus Guard کا ہے۔ کیا کرتا ہے: window **maximized** رہتی ہے + minimize بکس غائب + taskbar hide کی درخواست۔ **اور کچھ نہیں**: کوئی away detection نہیں، کوئی prompt نہیں، کوئی telemetry/episode نہیں، Screen lock الگ اور غیر متاثر — دونوں ساتھ ٹک = kiosk؛ دونوں الگ الگ بھی جائز۔ لاگو: shell کھلتے وقت + **Settings Save پر فوراً** (`LockdownChromeChanged`)؛ صرف full-screen اور minimize ہونے پر فریم واپس — کوئی episode نہیں، کوئی box نہیں۔ پڑھنے کی خرابی پر full screen **OFF** — taskbar خاموشی سے کبھی نہیں چھپتی۔
3. **POS (کارٹ):** منظور شدہ کالم = **کارٹ کالم: Item / Unit / Qty / Rate Rs / Pricing** — پہلے سے بعینہٖ موجود؛ **تبدیل نہیں ہوئے**۔ تلاش خانے پر **clear (×)** بٹن — صرف خانہ بھرا ہونے پر دکھائی دیتا ہے؛ دبانے پر متن مٹتا ہے، خانے میں کرسر باقی رہتا ہے۔
4. **خرید سپلائر:** **کوئی سپلائر چھپتا/رد نہیں ہوتا**۔ متعلقہ (بطورِ `product_supplier_directory`) **اوپر** — پہلے `is_preferred = 1` (تازہ خرید تاریخ اوپر)، پھر genuine history (`last_purchased_at` تازہ اوپر)؛ **باقی سب نیچے** — معمول کی الف-ب ترتیب۔ نیا سپلائر بنانے کا موجودہ راستہ (نام/فون/«Add supplier») بالکل وہی — جس سے کبھی خرید نہیں ہوئی اس سے ہمیشہ خریدنا ممکن رہے گا۔ نیا Core `GetSupplierDirectoryRanks()`؛ read خرابی پر پرانا الف-ب غیر متاثر۔
5. **یکساں person card:** گاہک / سپلائر / ڈاکٹر — ایک ہی shared control (`PersonCardView`): تصویر (نہ ہو تو initials)، نام، **زیادہ سے زیادہ ۳ ہلکی لائنیں** (muted)، **دائیں metric** (بڑا عدد + label + اختیاری hint)۔ **Edit / Photos… بٹن بالکل پرانی جگہوں پر — کارڈ کے اندر نہیں۔** Doctors پر کارڈ صرف منتخب قطار کے ساتھ (گرڈ میں نیا انتخاب — صفحے پر نئی grid row؛ قطار منتخب نہ ہو تو کچھ نہیں دکھتا)۔ F-42 extra-fields panel اپنی پرانی جگہ پر؛ رسید/PDF، کاروباری منطق، رقم کے فارمولے، لی آؤٹ/ترتیب — کچھ نہیں چھیڑا۔ page layout میں صارف دیکھے تو Doctors वाला card نوٹ رہے (اضافہ، نہ تبدیلی) — مالک چاہے تو الگ سے ہٹایا جا سکتا ہے۔
6. **بٹن ردِعمل:** **پورے app میں shared button styles سے** — `PrimaryButton`/`GhostButton`/`SidebarBrandButton`/`HeaderNavButton` میں `IsPressed` trigger: **0.96 scale + ہلکا opacity dip**۔ **کوئی glow/flash/tick/shake نہیں**؛ کامیابی/ناکامی کا الگ نشان نہیں — موجودہ **status text ہی** کامیابی/ناکامی کا ذریعہ ہے (مالک کا لفظ)۔

**غیر متاثر:** رسید/پی ڈی ایف (white paper)، گائیڈ کی تھیم و مواد و ترتیب، fixed dark rail، کاروباری فیصلے، مینیجر/کیشئر کے business rules، تمام مالی فارمولے/quote/posting، تاریخی بل، migration 040/041 — کچھ نہیں چھیڑا۔ poppy رہائی رنگ برقرار (D-126)۔ installer Phase 6 غیر مجاز۔ (2026-12-01): مالک نے `check_repo.py` کی PersonCardView DependencyProperty-aware ایڈیٹ باقی رکھنے کی اجازت دی؛ حصہ ۹ سے پہلے عملی قبولیت [قبولیت چیک لسٹ](PART-7-ACCEPTANCE-URDU.md) اور حصہ ۹ کی کھلی حدود کی [فہرست](PART-9-OPEN-LIMITS-URDU.md) درکار ہیں؛ حصہ ۹ ابھی شروع نہیں ہوا۔ عملی قبولیت (اصل Windows PC) ہمیشہ مالک کی ہے۔ [رپورٹ](PART-7-COUNTER-PROFILE-URDU.md)۔

<a id="decision-d-126"></a>

## D-126 — حصہ ۶: پوری ایپ تھیم — چار palettes، Light/Dark، صرف مالک، محفوظ بحالی

2026-12-01؛ مالک نے «نیکسٹ» پر حصہ ۶ منتخب کیا اور پہلے پوچھے گئے چار سوالات کے جوابات دیے؛ **بعد ازاں اسی دن رہائی رنگ اور ڈیفالٹ کا سوال پوچھا، جواب: Poppy برقرار** (نام یہی؛ rail مستقل dark):

1. **رنگ (2026-12-01 کا سوال-جواب):** **Poppy `#8A3324` ہی رہائی کا رنگ اور ڈیفالٹ برقرار** (مالکی ہدایت)؛ نئے مربوط انتخاب: Marigold (`#B45309`)، Neem (`#047857`)، Neel (`#1D4ED8`)؛ ہر palette کا اپنا Light **اور** Dark (کل ۸ انتخاب)؛ palette کے نام یہی رہنے دیے (Marigold / Neem / Neel)؛ dark rail مستقل dark — مالک نے تصدیق کی۔
2. **شکل:** مکمل dark mode شامل — تمام صفحے، گرڈ، ڈائیلاگ، بٹن، منتخب قطار theme-aware (رسید/پی ڈی ایف اب بھی سفید کاغذ پر)۔
3. **محفوظ بحالی:** ترجیح کاروباری DB میں (`appearance.theme`, settings)؛ **صرف مالک** بدل سکتا ہے (manager/cashier نہیں؛ SetMany کا owner-only gate + guard؛ SetUiOnly سے بچاتا ہے)؛ محفوظ انتخاب ری اسٹارٹ پر واپس لاگو؛ corrupt/گم row پر خاموش Marigold Light — **read کبھی row نہیں لکھتا**؛ مالک Save کرے تو ٹھیک، ورنہ ڈیفالٹ ہی رہتا ہے۔
4. **Scope:** spec جیسا + تمام گرڈ/ہیڈر/منتخب قطار/field/hover/scrim/ghost کی ہارڈ کوڈڈ hexes نئے theme tokens میں بدلیاں (کوئی page اپنے رنگ بند نہیں کرتا)؛ WCAG AA (≥4.5) ہر pair پر "theme contract" tests بنا دیے۔

**غیر متاثر طلب:** رسید/پی ڈی ایف white paper، گائیڈ کا اپنا theme (GuidePreferences)، dark sidebar rail (مستقل dark)، کاروباری منطق/مالی فارمولے/لی آؤٹ/اسکرینز کا order — کچھ نہیں چھیڑا گیا۔

یہ حصہ ۷ (کاؤنٹر/پروفائل/چھانٹی/تاریخ) کے لیے کھلا سوال نہیں حل کرتا: حصہ ۷ کا «کاروباری تاریخ کا محفوظ منظور شدہ مستقل رویہ» اپنا الگ فیصلہ مانگتا ہے اور پوچھے بغیر شروع نہیں ہوگا۔ [رپورٹ](THEME-APPEARANCE-URDU.md)۔

<a id="decision-d-125"></a>

## D-125 — ہر اکائی کا اپنا +/− قدم؛ ٹائپ شدہ اعشاری؛ صفر تصدیق؛ اسٹاک کی حد (حصہ ۵)

2026-11-30؛ مالک نے «نیکسٹ» پر حصہ ۵ (کارٹ مقدار) منتخب کیا اور قدم کے اصول خود طے کیے۔ یہ دس فیصلوں کے کھلے سوال ۳ کا جواب ہے — باقی دو (مدت پر منافع/ایک بل) D-124 میں پہلے ہی طے ہیں اور انہیں دوبارہ نہیں کھولا گیا۔

- **ہر managed یونٹ کا اپنا +/− قدم ہے؛ مالک خود طے کرتا ہے کہ کس یونٹ کا قدم کتنا ہو۔** جہاں ضرورت نہ ہو وہاں **ڈیفالٹ 0.25** چلتا رہے گا؛ جہاں ضرورت ہو وہاں مالک Manage units میں بدل دے گا۔
- **ٹائپ سے کوئی بھی اعشاری لکھا جا سکے گا، لیکن + / − دبانے پر صرف اس یونٹ کا طے شدہ قدم بڑھے گا یا گھٹے گا۔**
- **قدم کبھی منفی یا صفر نہیں ہوگا، اور مقدار کبھی اسٹاک سے زیادہ نہیں جائے گی۔**
- صفر مقدار پر سطر ہٹانے سے پہلے **تصدیق لازم** (ٹائپ شدہ یا − بٹن سے)· خالی/ادھورا/منفی خانہ **کبھی صفر نہیں بنتا**۔
- whole-only یونٹ (injection) کی بیس اکائی طلب **پوری** ہونی لازم ہے (موجودہ Core اصول برقرار); whole-only یونٹ کا قدم پوری عدد ≥ 1 — **صراحتاً دیا گیا** غیر-صحیح قدم انکار کرتا ہے (پرانا قدم محفوظ)؛ **وراثتی** (غیر مبدلا ہوا) قدم whole-only پر خودکار اگلے پورے عدد پر مرمت ہوتا ہے (0.25 → 1)، تاکہ موجودہ یونٹ کا «Whole units» باکس بھرنا کبھی بند نہ ہو۔
- اہم حد: +/− بٹن منتخب نمائش اکائی کی سمت پیمانے (unit/box/strip) پر کام کرتے ہیں؛ box/strip ہمیشہ پوری پیکنگ کی اکائیاں بڑھاتے ہیں (قدم 1) — managed step base یونٹ پر لاگو۔ یہ تفصیل رپورٹ میں درج؛ مالک چاہے تو اس کو الگ سے تبدیل کرے۔

یہی طے شدہ حدود حصہ ۵ کے نفاذ کی بنیاد ہیں؛ حصہ ۶ (پوری ایپ تھیم) اور حصہ ۷ (کاؤنٹر/پروفائل/چھانٹی/تاریخ) اپنے الگ «نیکسٹ» کے منتظر ہیں۔ مالی فارمولے، quote/posting راستے، تاریخی بل اور ڈرافٹس غیر متاثر۔ [حصہ ۵ رپورٹ](CART-QUANTITY-EDIT-URDU.md)۔

<a id="decision-d-124"></a>

## D-124 — تازہ حوالگی، حتمی بیرونی حدود اور ۱۶ حصوں کا اجازت نامہ

یہ مالک کی تازہ چیٹ کا محفوظ یکجا اندراج ہے، نیا خودساختہ مالی فیصلہ نہیں۔ موجودہ برانچ `arena/b4b7bf7b-area11a`، نسخہ **۰٫۱۶۶٫۰ — بیگونیا**۔ اس وقت اجازت **صرف دستاویزی حوالگی، کمٹ/پش، ریموٹ تصدیق اور ریپو سے خود جانچ** ہے؛ اس کے بعد رکیں۔ نیا حصہ ۱ بھی خود سے شروع نہیں۔ واحد مختصر داخلی دروازہ [ہینڈ آف](../HANDOFF.md)، آئندہ کام کا واحد منصوبہ [۱۶ حصے](REMAINING-16-PORTIONS-URDU.md)، موجودہ حالت کا واحد خلاصہ [حالت اور ثبوت](CURRENT-STATUS-AND-EVIDENCE-URDU.md) ہے۔ پرانے متن کا تاریخی نتیجہ محفوظ، اس کی اگلے کام/دوسری برانچ کی ہدایت موجودہ اجازت نہیں۔

### حتمی مالی اور مدت کی ہدایت

- دن صرف منتخب تاریخ؛ ہفتہ منتخب آخری تاریخ سمیت سات دن، پیر تا اتوار لازم نہیں؛ اپنی مدت شروع اور اختتام دونوں شامل۔ پہلے کا حصہ آغاز سے سخت پہلے، بعد کا حصہ اختتام سے سخت بعد تا آج، کوئی دن دہرایا نہیں جائے گا۔
- **پچھلا بقایا صرف ایک عدد**، پرانے مال/اندراجات کی تفصیل نہیں۔ **مرکزی منتخب مدت** کے مکمل بل/اشیا، واپسی، ادائیگی/وصولی، الگ مجموعے اور خالص تبدیلی۔ **بعد کا عدد صرف اختتام کے بعد سے آج تک خالص حسابی اضافہ یا کمی**، بعد کی تفصیل نہیں؛ اسے آج کا مکمل بقایا یا منتخب اختتام کا بقایا نہ کہیں۔ مثبت/منفی اور تفصیل شامل نہ ہونے کی وجہ واضح ہو۔ مالک کے مختصر لفظ «اگلا بقایا» کا یہی پہلے سے حتمی مفہوم ہے، نئی مکمل بقایا پالیسی نہیں۔ [اصل مکمل تعریف اور مثال](EXTERNAL-DOCUMENTS-PART3-URDU.md#L7)۔
- ہر بیرونی کھاتہ/رپورٹ/ہسٹری کے واٹس ایپ، پرنٹ اور متعلقہ برآمد پر ہر بار مدت اور واضح وارننگ؛ یاد رکھی چھوٹ یا بند کرنے کا سوئچ نہیں۔ **انفرادی اصل بل/رسید اس مدت سوال سے مستثنیٰ**؛ اس میں بھی منافع/تاحیات معلومات نہیں۔ باہر تمام منافع اور تاحیات خریداری/تاریخ کے مجموعے ممنوع؛ صرف کالم چھپانا کافی نہیں۔ اندر منافع مالک یا مجاز تفویض تک۔

### دس فیصلوں کی باقی مطلوبہ شکل

منتخب قطار ہی ہٹے؛ پہلے دو مکمل محفوظ حصے نہ چھیڑیں۔ مقدار میں جمع/تفریق **ایک منتخب اکائی**، اعشاری typing، عارضی خالی خانہ صفر نہیں، صفر پر تصدیق، منفی/غیرقانونی fraction سے انکار اور اصل quote۔ پوری ایپ کی ہلکی/گہری اور چار رنگی پسند، گائیڈ کی اپنی تھیم سے الگ۔ ہسٹری میں اجازت بدلنے پر ذخیرہ شدہ حساس قدریں صاف اور درست کالم بندش؛ دور کے کمپیوٹر کی اطلاع کو لفظی فوری نہ کہیں۔ گائیڈ کے صرف آخر میں اگلا/پچھلا اور راستے کا دایاں کلک/کی بورڈ؛ اصل بایاں کلک، مواد/ڈیزائن/ساختی واپسی محفوظ، خودکار پیش قدمی نہیں۔ خام تھرمل اصل، الگ ونڈوز/اے فور/پی ڈی ایف اور درست پیش نظارہ۔ کاؤنٹر کے منظور شدہ کالم/تلاش علامتیں/یکساں پروفائل/بٹن ردعمل؛ عام مکمل پردہ فوکس گارڈ نہیں۔ منفرد پی ڈی ایف پر پرانا مواد اووررائٹ نہیں؛ لازمی پہلی پاس ورڈ تبدیلی کے بغیر کاروباری پردہ نہیں۔ پہلے واقعی الگ آزمائشی سیٹ اپ، کامیاب قبولیت کے بعد الگ اجازت سے دکان۔ [دس فیصلوں کی اصل تاریخی رپورٹ](TEN-DECISIONS-PLAN-AND-CART-REMOVE-URDU.md) کے ابتدائی unanswered سوال یہاں اور حصہ۳ کی حتمی تعریف سے حل ہوئے؛ دوبارہ نہ پوچھیں۔

### طریقۂ کار، حفاظت اور تعارض

- پہلے مکمل منصوبہ، پھر ہر نیکسٹ پر صرف اگلا ایک مربوط زیادہ سے زیادہ محفوظ قابلِ جانچ حصہ، اسی کا نفاذ/ٹیسٹ/اصل بلڈ/لاگ، پھر رکنا۔ سولہ مقررہ دائرے، نامعلوم خرابیوں کے باوجود سولہ پیغامات میں کامیابی کی ضمانت نہیں۔ سوال آئے تو تبدیلی سے پہلے رک کر پوچھیں۔
- بہتر حل پر **«میرے پاس اس سے بہتر حل ہے»**، فائدہ/خطرہ/فرق واضح؛ پالیسی کی خاموش تبدیلی نہیں۔ مکمل منظور شدہ کام دوبارہ نہیں۔ مالی حساب/رعایت/واپسی/اسٹاک، کاروباری تاریخ، سالٹ/اکائی، بنیادی زمرہ+ٹیگ، ترجیحی+تاریخی سپلائر اور اصل محفوظ پوسٹنگ راستے بلااجازت تبدیل نہیں۔
- فیصلے اسی رجسٹر میں؛ منصوبہ اور حالت اس کے حوالے ہیں، متوازی فیصلے نہیں۔ مالک کی تازہ اجازت سے دائرہ، اصل کوڈ سے نفاذ، اسی کمٹ کے رن سے جانچ، اصل تجربے سے عملی قبولیت ثابت ہوگی۔ صرف فائل کی نئی تاریخ دلیل نہیں۔ غیرحل شدہ تضاد لکھیں اور متعلقہ کام روک کر مالک سے پوچھیں۔
- اصل ۳۱ نکاتی فہرست بعینہٖ نہیں ملی؛ موجودہ ۳۱ موضوعاتی مرتب عنوانات ہیں، بازیافت شدہ اصل فہرست نہیں۔ دس فیصلوں کا **۱ مکمل/۵ جزوی/۴ غیرنافذ** حساب مخصوص حالت رپورٹ میں، مکمل ایپ کا فیصد نہیں۔
- نامعلوم: مستقل کاروباری تاریخ کی مکمل اصل تعریف؛ اصل ۳۱ کی مطابقت؛ ہر ۳۲ انتباہ کی حتمی درجہ بندی؛ غیرموجود حقیقی آلات کی قبولیت؛ نئے مستقل retry ڈیزائن کے ضروری غیرطے فیصلے۔ متعلقہ حصے سے پہلے اصل مرجع تلاش، نہ ملے تو سوال۔ مدت/ہفتہ/بقایا/quantity step کے حل شدہ فیصلے دوبارہ کھولنے نہیں۔
- گٹ تاریخوں میں ۳۰ نومبر ۲۰۲۶، فراہم کردہ موجودہ تاریخ ۱۰ نومبر ۲۰۲۶ اور اجرا لیبل ۱۰ نومبر کا فرق غیرحل شدہ ہے؛ وجہ نامعلوم، تاریخ مٹانا/گھڑنا نہیں، شناخت کمٹ سے۔ اصل ۳۲ انتباہ/آلات/کلاؤڈ/لاگ/انسٹالر خطرے کی موجودہ حد حالت رپورٹ میں۔
- گٹ کوڈ/دستاویز بیک اپ ہے؛ اصل دکان کا ڈیٹابیس، تصاویر، راز، نظرانداز لاگ اور غیرکمٹ شدہ چیٹ اس میں نہیں۔ نئی چیٹ کی خودکار یاد کی ضمانت نہیں؛ مکمل تازہ حوالگی ریپو سے قابلِ دریافت ہو۔

<a id="decision-d-123"></a>

## D-123 — گائیڈ کا حتمی hybrid نقشہ، دو واپسی controls، چھ حصے، قدم وار نفاذ

**PT-112 پیش رفت:** اگلے «next» پر [Step3 sidebar/overlay/Pin](GUIDE-REDESIGN-STEP3-URDU.md) سورس میں؛closed-per-open،260+16effectivePin،spacefallback،Step1/2اصل۔ Runtime/measurementکیحدودreportمیں؛نیافیصلہنہیں۔

**PT-111 پیش رفت:** مالک کے «next» پر Step2 source میں؛[home/directory/article+outline،محدود ثبوت اور باقی](GUIDE-REDESIGN-STEP2-URDU.md)۔ نیا policy فیصلہ نہیں،پہلے منظور شدہ نقشے کا دوسرا قدم ہے۔

مالککیصریحتصدیق:Back/Escایکstructuralدرجہ،homeسےبند؛بڑاگول×«واپس کام پر»فوریclose،breadcrumbصرفمتن،تیسراHomeبٹننہیں۔ ہومچھبڑےحصے،نیااضافہچھٹےکےپورشنزمیں،آٹھکاہدفمنسوخ؛scrollکمکرنا،ضرورتپررہنےدینا۔ فیAREA11loginاسیPCپراپنیپسند،defaultfallback،businesssettingsسےالگ،Resetصرفguideپسند۔

باقیمنظورشدہنقشہ:homecards/sectioncompactlist/articlefullreading+headingoutline؛sidebarبندسےoverlay،Pinپرجگہاورزیادہسےزیادہ2columns؛Auto+saved2/3،width+height+fontmeasurement،تینthemesصاف/گرم/ٹھنڈا،textsize،sharedsearch/Ctrl+K،keyboard/focus،resumeheadingcard۔ Config/theme/dataکیالگحدوداورerror/smallwindow/RTLfallbackدونوںمیتھڈمنظور۔ ابcodeکیواضحاجازت،مگرایکساتھسبنہیں؛ہرقدمجانچ۔ [مکملمحفوظفیصلہ/Step1اورباقی](GUIDE-REDESIGN-STEP1-URDU.md)۔ یہنیاguideعملہے،StockTake/financialpolicyیاکاروباریحصہ6/installerکیاجازتنہیں۔ پراناEsc=directClose/clickablebreadcrumbsاور8targetمتروک؛سابقہnotesتاریخی۔

<a id="decision-d-122"></a>

## D-122 — Apply کے وقت ہر counted دوا active اور محفوظ scope میں ہو (A)

2026-11-10؛PT-101 کے واضح A/B سوال پر مالک کا جواب **a یعنی A**۔ ہر counted ordinary/Found row کو Apply کے وقت productactive اور session کے محفوظ room/category میں ہونا لازم؛باہر یا inactive ہو تو پوری Apply پہلی stock write سے پہلے روکے۔ **Counted zero شامل،uncounted skip**؛پرانی sheet/counts محفوظ،Cancel/new/physical recount۔ Fresh review یا disabled-host legacy route اس eligibility کو bypass نہیں کرسکتے۔ B کی صرف frozen membership کافی ہونے والی policy منتخب نہیں ہوئی۔

یہ موجودہ state کی شرط ہے،درمیان کی ہر classification تبدیلی کی مستقل history یا عمومی business-edit lock نہیں۔ NULL dimension wildcard،عین stored category ID؛current dimensions واپس درست ہوں تو fresh review اوراصل D-120/D-121 شروط الگ لازم۔ کوئی automatic rebaseline/repair،Applied history rewrite،نیا financial rule یا migration نہیں۔ D-120/A،D-121/A،Owner-only/once-only،stock/cost/unit/auth/receipt contracts برقرار۔ [اصل سوال/جائزہ](STOCKTAKE-SCOPE-ACTIVE-LIFECYCLE-REVIEW-URDU.md)؛[PT-102 implementation/محدود ثبوت/Windows باقی](STOCKTAKE-SCOPE-APPLY-OUTCOME-URDU.md)۔

<a id="decision-d-121"></a>

## D-121 — Found کے لیے بالکل کوئی batch record نہ ہو (A)

2026-11-10؛PT-97 کے واحد A/B سوال پر مالک کا واضح جواب **a** یعنی **A**۔ StockTake کی Found فہرست اور ہر AddFound public route میں صرف active دوا جو session کے محفوظ room/category scope میں ہو،کسی بھی row کی صورت اسی sheet پر نہ ہو،اور **کوئی batch record موجود نہ ہو**؛پرانا inactive یا zero-quantity batch بھی eligibility ختم کرتا ہے۔ B کا صرف no-active-batch طریقہ منتخب نہیں ہوا۔

یہ الگ bounded eligibility/read اصلاح کی اجازت ہے،پہلے `next` کی اجازت برقرار؛پرانی inactive quantities/history،مالی حساب یا موجودہ stock کو خاموش بدلنا نہیں۔ Search اور write ایک ہی معنی پر،write transaction میں دوبارہ check؛failed search کو verified empty نہ کہیں۔ D-120/A،uncounted≠zero،frozen cost،multiple open sessions،Owner-only/once-only Apply اورsessions-enabled authentication برقرار۔ Disabled-host compatibility کی optional-null CAS signature برقرار مگر eligibility bypass نہیں۔ No-batch کا مطلب موجودہ records کی عدم موجودگی ہے،raw SQL سے حذف شدہ مکمل تاریخی واقعے کی forensic guarantee نہیں۔ [اصل سوال/جائزہ](STOCKTAKE-FOUND-ELIGIBILITY-REVIEW-URDU.md)؛نفاذ/جانچ کی حالت اگلے checkpoint میں الگ،یہ خود runtime PASS نہیں۔

<a id="decision-d-120"></a>

## D-120 — StockTake کے دوران متعلقہ اسٹاک بدلے تو Apply روکیں (A)

2026-11-10؛PT-89کےA/Bسوالپرمالککاواضحجواب **a** یعنی **A**ہے۔ محفوظگنتیکےبعدخرید/فروختیامتعلقہstockchangeکاپتہچلےتوپوراApplystockلکھنےسےپہلےروکیں؛پرانیsheet/countsحوالےکیلئےمحفوظرہیں،وجہکےساتھcancel،نیاStockTakeسیشناوردوبارہجسمانیگنتی/جائزہ۔ RefreshیادوبارہCountپرانیstockbaselineخاموشیسےتازہنہیںکرتے۔ Bکاcurrentstockپرabsolutecountکیازتازہتصدیقیoverwrite/الگvarianceطریقہمنتخبنہیںہوا۔

یہstockconcurrencyکااصولہے؛frozenbook/cost،finite/non-negative/wholecount،Owner-only/once-onlyApply،uncountedکوzeroنہکرنااورGINTIکےاصولبرقرار۔ Stockrevisionmetadataحصہ5میںبدلاہواstockپکڑنےکیلئےہے،durablerun/requestidentityیاحصہ6نہیں؛دکانکیساریتجارتخودکاربندنہیںکرتا۔ پہلےسےکھلیlegacyشیٹکیbaselineثابتنہہوتواسےبھیApplyنہیں،cancel/new/recount۔ [PT-90/محدودنفاذاورجانچ](STOCKTAKE-STOCK-GUARD-URDU.md)؛[PT-89/اصلخطرہوسوال](STOCKTAKE-CONCURRENCY-SCOPE-URDU.md)۔ اصلWindows/provider/WPFاورStockTakeکےدوسرےstaleeditراستےباقی؛installer/6شروعنہیں۔

<a id="decision-d-119"></a>

## D-119 — Startup mode کی غیر مصدقہ read پر عارضی manual (C)

2026-11-10؛محدودcompatibilitySetMode/runtimeStartupجائزےمیںمالکنےMCQسے **C — خرابی پر عارضی manual** منتخبکیا۔ currentstartupmodeغائب/malformed/unreadableہوتوmanualruntimeرویہاورواضحwarning؛اسدورانstartup-modeکیprotected-closeپابندیOff،مگرالگFocusGuardکاD-118/Aفیصلہبرقرار۔ محفوظstartupmodeیاWindowsentriesخودنہیںبدلیں۔ درستreadبحالہوتواصلیmanual/auto/protectedاپنائیںاورwarningصافکریں۔ آخریmodeبرقراررکھنےوالاAاورہرخرابیپرprotectedوالاBمنتخبنہیںہوا۔

یہدانستہavailability/securitytrade-offہے؛DBreadخرابہوتوprotectedcloseبندہوسکتاہے،Windowsentryاببھیایپکھولسکتیہے۔ manualfallbackکوverifiedmanualیاکامیابShiftresetنہیںکہنا۔ یہنئیanonymousSave/Closeاجازت،مالیپالیسی،Windowssecuritycertification،durableidentity،حصہ6یاinstallerکیاجازتنہیں۔ [PT-87/نفاذ،ثبوتاورحدود](STARTUP-RUNTIME-COMPATIBILITY-URDU.md)۔

<a id="decision-d-118"></a>

## D-118 — Focus Guard کی غیر مصدقہ read پر آخری تصدیق شدہ حالت (A)

2026-11-10؛محدودFocusGuardجائزےکےدورانمالکنےMCQمیں **A — آخری تصدیق شدہ حالت** منتخبکی۔ موجودہمحفوظswitchکیreadخراب،غائبیاmalformedہوتواسیچلتیایپکیآخریتصدیقشدہOn/Offبرقرار؛اگرابھیکوئیحالتتصدیقنہیںہوئیتوعارضیOnاورواضحتنبیہ۔ بعدکیصحیحreadسےاصلOn/Offاپنائیںاورwarningصافکریں۔ تصدیقشدہOffکےبعدreadfailureکوبلااجازتOnنہیںبنایا؛وہردکردہBتھا۔ خرابیپربلاشرطOffبھیمنتخبنہیںہوا۔

یہruntimefallbackہے،محفوظswitchکوخودمرمت/تبدیلنہیںکرتا؛Owner-onlycheckedSave/CASبرقرار۔ Cached/defaultOffتصدیقنہیں،restartپرپچھلیprocessکیmemoryثبوتنہیں۔ Windowssecuritylock،تمامnative/taskbarعملیاتکیسند،startuprecoveryسےFocusOffکرنے،مالیپالیسی،حصہ6یاinstallerکیاجازتنہیں۔ [PT-85/نفاذاورباقیحدود](FOCUS-GUARD-READ-OUTCOME-URDU.md)۔

<a id="decision-d-117"></a>

## D-117 — مکمل1.1 طرز اردو تفصیل،دستیاب فیصلوں کی یکجا فہرست اور GitHub اپڈیٹ

مالک کی تازہ واضح ہدایت:ہوئے/باقی کام کی باریک point-wise تفصیل،دیر کی وجہ اور آئندہ کام کی تعداد کا صاف مگر غیرضمانتی اندازہ؛متعلقہ source/docs/فیصلے GitHub پر اپڈیٹ اوراگلا محدود کام شروع کیا جائے۔ اس دفعہ تفصیلی رپورٹ مانگی گئی،اس لیے معمول کے3–4 لائن خلاصے کی پابندی اس رپورٹ پر لاگو نہیں؛آئندہ کے لیے پرانا مختصر اصول برقرار۔ [مکمل رپورٹ](COMPLETE-STATUS-AND-DECISIONS-URDU.md)،[تمام فیصلوں کا index](DECISION-REGISTER-INDEX-URDU.md)،[شروع شدہ CustomField Update جائزہ](CUSTOM-FIELD-NEXT-SCOPE-URDU.md)۔

یہ نئی مالی/business policy،حصہ6یاinstaller کی قبل ازوقت اجازت نہیں؛1تا5 بند کرنے کی ترتیب برقرار۔ “ڈارک اسٹریم” کے نام سے الگ author/decision record دستیاب نہیں ملا؛درج شدہ فیصلے index میں ہیں،غیرموصولہ گفتگو کی نسبت نہ گھڑیں۔ نئی production fix اس documentation turn میں نہیں؛موجودہ code v0.134.0/3347suiteUNRUN۔


## ⏳ v0.134.0 — اسی5.1میںNativefieldwriter؛نئیpolicyنہیں

تازہnextپرRequired/Optionalکاloadedbaseline،riskسےپہلےprepare،postmodalrecheck،observedoutcome/exactrowاورDesktopinvalidation؛Owner/criticalrisk/finalpostingکےاصولنہیںبدلے۔ ExplicitRefreshFieldsصرفنئیحالتکاجائزہ،نہsave replayنہdurableidentity۔ [⏳ PT-76/حدود](NATIVE-FIELD-OUTCOME-REVIEW-URDU.md)؛3347suite/WindowsUNRUN؛remainingcustom/imperativewriters/registryباقی؛1تا5کیباقیتصدیقسےپہلے6/installerنہیں۔


## ⏳ v0.133.0 — اسی5.1میںCreateStaffoutcome؛نئیaccountpolicyنہیں

تازہnextپرCreateStaffobservedTx/currentPINlength/exactcreatedrowاورexistingPostingAttemptGuardسےDesktoplocalhandoffکیا؛Owner/name/role/duplicate/PINbusinessrulesاورپراناAPIبرقرار۔ AppcacheکیبجائےاسیwriteTxمیںموجودہPINlength؛ہمیشہ4digitsوالاUIlabelدرست۔ [⏳ PT-75/حدود](STAFF-CREATE-OUTCOME-REVIEW-URDU.md)؛3326suite/WindowsUNRUN؛remainingwriters/registryباقی۔ Unknown/ack-refreshfailurelocalguardنہdurableidentityنہحصہ6؛1تا5باقیکام+تصدیقسےپہلے6نہیں،installerنہیں۔


## ⏳ v0.132.0 — اسی5.1میںRecoveryword؛پرانےاصولبرقرار

تازہnextپرمجازloadedform،checkedcompare/exacthandoff/outcomesشامل؛normalization/4–40،خالیلفظسےarea11،nonsecretaudit،currentOwner/sessionاورimperativeAPIبرقرار۔ Recoverywordchangeکوpassword/PINresetیاfreshloginکی نئیpolicyنہیںبنایا۔ [⏳ PT-74/حدود](RECOVERY-EDIT-CONCURRENCY-REVIEW-URDU.md)؛3300suite/WindowsUNRUN؛CreateStaff/remainingwriters/registryباقی۔ EquivalentfactorycontentدوبارہSaveکوروکنادurableidentityنہیں؛1تا5باقیکام+تصدیقسےپہلے6نہیں،installerنہیں۔


## ⏳ v0.131.0 — اسی5.1میںStafftoggle/password/PINreset؛نئیپالیسی نہیں

تازہnextپرloadedaccountformکےcompare/exacthandoff/outcomeلگائے؛OwnerOffممنوع،freshinactiveadministration،next-actionfreshloginاورپرانےimperativeAPIsبرقرار۔ [⏳ PT-73/حدود](STAFF-EDIT-CONCURRENCY-REVIEW-URDU.md)؛3274suite/Windowsباقی؛recoveryword/CreateStaff/remainingwriters/startupregistryباقی۔ یہdurableidentityیاحصہ6نہیں؛1تا5باقیکام+ضروریتصدیقسےپہلے6نہیں،installerنہیں۔


## ⏳ v0.130.0 — اسی5.1میںpermissionlist/Reset؛نئیpermissionpolicyنہیں

تازہnextپرموجودہOwner-onlyrulesکےساتھloadedlistکیCAS/exacthandoffلگائی؛OwnerکےProfit/PurchaseCostexceptions،inactive-targetreview،roledefaultsاورimperativeSet/ResetAPIsبرقرار۔ [⏳ PT-72/حدود](PERMISSION-EDIT-CONCURRENCY-REVIEW-URDU.md)؛3248suite/Windowsباقی؛credential/recoveryreset、toggle、imperativewriters/startupregistryباقی۔ UIunknowninvalidateنہdurableidentityنہحصہ6؛1تا5باقیکام+ضروریتصدیقسےپہلے6نہیں،installerنہیں۔


## ⏳ v0.129.0 — اسی5.1میںWorkbookSettings؛نئیbusinesspolicyنہیں

تازہnextپرموجودہeditedrowCASکےساتھcoherentpreview/paireddependencybaseline/in-TxpreparationاورobservedApplyلگایا؛پرانےdiscount/supplierguards،lockedkeys،mixedfinancialvisibilityاوراصلUPDATE/auditloopبرقرار۔ [⏳ PT-71/حدود](WORKBOOK-SETTINGS-CONCURRENCY-REVIEW-URDU.md)؛3224suite/Windowsباقی؛remainingStaff/imperativewriters/startupregistryباقی۔ Localplan/UIlatchنہdurableidentityنہحصہ6؛1تا5باقیکام+ضروریتصدیقسےپہلے6نہیں،installerنہیں۔


## ⏳ v0.128.0 — اسی5.1میںAppicon؛نئیfile/مالیپالیسی نہیں

تازہnextپراسیSettingsکےiconChoose/Resetکواپنیloadedbaseline/currentOwnerکےساتھمحفوظکیا؛knownrollbackپراپنیcopyصاف،unknownپرretained؛oldicons/defaultfallback/shortcutbehaviorبرقرار۔ File+DBکوatomicیادurableidentityنہیںکہا،کسیrealshopfileکیصفائینہیںکی۔ [⏳ PT-70/حدود](ICON-EDIT-CONCURRENCY-REVIEW-URDU.md)؛3211suite/Windows/codec/physicalUNRUN۔workbook/remainingStaff/startupregistryباقی؛**1تا5باقیکام+تصدیقسےپہلے6نہیں**؛installerنہیںبنا۔


## ⏳ v0.127.0 — اسی5.1میںHardware؛نئیphysical/مالیپالیسی نہیں

مالککےcontinueپرموجودہفائلیںبرقراررکھیں؛وہپچھلےpublished70c2812سےعینملیںتوصرفمقامیGitنشان دہیاسیremoteسےملائی۔ Hardwareکےنوdependencieschecked،پانچrecordvalues+ایکauditایکtransaction؛checkedprinterchoice/exacthandoff۔ مجازSettingsgranteeکاپراناحق،manualticks/partialreason،CheckedBydisplaybehaviorاوراصلfinancialrulesبرقرار۔ [⏳ PT-69/حدود](HARDWARE-EDIT-CONCURRENCY-REVIEW-URDU.md)؛3188suite/Windows/physicalUNRUN۔icon/workbook/remainingStaff/startupregistryباقی؛**1تا5باقیکام+تصدیقسےپہلے6نہیں**؛installerنہیںبنا۔


## ⏳ v0.126.0 — 5.1 میں Backup schedule اورPricing؛نئی مالی پالیسی نہیں

تازہnextپرابھیاسی5.1کیپیشرفت:دوکھلےschedule/Pricingformsسےنیاکامپرانیstateسےoverwriteنہہو،exactsuccessbaselineاورموجودہاجازت۔ اصلbackup/password/restoreاورdiscount/actualcostfloor/Extra/SupplierBpoliciesنہیںبدلیں؛PricinggrantکاauditstoredOwnerسے۔ [⏳ PT-68/حدود](SCHEDULE-PRICING-CONCURRENCY-REVIEW-URDU.md)؛3168suite/WindowsUNRUN۔5.1Hardware/icon/workbook/remainingStaff/startupregistryابھیباقی؛**1تا5باقیکام+تصدیقسےپہلے6نہیں**؛installerنہیںبنا۔


## ⏳ v0.125.0 — ترتیب کی تازہ ہدایت،5.1 Settings

مالکنےواضحکیا:پہلےموجودہحصہمکمل،نامکمل5کیذیلیپیشرفت5.1/5.2کہیں؛**1تا5کےباقیکاماورضروریتصدیقمکملکیےبغیر6شروعنہیںکرنا۔** تازہNextسے5.1Settingsmainformکیcheckedread/saveپیشرفت؛[PT-67/باقی5.1](SETTINGS-EDIT-CONCURRENCY-REVIEW-URDU.md)۔25نئےfacts/3143suiteUNRUN؛5.1ابھیمکملنہیں۔ نئیمالییاbusinessپالیسی،durableidentityیاinstallerکیمنظورینہیں۔


## ⏳ v0.124.0 — حصہ5 میں مشترکہ Draft کا stale-edit check؛D-100 تبدیل نہیں

تازہnextسےاسیحصہ5میںsharedDraftSave/premark/discardپرexpected-statecheck،exactSave/confirmedRestore/HeldResumehandoff؛پرانیYesکےبعدبدلاDraftخاموشیسےpost/discardنہیں۔ Sharedپالیسیبرقرار،creator-onlylockنہیں؛مجازدوسراشخصfreshbaselineسےکامکرسکے۔ PurchasepayloadپرالگCost/main،list/discardپرpagepermissionبرقرار؛مالیحساب/discount/stock/Numberingنہیںبدلے۔ [⏳ PT-66/حدود](DRAFT-EDIT-CONCURRENCY-REVIEW-URDU.md)؛3118suiteUNRUN۔ Settings/StockTakeاورremainingroutesاسیحصہ5میںباقی؛حصہ6کینئیdurableidentityپالیسیخودسےشروعنہیںکی؛installerنہیںبنا۔


## ⏳ v0.123.0 — حصہ5 کا پہلا expected-state/snapshot checkpoint؛نئی مالی پالیسی نہیں

تازہNextنےصرفحصہ5منظورکیا۔ پرانیformکیstateعینwriteTxمیںملتیہے؛فرقہوتوrefuse/reopen/review،نہsilentmerge/overwrite۔ Product/Customer/extra/definition/native/catalogcheckededitsاورمحدودsnapshots؛Cashierphone،authorednewcost،SupplierB،discount/actualcostfloor،D-116resetpolicyاورBlackbox/BookCheckدائرہبرقرار۔ ⏳Settings/sharedDrafts/StockTake/remainingroutesکاجائزہابھیاسیحصہ5میںباقی؛3082suite/WindowsUNRUN۔ [⏳ PT-65/حدود](EDIT-CONCURRENCY-REVIEW-URDU.md)؛❌حصہ6شروعنہیں/installerنہیںبنا۔


<a id="decision-d-116"></a>

## ✅ D-116 — password/PIN بدلنے پر لازمی تازہ لاگ اِن (حصہ4/14)

مالک نے مثال/وضاحت کے بعد **A / require_new_login** منتخب کیا:متاثرہ موجودہ login اگلے عمل سے پہلے رد؛دوبارہ sign-in لازم۔ محفوظ ریکارڈ برقرار،ممکنہ unsaved-form loss قبول۔ idle اور12گھنٹے کی حد برقرار۔ ⏳ v0.122.0 میںsource اور22نئےtests لکھے؛3057suite/Windows/PT-64باقی،security/runtimePASSنہیں۔ [⏳ دائرہ/حدود](AUTHENTICATED-SESSION-REVIEW-URDU.md)۔ صرفحصہ4منظور؛CASحصہ5اورdurableidentityحصہ6الگمنظوریسے۔ مالی/SupplierB/Blackbox/backupکےپرانےفیصلےبرقرار۔


## ⏳ v0.120.0 حصہ42 — Next کا bounded collection/payment outcome review؛نئی مالی policy نہیں

⏳ CustomerCollect/SupplierPayunknownپرNothingchangedنہیں؛observedTxاور3UIlocalguards۔ ✅پرانےTxcallbackbodies/SQL/settlementاورSupplierBبرقرار؛دوواقعیالگpartialpaymentsردنہیں،نئیamount-baseddedup/draft/receiptpolicyنہیں۔ ⏳Restart/cross-page/cross-PC/globalidentityاورparentformsباقی۔ [⏳ PT-62](POS-PHASE4-PART42-URDU.md)،[⏳ trace](POS-PHASE4-LEDGER-OUTCOME-REVIEW.md)؛2963C#suiteUNRUN/FullPhase4OPEN؛❌installerنہیںبنی۔


## ⏳ v0.119.0 حصہ41 — Next کا محدود photo/file fault review؛نئی policy نہیں

⏳ Unknown COMMIT میں referenced photo حذف کرنے کا خطرہ اور untracked partial copy کا راستہ درست؛Product/Customer/Supplier staged copies بھی observed Tx سے۔ Gallery Add window-local guard؛parent form duplicate handling/global identity کی تصدیق نہیں۔ ✅ مالی حساب،refund/discount/permissions policy اورrecovery financial service unchanged۔ [⏳ PT-61](POS-PHASE4-PART41-URDU.md)،[⏳ trace](POS-PHASE4-PHOTO-FILE-FAULT-REVIEW.md)۔ ⏳2916C#suiteUNRUN/FullPhase4OPEN؛❌installerنہیںبنی۔


## ⏳ v0.118.0 حصہ40 — Next کا PRcurrent-boundaryreview؛نئی مالی policy نہیں

⏳5–7/17/21/23PRcurrentstoredReturnsactor،Owner/Managerdecisions،storedaudit،explicitPageاورcompleteReceipt،deniedUIcleanup/regrantfreshLoad؛99C#cases/2888suiteUNRUN۔ ✅مالیSQL/helpers/receiptCompose،عامجائزReturnsreaderاورrefund/stockpolicyبرقرار؛نئیSales/Cost/Profitشرطنہیں۔ ⏳Session/same-role-ID/CAS/provider/WPFباقی؛[⏳ PT-60](POS-PHASE4-PART40-URDU.md)،[⏳ trace](POS-PHASE4-PROVISIONAL-CURRENT-REVIEW.md)۔ ⏳FullPhase4OPEN؛❌installerbinaryنہیںبنی۔

## ⏳ v0.117.0 حصہ39 — Next کا bounded PR fault/retry review؛نئی مالی policy نہیں

⏳17/19/23–25PRSave/Attach/Cancelhonestoutcomeاورlocalcleanup/retryguards؛45C#cases/2789suiteUNRUN۔ ✅مالیSQL/privatehelpers/Link+CancelTxbodyبرقرار؛Linkدوبارہstock/paymentنہیں،Cancelcash-inنہیںبناتا،PRautomaticdraftنہیں۔ ⏳CurrentPRactor/reader/receipt/accessاورglobalidentityreviewالگباقی؛اسحصےکوسecuritycompletionنہکہیں۔ [⏳ PT-59](POS-PHASE4-PART39-URDU.md)،[⏳ trace](POS-PHASE4-PROVISIONAL-POSTING-REVIEW.md)۔ ⏳FullPhase4OPEN؛❌installerbinaryنہیںبنی۔

## ⏳ v0.116.0 حصہ38 — منظورشدہ Next کا bounded fault/retry review؛نئی policy نہیں

⏳20/23–25expense/drawing/write-off/Applyمیںhonestoutcomeاورlocalcleanup/retryحفاظت؛59C#cases/2744suiteUNRUN۔ ✅مالیSQL/privatehelpers/once-onlyApplyبرقرار؛expenseauto-draftنہیںبنایا،Blackbox/BookCheck/permissionsحسابنہیںبدلے۔ ⏳Localflagrestart/globalidentityنہیں؛provider/WPF/fullPhase4باقی۔ [⏳ PT-58](POS-PHASE4-PART38-URDU.md)،[⏳ trace](POS-PHASE4-EXPENSE-STOCK-FAULT-REVIEW.md)۔ ❌Installerbinaryنہیںبنی۔

## ✅ v0.115.0 حصہ37 — عامSaveکیsharedDraftrecovery اورعامDraftParkپرمنتخبانکار

✅ مالک نےپہلاoptionمنتخبکیا:عامCounterbill/PurchaseSaveخودکارsharedDraftمیں،پھراسیسےPost؛unknownpostingپرverificationmarker،ہلکیappاورمجازstaffکےلیےایکجگہ۔ ✅ دوسرےسوالمیںrefuse_hold:کھلےعامdraftسےParkcopyنہیں،اسیdraftکوSave/Complete۔ ✅ ہرجواب/reportمیںعلامتیںلازم:✅صرف100%مکمل،⏳جاری/کچھباقی،❌بالکلشروعنہیں۔ ⏳نیاsource/41cases/2685suiteUNRUN؛[⏳ PT-57](POS-PHASE4-PART37-URDU.md)،[⏳ trace](POS-PHASE4-AUTOMATIC-DRAFT-REVIEW.md)۔ ⏳حساب/permissions/refundsunchanged،FullPhase4OPEN؛❌installerbinaryنہیںبنی۔

## v0.114.0 حصہ36 — دو نئے recovery فیصلے واضح طور پر منظور

H-0001 کی consume-before-UI مثال کے بعد مالک نے MCQ میں **linked_draft** منتخب کیا: Resume کے اسی DB transaction میں Sale recovery draft؛Counter اسی سے جڑا،restart پر Drafts،unlinked copy نہیں۔ دوسری MCQ **keep_marker**: نامعلوم posting outcome پر document verification تک marker؛عام validation/تصدیق شدہ no-commit پر draft بحال۔ Error wording سے فیصلہ نہیں۔ [PT-56](POS-PHASE4-PART36-URDU.md)،[trace](POS-PHASE4-RECOVERY-FAULT-REVIEW.md)۔29نئےC#cases/2644suiteUNRUN؛pricing/refunds/SupplierB/permissions/Blackbox/BookCheck پالیسی نہیں بدلی۔ FullPhase4/installer OPEN۔

## v0.113.0 portion35 — Draft/Hold current access؛settledpolicyنہیںبدلی

Continueکےتحت5/6/7/15/16/23/25: Saledraft/held=POS؛Purchasedraftlist/discard=Purchases،payloadsave/open/update=Purchases+Cost/main۔ Sharedownershipبرقرار؛currentstoredcreator/audit؛typeonlydiscardprobeقبلpayload۔ UIstaledrawers/timer/modalrecheck/SAVED؛unsavedPOScartنہیںمٹایا۔ Draftpremark/Create/finalizeاورHeldResume/UIreconstructionالگباقی۔ [PT-55](POS-PHASE4-PART35-URDU.md)،[trace](POS-PHASE4-DRAFT-HELD-CURRENT-REVIEW.md)۔136نئےcases/2615C#/WindowsUNRUN؛session/CAS/COMMIT/fullPhase4/installerOPEN۔

## v0.112.0 portion34 — Quarantine current access؛نئیstock/refundpolicyنہیں

Continue کے تحت5/6/7/17/20/23/24/25: Quarantine reads/count=موجودہReturnsreader؛decision=موجودہReturnsOwner/Manager،Txمیںstoredactor۔ Countreadfailureکوzeroنہیںکہا۔ UIcurrentcapability/detachedrowguard/commitcleanup/SAVED؛restocked/expired/sold،destroy-note،AddBack/stockSQL/refunds/Cost/Profit/mainunchanged۔ Alertscannerکاالگراستہنہیںبدلا۔ [PT-54](POS-PHASE4-PART34-URDU.md)،[trace](POS-PHASE4-QUARANTINE-CURRENT-REVIEW.md)۔79نئےcases/2479C#/WindowsUNRUN؛session/CAS/actualCOMMIT/fullPhase4/installerOPEN۔

## v0.111.0 portion33 — receipt/history current access؛ کوئی نئی financial policy نہیں

Continue کے تحت5/6/7/15/17/21/23/24: Counter receipt=POS،Counter returnreceipt=Returns،دونوں History reprints=Sales؛grants کو union نہیں کیا۔ موجودہstoredactive/sameparsedrole چیک؛audit transaction میںstoredنام،غائبreturn کاجھوٹاauditنہیں،writefault واضحfailure۔ BillsstaleUI/action/nominal3stimerصفائی؛already-openpreview/file/paperrecallنہیں۔ Pricing/Extra/ReturnB/SupplierB/main/Cost/Profitunchanged۔ [PT-53](POS-PHASE4-PART33-URDU.md)،[trace](POS-PHASE4-RECEIPT-CURRENT-REVIEW.md)۔95نئےcases/2400C#/WindowsUNRUN؛FullPhase4/installerOPEN۔

## v0.110.0 portion32 — current Sale/Return account/module؛نئیfinancialpolicyنہیں

Continueکےتحت5/6/7/15/17/23میںstoredactive/sameparsedroleaccount،POS/Returnsgrant،transactionstoredactorاورrequiredlookupactor؛SaleDraftpremarkguard،Returnstaletimerصفائی۔ Authenticatedsessiontoken/same-roleIDproof/CASنہیںبنایا؛remainingreceipt/history/quarantine/draftsaveopen/held/quickadd/fullPOSstaleUIباقی۔ Pricing/Extra/ReturnB/SupplierB/main/Cost/Profitاورfinancialtailsunchanged۔ [PT-52](POS-PHASE4-PART32-URDU.md)،[trace](POS-PHASE4-COUNTER-CURRENT-ACCESS-REVIEW.md)۔74نئےcases/2305C#/WindowsUNRUN؛FullPhase4/installerOPEN۔

## v0.109.0 portion31 — Sale/customerReturn؛unknown drawerپرbillنہیں

Nextکےتحت15/17/19/23–25میںfault/retryاورacknowledgedcommitSAVED/localresetblock/formcleanup۔ CoreSaleکاdrawerreadexceptionallowختم،اسیTxمیںقبلSaveدوبارہچیک؛یہطےشدہclosed/unknowndrawerپرbillنہبنانےکےاصولکیاصلاحہے،نیاoptionنہیں۔ Pricing/Extra/ReturnB/SupplierB/loyaltyformulaاورReturnServiceunchanged؛card/onlinerefundکیexistingcashpolicyنہیںبدلی۔ Localflagdurableexactlyonceنہیں۔ [PT-51](POS-PHASE4-PART31-URDU.md)،[trace](POS-PHASE4-COUNTER-POSTING-INTEGRITY-REVIEW.md)۔55نئےcases/2231C#/WindowsUNRUN؛session/othermoney/draft/COMMIT/files/fullPhase4/installerOPEN۔

## v0.108.0 portion30 — Purchase/SupplierReturn؛نئیsettlementیاdeduppolicyنہیں

Nextکےتحت16/18/23–25میںfault/retryregressionsاورacknowledgedcommitکےبعدSAVED/consumedinput/localreentryUI۔ Samplestock،paidclamp،SupplierB،Cost+main،SRcash-vs-credit/negativecreditاورDraftterminalpremarkالگTxبرقرار؛Coreمالیcodeunchanged۔ LocalUIlatchdurableexactlyonceنہیں،بعدکیجائزdelivery/returnکودedupنہیںکیا۔ [PT-50](POS-PHASE4-PART30-URDU.md)،[trace](POS-PHASE4-STOCK-POSTING-INTEGRITY-REVIEW.md)۔50نئےcases/2176suiteC#/WindowsUNRUN؛Sale/customerReturn/COMMIT-I/O/draftfaults/fullPhase4/installerOPEN۔

## v0.107.0 portion29 — مستقل23/24/25؛نئیidempotencypolicyنہیں

NextمیںCustomerCollect/SupplierPay کےstatementfault/retry/books/payments/drawer/concurrencyregressionsاورacknowledgedcommitکےبعدSAVED/reentryUIپرکام۔ CoreمالیSQL/Database/permissions/SupplierB/Extra/returnB/backupA/BlackboxBookCheckنہیںبدلے۔ Partialیکساںamountکیبعدوالیادائیگیاںجائزnewpaymentsہوسکتیہیں؛amount/time/noteکیخودکارdedup/clampنہیںلگائی۔ LocalUIlatchکومکملrequesttoken/exactlyonceنہکہیں۔ [PT-49](POS-PHASE4-PART29-URDU.md)،[trace](POS-PHASE4-LEDGER-POSTING-INTEGRITY-REVIEW.md)۔32نئےcases/2126suiteC#/WindowsUNRUN؛COMMIT-I/Oambiguity/othermoneyroutes/session/fullPhase4/installerOPEN۔

## v0.106.0 portion28 — Catalog/Units؛مستقل5/6/7/24/25

ContinueمیںباقیCatalog/Unit Owner/Manager writersکےcurrentProductsaccount/audit،staleforms/failedreadsاورSAVED/partialBrandresultپرکام؛نئیbusinesspolicyنہیں۔ ValidProductsread-onlyreaderبرقرار،Cost/Profit/maincatalogکیشرطنہیں۔ Categoryunlink/restore،unitwholequantity/history،Brandname/linkکیالگTxpolicy،SupplierB/Extra/returnB/backupA/BlackboxBookCheckunchanged۔ [PT-48](POS-PHASE4-PART28-URDU.md)،[trace](POS-PHASE4-CATALOG-CURRENT-REVIEW.md)۔49نئےcases/2094suiteWindowsUNRUN؛session/CAS/remainingcallers/fullPhase4/installerOPEN۔ Next23–25integratedfault/retry/concurrency،ہرreportمستقل1–36done-source/actualexecution/باقیوجوہ/actualGitالگ۔

## v0.105.0 portion27 — stable5/6/7؛نئیbusinesspolicyنہیں

LatestNextمیںCustomer Update کےnull-custom-map current-account bypass،Product stored writer/audit/target،پہلےسےموجودexisting-editor Cost+main شرطکےCore stored-cost patch،اورstale customer/product forms پرمحدودکام۔ Cashier phone/name correction،Owner/Manager limit/product rules،authorednewproductcost/non-costCorepatch،POSquickcustomer،SupplierB،pricing/Extra/returnB،backupA اورBlackbox/BookCheck scope برقرار۔ [PT-47](POS-PHASE4-PART27-URDU.md)،[trace](POS-PHASE4-RECORD-WRITE-CURRENT-REVIEW.md)،[1–36حیثیت](NUMBERED-WORK-STATUS-URDU.md)۔36newfacts/2045cases WindowsUNRUN؛authenticatedsession/CAS/remainingcallers/fullPhase4/installerOPEN۔ ہررپورٹ میںان ہی مستقلنمبروںکیdone-source/actualexecution/باقیوجوہ/next/docs/actualGitpublication الگبتائیں۔

## Standing reporting instruction / D-110,D-115 scope preservation — v0.104.0 portion26

مالک نے ہرکام کی **مکمل نمبر وار done/remaining تفصیل** مانگی؛[مستقل1–36tracker](NUMBERED-WORK-STATUS-URDU.md) کے نمبر برقرار رکھیں،یہ36Nextنہیں۔ LatestNextمیں **نمبر8** managerکیcurrentOwner/selection/inputcleanup،selecteddefinitioncomparisonاورSAVEDfailureپرکام؛نئیbusinesspolicyنہیں۔ SupplierB/CostProfitmain/Extra/returnB/belowcost/backupA/BlackboxBookCheck settledscopeبرقرار۔ [PT-46](POS-PHASE4-PART26-URDU.md)،[trace/حدود](POS-PHASE4-CUSTOM-MANAGER-CURRENT-REVIEW.md)۔32facts/2009casesWindowsUNRUN؛actualsession/atomicCAS/record/fullPhase4/installerOPEN۔ ہررپورٹمیںsourcevsactualexecution،اسی نمبرکےباقیکام،nextnumbersاوراصلGitpublicationالگلکھیں۔

## D-110 / D-115 continuation — custom values checkpoint v0.103.0 (2026-11-10 release label)

Custom answers کے اندر current active/same-role actor اور stored custom audit؛missing parent کو successful empty نہیں کہتے۔ Stale editor rows/staged metadata صاف،Native failed metadata/selection صاف،postcommit reload fail پر SAVED۔ **POS quick customer creation پر نئی Customers grant نہیں**؛public answer routes/editor کی اپنی module شرط برقرار،internal workflow policy caller-owned۔ کوئی نئی accounting/Owner/free-text financial classification policy نہیں؛تمام parent/session authorization ابھی certified نہیں۔ [Trace](POS-PHASE4-CUSTOM-VALUES-CURRENT-REVIEW.md)،[PT-45](POS-PHASE4-PART25-URDU.md)۔32facts/1977casesWindowsUNRUN؛fullPhase4/installerOPEN۔ SupplierB/backupA/Blackbox/BookCheck unchanged۔

## D-110 / D-115 continuation — Photos checkpoint v0.102.0 (2026-11-10 release label)

Photosکےcurrentaccount/modulechecks،cachedpreview/selection/titleصفائی،stagedphotoکیcurrentwriterfailureپرparentrollback؛نئیbusinesspolicyنہیں۔ ProductcoverdecorationکوProductsکیاضافشرطنہیں،galleryکیالگgrantبرقرار؛ownavatarبغیرStaffgrantمگرcurrentaccountسے؛Staffgalleryکیپہلےکیdelegationنہیںبدلی۔ Existinginactiveparentکیhistoricalread/Hide/Restoreبرقرار،Addکےلیےactiveparent۔ [Trace](POS-PHASE4-PHOTO-CURRENT-REVIEW.md)،[PT-44](POS-PHASE4-PART24-URDU.md)۔30facts/1945casesWindowsUNRUN؛Native/custom/session/record/fullPhase4/installerOPEN۔ حساب/SupplierB/backupA/Blackbox/BookCheckunchanged۔

## D-110 / D-115 continuation — Settings checkpoint v0.101.0 (2026-11-10 release label)

نئیbusinesspolicyنہیں:Settingscurrentwriter،POSکااکیلاautoPrint،BackupکےscheduleاورSyncکےcloudconfigurationکیجائزdelegationبرقرار؛Owner-onlysecurity/startup/caps/workbookبھیcurrentOwnerسے۔ Quietsetter17runtimekeysتک،عامconfigurationنہیں۔ آئندہcloudkeyauditمیںاصلold/newkeyنہیں؛پرانےstoredrecordsنہیںبدلے۔ StaleSettings/cloudinputsصاف/hidden؛PIN/recoveryکےموجودہAuthrulesunchanged۔ [Trace](POS-PHASE4-SETTINGS-CURRENT-REVIEW.md)،[PT-43](POS-PHASE4-PART23-URDU.md)۔36facts/1915casesWindowsUNRUN؛حساب/SupplierB/backupA/Blackbox/BookCheckunchanged؛fullSettings/session/field/photo/record/globalPhase4/installerOPEN۔

## D-110 / D-115 continuation — transaction/permission checkpoint v0.100.0 (2026-11-10 release label)

نئیbusinesspolicyنہیں:جائزgranttransactionمیںغائبنہہو،explicitrevokeکوgrant-readerrorسےrole-defaultallowنہملے۔ کامیابmissingrowپرپراناdefault؛ordinaryOwnerbypassاورالگfinancial/mainبرقرار۔ SameconnectionpermissionReadاورconnection-ownedcommands؛per-instance synchronous serialization،globalconcurrency/sessionproofنہیں۔ [Trace](POS-PHASE4-TRANSACTION-PERMISSION-REVIEW.md)،[PT-42](POS-PHASE4-PART22-URDU.md)۔ SupplierB/backupA/accounting/Blackbox/BookCheckunchanged؛27facts/1879casesWindowsUNRUN؛Settings/session/record/files/cloud/fault/restore/fullPhase4/installerOPEN۔

## D-110 / D-115 continuation — گلہ checkpoint v0.99.0 (2026-11-10)

نئیbusinesspolicyنہیں:Cashoperatingmoneyاپنیgrantسے،ByPersonaggregatecurrentOwner/Manager+Cash،POSصرفstatus۔ Open/Closeابtransaction،Handovercurrentgiver/recipient،countedcashہیnextfloat/one-rupeereasonبرقرار۔ Readfailureunknown،sessionexpiryپرopen/unknowncountchecknoteنہفرضیclose۔ [Trace](POS-PHASE4-SHIFT-CURRENT-REVIEW.md)،[PT-41](POS-PHASE4-PART21-URDU.md)۔ SupplierB/backupA/Blackbox/BookCheckاور13accountingSQLunchanged۔1852C#cases/WindowsUNRUN؛دیگرservicesکےtransaction/permissionconnectionhazardاورfullPhase4/installerابھیOPEN۔

## D-110 / D-115 continuation — parent/roster checkpoint v0.98.0 (2026-11-10)

نیاbusinesspolicyنہیں:parentCustomers/RecoveryاپنےCustomersgrantسے،Suppliersاپنےgrantسے؛staffadministrationموجودہactiveOwnerہی،Staff/SettingsgrantیاManagerنامOwnerنہیںبناتا۔ گلہhandoverکےلیےالگcurrentCashactive-other-personpicker؛یہrecipientpostingeligibilityثبوتنہیں۔ Staleparent/staffstatecleanup/timers،ordinaryجائزformsبرقرار۔ [Trace](POS-PHASE4-PARENT-ROSTER-REVIEW.md)،[PT-40](POS-PHASE4-PART20-URDU.md)۔ SupplierB/backupA/financialposting/Blackbox/BookCheckunchanged؛1817C#cases/WindowsUNRUN،fullPhase4/installerOPEN۔

## D-110 / D-115 continuation — Recovery/monthly checkpoint v0.97.0 (2026-11-10)

نیا فیصلہ نہیں مانگا اور کوئی tax/business rule نہیں بدلا: Recovery current Customers،محفوظ ماہانہ report current Reports؛ordinary account/report کے لیے Cost/Profit/main کی نئی شرط نہیں۔ Fresh read/copy،failed output پرstale screen cleanup،actual document ہی print،post-save refresh failure پرSAVED/don't receive again۔ [Trace](POS-PHASE4-RECOVERY-MONTHLY-REVIEW.md)،[PT-39](POS-PHASE4-PART19-URDU.md)۔ Blackbox/BookCheck،SupplierB،backupA اور posting rules unchanged۔1789C#cases/Windows/installerUNRUN؛fullPhase4OPEN۔

## D-110 / D-115 continuation — Customer/Doctors checkpoint v0.96.0 (2026-11-10)

کوئینئیbusinesspolicyنہیں:CustomercollectionکےلیےcurrentCustomers،explicitprofitکےلیےالگProfit/mainاورCustomers؛companyrepکےلیےProducts۔ اندرTxcurrentactor،freshprofile/receiptreaderاورstaleUIcleanup۔ **D-115کےمطابقBlackbox/Audit/BookCheckunchanged**؛SupplierBاورbackupAبرقرار۔ [Trace](POS-PHASE4-CUSTOMER-CURRENT-REVIEW.md)،[PT-38](POS-PHASE4-PART18-URDU.md)۔1765C#cases/Windows/installerUNRUN؛fullPhase4OPEN۔

<a id="decision-d-115"></a>

## D-115 — صرف Black box کی menu visibility (2026-11-10)

مالک نے BookCheck کی نئی masking تجویز کے بجائے صرف چھوٹی تبدیلی کہی: متعلقہ حساس معلومات کی مکمل اجازت نہ ہو تو Black box نظر نہ آئے؛باقیBlackboxکےساتھمزیدتبدیلیضروری نہیں۔ CurrentAudit + Cost + Profit + mainONکاexistingCheckAccessنتیجہmenuمیںلاگو،نہتمامغیرمتعلقmodulesکیgrants۔ موجودہmetadata/detailreads،BookCheck،Auditrecords/SQLunchanged۔ Menuکےلیےpermissionsتبدیلیکےبعددوبارہsign-in؛فوریlive-menu/oldfileواپسیوعدہنہیں۔ [Scope/teststeps](BLACK-BOX-MENU-VISIBILITY.md)۔ v0.95.1،1741C#cases/WindowsUNRUN؛fullPhase4/installeropen۔

<a id="decision-d-114"></a>

## D-114 — Supplier accounting exception B (2026-11-10)

مالک نے purchase2000،paid500،payable1500کی مثال کے بعد **B / accounting_exception** منتخب کیا۔ Current Suppliers page grant سے account/paid/payable/purchases،statements/sharing،Pay اورSR settlement money مجاز،چاہے Cost یاmainOFF؛ان رقموں/SR total÷quantity سےpurchasecost inference واضح طورپر قبول۔ Direct item/batchcostاورtraypreviews اب بھی الگCost+mainسے۔ Quantity-onlySRکوhidden0کیقیمتنہبنائیں؛اصلpostingcurrentservercostسے۔ فیصلہدوبارہنہپوچھیں۔ [حصہ17 trace](POS-PHASE4-SUPPLIER-ACCOUNTING-REVIEW.md)،[PT-37](POS-PHASE4-PART17-URDU.md)۔ Source implemented،1740C#cases/Windows/installer UNRUN؛باقیPhase4OPEN۔ D-110کیعامcostvisibilityاسSupplieraccountingاستثناکےساتھپڑھیں؛D-113bulk/Audit/passwordA unchanged۔ نیچےSupplierunansweredوالےپرانےentriesتاریخیہیں۔

## D-110 / D-113 continuation — Stock Minus checkpoint v0.94.0 (2026-11-10)

No new financial/business-policy choice: existing separate Cost/Profit/main rules applied to StockMinus valuation;stored raw audit review details require bothfinancial/main just like Audit. Current Stock delegation for writing a review retained;review does not change stock. Source written,Windows/session/fullPhase4 open. [Trace](POS-PHASE4-STOCK-MINUS-REVIEW.md),[PT-36](POS-PHASE4-PART16-URDU.md). Owner password-change support from portion15 remains unchanged: new backups use new password;older files need original password. Supplier paid/payable/PaySR decision still unanswered.

## D-113 implementation checkpoint — v0.93.0 (2026-11-10)

Approved password A implemented in source across manual/auto/safety/rollback with current-user DPAPI and explicit Owner legacy recovery. Original password needed for older/new-PC restore; local safety password setup required first. No actual secret in chat.51new cases/1692total UNRUN;Windows/DPAPI/new-PC/fault/installer not certified. [Trace](POS-PHASE4-ENCRYPTED-BACKUP-REVIEW.md),[PT-35](POS-PHASE4-PART15-URDU.md). Supplier monetary-policy question remains unanswered; no new business-rule choice made. Earlier v0.92 status below is historical.

<a id="decision-d-113"></a>

## D-113 — bulk editable files Owner-default؛Audit metadata؛encrypted backup کے لیے A password (2026-11-10)

Owner requests lightweight two-tier architecture. Editable Excel/CSV export/import default Owner only;existing Staff & Permissions میں explicit **Allow Excel/CSV Bulk Export & Import** grant،صرف Owner assign کرے۔ Manager/staff rank کافی نہیں؛deny پرpartial/zero editable file نہیں۔ Separate Cost/Profit/main rule برقرار؛product editable file Cost/main،mixed shop workbook دونوںfinancial/main۔ Audit question کا انتخاب **metadata**:دونوںfinancial/main نہ ہوں توtime/person/action/module،rawold/new/details/entityنہیں؛اصلstored auditunchanged۔

Full backup کے لیےencrypted package + authenticated checksum،restore میںlive data سے پہلےtamper rejection۔ Owner نے **A password** منتخب کیا،recovery-key fileنہیں۔ Automatic کے لیےWindows-protected local secret،نئےPCپرoriginalpassword؛chat/source/log/settings/exportمیںsecretنہیں۔ صرفread/openبغیرcontentchangeقابلِ اعتمادdetectنہیں؛unkeyedSHA256اکیلاکافیanti-forgeryنہیں۔ Passwordگم/rotationپرoldbackupکےrecoveryخطرےواضحرکھیں،legacyfilesنہdeleteکریں۔

**v0.92.0 میںtier1 +Audit sourcewritten؛encrypted backup ابھی NOT IMPLEMENTED**۔ [Trace](POS-PHASE4-BULK-AUDIT-REVIEW.md)،[PT-34](POS-PHASE4-PART14-URDU.md)،[اگلے حصے کا password contract](SECURE-BACKUP-PASSWORD-PLAN.md)۔ Supplier2000/paid500/payable1500/PaySRعامledgerpolicyابھیunanswered؛اسفیصلےمیںاسکاaccountingexceptionخودسےمنتخبنہیںکیا۔

<a id="decision-d-112"></a>

## D-112 — continuous source publication and test-installer request (2026-11-10)

Owner requests every portion include both documentation and same-current-branch Git commit/push, plus a clear remaining-work/next-count estimate. Test installer is now authorized if feasible; not a production-readiness waiver. Never claim an artifact without a successful Windows publish/pack. Real isolated test data/backup restrictions remain. Current Linux toolchain cannot build WPF/Inno; no active Actions workflow. [Remaining plan / installer limitations](REMAINING-WORK-AND-TEST-INSTALLER-URDU.md). Supplier payment inference policy is still unanswered; separate financial checkboxes remain settled.

<a id="decision-d-111"></a>

## D-111 — Staff permissions میں الگ حساس مالی حصہ، hover، double-click scope اور live assignment list

مالک نے supplier مالی-policy سوال کے custom جواب میں نئی واضح UI درخواست دی: advanced financial/ledger section، ہر permission کی hover summary، double-click تفصیلی dialog، عملی scope اور enabled/disabled users کی موجودہ list، database persistence اور backend leak prevention۔ پہلے کا **D-110 Profit/Cost الگ checkboxes** فیصلہ برقرار؛ مثال کے combined label کو اسے ملانے کی اجازت نہیں سمجھا۔ Existing Suppliers/Customers module keys dedicated group میں، نئے blanket grants نہیں۔

v0.86.0 میں grouped UI، shared help metadata، owner-only secret-free current-DB read snapshot inspector، nominal3s refresh، grant/source vs inactive/main-gate labels؛ double-click سے accidental save روکنے کے لیے deferred single-click، native Space اور Details fallback۔ Writes موجودہ audited PermissionService.Set سے، failed save پر tick واپس۔ **Global backend propagation کی درخواست ابھی مکمل نہیں**؛ invoice/ledger/batch/stock/expense/audit/export/stale paths باقی اور UI میں صاف warning۔ Supplier balances/payments کے سابق دو متبادل اس نئے UI متن سے منتخب نہیں ہوئے؛ ان کا مالی-action اثر خود سے طے نہیں کرنا۔20 نئے/1469 C# cases UNRUN،75 static checks PASS، Windows mouse/keyboard/live-modal pending۔ [شواہد](POS-PHASE4-PERMISSION-INSPECTOR-REVIEW.md)، [PT-28](POS-PHASE4-PART8-URDU.md)۔

<a id="decision-d-110"></a>

## D-110 — View Profit اور View Purchase Cost الگ؛ مشترک main switch، ہر شخص کی اپنی اجازت

مالک کا تازہ واضح جواب **“keep both seprat checkbox”** ہے۔ یہ D-109 کا management-only History/Reorder انتخاب **منسوخ کرکے بدلتا ہے**۔ دو الگ ticks: `profit` / **View Profit** اور `purchasecost` / **View Purchase Cost**۔ موجودہ `profit.showMargins` main switch دونوں کو gate کرے؛ OFF پر مالک سمیت دونوں ممنوع۔ ON پر متعلقہ page/module اور شخص کی الگ tick لازم؛ صرف Reports یا manager عہدہ cost اجازت نہیں۔ صرف مالک grants/revocations اور main switch بدل سکتا ہے، اپنی دونوں مالی ticks بھی؛ مالک کا administrative module access ان سے ختم نہ ہو۔

cost منع ہو تو خرید rate کے ساتھ related line total/Bought aggregate/valuation بھی چھپیں؛ raw masks اور labels الگ genuine0 کو hidden نہ کہیں۔ Profit-only سے raw cost field نہیں، Cost-only سے explicit profit نہیں؛ تاہم مجاز profit/margin/quote سے cost یا cost+sale سے profit حساب کرکے نکل سکتا ہے، مطلق secrecy کا دعویٰ نہیں۔ پہلے تیار file/print واپس نہیں مٹ سکتا۔ Posting/actual batch cost اور ہر role کا cost floor اپنی اصل data سے، hidden0 سے نہیں۔

v0.85.0 checkpoint میں catalog/History/Reorder/DeadStock/ReportTotals/item quote اور product-preparation gates منتقل؛ **global everywhere rollout ابھی OPEN**: invoice، supplier ledger/batch، stock-take/variance، expense/audit/workbook/export اور stale preparation paths باقی۔ یہ release-wide security PASS نہیں۔24 نئے/1445 written C# cases UNEXECUTED؛73 static checks PASS؛ [trace/حدود](POS-PHASE4-FINANCIAL-VISIBILITY-REVIEW.md)، [محفوظ PT-27](POS-PHASE4-PART7-URDU.md)۔ الگ checkbox سوال دوبارہ نہ پوچھیں؛ اگلا کام باقی منظورشدہ rollout ہے۔


<a id="decision-d-109"></a>

## D-109 — تاریخی فیصلہ؛ D-110 سے superseded — History/Reorder management-only

فیز4 اگلے حصے میں مثال دی: خرید200/فروخت300، quantity10/total2000 سے rate چھپانے کے باوجود cost200 نکل آتی ہے۔ تین واضح متبادل پوچھے؛ مالک نے **صرف مالک/مینیجر (management)** منتخب کیا۔ متعلقہ Products History/Reorder module اجازت بھی لازم؛ عام staff کو خرید rate، line total، Bought مالی aggregate اور Reorder raw LastCost نہیں ملے۔ خرید quantity/date/supplier اور مجاز sale معلومات برقرار، پورا feature نہیں ہٹانا۔ Purchases/Suppliers یا Profit grants عام staff کو اس تاریخی purchase-cost rule سے مستثنیٰ نہیں کرتیں۔ مجاز operational receiving/SR/Write-off/Expenses تیاری اور واضح sale-profit کی الگ سابق permission/global policy unchanged۔

v0.83.0 Snipe میں raw rate+total masks، known flags، screen/print/CSV summary/cells اور current-reader snapshot gates شامل؛ public Report Days کا actorless profit bypass بند۔24 نئے/1401 written cases یہاں UNEXECUTED؛ Windows/PT-25 باقی۔ Report DeadStock valuation الگ موجود workflow ہے، اس فیصلے کو اس پر خودکار نہیں پھیلایا؛ اگلا review/واضح policy باقی۔ [شواہد/حدود](POS-PHASE4-SNAPSHOT-REVIEW.md)، [محفوظ PT-25](POS-PHASE4-PART5-URDU.md)۔ installer منظور نہیں۔


<a id="decision-d-108"></a>

## D-108 — next سے فیز3، پھر واضح جواب b سے جزوی واپسی طریقہ B

- مالک نے فیز3 کی اجازت دی؛ جزوی return کا سوال مثال کے ساتھ پوچھا گیا۔ جواب **b**: A560+B560، الگ Extra20، paid1100؛ پہلے لوٹنے والے item کی560، بعد والے کی صرف باقی540۔ proportional550/550 تجویز منتخب نہیں ہوئی۔ ایک request میں cap آخری درج return line سے کم ہوگا؛ preview میں وجہ واضح، اصل sale-item قیمتیں untouched۔
- Extra سختی سے sale-level، ordinary line/bill discounts/points/rounding کے بعد؛ per-person owner-only enabled/rupee cap، owner سمیت automatic grant نہیں۔ repeated Apply پوری amount replace کرتا ہے؛ cap دوبارہ نہیں بنتی۔ final actual allocated cost floor سب پر۔
- v0.78.0 Avocet source،30 نئے/1300 written tests،66 static checks، independent memory-only SQLite migration/BookCheck proof۔ Windows/Desktop/xUnit/PT-22 باقی؛ نہ مکمل financial/security certification، نہ full audit۔
- مکمل مرحلہ وار نامہ: [فیز3](POS-PHASE3-TEST-URDU.md)۔ اگلا next فیز4 جامع page/settings/15-point review؛ installer صرف بنا دو پر۔


<a id="decision-d-107"></a>

## D-107 — next سے فیز2؛ per-person limits، item editor اور اصل حساب (v0.77.0 Sandpiper)

صرف مالک ہر شخص کے لیے manual rate اجازت/حد، profit فیصد اجازت/حد، retail فیصد اجازت/حد اور one-bill basis override کی اجازت محفوظ کرے گا؛ عہدہ خود اجازت نہیں۔ غیر مالک کی پرانی/نئی account کو نئی pricing row کے بغیر خودکار رعایت/ریٹ اجازت نہیں۔ مالک خود اپنی limits بھی مقرر کرسکے۔ Settings کا نیا active key discount.billBasis (profit/retail)، ابتدائی future-bill default profit existing shop پر بھی؛ retired discount.mode inert رہتا ہے۔ allowed override صرف ایک bill، واضح popup اور next bill Settings default۔ total-basis bill >5% ہر save سے پہلے fresh confirmation، Core بھی check/consume، draftJSON میں approval نہیں۔

Owned item editor: normal/manual/itemprofit/itemretail؛ manual اوپر یا نیچے ہو، یا item % ہو، bill% دوبارہ نہیں؛ reset normal، بعد کی untouched lines پر موجودہ bill%۔ فی selected-unit reference سے manual cap، 1200−20%=960؛ actualcost اس سے اوپر ہو تو cost floor۔ reference retail missing ہو تو فیصد کمی ناپنا ممکن نہیں؛ مالک کی explicit rate-edit اجازت والا شخص مثبت rate دے سکتا ہے، actual cost سے نیچے پھر بھی نہیں۔ ہر role پر mandatory actual FEFO cost؛ پرانی optional-lock اور silent-clamp پالیسی اس نئی واضح شرط سے superseded۔ اس لیے پرانے bill-test expectations بھی updated، پرانے saved bills نہیں۔

فیز1 میں ملا ReadOnly/template مسئلہ اب dedicated guarded editor سے حل؛ پورا grid کھول کر permissions bypass نہیں۔ Settings UI-only اور workbook protected-policy write paths بھی بند۔ cost visibility محفوظ مگر profit-based percentage کا نتیجہ ریاضی سے cost کا اندازہ دے سکتا ہے؛ اسے absolute secrecy نہ سمجھیں۔ Extra Discount ابھی نہیں، فیز3 میں bill-level الگ ہوگا، product lines rewrite نہیں۔ تمام source checks Windows physical PASS نہیں۔


<a id="decision-d-106"></a>

## D-106 — یکجا منصوبہ منظور؛ next سے صرف فیز 1 (v0.76.0 Osprey)

مالک نے B کا مستقل چھوٹا سرچ پینل پسند کیا۔ اندر دہرایا POS/cashier ہٹانا، نرم گول ہلکے نمایاں actions، keyboard سے پورا Counter، سادہ تیر اندر اور Shift+تیر حصوں کے درمیان، exact barcode Enter اور selected-result Enter/double-click Add۔ مالی editor اور per-person caps فیز2 میں، فیز1 میں ان کے بننے کا دعویٰ نہیں۔

صرف مالک لوگوں کی price/profit-discount/retail-discount/manual-reduction اور one-bill-basis/Extra Discount permissions بدل سکے۔ separate per-person caps، no below-cost even owner، adjusted item bill-discount سے باہر، reset معمول میں۔ default profit owner Settings سے بدل سکے، one-bill override popup پھر Settings default reset۔ یہ سب مالی قواعد ابھی queued۔

آخری واضح Extra Discount فیصلہ: مکمل بل کے بعد الگ روپے کی چھوٹ، تمام products پہلے adjusted ہوں تب بھی ممکن؛ ان کے rates/line discounts/bill-percent نہ بدلیں۔ 1120−20=1100، receipt پر الگ Extra Discount اور final payable؛ صرف owner کی دی ہوئی per-person rupee allowance، repeated cap bypass نہیں، cost safety برقرار۔ اسے product-line price/discount میں تقسیم کرکے لکھنا مالک نے رد کیا۔ returns/refund settlement میں نئی policy درکار ہو تو پہلے مثال/MCQ؛ خاموش مفروضہ نہیں۔ مکمل scope/15 checks: [منصوبہ](POS-NEXT-REVIEW-PLAN-URDU.md)۔ ہر next پر ایک فیز، الگ Windows/physical ثبوت، installer authorized نہیں۔


<a id="decision-d-105"></a>

## D-105 — مالک نے Trial B کہا؛ حتمی پسند ابھی نہیں دی (v0.75.0 Kestrel)

دوسرا انداز: چھوٹا مستقل سرچ پینل اور اس کے ساتھ بڑا Cart۔ خالی سرچ پر ساری مصنوعات نہیں؛ منتخب چیز ڈالنے کے بعد matches صاف، پینل کی جگہ قائم۔ نام، طاقت، pack، stock، retail اور تصویر ایک عمودی card میں تاکہ تنگ پینل میں لمبی چوڑی table نہ گھمانا پڑے۔ باقی compact buttons/checkout/F4/modal وہی۔ A = v0.74.0 Marlin؛ B = v0.75.0 Kestrel۔ مالک دونوں کے بعد final چنے گا؛ کوئی preference یا physical PASS فرض نہیں۔ D-104 والے مالی فیصلے اب بھی queued، ابھی کوئی discount/default/receipt/stock تبدیلی نہیں۔ موجودہ code میں فیصد سابق کل فروخت کی رقم پر ہی ہے، profit پر منتقل نہیں ہوا۔ Installer کی اجازت نہیں۔


<a id="decision-d-104"></a>

## D-104 — پہلے POS کے دونوں انداز آزماؤ؛ ڈسکاؤنٹ کا نیا حکم الگ زیرِ انتظار

- مالک نے سرچ layout کے سوال پر کہا: “now one then in next 2nd both test which i prefer will done finel later”۔ پہلے عارضی نتائج، اگلے next پر چھوٹا مستقل search panel؛ دونوں آزمانے کے بعد حتمی انتخاب۔ پہلے انداز کو final منظوری نہیں۔
- compact Park/Save draft/Open drafts/Parked carts/Reprint/More بٹن، Cart بڑی جگہ، عام fields اور Complete sale مستقل سامنے؛ details صرف ضرورت پر۔ v0.74.0 Marlin اس پہلے UI تجربے کا کوڈ ہے؛ Windows/اصل پرکھ باقی۔
- **ڈسکاؤنٹ کا نیا فیصلہ، ابھی لاگو نہیں:** Settings میں مالک profit یا total بنیاد چن سکے۔ اپ ڈیٹ والے مالی حصے میں موجودہ دکان کے **آئندہ** بل بھی خود profit بنیاد پر منتقل ہوں۔ total بنیاد پر 5% سے زیادہ ہو تو ہر bill محفوظ کرنے سے پہلے واضح Yes/No تصدیق؛ مستقل بنیاد کا نشان ساتھ۔ یہ پچھلے retail-only حکم کی آئندہ مالی implementation کے لیے تبدیلی ہے، پرانے محفوظ bills دوبارہ حساب نہیں ہوں گے۔
- profit کی پیش کردہ مثال: cost 200، sale 300، profit 100، اس کا 10% = 10 رعایت؛ total بنیاد کا 10% = 30۔ اصل فروخت ہونے والے batch کی cost استعمال ہوگی، دکان کے کرایے کے بعد والے net-profit کی نہیں۔ اس UI تجربے میں حساب، موجودہ discount.mode، permissions، cost lock یا رسید نہیں بدلے۔ ابھی رعایت پرانا full-selling-total حساب ہے؛ queued کام کو shipped سمجھنا خطرناک ہے۔


<a id="decision-d-103"></a>

## D-103 — چھوٹی سکرین پر بل بٹن اور الگ کامیابی popup (v0.73.0 Laurel)

مالک کی دو Heather تصاویر: Complete sale نیچے نظر نہیں آتا، F4 بھی کچھ نہیں کرتا؛ بائیں product list کم چوڑی، دائیں فروخت کا حصہ چوڑا مگر بٹن ہمیشہ نظر آئے۔ بل کے بعد ✓، invoice، کل، وصول نقدی اور بہت بڑا واپس دینے والا بقایا چاہیے؛ سوال پر **درمیان میں الگ پاپ اَپ** منتخب، Done سے بند۔ Auto-print آن ہو تو کوشش، آف ہو تو نہیں؛ success-popup کی موجودہ setting الگ برقرار۔ modal صرف کامیاب محفوظ bill پر، دوبارہ save/print نہیں۔ سٹرپ/باکس/base unit، pack label، strength/volume کی وضاحت چار مثالوں اور screenshot کے 1×1 injection/5 gram کے فرق سے دی؛ product data/labels بدلنے کی اجازت فرض نہیں کی۔ 6 نئے Core tests لکھے، 1240 کل؛ Desktop کے لیے نیا ساختی گیٹ، Windows/عملی ثبوت باقی۔ اصل دکان/رسید/رعایت نہیں بدلی۔


<a id="decision-d-102"></a>

## D-102 — next پر آخری اردو ٹیوٹوریل (دستاویزی حصہ 4)

مالک نے حصہ 4 کے لیے next کہا۔ پہلے دی گئی ہدایت کے مطابق مکمل خلاصہ الگ، پھر عملی تفصیل الگ لکھی گئی: [آف لائن قابل پرنٹ کتاب](USER-GUIDE-URDU.html)، [اصل متن](USER-GUIDE-URDU.md)، 36 اسباق، تمام مرکزی صفحات اور Settings کے گروپ۔ بٹنوں کے English نام ساتھ، کوئی فرضی screenshot یا Windows جانچ کا دعویٰ نہیں۔ یہ صرف دستاویز ہے؛ app ورژن/رنگ/حساب/ڈسکاؤنٹ/رسید نہیں بدلے۔ مالک کا سمجھنا/عملی قبولیت اور v0.72.0 کے 1234 tests کا Windows رن باقی۔ Installer یا Phase 6 کو اجازت نہیں سمجھنا؛ اس کے لیے الگ بنا دو ضروری ہے۔


<a id="decision-d-101"></a>

## D-101 — Counter unavailable: آخری واضح جواب (v0.72.0 Heather)

- پہلے سوال میں minus کی اجازت والا جواب سمجھ نہیں آیا تھا؛ مالک نے دوبارہ سادہ مثال سن کر **بل نہ بنے، پہلے سٹاک لاؤ** منتخب کیا۔ یہی آخری فیصلہ ہے۔ سٹاک صفر/کم ہو تو مالک یا مینیجر بھی نہیں بیچ سکتے؛ D-93 قائم۔
- سٹاک ختم اور قیمت نہ ہونے، دونوں پر Counter میں فی بل ایک بار پاپ اپ۔ نیا/صاف/مکمل/پارک/لوڈ کیا ہوا بل اس یاد کو دوبارہ شروع کرتا ہے۔ قیمت وارننگ میں دوبارہ نہیں دکھانی۔
- سٹاک موجود ہو، قیمت نہ ہو: صرف مالک/مینیجر ریٹ درج کر کے بیچیں؛ کیشیئر نہیں۔ نیچے لاگت والا لاک اور ڈسکاؤنٹ پہلے جیسے رہیں۔
- رسید/چٹ پر دستیابی کا **کچھ بھی نہیں**؛ پہلے والا اوپر لائن کا جواب منسوخ۔ نیچے کے پرانے اندراج تاریخ ہیں، موجودہ حکم نہیں۔
- سات نئے ٹیسٹ لکھے، کل 1234؛ 61 static checks۔ Windows build/test + اصل Counter/رسید کی پرکھ باقی۔ اگلا حصہ اردو ٹیوٹوریل، مالک کے next پر۔


## تازہ status — v0.70.0 گرین + حصہ 3/4 مکمل v0.71.0 Heron (Windows/physical pending)

v0.70.0 Claret ونڈوز پر گرین (مالک کا مکمل لاگ: 1227/1227، 0 فیل، 1m37s) 🎉۔ Purchase والا کریش ٹھیک: پروڈکٹ چننے والے ڈبے میں دو چیزیں اکٹھی لگی تھیں جنہیں ونڈوز منع کرتی ہے (اسی لیے صفحہ کھلتے ہی مرتا تھا) — ایک ہٹا دی، شکل وہی، اب صفحہ کھلتا ہے؛ پرانا پن بھی نئی جگہ پر لگا دیا؛ باقی ساری سکرینیں چیک — کہیں یہ جوڑا نہیں۔ نیا `check_template_conflict` گیٹ (توڑ کر ثابت)۔ **1227 cases وہی، 60/60؛ rebuild + reinstall + اصل پرکھ pending۔** حصہ 2 اور 4 مالک کے "next" پر۔ باقی صرف Phase 6 مالک کے \"بنا دو\" پر۔

## تازہ status — نیا بیچ حصہ 1/4 مکمل v0.70.0 Claret (Windows/physical pending)

Fields کا بٹن اب واقعی چلتا ہے: قیمت فہرست میں شامل اور ڈیفالٹ لازمی؛ پروڈکٹ سیو پر پاپ اپ (لازمی چیزوں کے نام + "پھر بھی سیو کرو" — مالک کا warn-once فیصلہ)؛ سروس کبھی سیو نہیں روکتی؛ سٹیٹس سچ بولتا ہے (پروڈکٹ = پاپ اپ، فون/ایجنسی = صرف import، سیل/پرچیز = ترجیح)۔ مالک کے فیصلے: سیو وارننگ warn-once، پرنٹ لائن سٹاک+قیمت دونوں کے لیے، ڈسکاؤنٹ بات ختم، Purchase ایرر کی تصویر مالک بھیجے گا۔ **1227 cases (+4)، 59/59؛ Windows رن + اصل پرکھ pending۔** حصہ 2-4 مالک کے "next" پر۔ باقی صرف Phase 6 مالک کے \"بنا دو\" پر۔

## تازہ status — پورشن 3/4 مکمل v0.69.0 Mallard (Windows/physical pending)

ہر کھڑکی دکان کے ایپ نام سے (9 ڈائیلاگ + بندش/پاس ورڈ + کریش/شفٹ/گارڈ باکس)؛ سکرین سے اندرونی کوڈ ختم (F-52 وغیرہ + ٹیکس کاغذ + انسٹالر؛ ایک ٹیسٹ توقع بدلی، گنتی وہی)، 'Supabase'→'cloud'، کریش/خراب صفحہ/بٹن کے الفاظ شائستہ (فائل + سپورٹ والا؛ 'چیٹ' اور کمانڈ ختم)۔ جان کر رکھا: ٹائٹل میں ورژن (مالک کا فیصلہ)، سیکنڈ کاپی میں پروڈکٹ نام (ڈیٹابیس سے پہلے، چھونا منع)۔ نیا `check_deworkshop` گیٹ (توڑ کر ثابت)۔ **1223 cases، 58/58؛ Windows رن + اصل پرکھ pending۔** پورشن 4 مالک کے "next" پر۔ باقی صرف Phase 6 مالک کے \"بنا دو\" پر۔

## تازہ status — پورشن 2/4 مکمل v0.68.0 Jasper (Windows/physical pending)

ہر بل پر اس وقت کا فرق لکھا جاتا ہے (migration 034)؛ Bills میں 'Fix wrong time…' (صرف مالک) غلط وقت والے بل اکٹھے دکھاتا ہے، ایک دباؤ سب کو درست وقت پر لے جاتا ہے — رپورٹ والا وقت + پیسے کی قطاریں، ایک ٹرانزیکشن، بلیک باکس میں دونوں وقت۔ پرنٹ پر غلط چھوٹا + صحیح بڑا۔ 2 دن کی رکاوٹ ختم (مالک کا حکم): 30 دن تک فرق قبول، اس سے آگے بےہودہ جواب ٹھکرایا جائے؛ آف لائن کوئی فہرست/درستگی نہیں جب تک ٹائم سرور جواب نہ دے؛ 5 منٹ سے Bills پر اشارہ۔ **1223 cases (+17)، 57/57؛ Windows رن + اصل پرکھ pending۔** پورشن 3/4 مالک کے "next" پر۔ باقی صرف Phase 6 مالک کے \"بنا دو\" پر۔

## تازہ status — پورشن 1/4 مکمل v0.67.0 Charcoal (Windows/physical pending)

سیٹنگز کے نام اور ٹیب ایک خانہ ادھر ادھر تھے (اصل بگ) — درست: ہر نام اپنا ٹیب کھولتا ہے، "My settings" عملہ کھولتا ہے (مالک کا جواب)۔ لاک آن = minimize غائب، فل اسکرین، ٹاسک بار چھپی، Win+Down خاموش واپسی، Save پر فوراً لاگو۔ **1206 cases، 57/57؛ Windows رن + اصل پرکھ pending۔** ٹائم فیصلے محفوظ (پورشن 2): غلط وقت والے بل اکٹھے، اونر ایک ساتھ OK کرے، پرنٹ پر صحیح وقت بڑا + اصل چھوٹا، بلیک باکس میں دونوں، اثر صحیح وقت کا؛ 2 دن کی رکاوٹ ختم (منٹ بھی قیمتی، مہینے کا حساب نہ بگڑے)، صرف بےہودہ جواب ٹھکرایا جائے۔ پورشن 2/3/4 مالک کے "next" پر۔ باقی صرف Phase 6 مالک کے \"بنا دو\" پر۔

## تازہ status — v0.66.0 سبز: Windows پر 1206/1206 پاس (11 نومبر 2026)

مالک کے رن میں **1206 پاس، 0 فیل** — 9 مرمتیں ثابت، پرانے 6 بھی سبز۔ xUnit تصدیق مکمل؛ باقی صرف اصل پرکھ: دوبارہ build + انسٹال، کیوسک ثبوت (فل اسکرین، ٹاسک بار، کریش باکس)، اصل دکان کا ٹیسٹ۔ دوسرا کریش بھی پکڑا (× + انلاک پر re-entrant Close، stack trace کے ساتھ) — مرمت پش، ورژن وہی۔ پھر Phase 6 مالک کے \"بنا دو\" پر۔

## تازہ status — کیوسک لاگ اِن v0.66.0 Crimson (Windows/physical pending)

مالک کے جواب: فل اسکرین صرف auto-start میں، ٹاسک بار واقعی چھپے، صرف لاگ اِن (مین اسکرین وہی)۔ نیا: auto/protected دکان پر سائن اِن پوری اسکرین + ٹاسک بار غائب (تمام مانیٹر)؛ manual پر عام ونڈو؛ ٹاسک بار بندش پر واپس، اسٹارٹ پر مرمت، exit پر زبردستی واپس؛ کریش باکس لاگ اِن کے اوپر۔ ڈائیلاگ کریش کی مرمت بھی اسی میں۔ **1206 written cases، 57/57 static؛ Windows رن + دوبارہ انسٹال + اصل پرکھ (فل اسکرین؟ ٹاسک بار گئی اور واپس؟) pending۔** باقی صرف Phase 6 مالک کے "بنا دو" پر۔

## تازہ status — آخری صفائی (پروفیشنل) مکمل، v0.65.0 Gold

مالک کے جواب: پہلا لاگ اِن admin + area11، ڈیفالٹ area11 ہی، ٹیسٹ مشینری نکال دو (نوٹ کے ساتھ، حتمی فیصلہ ٹیسٹ رزلٹ پر)، ورژن بیج ابھی ہٹاؤ۔ نیا: seed میں admin، پرانی دکان migration سے admin (اپنا نام رکھا ہو تو وہی، دوسرا admin ہو تو تبدیلی نہیں)، خالی نام بھی admin؛ لاگ اِن سے بیج گیا (ونڈو ٹائٹل میں ورژن رہا)؛ IsolatedTestCopyService نکلی (checker میں غیرموجودگی پکی، git سے واپس آسکتی ہے)۔ **1206 written cases، 57/57 static؛ Windows/xUnit اور اصل زندگی کا ٹیسٹ pending۔** مرمت (ورژن وہی v0.65.0): پہلے رن کے سرخ ٹیسٹوں کی توقع درست کی (8 نام + 1 پرانا)، پروگرام میں کوئی تبدیلی نہیں — دوبارہ رن باقی۔ کریش مرمت (ورژن وہی): × پاس ورڈ اور forgot-password ڈائیلاگ ہر کلک پر کریش کرتے تھے (DialogResult کے بعد فالتو Close) — 4 لائنیں نکال دیں، checker میں پابندی لگا دی؛ انسٹال شدہ v0.64.0 میں بگ باقی ہے، دوبارہ build/انسٹال پر جائے گا۔ باقی صرف Phase 6 (آخری اجازت) مالک کے \"بنا دو\" پر۔

## تازہ status — Production Phase 5 (انسٹالر) مکمل، v0.64.0 Pine

مالک کے جواب: شارٹ کٹ دونوں جگہ، انسٹال کے بعد خود چلے، سادہ انگریزی۔ نیا: ایک فائل والا انسٹالر (`Area11-Setup-vX.exe` — ڈبل کلک، permission، next-next-finish)؛ Program Files میں پروگرام، ProgramData کبھی نہیں چھوتا (انسٹال/اپ ڈیٹ/اَن انسٹال)؛ آخر میں خود چلنا آن؛ اردو گائیڈ `docs/INSTALL-URDU.md`؛ پرانا zip راستہ بیک اپ۔ **1206 written cases، 57/57 static؛ Windows/xUnit، اصل setup build اور test-PC انسٹال/اپ ڈیٹ/اَن انسٹال pending** (v0.63.0 تا v0.59.0 بھی pending، v0.58.0 کی Windows 1163/1163 گرین)۔ باقی صرف Phase 6 (آخری اجازت) مالک کے \"بنا دو\" پر۔

## تازہ status — Production Phase 4 (حادثے) مکمل، v0.63.0 Copper

مالک کے جواب: دوسری کاپی بند، دوسرا کاؤنٹر بعد میں، سب سے بڑا ڈر ڈیٹا گم ہونا۔ جانچ میں درست ملے: بجلی/کریش حفاظت، بحالی سے پہلے safety بیک اپ، پرنٹر بند پر بھی سیو۔ نیا: (1) ایک دکان ایک کاپی — دوسری بار کھولنے پر ایک جملہ اور بند، Task Manager سے ماری ہوئی کاپی اگلے اسٹارٹ پر رکاوٹ نہیں؛ (2) روزانہ بیک اپ اب آن (نئی دکان + پرانی دکان migration سے، بند کرنے کا ٹک موجود)؛ ساتھ startup مرمت بھی شامل۔ **1200 written cases، 57/57 static؛ Windows/xUnit اور physical pending** (v0.62.0 تا v0.59.0 بھی pending، v0.58.0 کی Windows 1163/1163 گرین)۔ باقی مرحلے 5-6 مالک کی اجازت سے۔

## تازہ status — Production Phase 3 (پیسے کی درستگی) مکمل، v0.62.0 Moss

سات مالی اصول کوڈ + ٹیسٹ سے ثابت (رعایت کی حد، راؤنڈ ڈاؤن، بقایا، زائد وصولی، واپسی کی حد، ڈراؤر فارمولا، ایک تحریر میں کھاتے)۔ مالک کے جواب: سپلائر ادائیگی mix (کیش/بینک) — خریداری میں \"کس طرح\" کا انتخاب، بینک والی ڈراؤر سے نہیں کٹتی، رسید پر طریقہ چھپتا ہے؛ ٹیکس نہیں؛ پوائنٹ شرح وہی؛ دونوں تالے Settings میں (لاگت والا آن، حد والا بند — ڈیفالٹ وہی)۔ **1192 written cases، 57/57 static؛ Windows/xUnit اور physical pending** (v0.61.0 تا v0.59.0 بھی pending، v0.58.0 کی Windows 1163/1163 گرین)۔ باقی مرحلے 4-6 مالک کی اجازت سے۔

## تازہ status — Production Phase 2 (فالتو کوڈ + پاس ورڈ) مکمل، v0.61.0 Taupe

مالک کے اکٹھے جواب: چھوٹا فالتو خود ہٹا (5 مردہ methods، 14 سوئی keys، ٹیسٹ نئی keys پر)؛ 3 keys پرانی دکانوں کے لیے رکھیں (`discount.mode`، `stock.allowNegative`، `stock.warnNegative`)؛ Staff ٹیب سے کسی کا بھی PIN/پاس ورڈ بدلے؛ لاگ اِن پر "forgot password" — "area11" لکھے تو مالک لاگ اِن (غلط پر پابندی، اپنا لفظ لگ سکتا ہے، خالی = فیکٹری، بلیک باکس میں لفظ کبھی نہیں)۔ **1189 written cases، 57/57 static؛ Windows/xUnit اور physical pending** (v0.60.0 اور v0.59.0 بھی pending، v0.58.0 کی Windows 1163/1163 گرین)۔ باقی مرحلے 3-6 مالک کی اجازت سے۔

## تازہ status — Production Phase 1 (lockdown) مکمل، v0.60.0 Basalt

مالک نے Phase 1 بدل دیا: لاگ اِن خود کھلے؛ × پاس ورڈ مانگے اور پیچھے نہ ہٹے؛ چھوڑنے/چھوٹا کرنے پر پہلے چھوٹا "not allowed" باکس + اسکرین واپس؛ شارٹ کٹ یا Task Manager سے فرار بلیک باکس میں (کون/کب/کتنی دیر)۔ لاک آن ہو تو × ہر کھڑکی پر پاس ورڈ مانگے چاہے startup mode کچھ بھی ہو؛ Task Manager سے بند ہونا اگلے اسٹارٹ پر پکڑا جائے؛ لاک پہلے سے بند (off) ہے، مالک ٹک کرے تو چلے۔ **1180 written cases، 57/57 static؛ Windows/xUnit اور physical pending** (v0.59.0 بھی pending، v0.58.0 کی Windows 1163/1163 گرین ہو چکی)۔ باقی مرحلے 2-6 مالک کی اجازت سے۔

## تازہ status — Owner fixes، v0.59.0 Aegean

تین مانگیں ایک ساتھ: (1) نام+ائیکن ہر جگہ — الگ Settings ٹیب (Shop details سے باہر)، نام ہر کھڑکی/لاگ اِن/ٹاسک بار پر، ائیکن ہر کھڑکی پر، پرچی/WhatsApp پر نام پہلے سے تھا؛ (2) startup — ایڈمن نہ ہو تو اسی اکاؤنٹ پر لگے، سب پر ایڈمن سے، ایک entry، دائرہ صفحے پر لکھا آئے؛ فلمیں روکنا ایپ کا کام نہیں (Windows kiosk الگ ہے)؛ (3) expense categories اپنی — دو قسموں (running/stock) کے نیچے، صرف مالک بنائے، پرانا ریکارڈ ویسا رہے۔ فالتو کوڈ اکٹھا پوچھ کر ہٹے گا۔ پیداواری (production) منصوبہ `docs/PRODUCTION-PLAN.md` میں (5 مرحلے)۔ **1175 written cases، 57/57 static؛ Windows/xUnit اور physical pending** (v0.58.0 کی Windows 1163/1163 گرین ہو چکی)۔

## تازہ status — Portion 17 مکمل، v0.58.0 Burgundy

تصاویر کا جائزہ + ہر چننے والی فہرست پر کور: مالک نے Portion 17 کا pause ختم کیا اور سب لائنوں پر تصویر مانگی؛ پرانی گیلریاں/کور/سائز درست نکلے اور وہی رہے؛ ایک کور فارمولا + ایک سوال میں پوری فہرست کی تصویریں؛ Purchases، stock-take، Returns اور Reorder سب پر دوا کی تصویر؛ لوگوں کی تصویریں اجازت سے بندھی؛ بیک اپ میں تصویریں، cloud میں کبھی نہیں؛ نئی اردو دستاویز `docs/PHOTOS.md`۔ **1163 written cases، 57/57 static؛ Windows 1163/1163 گرین (10 نومبر 2026)، physical pending**۔ تمام master portions 4-18 code-complete؛ صرف Windows/physical تصدیق باقی۔

## تازہ status — Portion 16 مکمل، v0.57.0 Harbor

ونڈوز آغاز + محفوظ بندش: مالک کے چار فیصلے (× ہمیشہ پوچھے، لاگ اِن کھڑکی بھی محفوظ، سب اکاؤنٹ آغاز، Shift بحالی) نافذ؛ manual/auto/protected صرف مالک چنے؛ بند وہی کرے جو secret بتائے + اجازت رکھے؛ سچی حد دستاویز میں۔ **1159 written cases، 57/57 static؛ Windows/xUnit اور physical pending** (v0.52.0 کی Windows 1086/1086 گرین ہو چکی)۔ طے شدہ ترتیب (5، 6، 18) مکمل؛ صرف Portion 17 باقی، paused — مالک کے حکم پر شروع ہوگا۔

## تازہ status — Portion 15 مکمل، v0.56.0 Flint

خودکار cloud بھیج: ٹک لگانے پر دکان خود ہر چند منٹ بعد بھیجتی ہے (پسِ پردہ، دکان رُکے بغیر)؛ ایک وقت میں ایک push، ناکامی اگلے وقفے پر خود دوبارہ، آخری غلطی صفحے پر نظر آئے؛ «Bring» ہمیشہ آپ کے دو کلک سے؛ اصل cloud جانچ کا طریقہ بھی لکھ دیا۔ **1144 written cases، 57/57 static؛ Windows/xUnit، physical اور real-cloud pending** (v0.52.0 کی Windows 1086/1086 گرین ہو چکی)۔ طے شدہ ترتیب (5، 6، 18) مکمل؛ اگلا 16 ہے جب تک مالک کچھ اور نہ کہے؛ Portion 17 paused۔

## تازہ status — Portion 14 مکمل، v0.55.0 Ember

گلّے کا حساب صاف: کھولنے/بند کرنے/حوالگی پر ہر کمی بیشی اب اپنی قطار میں (کتنا ہونا چاہیے تھا، کتنا نکلا، وجہ، کس نے گنا)؛ Shift صفحے پر نئی فہرست؛ Alerts صفحے سے Shift کا صفحہ ایک کلک پر؛ پرانے فرق ویسے ہی الرٹ دیتے ہیں، کوئی رقم نہیں بدلتی۔ **1130 written cases، 57/57 static؛ Windows/xUnit اور physical pending** (v0.52.0 کی Windows 1086/1086 گرین ہو چکی)۔ طے شدہ ترتیب (5، 6، 18) مکمل؛ اگلا 15 ہے جب تک مالک کچھ اور نہ کہے؛ Portion 17 paused۔

## تازہ status — Portion 13 مکمل، v0.54.0 Dusk

دوائی کی مکمل تاریخ: ہر خرید (کب، کس سے، کس بھاؤ) اور ہر فروخت (کب، کس بل، کس کو) — پرنٹ، واٹس ایپ اور CSV بھی۔ نفع اب ایک ہی سوئچ سے ہر جگہ چھپے یا دکھے؛ گاہک صفحے پر نفع ہر ایک کو دکھتا تھا، اب بند۔ **1116 written cases، 57/57 static؛ Windows/xUnit اور physical pending** (v0.52.0 کی Windows 1086/1086 گرین ہو چکی)۔ طے شدہ ترتیب (5، 6، 18) مکمل؛ اگلا 14 ہے جب تک مالک کچھ اور نہ کہے؛ Portion 17 paused۔

## تازہ status — Portion 12 مکمل، v0.53.0 Midnight

واٹس ایپ + PDF: ہر صفحے سے ایک ہی طریقہ — موبائل نمبر خود درست (03xx → 92)، ایپ میں متن تیار، ساتھ PDF فائل جو مالک خود لگائے؛ ایپ نہ ہو تو صاف غلطی۔ ٹرگر: آرڈر پیڈ، بل، گاہک/سپلائر گوشوارہ + مختصر یاددہانی، سیل رپورٹ، خریداری انوائس، حوالگی پرچی۔ **1102 written cases، 57/57 static؛ Windows/xUnit اور physical pending** (v0.52.0 کی Windows 1086/1086 گرین ہو چکی)۔ طے شدہ ترتیب (5، 6، 18) مکمل؛ اگلا 13 ہے جب تک مالک کچھ اور نہ کہے؛ Portion 17 paused۔

## تازہ status — Portion 11 مکمل، v0.52.0 Espresso

ہر جگہ پرنٹ: Reorder پیڈ، Sales رپورٹ، StockTake شیٹ، Purchase انوائس (Save پر خودکار) اور Expense واؤچر — نئی پرچیاں؛ Bills/Customers/Suppliers پر کئی قطاریں ٹک کر کے ایک ساتھ پرنٹ (`defaultBulk` سے مین بٹن، `bulkFormat` سے الگ پرچیاں یا ایک A4 فہرست)؛ چھاپنے سے پہلے پیش نظارہ (preview)؛ ہر پرنٹ صرف پڑھتا ہے، کچھ بدلتا نہیں۔ **1086 written cases، 57/57 static؛ Windows 1086/1086 گرین (10 نومبر 2026)، physical pending**۔ طے شدہ ترتیب (5، 6، 18) مکمل؛ اگلا 12 ہے جب تک مالک کچھ اور نہ کہے؛ Portion 17 paused۔

## تازہ status — Portion 10 مکمل، v0.51.0 Coffee

لفظوں والی تلاش: تینوں صفحوں (Products، Counter، Purchase) پر ایک ہی اصول — ہر لفظ کہیں نہ کہیں ملنا چاہیے، ترتیب کوئی بھی ہو؛ «panadol 100ml» صرف 100ml والی نکالے؛ «50 ml» اور «50ml» ایک ہی؛ ایک لفظ کی تلاش پہلے جیسی؛ کچھ نہ ملے تبھی تجویز۔ **1070 written cases، 57/57 static؛ Windows/xUnit اور physical pending** (v0.50.0 کی Windows 1055/1055 گرین ہو چکی)۔ طے شدہ ترتیب (5، 6، 18) مکمل؛ اگلا 11 ہے جب تک مالک کچھ اور نہ کہے؛ Portion 17 paused۔

## تازہ status — Master Portion 6 مکمل، v0.46.0 Rust

خرید والے صفحے پر expiry چننے کا انتظام: مہینہ + سال کے خانے اور کیلنڈر؛ لکھنا اور خالی چھوڑنا ویسے ہی؛ نیچے زندہ لائن بتاتی ہے کیا محفوظ ہوگا (`June 2027 · stored as 2027-06-30`)، غلط لکھنے پر سرخ رہنمائی۔ پٹی پر چھپی صورت `06/27` اب ویسے ہی پڑھی جاتی ہے (ہمیشہ 2000–2099)؛ پرانی صورتیں اور محفوظ شدہ expiry ویسے ہی۔ **996 written cases، 57/57 static؛ Windows/xUnit اور physical pending**۔ نیا Portion 18 (دستاویزات پر اپنے خانے) اگلا منظورشدہ؛ Portion 17 paused۔

## تازہ status — Master Portion 5 مکمل، v0.45.0 Sienna (D-100)

محفوظ مقامی drafts تیار: بل اور خرید دونوں کے ادھورے کام کا مسودہ محفوظ/کھول/مکمل/post ہو سکتا ہے۔ مسودہ رہنے تک **کوئی بل، خرید، ادائیگی، اسٹاک یا مالی اثر نہیں** اور sync میں بھی نہیں جاتا۔ حتمی post وہی پرانا guarded راستہ چلاتی ہے، کوئی guard کمزور نہیں۔ دوہرا post ناممکن (پہلے نشان، پھر دستاویز)؛ ناکام post پر مسودہ بحال؛ درمیان میں رکنے والا مسودہ صرف تصدیق کے بعد discard۔ Drafts ہر مجاز شخص کے لیے **مشترکہ**، discard وجہ اور audit کے ساتھ۔ **988 written cases، 57/57 static؛ Windows/xUnit اور physical pending**۔ Portion 6 (expiry picker) اگلا منظورشدہ؛ Portion 18 اس کے بعد؛ Portion 17 paused۔

## تازہ status — Master Portion 4 مکمل، v0.44.0 Henna (D-100)

مالک کی وضاحت: **ہر خانہ لازمی ہو یا اختیاری، یہ اس کا اپنا اختیار ہے** — تصویر، نام، کوئی بھی چیز۔ v0.43.0 والی "تصویر کبھی لازمی نہیں" پابندی واپس؛ لازمی تصویر والا خانہ بن سکتا ہے، اور نئے ریکارڈ والے فارم (دوا، گاہک بشمول کاؤنٹر quick-add، سپلائر) میں تصویر چننے کا بٹن ہے — چنی ہوئی تصویر اسی transaction میں محفوظ ہوتی ہے، ناکامی پر واپس بھی مٹتی ہے۔ **نام ہمیشہ لازمی** رہیں گے (مالک کا فیصلہ)۔ Drafts **مشترکہ** ہوں گے۔ سپلائر-edit کی ضرورت نہیں۔ بل/خرید/اخراجات پر اپنے خانے نیا الگ Portion 18 ہوگا (Portion 6 کے بعد)۔ **976 written cases، 57/57 static؛ Windows/xUnit اور physical pending**۔

## Owner request — Portion 16 startup and close modes

Owner describes three Settings modes: manual start/normal close; automatic start on Windows sign-in/normal close; automatic start with closing authorized by owner password or staff explicitly granted the close permission in Staff & Permissions. The exact minimize behavior and pre-login/recovery cases need confirmation when designing Portion 16. A regular application cannot guarantee prevention of OS shutdown, power loss or forced termination. Requested for later, not implemented.

## تازہ status — Master Portion 3، v0.42.0 Kyanite

مالک نے NEXT سے primary category / additional tags Portion 3 کی اجازت دی۔ Code review میں product-list projection سے editor کھولنے پر tag IDs خالی آنے اور save سے tags ضائع ہونے کا خطرہ ملا؛ editor اب مکمل record پڑھتا ہے۔ اضافی tags کے لیے primary واضح منتخب ہوگا؛ tags نہ ہوں تو category خالی رہ سکتی ہے۔ پرانے tag-only records پر کوئی guessed primary یا خودکار rewrite نہیں۔ Raw SQLite نے ایک ممکنہ tag-only/Uncategorised حالت دکھائی، مگر مالک کے اصل واقعہ کی exact reproduction نہیں۔ Workbook category updates پر preview/apply guard ہے؛ CSV import tag links نہیں بناتا۔ Category put-away primary unlink کر کے دوسرے tags چھوڑ سکتا ہے؛ مالک کا جائزہ باقی ہے۔ **929 written cases، 57/57 static؛ Windows/xUnit اور PT-14 pending**۔ Portions 4–15 الگ approval مانگتے ہیں۔


## تازہ status — Master Portion 2، v0.41.0 Siderite

مالک نے Product editing کے لیے **Edit Product button اور row double-click دونوں** منتخب کیے اور NEXT کہا۔ مالک کے فیصلے کے مطابق Counter کی اجازت نہ ہونے پر Dashboard fallback کا code بھی لکھا گیا؛ permissions نہیں بڑھیں۔ Portion 2 میں full-width product list، thumbnail، New اور modal editor، default-No close/put-away warning اور separately saved extra fields کی حفاظت لکھی گئی۔ **922 written cases، 57/57 static؛ Siderite Windows/WPF build، xUnit اور PT-13 physical verification pending**۔ Baltic کا owner Windows Core/Tests 921/921 PASS پہلے والا ثبوت ہے۔ Portions 3–15 کو الگ اجازت درکار ہے۔


**Latest owner evidence:** Baltic v0.40.0 Windows Core/Tests **921 passed / 0 failed / 0 skipped / 921**, 1m14s, ALL GREEN. This does not prove Desktop/WPF build or PT-12. Owner selected Dashboard as fallback without Counter permission; existing Baltic code needs adjustment. For Portion 2, owner selected both an Edit Product button and row double-click; coding approval remains separate.

## تازہ status — Master checklist Portion 1, v0.40.0 Baltic

مالک نے NEXT سے header/navigation Portion 1 شروع کرنے کی اجازت دی۔ Code میں permitted Counter پر startup، ورنہ پہلا permitted عام page (مالک سے fallback تصدیق باقی)، Area11 سے Dashboard مگر الگ Dashboard tab نہیں، اور Returns/Partners/Doctors/Import-Export کے section controls header میں رکھے گئے ہیں۔ Settings controls پہلے موجود تھے۔ **921 written cases، 57/57 static؛ Windows/WPF build، xUnit اور PT-12 ابھی pending ہیں۔** مالک کا بتایا ہوا 918/918 نتیجہ version/banner کے بغیر محفوظ ہے؛ اسے خودکار طور پر کسی version سے نہ جوڑیں۔ Portions 2–15 کی الگ منظوری درکار ہے۔


## تازہ owner feedback — Tourmaline 916/918، repair اور delayed testing

مالک کے Windows Core/Tests run میں **916 پاس، 2 فیل، 918 کل، skipped صفر** آئے۔ v0.39.1 Admiralty میں migration fixture اور draft `@id` binding درست کی گئی؛ Windows rerun اور PT-11 باقی ہیں۔ مالک نے ہدایت دی کہ اس کی physical testing کے نتائج دیر سے آئیں تو اگلا منظور شدہ portion جاری رکھا جائے، بعد کا feedback درج اور حل ہو؛ سنگین مالی/data-safety خطرات کو فوری ترجیح دی جائے۔ مالک نے repair کے بعد Part 1 header/navigation شروع کرنے کو کہا؛ اس کی اصل checklist کی تفصیلی مطلوبہ تبدیلیاں واضح کرنا باقی ہے، اس لیے UI کو اندازے سے نہ بدلا جائے۔


> **یہ فائل کیا ہے؟** مالک (ڈاکٹر عادل عبداللہ) کی ہر ہدایت، فیصلہ اور ترجیح یہاں نمبر کے ساتھ محفوظ ہوتی ہے۔
> کوئی بات زبانی نہیں رہتی۔ نئی ہدایت = نیا نمبر۔ پرانی ہدایت کوئی ایجنٹ خاموشی سے نہیں بدل سکتا۔
>
> **تاریخی checkpoint کی اپڈیٹ،موجودہ مجموعی حیثیت نہیں:** 1 نومبر 2026 · **ورژن:** v0.39.0 Tourmaline `#7A1F5C` — D-99 کے مطابق صرف نئے master checklist کا **Phase 1 schema/data contracts** لکھا گیا ہے۔ Migration 030، format-3 sync parents، سات later-phase settings اور guarded isolated-test rebuild کے ساتھ **918 written cases in 71 files**، **57/57 static checks (real C# grammar/members سمیت)** اور **17/17 raw SQLite rehearsal groups** ہیں۔ یہ Windows compile/xUnit، WPF، real cloud، printer یا physical PASS نہیں؛ مطلوبہ owner run **`ALL GREEN - 918 of 918`** ہے۔ Cobalt 900/900 previous-release evidence ہے۔ Q1=A، Q2=C، Q3=A، Q4=C محفوظ ہیں؛ Phases 2–7 الگ approval کے بغیر شروع نہیں ہوئے، کوئی bulk-print/WhatsApp/profit UI یا automatic-sync scheduler نہیں بنا۔ D-77 کے fake demo bills واپس نہیں آئے، genuine books اور D-93/PR rules نہیں بدلے۔
> **سند (Authority):** `AREA11-MASTER-SPEC.md` (37 حصے + Appendix A) — اور جہاں مالک نے بعد میں کوئی نیا حکم دیا، وہی چلے گا (Spec §1.2.2)۔

---

## 0. ایک لنک کافی ہے (اصول U-13)

کسی بھی نئے ایجنٹ کو صرف یہ لنک دینا کافی ہے:

```
https://github.com/Dr-Adil-Abdullah/AREA11a
```

وہ خود یہ چار فائلیں پڑھے گا اور سمجھ جائے گا کہ کیا ہو چکا ہے اور کیا کرنا ہے:

| File | کس کے لیے |
|---|---|
| `HANDOFF.md` | سب سے پہلے — کیا بنا، کیا باقی، اگلا کام، احتیاطیں |
| `AGENTS.md` | کام کرنے کا طریقہ اور ناقابلِ تغیر اصول |
| `docs/PROGRESS.md` | ہر فیچر کی فہرست: حالت، فائل، ٹیسٹ، "مکمل کب ہوگا" |
| `docs/RULES-MATRIX.md` | آپ کے 116 نمبر والے اصول → کہاں لاگو ہوئے |

---

<a id="owner-foundational-principles"></a>

## 1. بنیادی اصول (مالک کے مقرر کردہ)

| نمبر | اصول |
|---|---|
| **D-00** | کوڈ، ڈیٹابیس اور سافٹ ویئر کی زبان **انگریزی**؛ مالک سے بات **اردو** میں۔ (Q-07) |
| **D-00a** | پیسہ ہمیشہ **پیسہ (integer paisa)** میں محفوظ ہوگا، کبھی اعشاریہ میں نہیں۔ مقدار ہمیشہ **بنیادی یونٹ** (گولی/کیپسول/ملی/عدد) میں۔ |
| **D-00b** | کوئی چیز ڈیلیٹ نہیں ہوتی — `active = 0` یا اُلٹی اندراج۔ اصل بل کبھی تبدیل نہیں ہوتا۔ |
| **D-00c** | ہر ماڈیول میں لاگ (بلیک باکس): کون، کب، کیا، **پرانی قدر → نئی قدر**۔ لاگ کبھی ڈیلیٹ نہیں ہوتا۔ |
| **D-00d** | ہر فیچر کے بعد: بلڈ صاف، ٹیسٹ پاس، ایپ چلا کر دیکھنا، گٹ اپ ڈیٹ، `HANDOFF` اپ ڈیٹ۔ |

---

## 2. آج کے فیصلے (19 اکتوبر 2026)

<a id="decision-d-001"></a>

### D-01 — ڈیٹابیس: اصل schema ہوبہو
نیا ڈیٹابیس **اصل `schema.ts` کی migrations 001–013 بالکل ویسی ہی** استعمال کرے گا، تاکہ مالک کا موجودہ `area11.db` ویسا ہی کھل جائے۔
- ✅ مکمل ہو گیا: 13 فائلیں `dotnet/Area11.Core/Data/Migrations/` میں، الفاظ بدلے بغیر۔
- ✅ جانچ: تمام 14 مائیگریشنز (001–013 + ہماری 014) قطار میں چلائی گئیں → **31 ٹیبل** بنے، کوئی خرابی نہیں۔
- مکمل کالم فہرست: [`docs/SCHEMA-REFERENCE.md`](SCHEMA-REFERENCE.md)

<a id="decision-d-002"></a>

### D-02 — کیشیئر کی واپسی: قرنطینہ + مستقل الرٹ
کیشیئر جب گاہک سے مال واپس لے، تو مال **فوراً شیلف پر نہیں** جائے گا بلکہ **قرنطینہ** میں جائے گا، اور:
- ایک **بڑا الرٹ** ہر صفحے کے اوپر چلتا رہے گا جب تک **صرف مالک** اسے **وجہ لکھ کر** ختم نہ کرے۔
- مالک تین میں سے ایک فیصلہ کرے گا: **اسٹاک میں واپس** / **خراب-میعاد گزری (رائٹ آف)** / **بک گیا**۔
- صرف "اسٹاک میں واپس" سے اسٹاک بڑھے گا۔
- مالک یا مینیجر خود واپسی کرے تو مال **فوراً اسٹاک** میں (U-32)۔
- یہ سیٹنگ سے بدلنے کے قابل ہوگا: `returns.cashierRestockToShelf` (ڈیفالٹ **OFF**)۔
> یہ U-32 اور پرانے stage-16 قاعدے کا تصفیہ ہے (Spec §35.1) — مالک کا فیصلہ یہی ہے۔

<a id="decision-d-003"></a>

### D-03 — اجازتیں: ہر شخص کے لیے علیحدہ، سیٹنگ سے
مالک **Settings → Staff** میں ہر بندے کا نام، رول (مالک / مینیجر / کیشیئر / سیل مین) اور پھر **ٹک باکس** سے چنے گا کہ وہ کون کون سا حصہ دیکھ سکتا ہے:
`POS · Sales · Returns · Customers · Products · Purchases · Suppliers · Stock · Stock-take · Cash · Reports · Profit · Audit · Import · Backup · Settings · Staff · Sync`
- رول سے **ڈیفالٹ** آئیں گے، مالک جس کے لیے چاہے بدل دے۔
- "رول ڈیفالٹ پر واپس" = اسی شخص کے بدلے ہوئے نشان مٹا دینا۔
- **مالک کا اکاؤنٹ ہمیشہ سب کچھ دیکھ سکتا ہے** (وہ خود کو بند نہیں کر سکتا)۔
- اجازت صرف مینو چھپانے سے نہیں، بلکہ **سروس کی سطح پر** چیک ہوگی (کوئی چالاکی سے صفحہ کھول بھی لے تو کام نہیں کرے گا)۔
- ڈیٹابیس: مائیگریشن `014_user_permissions.sql` (نیا، پرانے ڈیٹا کو نقصان نہیں)۔

<a id="decision-d-004"></a>

### D-04 — ادھورے فیچر: فیز 2 اور 3 میں
جو فیچر اصل ویب ایپ میں بھی نہیں بنے (Spec §33.2) وہ **ضائع نہیں ہوں گے**؛ دستاویز میں رہیں گے اور **Phase 5** میں بنیں گے (نیچے §5 دیکھیں)۔ جس فیچر میں نقصان/خطرہ ہو، پہلے مالک سے پوچھا جائے گا۔

<a id="decision-d-005"></a>

### D-05 — پرنٹنگ: فوری، بغیر ڈائیلاگ
"بل پرنٹ" دبانے پر **فوراً** پرنٹ ہو، کوئی ونڈو یا ڈائیلاگ نہ کھلے۔
- راستہ: Windows کے پرنٹ اسپولر کو سیدھا ESC/POS کمانڈز (`winspool.drv` → `WritePrinter`) — رفتار تقریباً فوری۔
- سیٹنگ: پرنٹر کا نام، رول 58/80 ملی میٹر، کاپیاں، آٹو کٹ۔
- پرنٹر نہ ہو تو بھی بکری نہیں رکتی — اسکرین پر جھلک (preview) آ جائے گی۔
- A4 دستاویزات کے لیے الگ `PrintDialog` والا راستہ۔

<a id="decision-d-006"></a>

### D-06 — کیمرہ: فیز 1 میں نہیں
کیمرہ صرف دوا/گاہک کی **تصویر** کے لیے تھا، بلنگ کے لیے نہیں۔
- **بارکوڈ گن = کی بورڈ** — بس اسکین کریں، کوڈ خود لکھا جاتا ہے، کوئی الگ ڈرائیور نہیں۔
- تصویر بعد میں: پہلے فائل سے (browse)، کیمرہ Phase 5 میں (اگر مالک چاہے)۔

<a id="decision-d-007"></a>

### D-07 — رسید کی تحریر: سب سیٹنگ سے
دکان کا نام، پتہ، فون، ڈیٹ ٹائم، نیچے کی سطریں ("خریدا ہوا سامان کتنے دن میں واپس ہوگا" وغیرہ)، ٹیکس کا نام — سب **سیٹنگ میں ٹائپ** ہوں گے، کوڈ میں جڑے ہوئے نہیں۔
- جو لکھا جائے گا، وہی پرنٹ ہوگا: انگریزی لکھیں تو انگریزی، اردو لکھیں تو اردو۔
- اردو کو تھرمل پرنٹر خراب کرتا ہے، اس لیے اردو سطر **تصویر بنا کر** چھپے گی (خود بخود پہچان)۔

<a id="decision-d-008"></a>

### D-08 — لائلٹی: سب سے آخر میں
پوائنٹس، اسٹار اور ٹائٹل (فلانٹ) **Phase 6** میں۔ سیٹنگ سے طے ہوگا: کتنے منافع پر کتنے پوائنٹ، کتنے پوائنٹ پر کتنے اسٹار، کس اسٹار پر کون سا ٹائٹل۔

<a id="decision-d-009"></a>

### D-09 — پروٹوٹائپ کا مطلب
"پروٹوٹائپ" = وہ پہلا کام جو **صرف یہ دکھانے** کے لیے تھا کہ سسٹم چل سکتا ہے (بٹن، ڈیٹابیس، لاجک)۔ وہ اصل پروڈکٹ نہیں۔
**اصل ایپ = ریپو کے روٹ میں `Area11.sln`** (کوڈ `dotnet/` میں ہے)۔ پرانا `prototypes/Area11.WPF/` صرف مثال کے طور پر رکھا ہے۔ **ظاہری شکل وہی رہے گی** جو آپ چاہتے ہیں — صرف اندر کی تعمیر صاف ہوگی۔

<a id="decision-d-010"></a>

### D-10 — ڈاٹ نیٹ 10 اور دکان کا کمپیوٹر
دکان کے کمپیوٹر پر .NET نصب کرنے کی **ضرورت نہیں** پڑے گی اگر ہم **self-contained** (اپنے اندر سب کچھ) بنا کر دیں: ایک فولڈر، اس میں `.exe`، بس ڈبل کلک۔
- .NET 8 کی سپورٹ **نومبر 2026** میں ختم ہو رہی ہے؛ .NET 10 LTS **نومبر 2028** تک چلے گا۔
- اس لیے: **.NET 10 LTS + self-contained**۔ فولڈر کا حجم تقریباً 150–200 MB (عام بات ہے)۔
- حتمی فیصلہ مالک کا (سوال نیچے)۔

<a id="decision-d-011"></a>

### D-11 — انسٹالر
- **پورٹیبل فولڈر** (ZIP): کاپی کریں، `.exe` چلائیں، کوئی ایڈمن اجازت نہیں چاہیے، بیک اپ لینا آسان۔
- **MSI/انسٹالر**: سٹارٹ مینو + ڈیسک ٹاپ آئیکن، Programs میں اندراج، اَن انسٹال۔ ایڈمن چاہیے۔
- **سفارش:** پہلے پورٹیبل سے چلائیں، آخر میں **Inno Setup** کا ایک سادہ انسٹالر بنا دیں (یہ MSI سے آسان اور چھوٹا ہے؛ MSI بھی ممکن ہے)۔
- **اہم:** ڈیٹا `C:\ProgramData\Area11\` میں رکھا جائے گا (Program Files میں نہیں) تاکہ اپ ڈیٹ پر ڈیٹا محفوظ رہے۔

<a id="decision-d-012"></a>

### D-12 — دوسرا کاؤنٹر
ابھی نہیں، مگر **راستہ کھلا رکھا جائے گا**: کاروباری لاجک الگ لائبریری میں ہوگا، اس لیے بعد میں سرور + دوسرا کاؤنٹر جوڑنا آسان ہوگا اور **اسکرین کو چھیڑنا نہیں پڑے گا**۔ (Spec §34.9)

<a id="decision-d-013"></a>

### D-13 — ہر فیچر پر نقصان کی اطلاع
اگر کسی فیچر میں دکان کا نقصان، حساب کی خرابی یا بکری رکنے کا خطرہ ہو تو مالک کو **پہلے** اردو میں بتایا جائے گا: "اس فیچر میں یہ نقصان ہے…" — پھر فیصلہ مالک کا۔

<a id="decision-d-014"></a>

### D-14 — ایک ہی فائل میں سب کچھ
یہ فائل (`OWNER-DECISIONS.md`) ہر نئی ہدایت کے ساتھ بڑھتی رہے گی۔ کوئی بات صرف چیٹ میں نہیں رہے گی۔

<a id="decision-d-015"></a>

### D-15 — ٹیسٹنگ ساتھ ساتھ
ہر فیز کے آخر میں چلنے والا، ٹیسٹ شدہ بلڈ مالک کو دکھایا جائے گا — سب کچھ ایک دم بنانے کے بعد نہیں۔

<a id="decision-d-016"></a>

### D-16 — ویب ایپ کو نقصان نہیں
اصل Next.js ایپ (`Dr-Adil-Abdullah/Area11`) کو نہ چھیڑا جائے گا، نہ ڈیلیٹ کیا جائے گا۔

<a id="decision-d-017"></a>

### D-17 — تین پروجیکٹ (منظور)
مالک نے منظور کیا: `Area11.Core` (لاجک) + `Area11.Desktop` (اسکرین) + `Area11.Tests` (ٹیسٹ)۔
اس سے دوسرا کاؤنٹر بعد میں بغیر اسکرین بدلے جڑ سکے گا۔ (`Area11.sln`)

<a id="decision-d-018"></a>

### D-18 — ونڈوز 10
دکان کا کمپیوٹر **Windows 10** ہے۔ ہدف: `net10.0-windows`، **self-contained** بنڈل تاکہ کمپیوٹر پر کچھ انسٹال نہ کرنا پڑے۔
اگر دکان کے کمپیوٹر پر .NET 10 نہ چلے تو ایک ہی لائن بدل کر .NET 8 پر بنایا جا سکتا ہے (بتایا جائے گا)۔

<a id="decision-d-019"></a>

### D-19 — انسٹالر (آخری مرحلے میں)
ابھی (کام کے دوران) پورٹیبل فولڈر ہی رہے گا۔ **جب کام مکمل ہو جائے** تو ایسا انسٹالر بنے گا کہ:
- چلائیں → خود انسٹال ہو جائے (ڈیسک ٹاپ آئیکن، سٹارٹ مینو، اَن انسٹال)۔
- جو چیز کم ہو (کوئی ونڈوز کمپونٹ، پرنٹر ڈرائیور، ضروری لائبریری) وہ **خود چیک کر کے انسٹال** کرے۔
- ڈیٹا `C:\ProgramData\Area11` میں رہے گا تاکہ اپ ڈیٹ پر محفوظ رہے۔
- نوٹ: ہماری ایپ C# ہے، **Python کی ضرورت نہیں**۔ .NET بھی اندر ہی ہوگا۔

<a id="decision-d-020"></a>

### D-20 — چار فیز
مالک کی ہدایت: کام کو **چار فیز** میں تقسیم کریں، ہر فیز کے آخر میں چلنے والا بلڈ تاکہ ساتھ ساتھ ٹیسٹ ہو سکے۔ (نیچے §5)

<a id="decision-d-021"></a>

### D-21 — تصاویر (فوٹو)
- ہر پروڈکٹ کی **2–3 تصاویر**، اور سپلائر/سیلر اور گاہک کی بھی تصویر — جہاں ضرورت ہو وہاں آپشن۔
- **کیمرے سے بھی** تصویر لی جا سکے گی (فائل سے بھی)۔
- فائل `data/photos` فولڈر میں، ڈیٹابیس میں صرف نام (U-19)۔
- ڈیٹابیس میں نیا ٹیبل `photos` (مائیگریشن 015) — کئی تصاویر، ترتیب کے ساتھ۔
- پرانا `products.photo` کالم محفوظ رہے گا (پرانا ڈیٹا نہ ٹوٹے)۔

<a id="decision-d-022"></a>

### D-22 — قرنطینہ کا فیصلہ مینیجر بھی کر سکتا ہے
"کرتینہ (قرنطینہ) میں چلا جائے تو مینیجر بھی کر سکتا ہے" — یعنی واپس شدہ مال قرنطینہ میں جائے تو
**مالک یا مینیجر** اس کا فیصلہ کر سکتے ہیں (اسٹاک میں واپس / خراب-میعاد گزری / بک گیا)۔
الرٹ ختم کرنا پھر بھی **صرف مالک** کا کام ہے (وجہ لکھ کر)۔

<a id="decision-d-023"></a>

### D-23 — پرنٹ: فوری
بل پرنٹ پر کوئی ڈائیلاگ نہیں، سیدھا پرنٹر کو (ESC/POS)۔ 58 اور 80 ملی میٹر دونوں۔

---

<a id="decision-d-024"></a>

### D-24 — ہر ورژن کا اپنا رنگ

**فیصلہ (20 اکتوبر 2026):** جب بھی کوڈ میں تبدیلی ہو، ایپ کا رنگ بھی بدلے۔ اس سے مالک ایک نظر میں
جان لے گا کہ کون سا ورژن چل رہا ہے۔ ہر ورژن کا نمبر، رنگ اور تبدیلی `docs/VERSIONS.md` میں لکھی جائے گی،
اور چیکر تینوں جگہوں (کوڈ، تھیم، فائل) کا میل خود جانچے گا۔

<a id="decision-d-025"></a>

### D-25 — ہر چیز دستاویز میں

**فیصلہ (20 اکتوبر 2026):** ہر کام، ہر فیصلہ اور ہر اگلا قدم ریپو میں لکھا جائے گا، تاکہ اگر کسی بھی
وقت یہ ایپ کسی اور ایجنٹ کو سونپی جائے تو وہ صرف لنک سے سب سمجھ جائے۔ فائلیں: `HANDOFF.md`،
`AGENTS.md`، `docs/PROGRESS.md`، `docs/VERSIONS.md`، `docs/RULES-MATRIX.md`۔

<a id="decision-d-026"></a>

### D-26 — پرنٹ: دونوں چوڑائیاں، اور آٹو یا مینوئل سیٹنگ سے

**فیصلہ (20 اکتوبر 2026، مالک کے جواب):**

1. **کاغذ:** 58 mm اور 80 mm دونوں سپورٹ ہوں۔ 58 mm = ایک لائن میں 32 حروف، 80 mm = 48 حروف۔
   ابھی ڈیفالٹ 58 mm ہے، سیٹنگ `printer.width` سے بدل جائے گا۔
2. **پرنٹ کب ہو:** یہ **سیٹنگ** ہے — خود بخود یا بٹن سے۔ اب یہ **Settings → Printing** میں ہے
   ("Print the receipt automatically after each sale")، اور کاؤنٹر اسکرین پر بھی وہی سوئچ ہے۔
   قدر `printer.autoPrint` میں محفوظ ہوتی ہے، اس لیے ری اسٹارٹ کے بعد بھی یاد رہتی ہے۔

**نقصان کی اطلاع:** اگر آٹو پرنٹ آن ہو اور کاغذ ختم ہو یا پرنٹر بند ہو تو بل محفوظ رہتا ہے
(کوئی نقصان نہیں)، مگر رسید نہیں نکلتی — اسکرین پر سرخ پیغام آئے گا اور
"Print last bill again" سے دوبارہ چھپ سکتے ہیں۔

<a id="decision-d-027"></a>

### D-27 — ادھار کبھی گَلے (drawer) میں نہیں گناجائے گا

**فیصلہ (20 اکتوبر 2026، v0.2.5):** جب بل کے دو حصے ہوں — کچھ نقد، کچھ اُدھار (کھاتے پر) —
تو `payments` جدول میں صرف وہ رقم لکھی جائے گی جو **واقعی ہاتھ لگی** (نقد / آن لائن / کارڈ)۔
اُدھار والا حصہ `sales.due_paisa` اور گاہک کے `balance_paisa` میں جائے گا۔

**وجہ:** اُدھار کو بھی "payment" لکھ دینے سے گَلے کی رپورٹ میں وہ پیسے گنے جائیں گے
جو دکان نے وصول ہی نہیں کیے — یعنی رپورٹ جھوٹ بولیگی اور مالک کو نقصان کا پتہ نہیں چلے گا۔

**نقصان کی اطلاع:** اُدھار الگ کالم میں نظر آتا ہے، اس لیے روز کی رپورٹ میں
"نقد + آن لائن" اور "کھاتے پر" دونوں دکھانے ہوں گے (Phase 3 کی رپورٹ میں اسی طرح ہوگا)۔

<a id="decision-d-028"></a>

### D-28 — واپسی: پہلے کھاتہ، پھر نقد؛ اور ہر واپسی کا اپنا نمبر

**فیصلہ (21 اکتوبر 2026، v0.3.0):**

1. **واپسی اصل بل کے نمبر پر ہی ہوگی۔** جتنا بیچا گیا اُس سے زیادہ واپس نہیں، اور جتنی رقم
   وصول ہوئی اُس سے زیادہ واپس نہیں۔ اصل بل کے اندراج کبھی نہیں بدلیں گے۔
2. **اگر بل اُدھار پر تھا** تو رقم پہلے گاہک کے کھاتے سے کم ہوگی؛ باقی بچے تو نقد واپس ہوگا۔
3. **ہر واپسی کا ایک مستقل نمبر** `RET-0001` ہوگا (تمام لائنوں کے لیے ایک ہی)، اور اُس کی اپنی
   پرچی چھپے گی جس میں لکھا ہوگا کہ سامان **ویپس شیلف پر** گیا یا **قرنطینہ (Q-0001)** میں۔
4. **قرنطینہ کا فیصلہ** صرف مالک یا منیجر کرے گا: شیلف پر / خراب-میعاد گزری (نقصان) / بیچ دیا۔
   فیصلہ ایک بار ہوتا ہے اور تاریخ میں ہمیشہ رہتا ہے۔
5. **خراب/میعاد گزری** پر نوٹ لکھنا لازم ہے، تاکہ نقصان کی وجہ ریکارڈ رہے۔

**نقصان کی اطلاع:** "خراب" منتخب کرنے پر مال کی لاگت نقصان میں جاتی ہے مگر اسٹاک نہیں بڑھتا —
اِس لیے ماہانہ رپورٹ میں یہ رقم الگ "نقصان" کے کالم میں دکھے گی (Phase 3)۔

<a id="decision-d-029"></a>

### D-29 — الرٹ صرف مالک ختم کرے گا، وجہ لکھ کر؛ اور مسئلہ دوبارہ ہو تو الرٹ خود لوٹ آئے گا

**فیصلہ (21 اکتوبر 2026، U-31، v0.3.1):**

1. کوئی الرٹ اپنے آپ غائب نہیں ہوگا۔ صرف **مالک** اُسے ختم کر سکتا ہے اور **وجہ لکھنا لازم** ہے
   (کم از کم 3 حروف)۔ وجہ، نام اور وقت ہمیشہ کے لیے محفوظ رہتے ہیں۔
2. مالک چاہے تو ختم شدہ الرٹ **واپس** بھی لا سکتا ہے — یہ بھی بلیک باکس میں درج ہوتا ہے۔
3. **اہم اضافہ:** اگر وہی دوا دوبارہ حرکت کرے (نئی فروخت یا اسٹاک کی تبدیلی) تو ختم شدہ الرٹ
   **خود بخود دوبارہ کھل جائے گا**۔ ورنہ ایک بار وجہ لکھ دینے سے وہ دوا ہمیشہ کے لیے خاموش ہو جاتی،
   اور نقصان چھپ جاتا — جو U-31 کا مقصد نہیں۔

**نقصان کی اطلاع:** "Hide for this session" صرف اِس نشست کے لیے بار چھپاتا ہے؛ الرٹ اور اُس کی
گنتی برقرار رہتی ہے، اور اگلی بار سائن اِن پر دوبارہ نظر آئے گا۔

<a id="decision-d-030"></a>

### D-30 — بنا بل واپسی `PR-`: پیسے فوراً واپس، مال فوراً شیلف پر، بل بعد میں

**فیصلہ (21 اکتوبر 2026، U-33، v0.3.2):**

1. گاہک کے پاس بل نہ ہو اور دکان میں رش ہو تو کیشیئر **فوراً پیسے واپس** کرے گا اور مال **فوراً
   شیلف پر** رکھے گا۔ ایک مستقل نمبر `PR-0001` بنے گا۔
2. **لال بیج** اُس وقت تک بلنک کرے گا جب تک اصل بل منسلک نہ ہو۔ صرف **مالک یا منیجر** بل منسلک
   کر سکتا ہے۔
3. **بل منسلک کرنے سے اسٹاک دوبارہ نہیں بڑھے گا** (31.6) — مال پہلے ہی شیلف پر جا چکا ہے۔
4. بل منسلک ہونے کے بعد الرٹ **پیلا** ہو جائے گا ("بل منسلک، مالک کی تصدیق باقی") اور صرف مالک
   وجہ لکھ کر ختم کرے گا (15.5.4)۔
5. غلطی سے بنی انٹری **وجہ لکھ کر کینسل** ہوگی اور اُسی بیچ سے اُتنا ہی اسٹاک **کم** ہوگا،
   ورنہ شیلف میں وہ دوا ہمیشہ کے لیے زیادہ رہ جاتی۔
6. سمارٹ بل تلاش: دوا کا نام، فون نمبر، گاہک کا نام یا تاریخ ڈال کر پرانے بل مل جائیں گے۔

**نقصان کی اطلاع:** بنا بل واپسی میں یہ جانچ ممکن نہیں کہ گاہک نے اصل میں کتنے پیسے دیے تھے۔
اسی لیے نمبر مستقل ہے، بیج نہیں رکتا، اور الرٹ صرف مالک ختم کرتا ہے۔

<a id="decision-d-031"></a>

### D-31 — گنتی (اسٹاک ٹیک) `ST-`: کتاب جم جاتی ہے، گنتی جیتتی ہے

**فیصلہ (21 اکتوبر 2026، 19.2، v0.3.4):**

1. سیشن کھولتے ہی **کتاب کا اسٹاک جم جاتا ہے** — گنتی کے دوران کوئی فروخت ہو تو شیٹ نہیں ہلتی۔
2. ہر بیچ کی الگ سطر ہے۔ دو بیچ = دو سطریں، کیونکہ مالک دو ڈبے گن رہا ہے۔
3. گنتی لکھنے سے **اسٹاک نہیں بدلتا**؛ صرف **Apply** بدلتا ہے، اور وہ بھی:
   - صرف **مالک** کر سکتا ہے،
   - **ایک ہی بار** (19.2.4)۔
4. کمی اور زیادتی کی قیمت اُس **جمے ہوئے لاگت** پر لگتی ہے جو سیشن کھلتے وقت تھی —
   گنتی کے دوران خرید ہو جائے تو حساب نہیں بدلتا۔
5. منفی کتابی اسٹاک بھی گنتی سے درست ہو جاتا ہے (U-30)۔
6. جو دوا شیلف پر ملی لیکن کتاب میں نہیں، اُسے `GINTI-ST-0001` بیچ ملتا ہے۔
7. جو سطر گنی ہی نہیں گئی، اُس کا اسٹاک **صفر نہیں** کیا جاتا — انتباہ آتا ہے۔
8. سیشن کینسل کرنے کی **وجہ لازمی** ہے اور اسٹاک پر کوئی اثر نہیں پڑتا۔

**نقصان کی اطلاع:** اگر گنتی کے دوران کوئی فروخت ہو جائے تو اُس دن کا "کتاب بمقابلہ اصل" فرق
اتنا ہی سچ ہے جتنا گنتی کے وقت تھا — Apply کے بعد نئی فروخت الگ سے چلتی رہے گی۔

<a id="decision-d-032"></a>

### D-32 — بلڈ کی غلطی CS0509: `ReturnLineOption` سील نہیں رہے گا

**فیصلہ (21 اکتوبر 2026، v0.3.5 Ruby):**

پہلی Phase 2 بلڈ `Area11.Core` میں `ReturnService.cs(504)` پر رُکی:

> `CS0509: 'ReturnService.ItemRow': cannot derive from sealed type 'ReturnLineOption'`

**وجہ:** `ItemRow` نے `ReturnLineOption` سے وراثت لی تاکہ بیچ نمبر (batch id) شامل کر سکے،
جبکہ `ReturnLineOption` کو `sealed` لکھا گیا تھا۔ یہ غلطی اسٹیٹک چیکر نہیں دیکھ سکتا۔

**حل:** `ReturnLineOption` اب **sealed نہیں** (یہ صرف ڈیٹا لے جانے والی کلاس ہے)۔
اس کے علاوہ `tools/check_repo.py` میں **17واں چیک** شامل کر دیا گیا ہے: کوئی بھی کلاس
`sealed` کلاس سے وراثت نہیں لے سکے گی۔ چیکر نے اسی بگ کو دوبارہ پکڑ کر دکھایا (ٹیسٹ کیا گیا)۔

**دوبارہ نہ ہو:** Version اب **0.3.5 · Ruby `#9F1239`** ہے۔

<a id="decision-d-033"></a>

### D-33 — دوسری بلڈ غلطی CS0136، اور نیا چیکر قانون

**فیصلہ (21 اکتوبر 2026، v0.3.6 Sky):**

بلڈ `Area11.Core` میں `SaleService.cs(609)` پر رُکی:

> `CS0136: A local or parameter named 'method' cannot be declared in this scope because that name is used in an enclosing local scope`

**وجہ:** ادائیگی کے لوپ کے اندر `var method` لکھا گیا تھا، اور اُسی میتھڈ میں نیچے `string method;`
بھی موجود تھا۔ C# میں اندرونی بلاک کا متغیر باہر والے بلاک کا نام نہیں لے سکتا — چاہے
باہر والا نام بعد میں لکھا گیا ہو۔

**حل:** لوپ کا متغیر اب `rowMethod` ہے۔

**نیا چیکر قانون (18واں چیک):** ہر میتھڈ کے اندر اعلان شدہ متغیرات اور اُن کے بلاک نوٹ کیے جاتے ہیں؛
اگر دو اعلان ایک ہی بلاک میں ہوں یا ایک دوسرے کے اندر ہوں تو چیکر **بلڈ سے پہلے** روک دیتا ہے
(CS0136 / CS0128)۔ دو الگ لوکل فنکشنز کے پیرامیٹر ایک جیسے نام رکھ سکتے ہیں — چیکر اُنہیں
غلطی نہیں سمجھتا (جانچ کر دیکھا گیا)۔

**دوبارہ نہ ہو:** Version اب **0.3.6 · Sky `#0369A1`** ہے۔

<a id="decision-d-034"></a>

### D-34 — تیسری بلڈ غلطی: `ServiceResult<int>.Value` کبھی null نہیں ہوتا

**فیصلہ (21 اکتوبر 2026، v0.3.7 Lime):**

Core اور Tests کمپائل ہو گئے۔ پہلی بار **Desktop** پر بلڈ رُکی:

> `ReturnsViewModel.cs(152,41): CS0037: Cannot convert null to 'int' because it is a non-nullable value type`
> `ReturnsViewModel.cs(159,57): CS1061: 'int' does not contain a definition for 'Value'`

**وجہ:** `ServiceResult<T>` میں `Value` کی قسم `T?` ہے۔ یہ **صرف ایک annotation** ہے؛
جب `T` اصل میں `int` ہو تو `Value` بھی سادہ `int` ہی رہتا ہے — `int?` نہیں۔
لہٰذا `found.Value is null` اور `found.Value.Value` دونوں غلط تھے۔

**حل:** بل تلاش کرنے والا کوڈ اب `found.Ok` اور `found.Value > 0` دیکھتا ہے، اور نمبر کو
ایک بار `saleId` میں لے لیتا ہے۔

**نیا چیکر قانون (19واں چیک):** چیکر `AppServices` سے جان لیتا ہے کہ `_services.Returns` کون سی
سروس ہے، پھر اُس سروس کے ہر میتھڈ کا نتیجہ دیکھتا ہے۔ اگر نتیجہ `ServiceResult<int>` جیسی
value type ہو تو `x.Value is null` اور `x.Value.Value` دونوں کو بلڈ سے پہلے پکڑ لیتا ہے۔
یہ جانچ ہر میتھڈ کے اندر الگ ہوتی ہے، کیونکہ ایک ہی فائل میں `result` ہر جگہ مختلف قسم کا ہوتا ہے۔

**دوبارہ نہ ہو:** Version اب **0.3.7 · Lime `#65A30D`** ہے۔

<a id="decision-d-035"></a>

### D-35 — گاہک کا کھاتہ: رقم صرف بل، وصولی اور واپسی سے بدلے گی

**فیصلہ (21 اکتوبر 2026، v0.3.8 Teal):**

1. **ادھار خود سے نہیں بدلتا۔** `customers.balance_paisa` صرف تین راستوں سے بدلتا ہے:
   ادھار بل (بڑھتا ہے)، رقم کی وصولی `PAY-nnnn` (گھٹتا ہے)، اور واپسی کا کھاتہ والا حصہ (گھٹتا ہے)۔
   ہاتھ سے "بیلنس ٹھیک کرو" کا کوئی بٹن نہیں ہوگا — غلطی ہو تو وہ ایک نئی وصولی یا واپسی سے ٹھیک ہوگی،
   اور وہ اپنا نمبر اور اپنی وجہ چھوڑے گی۔
2. **ادھار سے زیادہ رقم وصول نہیں ہوگی۔** اگر گاہک پر 300 روپے ہیں اور کاؤنٹر 500 لکھے تو سافٹ ویئر
   صاف انکار کرے گا۔ نہ منفی کھاتہ بنے گا، نہ **ایڈوانس** رکھا جائے گا۔ ایڈوانس کا اپنا قانون اور
   اپنی الگ لائن درکار ہوگی، ورنہ گلّے کا حساب اور کھاتہ دونوں گڈمڈ ہو جائیں گے۔
3. **کھاتہ اپنی تاریخ سے ملا کر دکھایا جائے گا۔** صفحہ کھلنے پر بیلنس دوبارہ ہر لائن سے جوڑا جاتا ہے۔
   اگر محفوظ بیلنس اور جوڑ برابر ہوں تو سبز لکھا آئے گا **"Books match"**، ورنہ فرق سرخ رنگ میں۔
   یہ اُس دکان کے لیے ہے جہاں کاغذ والا کھاتہ اور سافٹ ویئر دونوں چلتے ہیں: شک ہو تو صفحہ خود بتا دے گا۔
4. **واپسی کھاتہ صفر سے نیچے نہیں لے جائے گی۔** `MAX(0, …)` وہی ہے جو `ReturnService` پہلے سے لگاتا ہے،
   اور صفحہ کا حساب بھی وہی clamp لگاتا ہے — ورنہ صحیح ڈیٹابیس بھی "ملاپ نہیں" دکھاتی۔
5. **لائلٹی ابھی بند ہے۔** پوائنٹ (ایک پوائنٹ فی 100 روپے)، 1 سے 5 ستارے، اور پانچویں ستارے پر
   نارمل گاہک **VIP** — یہ سب کوڈ میں لکھا اور جوڑا جا چکا ہے، مگر `loyalty.enabled` بند ہونے تک
   ایک پوائنٹ بھی نہیں ملے گا۔ واپسی پر پوائنٹ واپس کٹتے ہیں (ریفنڈ سے پوائنٹ نہیں کمائے جا سکتے)،
   اور ستارے کبھی گھٹتے نہیں — گاہک کی عزت واپس نہیں لی جاتی۔
6. **بیان (Statement) اُسی پرنٹر پر** 58 یا 80 mm پر چھپے گا؛ دکان کو دوسرا پرنٹر نہیں چاہیے۔

**خطرہ جو صاف بتا دیا گیا:** وصولی کا مطلب ہے گلّے میں نقد آیا۔ یہ رقم `payments` میں `customer_id` کے
ساتھ اور `sale_id` کے **بغیر** لکھی جاتی ہے، اسی لیے یہ بکری نہیں گنی جاتی — نہ دن کی بکری میں، نہ منافع میں۔
اگر یہ لائن بلیک باکس میں نہ ہو تو بعد میں پتہ نہیں چلے گا کہ گلّے کا پیسہ کہاں سے آیا۔

**دوبارہ نہ ہو:** Version اب **0.3.8 · Teal `#0F766E`** ہے۔

<a id="decision-d-036"></a>

### D-36 — سپلائر کا کھاتہ اور واپسی `SR-`: payable = اوپننگ + خریداری − ادائیگی − کریڈٹ نوٹ

**فیصلہ (21 اکتوبر 2026، v0.3.9 Tangerine):**

1. **سپلائر کا حساب خود سے نہیں بدلتا۔** `suppliers.balance_paisa` صرف تین راستوں سے بدلتا ہے:
   خریداری (بڑھتا ہے)، اُسے دی گئی رقم (گھٹتا ہے)، اور واپسی کا **کریڈٹ نوٹ** (گھٹتا ہے)۔
   صفحہ کھلنے پر یہی تینوں لائنوں سے دوبارہ جوڑا جاتا ہے اور سبز لکھا آتا ہے **"Books match"**۔
2. **خریداری کے ساتھ جو رقم فوراً دی گئی، وہ الگ لائن ہے۔** ورنہ حساب میں وہ رقم دوبارہ "واجب الادا" لگتی
   اور صفحہ اپنی ہی تاریخ سے نہ ملتا۔ (یہی وہ خرابی تھی جو لکھتے وقت پکڑی گئی۔)
3. **ادھار سے زیادہ ادائیگی مسترد۔** اگر سپلائر کو 8,000 روپے دینے ہیں اور کاؤنٹر 9,000 لکھے تو سافٹ ویئر
   انکار کرے گا۔ ادائیگی سے حساب **منفی نہیں** ہو سکتا۔
4. **واپسی `SR-nnnn` دو طرح سے:** کریڈٹ نوٹ (حساب گھٹتا ہے، اور اگلے بل میں سے کٹ جاتا ہے) یا
   **نقد واپس** (مال گیا، پیسے ہاتھ میں آئے — حساب ویسا ہی رہتا ہے)۔ دونوں میں مال اُسی بیچ سے نکلتا ہے۔
5. **نقد واپسی `payments` میں نہیں لکھی جاتی۔** وہ `supplier_returns.settled = 1` میں رہتی ہے۔
   **Phase 3 کا گلّہ/شفٹ رپورٹ اِن قطاروں کو نقد آمد گنے گا**، ورنہ گلّہ اِس رقم کے برابر زیادہ دکھے گا۔
6. **کریڈٹ نوٹ قرض سے بڑا ہو تو حساب منفی جا سکتا ہے** (سپلائر کے ذمے ہمارا پیسہ) — یہ جان بوجھ کر ہے۔
   صفر پر روکنا دکان کا پیسہ خاموشی سے مٹا دیتا؛ صفحہ صاف لکھتا ہے کہ رقم ہمارے حق میں ہے۔
7. **اسٹاک منفی ہو سکتا ہے (U-30):** بیچ میں سے زیادہ مال بھیجا جائے تو واپسی پھر بھی مکمل ہوگی،
   بڑا سرخ نوٹس آئے گا — سوائے اُس صورت کے جب مالک نے Settings میں منفی اسٹاک بند کر رکھا ہو۔
8. **صرف مالک یا مینیجر** ادائیگی اور `SR` کر سکتا ہے (Spec 9.3.5)۔

**دوبارہ نہ ہو:** Version اب **0.3.9 · Tangerine `#C2410C`** ہے۔

<a id="decision-d-037"></a>

### D-37 — میعاد کی تین سطحیں سیٹنگز سے آتی ہیں (F-29)

**فیصلہ (21 اکتوبر 2026، v0.3.10 Ink):**

1. **تینوں سطحیں `expiry.levels` سے پڑھی جاتی ہیں۔** پہلے `Expiry.StatusLabel` اپنے تینوں نمبر وصول کر کے
   اُنہیں نظر انداز کرتا تھا اور کوڈ میں لکھے 365 / 180 / 90 پر فیصلہ کرتا تھا — یعنی سیٹنگ بدلنے سے کچھ نہیں
   ہوتا تھا۔ اب ہر اسکرین وہی نمبر دیتی ہے جو مالک نے محفوظ کیے ہیں۔
2. **لیول 3 قریب ترین ہے، لیول 1 سب سے دور۔** یعنی 90 دن والا بیچ لیول 3 (سرخ) ہے، 180 دن والا لیول 2 (پیلا)
   اور 365 دن والا لیول 1 (نیلا)۔ حد **شامل** ہے: ٹھیک 90 دن والا بیچ پہلے ہی لیول 3 ہے۔
3. **میعاد گزرا بیچ ہمیشہ "EXPIRED" ہے**، چاہے مالک نے سطحیں کتنی ہی بڑی لکھی ہوں۔ پرانی دوا کو کوئی
   رنگ بچا نہیں سکتا۔
4. **ڈیش بورڈ کا "جلد ختم" کارڈ لیول 3 کے دن گنتا ہے** (پہلے '+3 ماہ' کوڈ میں لکھا تھا)۔ سیٹنگ بدلیں،
   کارڈ اگلی بار کھلنے پر خود بدل جائے گا — دوبارہ شروع کرنے کی ضرورت نہیں۔
5. **دو برابر سطحیں مسترد۔** 365 / 180 / 180 محفوظ نہیں ہو سکتیں، کیونکہ ایک رنگ کبھی نظر ہی نہیں آئے گا۔
6. **خراب محفوظ فہرست دکان کو نہیں توڑے گی۔** JSON ٹوٹا ہوا ہو، خالی ہو یا ترتیب اُلٹی ہو تو فہرست خود
   ترتیب پا لیتی ہے؛ کچھ بھی قابلِ استعمال نہ ہو تو 365 / 180 / 90 پر واپس آ جاتی ہے۔
7. **محفوظ شدہ JSON اصل schema والی شکل میں رہتا ہے** — چھوٹے نام `level` / `days` / `color` / `label` —
   تاکہ پرانا `area11.db` اور نیا سافٹ ویئر ایک ہی چیز دیکھیں۔

**دوبارہ نہ ہو:** Version اب **0.3.10 · Ink `#0F172A`** ہے۔

<a id="decision-d-038"></a>

### D-38 — گاہک کی درستی: نام اور فون بدل سکتے ہیں، ادھار نہیں

**فیصلہ (21 اکتوبر 2026، v0.3.11 Wine):**

1. **ادھار تاریخ ہے، خانہ نہیں۔** کھاتہ صفحے پر نام، فون، زمرہ اور کریڈٹ لمٹ درست ہو سکتے ہیں،
   مگر `balance_paisa` اِس فارم سے **کبھی** نہیں بدلتا۔ رقم صرف تین راستوں سے بدلتی ہے: ادھار بل،
   وصولی، اور واپسی (D-35)۔ اِسی لیے درستی کے بعد بھی صفحہ سبز **"Books match"** لکھتا ہے۔
2. **فون نمبر پیسہ نہیں ہے۔** کاؤنٹر غلط نمبر سے نہیں چل سکتا، اِس لیے کیشیئر بھی نام اور فون درست
   کر سکتا ہے۔
3. **کریڈٹ لمٹ پیسہ ہے۔** لمٹ واقعی بدلنی ہو تو صرف **مالک یا مینیجر**۔ انکار کی صورت میں **کچھ بھی**
   محفوظ نہیں ہوتا — اُسی فارم میں لکھا نیا نام بھی نہیں۔ آدھا ادھا تبدیلی سے بچنے کے لیے پورا فارم ایک ساتھ۔
4. **لمٹ اُدھار سے کم ہو تو محفوظ ہوتی ہے، مگر خبردار کیا جاتا ہے۔** لمٹ گھٹانا دکان کا حق ہے (مزید ادھار
   بند کرنے کا طریقہ)؛ اگلا ادھار بل اُس وقت تک مسترد ہوگا جب تک ادھار لمٹ سے نیچے نہ آئے۔
5. **ایک فون دو گاہکوں پر ہو تو بھی محفوظ ہوتا ہے** (ایک ہی گھر کے دو لوگ)، مگر لکھا جاتا ہے کہ تلاش
   میں دونوں آئیں گے — تاکہ کوئی رقم غلط کھاتے میں نہ ڈالے۔
6. **0 کا مطلب کوئی حد نہیں** (وہی قانون جو بل میں ہے)۔ منفی لمٹ صاف مسترد۔
7. **ہر تبدیلی بلیک باکس میں** پرانا → نیا کے ساتھ، صرف وہی خانے جو بدلے (Spec 22.4)۔
8. **زمرہ بل کا ریٹ طے کرتا ہے** (Normal / VIP / Doctor)؛ ستارے صرف پوائنٹس سے بنتے ہیں اور اُن سے کوئی رقم
   نہیں بدلتی۔

**دوبارہ نہ ہو:** Version اب **0.3.11 · Wine `#6B1D2F`** ہے۔

<a id="decision-d-039"></a>

### D-39 — سپلائر واپسی کی آخری تاریخ: 180 سے 90 دن کے درمیان یاد دہانی

**فیصلہ (21 اکتوبر 2026، v0.3.12 Cocoa):**

1. **سپلائر مال ہمیشہ واپس نہیں لیتا۔** میعاد ختم ہونے سے ایک مقررہ دن پہلے کے بعد وہ انکار کر سکتا ہے
   (ڈیفالٹ **90 دن**)۔ اِسے "کٹ آف" کہا گیا ہے، اور یہ سیٹنگز میں بدلا جا سکتا ہے۔
2. **جس بیچ کی میعاد 180 سے 90 دن کے درمیان ہو، وہ الرٹ بورڈ پر آتا ہے** — «Return to supplier»۔
   رنگ **پیلا** ہے، سرخ نہیں: ابھی کچھ غلط نہیں ہوا، مگر فیصلہ کرنے کی آخری تاریخ قریب ہے۔
3. **ہر الرٹ میں آخری تاریخ لکھی ہوتی ہے** (میعاد − کٹ آف)، مقدار اور میعاد کے ساتھ۔ مالک کو حساب
   خود نہیں لگانا پڑتا۔
4. **یاد دہانی کٹ آف سے پہلے شروع ہونی چاہیے۔** 60 اور 90 جیسا جوڑ سیٹنگز میں محفوظ نہیں ہوگا، ورنہ وہ
   الرٹ کبھی نظر آ ہی نہ سکے۔
5. **مالک وجہ لکھ کر الرٹ ختم کرتا ہے** (U-31 کے مطابق)۔ ایک بیچ کے لیے یہ فیصلہ ایک بار ہے: وقت آگے
   بڑھتا ہے، بیچ دوبارہ اُس کھڑکی میں داخل نہیں ہوتا، اِس لیے ختم شدہ الرٹ خود واپس نہیں آتا۔
6. **کٹ آف گزرنے کے بعد الرٹ خود غائب ہو جاتا ہے** — مال اب واپس نہیں ہو سکتا۔ اُس وقت بیچ میعاد والے
   رپورٹ اور تحریری (write-off) کے راستے پر رہتا ہے؛ فروخت کبھی نہیں رکتی (U-30)۔
7. **ہر صفحے کی پٹی میں گنتی** آتی ہے: کتنے بیچ سپلائر کی آخری تاریخ کے قریب ہیں۔
8. **دونوں نمبر سیٹنگز → اسٹاک ٹیب** پر ہیں (ڈیفالٹ 180 اور 90)، تاکہ ہر سپلائر کی پالیسی کے مطابق
   بدلے جا سکیں۔

**دوبارہ نہ ہو:** Version اب **0.3.12 · Cocoa `#6B4423`** ہے۔

<a id="decision-d-040"></a>

### D-40 — گلہ (شفٹ): متوقع نقد تاریخ سے بنتا ہے، ہاتھ سے نہیں

**فیصلہ (21 اکتوبر 2026، v0.4.0 Pink):**

1. **ایک وقت میں ایک ہی دریچہ کھلا رہتا ہے۔** یہ ایک کاؤنٹر کی دکان ہے؛ دوسرا کاؤنٹر فیز 4 کا کام ہے،
   اُس وقت ہر کاؤنٹر کی اپنی گلہ ہوگی۔
2. **کھولتے وقت صرف ایک نمبر لکھا جاتا ہے** — وہ نقد جو آپ شروع میں دریچے میں رکھتے ہیں (شروعاتی رقم)۔
   باقی سب حساب سے خود آتا ہے۔
3. **متوقع نقد = شروعاتی رقم + نقد بل + کھاتے کی وصولی + سپلائر سے نقد واپسی − گاہک کو نقد واپسی −
   سپلائر کو دی گئی رقم۔** یہ تاریخ سے دوبارہ جوڑا جاتا ہے، اسکرین کے نمبر سے نہیں۔
4. **کارڈ، آن لائن اور ادھار دریچے میں نہیں آتے۔** کارڈ کا پیسہ بینک میں گیا، ادھار کا پیسہ آیا ہی نہیں۔
   اِنہیں گننا گلہ جھوٹا کر دیتا۔
5. **بند کرتے وقت صرف تین الفاظ:** «exact»، «over by Rs 5»، «short by Rs 120»۔ کوئی سزا نہیں، کوئی
   رنگ برا نہیں — صرف لکھا جاتا ہے تاکہ آپ کو معلوم ہو۔
6. **ایک گلہ دو بار بند نہیں ہوتی۔** جس نے کھولی وہی بند کرتا ہے، یا مالک/مینیجر اُس کی جگہ۔ ہم منصب
   (ساتھی کیشیئر) دوسرے کی گلہ نہیں بند کر سکتا۔
7. **اجازت `cash` ہے۔** ڈیفالٹ میں مالک اور مینیجر کے پاس ہے؛ کیشیئر کو مالک Settings → Staff سے
   ٹک کرے گا — ورنہ وہ صفحہ نہیں دیکھ سکتا۔
8. **سپلائر کو دی گئی رقم دریچے سے جاتی ہے،** بشمول وہ رقم جو خریداری کے وقت فوراً دی گئی ہو۔ نقد واپسی
   `SR` بھی دریچے میں **آتی** ہے (سپلائر پیسے واپس کرتا ہے)۔
9. **ابھی اخراجات (چائے، ٹفن، کرایہ) درج نہیں ہو سکتے** (F-32 اگلا کام ہے)۔ اِس لیے اگر مالک دریچے سے
   کوئی خرچ ادا کرے تو گلہ **short** دکھے گی۔ یہ جان بوجھ کر ہے: اگلی نسخہ اخراجات کو دریچے سے کم کرے گا،
   اور تب تک اُس رقم کو نوٹ میں لکھ دیں۔

**دوبارہ نہ ہو:** Version اب **0.4.0 · Pink `#DB2777`** ہے۔

<a id="decision-d-041"></a>

### D-41 — «GitHub نہیں پہنچ رہا» اور «لاک فائل» دو الگ بیماریاں ہیں

**فیصلہ (21 اکتوبر 2026، v0.4.2 Violet):**

1. **سرخ ڈبے کی پہلی سطر دیکھیں، پورا ڈبہ نہیں۔** `Failed to connect ... port 443` کا مطلب ہے
   کمپیوٹر GitHub تک پہنچ ہی نہیں سکا — کوڈ اور برانچ بالکل ٹھیک ہیں، راستہ بند ہے۔
2. **اِس بیماری کا علاج نیٹ ورک میں ہے، سافٹ ویئر میں نہیں۔** `tools\CHECK-NETWORK.cmd` ڈبل کلک کریں؛
   اُس کا **قدم 2** فیصلہ کرتا ہے: پورٹ 443 کھلا ہے یا بند۔
3. **ترتیب:** VPN بند کریں (یا اگر ISP بلاک کر رہا ہو تو آن) → موبائل ہاٹ اسپاٹ → DNS بدلیں
   (1.1.1.1 / 8.8.8.8) اور `ipconfig /flushdns` → پرانا پراکسی صاف کریں۔
4. **بغیر git بھی وہی کوڈ مل سکتا ہے۔** براؤزر میں برانچ کی ZIP کھولیں، `D:\` میں ایکسٹریکٹ کریں،
   اور اُس فولڈر میں `START-AREA11.bat` چلائیں — وہ `.git` نہ ہونے پر اپ ڈیٹ چھوڑ کر سیدھا بلڈ کرتا ہے۔
   رنگ کی تبدیلی (Violet) ثابت کرتی ہے کہ نیا کوڈ آیا۔
5. **`update_ref failed for ref 'ORIG_HEAD'` ایک اور بیماری ہے** (ادھورا پل، `.git` میں `.lock`)۔
   اُس کے لیے `tools\FIX-UPDATE.cmd` ہے۔ دونوں کو ایک سمجھنا وقت ضائع کرتا ہے۔
6. **دونوں صورتوں میں دکان کا ڈیٹا محفوظ ہے۔** `C:\ProgramData\Area11` اِن میں سے کسی عمل میں
   نہیں آتا، اور دونوں ٹول صرف `.git` کے اندر کی فائلیں دیکھتے/ہٹاتے ہیں۔

**دوبارہ نہ ہو:** Version اب **0.4.2 · Violet `#7C3AED`** ہے۔

<a id="decision-d-042"></a>

### D-42 — اخراجات اور مالک کی نکاسی: ایک خریداری نہیں، اور نقد/مال دو الگ چیزیں

**فیصلہ (21 اکتوبر 2026، v0.4.4 Rust):**

1. **خرچ خریداری نہیں ہے۔** کرایہ، بجلی، تنخواہ، ٹفن، پیکنگ، مرمت — اِن سے کوئی مال نہیں آتا،
   کسی سپلائر کا کھاتہ نہیں ہلتا؛ صرف دریچے سے پیسہ جاتا ہے۔ اِسی لیے یہ صفحہ خریداری سے الگ ہے۔
2. **مالک کی نکاسی دو طرح کی ہے، اور فرق اہم ہے:**
   **نقد** — دریچے سے پیسہ گیا، گلہ کم ہوگی۔
   **مال** — شیلف سے دوا گئی، **لاگت** پر گنی جائے گی، دریچے کی نقدی کو ہاتھ نہیں لگے گا۔
3. **مال selling price پر نہیں، purchase cost پر گنا جاتا ہے۔** ورنہ مالک اپنی ہی دوا پر منافع
   لکھ لے گا — اور کتاب جھوٹ بولے گی۔ مثال: 5 گولیاں × Rs 200 لاگت = Rs 1,000 (ریٹیل Rs 1,500 نہیں)۔
4. **گلہ میں دونوں الگ لکھی جاتی ہیں:** «Shop expenses» اور «Owner took (cash)»۔ مال والی نکاسی
   گلہ میں **نہیں** آتی، کیونکہ نقد نہیں نکلا۔ اِسی لیے اب چائے والے کو دریچے سے دینے پر گلہ
   «short» نہیں دکھے گی۔
5. **اجازت:** خرچ لکھنے کے لیے `cash` اجازت (مالک/مینیجر)؛ **نکاسی صرف مالک** — کیشیئر یا مینیجر
   دکان کا مال اپنے لیے نہیں لے سکتا۔
6. **کوئی اندراج نہ بدلتا ہے نہ مٹتا ہے۔** غلطی دوسرے اندراج سے درست ہوگی، اور بلیک باکس میں
   دونوں رہیں گے (وہی قانون جو write-off اور گنتی کا ہے)۔
7. **اگر گلہ کھلی ہو تو رقم اُسی گلہ میں سے کم ہوگی؛** بند ہو تو اندراج محفوظ ہوگا مگر خبردار کیا
   جائے گا کہ یہ کسی گلہ کی گنتی میں نہیں آئے گا۔ گلہ کھولنے سے پہلے کے اخراجات اُس گلہ میں
   شمار نہیں ہوتے — ہر گلہ صرف اپنے وقت کے پیسے گنتی ہے۔
8. **مال والی نکاسی میں منفی اسٹاک (U-30):** شیلف سے زیادہ لکھا جائے تو اندراج مکمل ہوگا، سرخ وارننگ
   آئے گی — سوائے اُس صورت کے جب مالک نے Settings میں منفی اسٹاک بند کر رکھا ہو۔

**دوبارہ نہ ہو:** Version اب **0.4.4 · Rust `#9A3412`** ہے۔

<a id="decision-d-043"></a>

### D-43 — پرانا اُدھار: قسط پہلے سب سے پرانے بل پر، اور «SR» نہیں «PAY»

**فیصلہ (21 اکتوبر 2026، v0.4.5 Orchid):**

1. **عمر اصل بل کی تاریخ سے گنی جائے گی۔** رقم دینے سے پرانا پیسہ «نیا» نہیں ہو جاتا؛ جو بل جتنا
   پرانا ہے، اُس میں بچی ہوئی رقم اُتنی ہی پرانی رہے گی۔ اِسی لیے چار خانے سچ بولتے ہیں:
   **0-30، 31-60، 61-90، 90+** دن۔
2. **قسط پہلے سب سے پرانے بل پر لگے گی** (FIFO) — جیسے دکاندار اپنی کاپی میں پرانا صفحہ پہلے
   نمٹاتا ہے۔ 90+ والا خانہ واقعی وہ پیسہ دکھاتا ہے جو تین ماہ سے وصول نہیں ہوا۔
3. **چاروں خانوں کا مجموعہ کھاتے کے برابر ہونا لازمی ہے۔** نہ ہو تو وہ سطر سرخ ہو جائے گی اور
   لکھا آئے گا «CHECK THE BOOKS» — غلط حساب چھپایا نہیں جائے گا۔
4. **نمبر `PAY-nnnn` ہے، `SR-` نہیں۔** میری روڈ میپ پر اِس فیچر کا نام «SR recovery» لکھا تھا، مگر
   ماسٹر اسپیک §5.1.12 کے مطابق **`SR-` صرف سپلائر ریٹرن** کا نمبر ہے۔ دو دستاویز ایک سابقہ نہیں
   بانٹ سکتیں، ورنہ پرچی اور کھاتہ دونوں الجھ جائیں گے — اِس لیے وصولی کی پرچی وہی پرانا
   `PAY-nnnn` نمبر لیتی ہے جو کھاتے میں قسط کو پہلے سے ملتا ہے۔ روڈ میپ درست کر دیا گیا۔
5. **پرچی میں تین نمبر ہوں گے:** پہلے کتنا اُدھار تھا، اب کتنا ملا، اور کتنا باقی ہے — ساتھ وہ بل
   جن پر یہ رقم لگی۔ صرف «Rs X ملا» لکھنا گاہک کے لیے بیکار ہے۔
6. **پرچی تاریخ سے دوبارہ بنتی ہے۔** مہینے بعد دوبارہ پرنٹ کریں تو وہی نمبر آئیں گے جو گاہک
   اپنے ساتھ لے گیا تھا — رقم کو «آج کے کھاتے» سے نہیں ملایا جاتا۔
7. **اجازت:** یہ صفحہ `customers` اجازت سے کھلتا ہے — وہی جو کھاتہ کھولتی ہے، کیونکہ پیسہ لینے والا
   گاہک تلاش کر سکے۔ کیشیئر کو یہ ڈیفالٹ میں حاصل ہے؛ دکان چاہے تو کسی شخص کے لیے بند کر دے
   (منظوری شدہ «نہیں» ہمیشہ ڈیفالٹ کو ہرا دیتی ہے)۔
8. **کتنی پرانی اُدھار «overdue» ہے؟** دو ماہ سے زیادہ (61 دن اور اُوپر) — «Only over two months»
   کا ٹک اُنہی لوگوں کی فہرست دیتا ہے جنہیں فون کرنا ہے۔

**دوبارہ نہ ہو:** Version اب **0.4.5 · Orchid `#86198F`** ہے۔

<a id="decision-d-044"></a>

### D-44 — کوئی خرابی خاموش نہیں رہے گی

**فیصلہ (21 اکتوبر 2026، v0.4.6 Graphite):**

1. **پہلی بار تینوں پروجیکٹ صاف بلڈ ہوئے، مگر پروگرام سائن اِن سے پہلے بند ہو گیا** اور کہیں کچھ
   نہیں لکھا۔ وجہ: Windows پروگرام (WinExe) کا اپنا کنسول نہیں ہوتا — خرابی کہیں دکھتی ہی نہیں۔
   «Area11 stopped with an error» ہی واحد ثبوت تھا، جو ٹھیک ہونے کے لیے کافی نہیں۔
2. **اب ہر خرابی ایک فائل چھوڑتی ہے:** `C:\ProgramData\Area11\logs\crash-YYYY-MM-DD_HHmmss.txt`
   — مکمل stack trace، اندرونی خرابیاں، ورژن، فولڈر۔ `Program.Main` (ہمارا اپنا entry point) WPF کے
   اسٹارٹ اپ کو لپیٹتا ہے، اس لیے پہلی ونڈو سے **پہلے** کی خرابی بھی لکھی جائے گی۔
3. **بیچ فائل خود وہ فائل چھاپے گی** جب پروگرام غلطی سے بند ہو۔ `tools\SHOW-LOG.cmd` ڈبل کلک کر کے
   بھی وہی رپورٹ اور آج کے لاگ کا آخر کبھی بھی دیکھا جا سکتا ہے۔
4. **پروگرام کبھی چپ چاپ نہیں مرے گا:** اسٹارٹ اپ کی خرابی = فائل + پیغام + کنسول۔ چلتے ہوئے کسی
   صفحے کی خرابی = فائل + پیغام، **مگر ایپ چلتی رہے گی** (دکان کا کاؤنٹر پس منظر کی خرابی سے بند نہیں
   ہوگا)۔
5. **SQL مائیگریشن فولڈر:** رنر اب پروگرام کے ساتھ، پھر سورس ٹری میں تلاش کرتا ہے، اور نہ ملے تو
   ہر تلاش شدہ فولڈر کا نام پیغام میں لکھتا ہے؛ Desktop پروجیکٹ خود `Migrations` کاپی کرتا ہے۔
6. **چیکر کی 21ویں شرط:** ہر XAML فائل میں ہر `StaticResource` کلید موجود ہو۔ پہلے صرف وہ صفحات
   جانچے جاتے تھے جن کا ویو ماڈل نقشے میں درج تھا — سائن اِن ونڈو کبھی جانچی ہی نہیں گئی۔
7. **D-25 بدستور:** یہ سب `HANDOFF.md`, `PROGRESS.md`, `VERSIONS.md` اور اِسی فائل میں درج ہے۔

**دوبارہ نہ ہو:** Version اب **0.4.6 · Graphite `#3F3F46`** ہے۔

<a id="decision-d-045"></a>

### D-45 — ٹیسٹ دکان کے مالک نہیں، حساب کتاب مالک ہے

**فیصلہ (21 اکتوبر 2026، v0.4.7 Aubergine):**

1. **پہلی بار پورا ٹیسٹ سیٹ آپ کے کمپیوٹر پر چلا:** 270 میں سے **259 پاس، 11 فیل، وقت 305 سیکنڈ**۔
   یہ پہلا موقع تھا جب کسی نے سچ میں دیکھا کہ کیا کام کرتا ہے اور کیا نہیں — اور اِسی لیے یہ رن
   قیمتی تھا۔
2. **تین خرابیاں پروگرام کی تھیں، ٹیسٹ کی نہیں:**
   - **وصولی کی پرچی اپنا ہی پیسہ نہیں ڈھونڈ سکتی تھی۔** تاریخ کا سوال دو حصوں کو جوڑ کر بنا تھا، مگر
     باہر والا حصہ «کس قسم کا پیسہ ہے» (قسط یا واپسی) کالم ہی نہیں لا رہا تھا۔ نتیجہ: «یہ قسط گاہک کی
     تاریخ میں نہیں» — یعنی یہ سہولت شروع سے ہی چل نہیں سکتی تھی۔ ایک جگہ اِس کی وجہ سے پروگرام
     خالی حوالے پر گر کر بند بھی ہو سکتا تھا۔
   - **جس بل میں ادائیگی کی سطر نہ ہو، پرچی پر «Change» غائب تھی۔** پرانا یا درآمد شدہ بل ایسا ہوتا ہے،
     اور گاہک پرچی پڑھ کر یہ سمجھتا کہ اُس نے پورے پیسے دے دیے۔ اب **بقایا/واپسی ہمیشہ پرچی پر** لکھی
     جائے گی، چاہے اندر ادائیگی کی سطر ہو یا نہ ہو۔
   - **ڈیٹا بیس کھولنے کا ترتیب غلط تھا:** پروگرام پہلے «WAL» موڈ مانگتا تھا اور انتظار کی مدت بعد میں
     مقرر کرتا تھا۔ اینٹی وائرس یا دوسری کاپی کی ایک لمحے کی روک ہی پوری سطر فیل کر دیتی تھی۔ اب **پہلے
     انتظار (5 سیکنڈ)، پھر موڈ** — اور موڈ نہ بدلے تو بھی بل رُکے گا نہیں۔
   - **جو پیغام «لوڈ نہیں ہو سکا» کہے، وہ وجہ بھی بتائے۔** اب ساتھ اصل وجہ لکھی آتی ہے، تاکہ دکاندار
     کو معلوم ہو کہ دوسری کاپی بند کرنی ہے یا کچھ اور۔
3. **باقی آٹھ خرابیاں ٹیسٹوں کی اپنی غلطیاں تھیں، اور ٹیسٹ ٹھیک کیے گئے، پروگرام نہیں:**
   - «15 مائیگریشن» ہاتھ سے لکھا ہوا تھا؛ فائلیں 19 ہیں۔ اب ٹیسٹ فولڈر گن کر خود موازنہ کرتا ہے۔
   - گولائی کا ٹیسٹ 10 روپے کے قدموں میں گول کر کے 1 روپی کا جواب چاہ رہا تھا (549.99 کا صحیح جواب
     540.00 ہے)۔
   - آڈٹ کی جدول کا نام `audit_log` لکھا تھا؛ اصل نام `audit_logs` ہے۔
   - کریڈٹ لمٹ کا ٹیسٹ **مالک** کے طور پر چل رہا تھا، اور مالک کو ماسٹر اسپیک §13.4.2 ہمیشہ اجازت
     دیتا ہے؛ نیز `credit.blockOverLimit` بند تھا۔ اب کیشیئر اور آن سیٹنگ کے ساتھ جانچا جاتا ہے۔
   - کھاتے کی دوڑتی رقم 40,000 مانگی گئی تھی جبکہ 900 کا بل اور 400 کی وصولی کے بعد **50,000** بنتی ہے۔
   - گلہ کا ٹیسٹ 300,000 مانگ رہا تھا، مگر تبصرہ ہی کسی اور دن کا تھا؛ اُس دن دراز میں **200,000** ہیں
     (4,000 واپس آیا، 2,000 دیے گئے)۔
4. **قانون:** جب ٹیسٹ اور ماسٹر اسپیک میں اختلاف ہو تو **ٹیسٹ بدلے گا**۔ ٹیسٹ کا کام دکان کے حساب کی
   حفاظت ہے، اُسے اپنا الگ حساب بنانے کا حق نہیں۔
5. **جو نمبر خود بدل سکتا ہے، وہ کبھی ٹیسٹ میں ہاتھ سے نہیں لکھا جائے گا** (مائیگریشن کی گنتی، ٹیسٹوں
   کی گنتی)۔ وہ ہمیشہ فولڈر یا فائل سے پڑھا جائے گا، ورنہ ہر نئی فائل پرانا ٹیسٹ توڑ دے گی۔
6. **رفتار:** 19 مائیگریشن ہر ٹیسٹ میں دوبارہ چل رہی تھیں — یہی 305 سیکنڈ کی وجہ تھی۔ اب ایک بار
   سکیما بنتی ہے، ہر ٹیسٹ اُس کی نقل سے شروع ہوتا ہے، اور نقل اپنے بعد مٹا دی جاتی ہے۔ ٹیسٹ پھر بھی
   اصلی 19 مائیگریشن کو ہی چلاتے ہیں — صرف 270 بار نہیں۔
7. **`tools\RUN-TESTS.cmd`** اب صرف «Failed: 0» دیکھنے کو کہتا ہے (پہلے «Passed: 173» لکھا ہوا تھا،
   جو کبھی سچ نہیں تھا) اور صرف Core + ٹیسٹ بناتا ہے، تاکہ ونڈو پروگرام کی خرابی ٹیسٹ رپورٹ کو نہ روکے۔

**دوبارہ نہ ہو:** Version اب **0.4.7 · Aubergine `#4A1D5F`** ہے۔

<a id="decision-d-046"></a>

### D-46 — ٹیسٹ تیز ہوں، مگر دکان کا ڈیٹا اُتنا ہی محفوظ رہے

**فیصلہ (21 اکتوبر 2026، v0.4.8 Denim):**

1. **دوسرے رن میں 271 میں سے 270 پاس ہوئے۔** صرف ایک فیل ہوا، اور وہ ٹیسٹ کی اپنی غلطی تھی: اُس نے فرض
   کر لیا تھا کہ تینوں اندراج ایک ہی سیکنڈ میں محفوظ ہوں گے، اِس لیے فہرست کا ترتیب بھی وہی ہوگا۔ اِس
   کمپیوٹر پر ہر اندراج میں تقریباً دو سیکنڈ لگے، اِس لیے نئے اندراج پہلے آئے — جو پروگرام کا وعدہ ہی ہے
   («سب سے نیا پہلے»)۔ **ٹیسٹ اب ترتیب کے اصول کی جانچ کرتا ہے، کسی ایک مشین کے وقت کی نہیں**، اور ہر
   سطر کو اُس کی قسم سے ڈھونڈتا ہے۔
2. **288 سیکنڈ کی اصل وجہ مائیگریشن نہیں تھی۔** پروگرام جب بھی ڈیٹا بیس کھولتا تھا، SQLite سے WAL موڈ
   مانگتا تھا، اور ہر بند ہونے پر وہ WAL فائل مٹ جاتی تھی۔ ایک ٹیسٹ میں یہ فائل درجنوں بار بنتی اور مٹتی
   تھی — اور ونڈوز ہر نئی فائل کو وائرس کے لیے جانچتا ہے۔ اب **WAL ایک بار فی رن** مانگا جاتا ہے؛ یہ
   دکان کے پروگرام کو بھی فائدہ دیتا ہے (ہر بل پر درجنوں بیکار فائل آپریشن کم)۔
3. **ٹیسٹ کا ڈیٹا بیس اب ڈسک کا محتاج نہیں:** `journal_mode=MEMORY` اور `synchronous=OFF` — سکیما، SQL اور
   ٹرانزیکشن بالکل وہی رہتے ہیں، صرف بجلی جانے سے بچاؤ ہٹایا گیا ہے، جو %TEMP% کی عارضی فائل کے لیے
   بےمعنی ہے۔
4. **دکان کا اصل ڈیٹا بیس بدستور محفوظ ہے:** WAL اور ہر کمٹ پر sync — بجلی جانے پر بھی بل ضائع نہیں ہوگا۔
   تیزی کا کوئی بھی فیصلہ دکان کے ڈیٹا پر لاگو نہیں ہوتا۔
5. **قانون:** جو ٹیسٹ وقت یا ترتیب پر منحصر ہو، وہ ٹیسٹ کمزور ہے؛ اُسے اصول پر جانچنا چاہیے۔

**دوبارہ نہ ہو:** Version اب **0.4.8 · Denim `#1D4E89`** ہے۔

<a id="decision-d-047"></a>

### D-47 — رپورٹ: منافع وہی ہے جو ڈاکٹر صاحب کا ہے

**فیصلہ (21 اکتوبر 2026، v0.4.9 Iris):**

1. **چار بٹن:** آج، آخری 7 دن، آخری 30 دن، یہ مہینہ۔ «7 دن» کا مطلب آج اور اُس سے پہلے کے چھ دن —
   دکاندار اِسی کو «اِس ہفتے» کہتا ہے۔
2. **منافع کا فارمولا ماسٹر اسپیک §21.6 ہی ہے:** (فروخت − واپسی) − (بکی ہوئی چیزوں کی لاگت − وہ لاگت جو
   واپس شیلف پر آئی)۔ مثال (Spec 15.6): 6 بیچے 480 میں، لاگت 300؛ 3 واپس آئے 240 کی واپسی، لاگت 150
   واپس شیلف پر — منافع **90** ہے، **منفی 60 نہیں**۔
3. **قرنطینہ میں گئی واپسی نقصان ہی رہے گی:** رقم واپس گئی (240) مگر مال شیلف پر نہیں آیا، اِس لیے پوری
   لاگت کٹے گی — منافع −60۔ یہی وہ فرق ہے جو ٹیسٹ بھی جانچتے ہیں۔
4. **ایک ہی اصول ہر جگہ:** یومیہ چارٹ، ٹاپ 10 (تعداد اور منافع)، اور کیٹیگری کی تقسیم — سب میں واپسی
   کٹی جاتی ہے۔ اِسی لیے **ٹاپ 10 کے منافع کا مجموعہ کل منافع کے برابر آتا ہے**؛ دو صفحے ایک دوسرے کو
   جھٹلا نہیں سکتے۔ ٹاپ 10 **واپس آنے والی چیزوں کے بعد** گنا جاتا ہے: جو 3 واپس آئیں، وہ 6 کی بکری
   میں نہیں گنی جائیں گی۔
5. **ڈیڈ اسٹاک:** جس چیز کا اسٹاک شیلف پر موجود ہو اور **60 دن** سے کوئی بکری نہ ہوئی ہو۔ قیمت **لاگت**
   پر لکھی جاتی ہے — یہ وہ پیسہ ہے جو شیلف پر سو رہا ہے، بکری کی قیمت پر نہیں۔
6. **سب سے اچھا اور سب سے برا دن** پوری تاریخ میں دکھایا جاتا ہے (§21.4)۔
7. **منافع صرف مالک دیکھے گا** (Spec 12.1.2)۔ مینیجر کو باقی سب نظر آئے گا — بِل، بکری، کیش، کھاتہ،
   اخراجات — مگر منافع کا خانہ اُس کے لیے غائب ہو جائے گا، اور سروس بھی اُسے صفر دے گی (چھپانا صرف
   اسکرین پر نہیں، حساب میں بھی ہے)۔ کیشیئر یہ صفحہ کھول ہی نہیں سکے گا۔
8. **مالک کے لیے «خالص»:** منافع − اخراجات − نقد نکاسی۔ یاد رہے: نکاسی کاروبار کا خرچ نہیں ہوتی، مگر
   مالک نے اُسے دیکھنا چاہا ہے، اِس لیے وہ الگ خانے میں ہے۔
9. **CSV اور واٹس ایپ ابھی نہیں** — وہ F-35 کے ساتھ آئیں گے۔ یہ صفحہ پہلے اسکرین پر سچ بولے، پھر کاغذ
   پر۔

**دوبارہ نہ ہو:** Version اب **0.4.9 · Iris `#4C1D95`** ہے۔

<a id="decision-d-048"></a>

### D-48 — جو کالم اپنی جگہ نہ پائے، وہ خاموشی سے صفر نہ بنے

**فیصلہ (21 اکتوبر 2026، v0.4.10 Mulberry):**

1. **تیسرا رن: 283 میں سے 282 پاس، وقت صرف 27 سیکنڈ** (پہلا رن 305 سیکنڈ تھا)۔ رفتار کا مسئلہ
   واقعی حل ہو گیا۔
2. **آخری فیل حساب کا نہیں، نام کا تھا:** رپورٹ کے سوال میں منافع کا کالم `profit` کہلاتا تھا، مگر
   کوڈ کی جگہ کا نام `ProfitPaisa` ہے۔ Dapper نام سے ملاتا ہے اور جو نہ ملے **اُسے خاموشی سے چھوڑ
   دیتا ہے** — نہ کوئی خرابی، نہ لاگ، اور منافع صفر۔ یعنی ایک منافع بخش دن «صفر منافع» دکھا رہا تھا۔
3. **اب نام ایک ہی ہے** (`profitPaisa`)، اور ٹیسٹ مزید سخت: دونوں فہرستوں کی رقم، تعداد اور منافع
   آپس میں اور کل منافع سے ملنے چاہئیں۔ جو ٹیسٹ اِس خرابی کو پکڑا، وہ اسی طرح رہے گا۔
4. **چیکر کی 22ویں شرط:** ہر `Query<T>` کے SELECT کا ہر کالم اُس کلاس میں موجود ہونا لازمی ہے جس میں
   پڑھا جا رہا ہے — وراثت اور snake_case کو شمار کر کے۔ اور یہ شرط **اُن سوالوں پر بھی چلتی ہے جو
   const string میں لکھے ہوں** (یہی اِس خرابی کی چھپنے کی جگہ تھی)۔ ثبوت: نام جان بوجھ کر غلط کیا،
   چیکر فیل ہوا؛ واپس ٹھیک کیا، پاس ہو گیا۔
5. **قانون:** جو خرابی «قیمت غلط» نہیں بلکہ «کالم غائب» ہو، وہ سب سے خطرناک ہے کیونکہ کچھ نہیں
   گرتا۔ ایسی ہر چیز مشین سے جانچی جائے گی، اُسے نظر سے ڈھونڈنے کی امید نہیں چھوڑی جائے گی۔

**دوبارہ نہ ہو:** Version اب **0.4.10 · Mulberry `#701A45`** ہے۔

<a id="decision-d-049"></a>

### D-49 — بلیک باکس کھلتا ہے، مگر صرف پڑھنے کے لیے

**فیصلہ (21 اکتوبر 2026، v0.5.0 Ultramarine):**

1. **یہ صفحہ تاریخ بدل نہیں سکتا۔** کسی بھی بٹن سے کوئی سطر مٹائی، بدلی یا ترتیب نہیں بدلی جا سکتی۔
   سروس میں UPDATE اور DELETE موجود ہی نہیں (Spec 22.1)۔ غلطی کی درستی = **دوسری سطر**، پہلی کو
   چھیڑنا نہیں۔
2. **تلاش ہر جگہ چلتی ہے:** عمل (action)، شخص کا نام، چیز (medicine/sale)، اور **پرانی و نئی قیمت**۔
   دکاندار کو یاد نہیں ہوتا کہ کون سا بٹن دبایا تھا، اُسے یہ یاد ہوتا ہے کہ «قیمت 58 سے 80 ہوئی تھی»۔
3. **دو ڈراپ ڈاؤن صرف وہی دکھاتے ہیں جو جدول میں واقعی موجود ہے** — خالی نام کا انتخاب دکاندار کی
   مدد نہیں کرتا۔
4. **وقت کے چار بٹن:** آج، 7 دن، 30 دن، ہمیشہ۔ اور ایک صفحے پر 200 سے 10,000 سطریں — «سب» کا بٹن
   نہیں، کیونکہ بلیک باکس ہر سال بڑھتا ہے اور ایک دن دکان کا کمپیوٹر رُک جائے گا۔
5. **CSV وہی ہے جو اسکرین پر ہے:** وہی فلٹر، وہی ترتیب، وہی سطریں۔ زیادہ یا کم سطریں دینا سب سے بڑا
   دھوکہ ہوتا۔ فائل **UTF-8 BOM** کے ساتھ لکھی جاتی ہے تاکہ ایکسل میں اردو نام ٹوٹے نہیں، اور اندر
   آنے والے کوما اور کوٹیشن (RFC 4180) اُس طرح لکھے جاتے ہیں کہ کالم شفٹ نہ ہوں۔
6. **اجازت `audit` ڈیفالٹ میں صرف مالک کی ہے** (Spec 12.1.2)۔ مینیجر کو نہیں — چاہے وہ رپورٹس دیکھ
   سکتا ہو۔ مالک چاہے تو کسی ایک شخص کو یہ اجازت دے سکتا ہے (Settings → Staff)۔ کیشیئر کو کبھی نہیں،
   اور یہ اسکرین چھپانے سے نہیں بلکہ **سروس میں** روکا جاتا ہے۔
7. **ہر سطر میں چار چیزیں:** کب، کس نے، کس چیز پر، اور کیا بدلا (`پرانا  →  نیا`)۔

**دوبارہ نہ ہو:** Version اب **0.5.0 · Ultramarine `#2A2F8F`** ہے۔

<a id="decision-d-050"></a>

### D-50 — سکرین آسان کرو: ایک گھنٹی، دو قسم کے الرٹ، اور گاہک بنانے کا فارم

**فیصلہ (22 اکتوبر 2026، v0.6.0 Peacock):** مالک نے اپنی سکرین دیکھ کر چھ باتیں کہیں۔ سب مانی گئیں:

1. **سائیڈ بار چھوٹی ہو گئی** — 228 سے **176 پکسل**۔ ہر صفحے کا نام ایک لائن میں، اور نیچے والی
   تفصیل ہٹا کر ٹول ٹپ میں ڈال دی (چوڑی لائن پڑھنے کی چیز نہیں، دبانے کی چیز ہے)۔ مینو اب پانچ
   چھوٹے گروپوں میں ہے: **بیچنا، اسٹاک، گاہک و سپلائر، پیسہ، سسٹم**۔
2. **لال سرخ پٹی ہمیشہ کے لیے ختم۔** وہ ہر صفحے پر وہی تین عدد چِلّاتی رہتی تھی اور مالک نے اُسے
   پڑھنا چھوڑ دیا تھا۔ اب **اوپر دائیں کونے میں ایک گھنٹی** ہے، Area11 کے لوگو کے بالکل سامنے، اور
   اُس پر **گنتی کا بیج**: **لال** جب مالک کو رُکنا پڑے، **زرد** جب صرف گھر کی صفائی ہو۔
3. **دو قسم کے الرٹ — اور یہ فرق سروس میں ہے، سکرین میں نہیں:**
   - **یاد دہانی (ہلکا):** پرانا کھلا گلا، یا وہ بل جس پر صرف مالک کی "ہاں" باقی ہے۔ **کوئی بھی
     لاگ اِن شخص ایک کلک میں ہٹا سکتا ہے**، وجہ لکھنے کی ضرورت نہیں — کیونکہ اِس سے کوئی رقم یا
     اسٹاک نہیں چھپتا: گلّا شفٹ کے صفحے پر کھلا ہی رہتا ہے۔
   - **مسئلہ (بھاری):** مائنس اسٹاک، باسی دوا، ری آرڈر لیول سے نیچے شیلف، بغیر بل کے واپس کی گئی رقم،
     قرنطینہ، سپلائر کی واپسی کی تاریخ۔ **صرف مالک، اور صرف لکھی ہوئی وجہ کے ساتھ۔**
   - **حفاظت:** `DismissLight` ہر وہ چابی **رد** کرتا ہے جو یاد دہانی نہ ہو۔ یہی ایک لائن پوری سکیورٹی
     ہے — ورنہ کیشیئر ایک کلک میں "اسٹاک مائنس ہے" بند کر دیتا۔ اُس کی کوشش بلیک باکس میں ریکارڈ ہوتی ہے۔
4. **نام پر کلک → سیٹنگز۔** اوپر بائیں "Area11 … دکان کا نام" دبانے سے سیٹنگز کا **دکان** ٹیب کھلتا ہے۔
   **شخص کا نام / ابتدائی حروف پر کلک → سیٹنگز کا "اسٹاف و اجازت" ٹیب۔** جس شخص کو سیٹنگز کی اجازت
   نہیں، اُس کے لیے یہ دو بٹن **بند** رہتے ہیں (دبانے پر کچھ نہ ہونے سے بہتر ہے کہ بٹن ہی نہ دبے)۔
5. **گاہک، سپلائر اور ادھار وصولی ایک مینو میں۔** ایک ہی کتاب دو طرف سے پڑھی جاتی ہے، اس لیے ایک
   اندراج "Customers & suppliers" اور اندر **تین ٹیب**: گاہک، ادھار وصولی، سپلائر۔ صفحات وہی پرانے ہیں —
   صرف پتہ بدلا ہے، کوئی قاعدہ دُہرایا نہیں گیا۔
6. **"نیا گاہک" پہلے کبھی بنا ہی نہیں تھا۔** سروس (`PartnerService.CreateCustomer`) موجود تھی مگر
   کوئی سکرین اُسے بلاتی ہی نہیں تھی — یعنی دکان میں گاہک شامل کرنے کا کوئی راستہ نہیں تھا۔ اب ہے:
   گاہک ٹیب میں **+ New**، پھر نام، فون (اختیاری)، قسم۔ کھاتہ **صفر** سے شروع ہوتا ہے۔
   **ایک فون نمبر صرف ایک کھاتے کا ہو سکتا ہے** — دو گاہک ایک ہی نمبر پر ہوں تو ایک خاندان کا ادھار
   دو جگہ بٹ جاتا ہے اور کاؤنٹر پر کسی کو معلوم نہیں ہوتا کہ کس سے لینا ہے۔ دوسری کوشش صاف الفاظ میں
   رد ہوتی ہے اور پہلے گاہک کا نام بتاتی ہے۔ (فون خالی چھوڑنا ہمیشہ جائز ہے۔)
7. **دو نئے الرٹ:** (الف) **ری آرڈر لیول سے نیچے شیلف** — سب ایک ہی لائن میں، سب سے کم پہلے ("2 medicines
   are below the reorder level — lowest first: …”), کیونکہ 200 الگ لائنیں وارننگ نہیں ہوتیں۔
   (ب) **جو بیچ ایکسپائر ہو چکا اور شیلف پر پڑا ہے** — لاگت پر قیمت کے ساتھ، تاکہ نقصان کا اندازہ ہو۔
   دونوں **بھاری** ہیں: باسی دوا بیچنا مالک کا فیصلہ ہے، کیشیئر کا نہیں۔
8. **گھنٹی کب تازہ ہوتی ہے؟** صفحہ بدلنے پر، گھنٹی کھولنے پر، اور کسی یاد دہانی کو ہٹانے کے بعد۔
   کوئی ٹائمر نہیں، کوئی پس منظر کی تھریڈ نہیں — دکان کا کمپیوٹر خاموش رہنا چاہیے۔

**اس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):** یاد دہانی کوئی چیز نہیں روکتی، مگر ایک لمحہ
آتا ہے جب دکان میں کوئی گھنٹی نہیں دیکھتا۔ اسی لیے **مسئلے کبھی ہلکے نہیں ہوتے** — "اسٹاک مائنس"،
"باسی دوا" اور "بغیر بل رقم" کے لیے ایک کلک کی سہولت نہیں، اور یہ جان بوجھ کر ہے۔

**دوبارہ نہ ہو:** اُس وقت Version **0.6.2 · Magenta `#A21CAF`** تھا (0.6.0 کا پہلا بلڈ دو خرابیوں پر رُکا، 0.6.1 میں ٹھیک ہوا،
اور 0.6.2 میں ٹیسٹ کا ایک غلط انتظار درست ہوا — تفصیل `docs/VERSIONS.md` میں)۔

<a id="decision-d-051"></a>

### D-51 — سکرین کی ترتیب دارالحکومت: چھوٹا نام، دکان درمیان میں، شخص بائیں بار میں، اور کھلنے بند ہونے والے گروپ

**فیصلہ (22 اکتوبر 2026، v0.7.0 Cobalt):** مالک نے کہا کہ اُس کی ترتیب وہی رہے گی — صرف سکرین بدلنی ہے۔
اس نے اوپر کی بار کے چار ٹکڑے گنوائے۔ سب مانے گئے:

1. **"Area11" لفظ چھوٹا کر دو۔** اوپر بائیں یہ اب ایک **نشان** ہے، عنوان نہیں: 24 پکسل کا گول مربع
   جس میں A11 لکھا ہے، ساتھ 12.5 پکسل کا نام۔ اوپر کی بار 56 سے **46 پکسل** رہ گئی۔
2. **دکان کا نام چھوٹا، درمیان میں — اور دبانے پر سیٹنگز۔** شو کیس کی طرح درمیان میں، اسی لیے اب
   دائیں طرف کوئی آئیکن نہیں (ورنہ نام دائیں دھکیل جاتا)۔
3. **گھنٹی کا بیج دکان کے نام کے ساتھ۔** الگ "کنارے والی" گھنٹی ختم۔ گنتی کا بیج وہی ہے: **زرد** جب
   صرف گھر کی صفائی ہو، اور گھنٹی **بھری ہوئی** جب الرٹ صفحہ کھلا ہو۔ گھنٹی **صفحہ** کھولتی ہے،
   کھسکنے والا پینل نہیں — پینل کسی کا کام ڈھانپ لیتا تھا۔
4. **لاگ اِن شخص کی تصویر بائیں بار میں آ گئی۔** نیچے، ورژن کے ساتھ: تصویر، نام، کردار۔ دبانے پر
   اُس کا **اپنا مینو**: **My settings** اور **Sign out**۔ (ابتدائی حروف تصویر کا کام دیتے ہیں — مائیگریشن
   015 میں تصویر کی جگہ ہے، مگر ہر دکان کے پاس ہر شخص کی تصویر نہیں ہوتی؛ تصویر لگانے کا کام Phase 4 میں۔)
5. **ہر گروپ کھل/بند ہوتا ہے۔** SELL، STOCK، CUSTOMERS & SUPPLIERS، MONEY، SYSTEM — ہر سرخی پر
   کلک کریں تو اُس کے صفحات **چھپ جاتے ہیں**، دوبارہ کلک سے واپس۔ **حالت اگلے دن یاد رہتی ہے** (سیٹنگ
   `menu.collapsedGroups` میں محفوظ)۔ جو صفحہ کھلا ہوا ہے وہ بند ہونے پر بھی **اسکرین پر رہتا ہے** —
   آدمی نے مینو سمیٹا تھا، یہ نہیں کہا تھا کہ اُسے اُس کے کام سے ہٹا دو۔
6. **ایک ٹک: "Keep every group open"۔** Settings → Shop میں۔ جس دکان کو روز پورا مینو چاہیے، وہ ایک بار
   ٹک لگائے اور سرخیوں کی کلک بند ہو جائے۔ (ٹک لگا ہو تو سرخیوں کا بٹن ہی نہیں دبتا۔)
7. **لفافہ (fold) بلیک باکس میں نہیں لکھا جاتا۔** اِس کے لیے ایک **خاموش دروازہ** بنا:
   `SettingsService.SetUiOnly`۔ یہ سیٹنگ محفوظ کرتا ہے، مگر **آڈٹ لائن نہیں لکھتا** — دن میں دس بار مینو
   سمیٹنا اور اُس سے قیمت کی تبدیلی دب جانا، یہ تاریخ نہیں ہوتی۔ (ناجائز چابی پھر بھی رد ہوتی ہے۔)

**اس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):** جو گروپ بند ہو، اُس کا صفحہ مینو میں نظر نہیں
آتا — کوئی نیا شخص جو پرانا کمپیوٹر استعمال کرے، اُسے لگے گا کہ صفحہ ہے ہی نہیں۔ اسی لیے سرخی **کبھی
غائب نہیں ہوتی** (صرف اُس کے صفحات چھپتے ہیں)، اور سرخی پر تیر (▾ / ▸) حالت بتاتا رہتا ہے۔

**دوبارہ نہ ہو:** Version اب **0.7.0 · Cobalt `#1D4ED8`** ہے۔


<a id="decision-d-052"></a>

### D-52 — بیک اپ: ایک زپ، اور دکان واپس آ سکتی ہے (F-36)

**فیصلہ (22 اکتوبر 2026، v0.8.0 Violet):** ترتیب وہی رہی — اگلا کام **بیک اپ** تھا۔

1. **ایک زپ میں پوری دکان:** `area11.db` (ڈیٹابیس) + `photos\` (تصاویر) + ایک پڑھی جانے والی
   `area11-backup.txt` (کب بنا، کس ورژن نے، کتنی تصاویر)۔ فولڈر: `C:\ProgramData\Area11\backups`۔
2. **کاپی خود SQLite لیتا ہے (`VACUUM INTO`)**، فائل کاپی نہیں۔ بل بنتے ہوئے فائل کاپی کریں تو آدھا لکھا
   ڈیٹابیس بن سکتا ہے جو مہینوں بعد کھلے — اور تب دکان کے پاس کچھ نہیں ہوتا۔
3. **صرف ڈیٹابیس** کا ٹک بھی ہے (زپ چھوٹی ہو جاتی ہے)، مگر صفحہ صاف لکھتا ہے کہ **تصاویر ختم ہو جائیں گی**۔
4. **خودکار بیک اپ:** دن میں ایک بار (پہلے سائن اِن پر)، ہر N گھنٹے، آخری N محفوظ۔ **پروگرام صرف اپنی
   خود کی بنائی ہوئی فائلیں ہٹاتا ہے** — مالک کی بنائی ہوئی کوئی زپ کبھی نہیں ہٹتی۔ پرانی زپ چند سو
   کلو بائٹ کی ہوتی ہے، کھو جانے والا بیک اپ سالوں کا ہوتا ہے۔
5. **بحالی (restore) دو کلک ہیں:** پہلا منتخب کرتا ہے، دوسرا **سرخ** بٹن جس پر فائل کا نام لکھا ہوتا ہے۔
6. **بحالی سے پہلے تین حفاظتیں:**
   - فائل پہلے جانچی جاتی ہے (`PRAGMA quick_check` + تین ٹیبل) — چھٹیوں کی تصاویر کی زپ صاف رد ہوتی ہے؛
   - **موجودہ ڈیٹابیس کی کاپی پہلے بنتی ہے**: `area11-before-restore-<وقت>.db` (یہ کبھی نہیں ہٹتی)؛
   - پرانی `-wal` / `-shm` فائلیں ہٹائی جاتی ہیں — ورنہ پرانی ڈیٹابیس کا ادھورا حصہ نئی پر چڑھ جاتا ہے۔
7. **بحالی کے بعد پروگرام خود بند ہو کر دوبارہ کھلتا ہے۔** یہ Spec 23.2 کے "بغیر ری اسٹارٹ" سے ہٹ کر ہے،
   اور جان بوجھ کر: بحالی فائل ہی بدل دیتی ہے، مگر ہر کھلا صفحہ پرانے نمبر اپنے اندر رکھتا ہے — پرانے
   نمبر دکھانے والی سکرین نہ ہونے سے بُری ہے۔ وقت ایک سیکنڈ کا ہے، مالک کو کچھ کرنا نہیں پڑتا۔
8. **`.db` فائل بھی بحال ہو سکتی ہے** — پرانے ورژن کا بیک اپ بھی کام کرے گا۔
9. صفحہ **SYSTEM → Backup & restore** میں ہے، صرف مالک کے لیے (سیٹنگز سے ایک بھروسے والے شخص کو دیا جا سکتا ہے)۔

**اس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):** بیک اپ کا مطلب ہے کہ **آخری بیک اپ تک** سب کچھ
واپس آ جائے گا — اُس کے بعد کی بکریاں، وصولیاں اور خرچ **اسی دکان میں رہ جائیں گے**۔ اسی لیے خودکار بیک اپ
دن میں ایک بار ہے، اور بحالی کے پیغام میں تاریخ صاف لکھی آتی ہے۔ دوسرا نقصان: زپ اگر اُسی کمپیوٹر پر رہے
اور وہ کمپیوٹر جل جائے، تو بیک اپ بھی گیا — **کاپی ہر ہفتے USB یا ای میل پر لازمی**۔

**دوبارہ نہ ہو:** Version اب **0.8.0 · Violet `#6D28D9`** ہے۔


<a id="decision-d-053"></a>

### D-53 — ایکسل کی جگہ CSV: فائل وہی، مگر بلڈ نہیں ٹوٹے گا

**فیصلہ (22 اکتوبر 2026، v0.9.0 Rosewood):** ایکسل کی فائل (`.xlsx`) پڑھنے کے لیے ایک نیا پیکج
(ClosedXML) چاہیے ہوتا۔ میں نے وہ **نہیں** ڈالا، اور وجہ صاف ہے:

- یہ پروگرام **آپ کے کمپیوٹر** پر بہت جلد بنتا ہے۔ ایک نیا پیکج ڈالنے کا مطلب ہے کہ پہلی بار بلڈ
  کرتے وقت وہ انٹرنیٹ سے ڈاؤن لوڈ ہوگا؛ اگر اُس دن نیٹ نہ ہو (اور آپ کے ہاں نیٹ کی رکاوٹ پہلے بھی
  آئی ہے — v0.4.2) تو **پورا پروگرام ہی نہیں بنے گا**، صرف ایک فائل نہیں۔
- CSV وہی کام کرتا ہے: ایکسل اُسے کھولتا ہے اور اُسے محفوظ کرتا ہے۔ دواوں کی فہرست آخر میں
  **قطاروں اور کالموں** کی چیز ہے، رنگوں اور چارٹس کی نہیں۔
- CSV کا ایک فائدہ بھی ہے: وہ نہیٹ پلین ٹیکسٹ ہے، اس لیے آپ خود بھی نوٹ پیڈ میں اُسے دیکھ سکتے ہیں۔

**آپ کو کیا کرنا ہے:** ایکسل میں پرانی فہرست کھولیں → **File → Save As** → قسم میں
**"CSV UTF-8 (comma delimited)"** چنیں (سادہ "CSV" نہیں — اُس میں اردو نام خراب آتے ہیں) → Save۔
پھر پروگرام کے **Excel / CSV** صفحے سے وہ فائل چن لیں۔ یہ طریقہ خود صفحے پر لکھا ہوا ہے۔

**اس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):** ایک CSV میں **ایک ہی فہرست** ہو سکتی ہے —
دوا، گاہک اور سپلائر تین الگ فائلیں ہیں، ایک ہی "ورک بک" میں تین شیٹس نہیں۔ رنگ، بڑے حروف اور
فارمیٹنگ محفوظ نہیں رہتے (اسی لیے نمبروں کو ہم خود جانچتے ہیں، ایکسل پر بھروسا نہیں کرتے)۔ اگر کبھی
واقعی `.xlsx` ضروری ہو، تو وہ الگ فیصلہ ہوگا اور الگ ورژن میں — اُس وقت پیکج سمیت پوری طرح جانچا جائے گا۔

<a id="decision-d-054"></a>

### D-54 — گاہک کا پرانا ادھار: کھاتے کی پہلی لائن، نوٹ نہیں

**فیصلہ (22 اکتوبر 2026، v0.9.0 Rosewood، مائیگریشن 020):** ایک دکان جو Area11 میں آ رہی ہے، اُس کے
بیس گاہکوں کا پرانا ادھار کاغذ پر ہے۔ پہلے اُسے لانے کا صرف ایک راستہ تھا: ایک جھوٹا بل بنانا — جو
دن کی بکری میں جعلی فروخت اور رپورٹ میں جعلی منافع ڈال دیتا۔

اب: `customers` میں **`opening_balance_paisa`** کالم آ گیا (وہی جو `suppliers` میں شروع سے تھا)، اور
گاہک کا کھاتہ صفحہ اپنی **پہلی لائن** "Udhaar carried into Area11" سے شروع کرتا ہے اور اُسے **گنتی
میں شامل** کرتا ہے۔

- **کیوں ضروری تھا:** کھاتہ صفحہ ہر رقم تاریخ سے جوڑ کر دیکھتا ہے ("Books match")۔ اگر ابتدائی ادھار
  صرف `balance_paisa` میں ہوتا اور تاریخ میں نہ ہوتا، تو وہ گاہک **ہمیشہ** سرخ "MISMATCH" دکھاتا —
  اور ایک ایسا صفحہ جو ہمیشہ جھوٹ بولے، اُس پر کوئی بھروسا نہیں کرتا۔
- **قواعد نہیں بدلے:** ادھار اب بھی صرف بل، وصولی اور واپسی سے ہلتا ہے۔ ابتدائی ادھار ایک **آغاز** ہے،
  چلتا ہوا کھاتہ نہیں۔ وصولی پھر بھی ادھار سے زیادہ قبول نہیں ہوتی۔
- **پرانی ڈیٹابیس محفوظ:** کالم خالی (0) کے ساتھ آتا ہے، اس لیے پرانی `area11.db` ویسے ہی کھلتی ہے۔
- **ادھار صفحہ (Recovery):** پرانا ادھار **چار عمروں کے کالم میں نہیں ڈالا جاتا** (اُس کی کوئی تاریخ نہیں،
  اور دن گننا اندازہ لگانا ہوتا)۔ وہ "carried in" کے نام سے الگ لکھا جاتا ہے، مگر "Books match" کی
  گنتی میں شامل ہے، اور "Only over two months" چھاننی اُس گاہک کو **نہیں چھپاتی** — کیونکہ وہ پیسہ پرانا ہی ہے۔

**اس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):** ابتدائی ادھار **ایک بار** لکھا جاتا ہے۔ اگر
فائل میں وہ رقم غلط لکھی گئی، تو تصحیح کا راستہ وہی ہے جو ہر رقم کا ہے: وصولی یا نیا کھاتہ — پروگرام
اُسے "چھپا کر" بدلنے کا کوئی بٹن نہیں دیتا، اور یہ جان بوجھ کر ہے۔ لکھنے سے پہلے preview میں رقم دیکھ لیں۔

**دوبارہ نہ ہو:** Version اب **0.9.0 · Rosewood `#E11D48`** ہے۔

---

<a id="decision-d-055"></a>

### D-55 — ری آرڈر پیڈ: تین درجے، ایک کم از کم، اور واٹس ایپ پر آرڈر (F-38)

**فیصلہ (22 اکتوبر 2026، v0.10.0 Petrol):** ہر دوا کا **ایک ہی نمبر** ہے — `products.reorder_level`
(کم از کم مقدار)۔ اسی ایک نمبر سے تینوں درجے نکلتے ہیں، کوئی دوسرا پیمانہ نہیں:

| درجہ | قاعدہ | رنگ | مطلب |
|---|---|---|---|
| **ختم** | شیلف پر 0 یا اس سے کم | سرخ | آج ہی منگوانا ہے |
| **ابھی منگوائیں** | کم از کم کے برابر یا نیچے | امبر | حد پر آ گئی |
| **کم ہو رہی ہے** | کم از کم سے ڈیڑھ گنا تک | ہلکا | آنے والے دنوں میں ختم ہوگی |

- **تجویز کردہ مقدار:** شیلف کو **کم از کم کا دو گنا** کرنے کے برابر، پوری گولی میں (اوپر کی طرف)۔
  مالک پیڈ پر کوئی بھی مقدار لکھ سکتا ہے — تجویز صرف شروعات ہے۔
- **کس سے منگوانا ہے:** جس سپلائر نے یہ دوا **آخری بار** بیچی۔ کسی دوا کی خریداری نہ ہوئی ہو تو
  "no supplier yet" لکھا جاتا ہے — اندازہ لگا کر نام نہیں ڈالا جاتا۔
- **ایک پیغام، ایک سپلائر:** دو سپلائر کی دوائیں ٹک ہوں تو "Open WhatsApp" بند ہو جاتا ہے۔ دو ایجنٹ
  والا پیغام کسی کام کا نہیں۔
- **واٹس ایپ مفت:** `wa.me` لنک، کوئی API یا کی نہیں (Spec §11.2.5 / T-09)۔ `0300-1234567` خود
  `923001234567` بن جاتا ہے؛ نمبر خالی ہو تو `wa.me` کھلتا ہے اور مالک خود رابطہ چن لیتا ہے۔
- **مقدار الفاظ میں:** "1 box + 1 strip + 5 tablet" — سپلائر وہی پڑھتا ہے جو دکان کہتی ہے، خالی عدد نہیں۔
- **کم از کم بدلنا:** صرف وہی ایک کالم بدلتا ہے (ریٹ، لاگت، پیک، ریک — کچھ نہیں چھوتا)، اور پرانا → نیا
  بلیک باکس میں جاتا ہے۔ اجازت `reorder` ہے: مالک اور مینیجر، کیشیئر نہیں۔

**اس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **تجویز ایک اندازہ ہے** (کم از کم کا دو گنا)۔ دکان کی رفتار ہفتے میں بدلتی ہے؛ اگر تیز بیچنے والی دوا
   ہے تو خود مقدار بڑھا کر لکھیں — پروگرام یہ نہیں جان سکتا کہ آنے والے ہفتے کتنی بکیں گی۔
2. **"آخری سپلائر" پرانا ہو سکتا ہے** اگر دکان نے ایجنٹ بدل دیا ہو اور نئی خریداری ابھی درج نہ ہوئی ہو۔
   پیڈ پر نمبر لکھا ہوا دکھتا ہے؛ بھیجنے سے پہلے ایک نظر ڈال لیں۔
3. **بھیجنا پروگرام نہیں جان سکتا۔** بلیک باکس میں صرف یہ لکھا جاتا ہے کہ آرڈر *پروگرام سے نکلا*
   (کس سپلائر کو، کتنی دوائیں)۔ واٹس ایپ میں "Send" دبانا اور سپلائر کا جواب آنا اِس ریکارڈ میں نہیں —
   اِس لیے پیغام کے آخر میں صاف لکھا ہے کہ اشیاء اور ریٹ کی تصدیق کر دیں۔

**دوبارہ نہ ہو:** Version اب **0.10.0 · Petrol `#0F4C5C`** ہے۔

---

<a id="decision-d-056"></a>

### D-56 — اسٹاک مائنس رجسٹر: ہر مائنس شیلف، اور مالک کا ماہانہ جائزہ (F-39)

**فیصلہ (22 اکتوبر 2026، v0.11.0 Blackberry):** جو دوا شیلف پر **صفر سے نیچے** ہے، وہ ایک نئے صفحے
**STOCK → Stock minus** پر آتی ہے۔ اُس پر لکھا ہوتا ہے: موجودہ مائنس تعداد، **لاگت پر قیمت**، اور
**کب سے مائنس ہے** — یعنی وہ حرکت جس نے چلتا ہوا میزان صفر سے نیچے کیا (`sold INV-0001`،
`stock-take correction`، `sent back to the supplier` وغیرہ)۔

- **موجودہ تعداد بیچوں سے آتی ہے، تحریکوں سے نہیں۔** تحریکیں صرف "کب سے" اور "کیوں" بتاتی ہیں۔
  اگر کوئی دوا پرانی ڈیٹابیس سے آئی اور اُس کی تحریکیں درج نہیں، تو صفحہ صاف کہتا ہے
  "no stock movement on record" — جھوٹی تاریخ نہیں گھڑی جاتی۔
- **نیا واقعہ (episode):** اگر شیلف مائنس ہو کر واپس صفر یا اوپر آ جائے اور پھر دوبارہ مائنس ہو، تو
  "کب سے" **نئی** تاریخ سے گنتا ہے۔ پچھلے مہینے کا نوٹ اِس نئے مسئلے کو "دیکھا ہوا" نہیں بناتا۔
- **ماہانہ جائزہ:** مالک اُس دوا کو چن کر لکھتا ہے کہ اُسے کیا ملا (کم از کم **3 حرف**)، اور **Mark
  reviewed** دباتا ہے۔ یہ ایک **مستقل لائن بلیک باکس** میں جاتی ہے: کون، کب، اُس وقت کی مائنس تعداد،
  اور نوٹ۔ کوئی نیا ٹیبل نہیں بنا (مائیگریشن نہیں) — بلیک باکس ہی اصل ہے اور وہ کبھی نہیں مٹتا۔
- **جائزہ اسٹاک نہیں بدلتا۔** مائنس صرف **اسٹاک ٹیک، واپسی یا رائٹ آف** سے درست ہوتا ہے؛ صفحہ یہ
  بات اپنے نوٹ میں صاف لکھتا ہے۔ (U-30: مائنس کسی کام کو روکتا نہیں۔)
- **اجازت:** `Stock` — مالک، مینیجر، اور جسے مالک یہ اجازت دے؛ کیشیئر نہیں۔

**اس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **"کب سے" تحریکوں پر منحصر ہے۔** جس دوا کی تحریکیں مکمل درج نہیں (پرانا اسٹاک، سیدھا بیچ میں
   ڈالا گیا)، اُس پر تاریخ نہیں آتی — پھر بھی وہ فہرست میں رہتی ہے، مگر "unknown" لکھا ہوتا ہے۔
2. **جائزہ مسئلہ حل نہیں کرتا، صرف ریکارڈ کرتا ہے۔** اگر اسٹاک ٹیک نہ ہو تو مائنس ویسے ہی رہے گا اور
   ہر مہینے وہی لائنیں آئیں گی — یہ جان بوجھ کر ہے، تاکہ مسئلہ چھپ نہ جائے۔
3. **"لاگت پر قیمت" نقصان کا حساب نہیں**، بلکہ اُن اشیاء کی لاگت ہے جو شیلف پر نہیں۔ اصل نقصان تب
   پتا چلتا ہے جب اسٹاک ٹیک ہو۔

**دوبارہ نہ ہو:** Version اب **0.11.0 · Blackberry `#4A044E`** ہے۔

---

<a id="decision-d-057"></a>

### D-57 — لائلٹی: روپے → پوائنٹ → اسٹار → خطاب، اور پوائنٹ کاؤنٹر پر خرچ (F-40)

**فیصلہ (22 اکتوبر 2026، v0.12.0 Mocha):** لائلٹی **ڈیفالٹ بند** ہے (Q-06)۔ مالک **Settings → Sales
rules → Loyalty points** سے خود آن کرتا ہے، اور وہیں تین چیزیں لکھتا ہے:

| ترتیب | مطلب |
|---|---|
| **1 پوائنٹ فی کتنے روپے** | گاہک جو روپے ادا کرتا ہے، اُن پر پوائنٹ ملتا ہے (ڈیفالٹ: ہر 100 روپے پر 1 پوائنٹ) |
| **کتنے پوائنٹ پر VIP** | پانچواں اسٹار اِسی نمبر پر (ڈیفالٹ: 500) |
| **خرچ کرنے کا ریٹ** | ہمیشہ **1 پوائنٹ = 1 روپے** — یہ بدلتا نہیں |

- **کاؤنٹر پر خرچ:** جب گاہک منتخب ہو اور اُس کے پوائنٹ ہوں، تب ہی "Points to use" کا خانہ آتا ہے۔
  لکھی ہوئی رقم بِل سے کم ہو جاتی ہے۔
- **بِل کی لکیریں پھر بھی جوڑ کھاتی ہیں:** پوائنٹ کی چھوٹ **پہلے** لگوائی جاتی ہے، پھر ٹیکس/راؤنڈ آف/چھوٹ
  ساری لکیروں میں تقسیم ہوتی ہے — یعنی پرچی پر لکھی اشیاء کا مجموعہ پرچی کے ٹوٹل کے برابر رہتا ہے (Spec 11.4)۔
- **ادائیگی کی لائن منفی ہوتی ہے:** `payments` میں `loyalty` کے نام سے **منفی** رقم (5 پوائنٹ = −500 پیسہ،
  Spec 13.6.1)۔ گلّے کو وہ پیسہ کبھی نہیں دیا جاتا جو دکان کے پاس آیا ہی نہیں۔ پرچی پر **"Points used"**
  لکھا آتا ہے، مائنس کا نشان نہیں (ورنہ گاہک اُسے واپسی سمجھے)۔
- **کبھی انکار نہیں، صرف حد:** مانگے گئے پوائنٹ تین حدوں سے بڑھ نہیں سکتے — (1) گاہک کے پوائنٹ،
  (2) بِل کی رقم، (3) اگر "کبھی لاگت سے نیچے نہ بیچو" بندوبست آن ہے تو سامان کی لاگت۔ کم پوائنٹ لگنے پر
  صاف انتباہ آتا ہے کہ واقعی کتنے لگے۔
- **پوائنٹ خرچ ہونے پر کھاتے سے کٹتے ہیں**، اور اُس بِل پر نئے پوائنٹ صرف اُس رقم پر ملتے ہیں جو گاہک نے
  واقعی ادا کی (ادھار والا حصہ پوائنٹ نہیں کماتا)۔
- **اسٹار اور خطاب:** 1..5 اسٹار، اور ساتھ لفظ — New / Regular / Good / Very good / VIP۔ کھاتہ صفحہ
  دونوں دکھاتا ہے، اور پوائنٹ کی قیمت روپوں میں ("320 point(s) - Rs 320 to spend")۔

**اس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **پوائنٹ دکان کی ذمہ داری ہیں۔** جب گاہک 500 پوائنٹ جمع کر لے تو دکان پر Rs 500 کا بوجھ ہے؛ اُس دن
   منافع کم دکھے گا۔ یہ غلطی نہیں — پوائنٹ اُس وقت "کمائے" گئے تھے جب مال بکا تھا۔
2. **کیشیئر بِل پر پوائنٹ لگا سکتا ہے۔** اگر یہ نہیں چاہیے تو لائلٹی بند رکھیں؛ فی الحال پوائنٹ لگانے کے
   لیے الگ اجازت نہیں (صرف POS کی اجازت کافی ہے) — بلیک باکس میں ہر استعمال (`points_redeemed`) نام کے
   ساتھ درج ہوتا ہے، اِس لیے غلط استعمال چھپ نہیں سکتا۔
3. **واپسی پر پوائنٹ واپس کٹتے ہیں**، مگر اسٹار واپس نہیں ہوتے (کسی کا خطاب چھیننا اچھا نہیں لگتا) — یعنی
   واپسی کے بعد گاہک کا خطاب اُس کے موجودہ پوائنٹ سے زیادہ ہو سکتا ہے۔
4. **پرانا سوچا ہوا نکتہ:** PROGRESS میں "X منافع → Y پوائنٹ" لکھا تھا؛ اصل قاعدہ (Spec 13.6.1) **خرچ**
   پر پوائنٹ دیتا ہے، اور اِسی پر عمل ہوا ہے۔ اگر مالک منافع پر پوائنٹ چاہتا ہے تو یہ نیا فیصلہ ہوگا۔

**دوبارہ نہ ہو:** Version اب **0.12.0 · Mocha `#6B4F3A`** ہے۔


<a id="decision-d-058"></a>

### D-58 — تصاویر اور کیمرہ: نقل، چھپانا، مٹانا کبھی نہیں (F-41)

**فیصلہ (22 اکتوبر 2026، v0.13.0 Deep Sea):** دوا، گاہک اور سپلائر — تینوں کی تصویریں، اور کیمرے سے
تصویر۔ ہر صفحے پر **"Photos…"** بٹن ہے (دوا کے کارڈ میں Save کے نیچے، گاہک کے کارڈ میں Edit کے نیچے،
سپلائر کے صفحے پر Pay کے ساتھ)۔

| بات | فیصلہ |
|---|---|
| فائل کہاں رہتی ہے | `C:\ProgramData\Area11\photos` — ڈیٹابیس میں **صرف نام** (قاعدہ U-19) |
| اصل تصویر کا کیا ہوتا ہے | **کاپی** ہوتی ہے، منتقل نہیں — مالک کی موبائل/فوٹو والی فائل اپنی جگہ رہتی ہے |
| کون سی فائل قبول | `jpg`, `jpeg`, `png`, `bmp`, `gif` |
| کتنی بڑی | زیادہ سے زیادہ **12 MB**؛ خالی فائل، غلط قسم یا حد سے بڑی فائل **کاپی سے پہلے** مسترد |
| ایک ریکارڈ پر کتنی | زیادہ سے زیادہ **6** (مالک نے 2–3 کہا تھا؛ 6 گنجائش ہے، فہرست پھر بھی چھوٹی رہتی ہے) |
| غلط تصویر | **"ہٹا دیں"** — یعنی `active = 0` (مائیگریشن **021**)؛ نہ فائل جاتی ہے، نہ قطار، نہ نام |
| واپس لانا | **"دکھائیں"** — وہی قطار، وہی فائل |
| بلیک باکس | `photo_add`, `photo_hide`, `photo_restore` — کون، کب، کون سی فائل |

- **کیمرہ Windows Camera ایپ سے:** گیلری کا "Take a photo" بٹن ونڈوز کی **Camera** ایپ کھولتا ہے (اگر
  نصب ہو)، اور پھر "Add a photo" سے وہ فائل منتخب کرنی ہوتی ہے جو کیمرے نے محفوظ کی۔ **وجہ:** پروگرام کے
  اندر براہِ راست پیش نظارہ (live preview) کے لیے ونڈوز کا ایک الگ رن ٹائم کمپوننٹ چاہیے جو مالک کے
  کمپیوٹر پر بنا اور جانچا نہیں جا سکتا؛ دکان میں چلنے والا کیمرہ، صرف بہتر دکھنے والے کیمرے سے بہتر ہے۔
- **اجازت ریکارڈ کے ساتھ چلتی ہے:** دوا کی تصویر `products`، سپلائر کی `suppliers`، گاہک کی `customers`
  کی اجازت سے۔ کیشیئر گاہک کی تصویر دیکھ سکتا ہے (کھاتہ اُس کا کام ہے)، اسٹاک کی نہیں۔
- **ریکارڈ موجود ہو تو ہی تصویر:** جو دوا/گاہک/سپلائر فہرست میں نہیں یا غیر فعال ہے، اُس پر تصویر نہیں لگتی۔

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **گاہک کی تصویر میں اُس کا چہرہ یا شناختی کارڈ ہو سکتا ہے۔** فائل اِسی کمپیوٹر پر رہتی ہے اور بیک اپ
   (F-36) میں شامل ہو جاتی ہے — بیک اپ کی زپ کسی اجنبی کو نہ دیں۔
2. **کوئی شخص فائل ہاتھ سے مٹا دے تو قطار رہ جاتی ہے** اور گیلری اُس پر "missing" کہتی ہے۔ پروگرام خود
   کبھی نہیں مٹاتا (D-00b)، مگر ونڈوز کے اندر کوئی بھی فائل مٹا سکتا ہے۔
3. **کیمرہ دو قدم ہے** (کیمرہ ایپ → Add a photo)، اور اُس کے لیے ونڈوز 10 کی **Camera** ایپ درکار ہے۔
   ایک ہی بٹن سے تصویر نہیں آتی۔
4. **12 MB کی حد سے بڑی تصویر مسترد ہوتی ہے** — موبائل کی بہت بڑی تصویر چھوٹی کرنی پڑے گی۔
5. **تصویر میں تلاش نہیں** — کیپشن/ٹیگ نہیں؛ فی الحال صرف گیلری میں دیکھی، کھولی یا پرنٹ کی جا سکتی ہے۔
6. **ایک ریکارڈ پر چھ سے زیادہ نہیں** — زیادہ چاہیں تو یہ نیا فیصلہ ہوگا (اور فہرست کا مقصد ہاتھ سے نکل
   جائے گا)۔

**دوبارہ نہ ہو:** Version اب **0.13.0 · Deep Sea `#0C4A6E`** ہے (پچھلا Mocha `#6B4F3A`)۔


<a id="decision-d-100"></a>

### D-100 — **ہر خانے کا لازمی/اختیاری مالک کا اختیار + staged تصویر + مشترکہ drafts** (10 نومبر 2026)

1. **اختیار مالک کا:** تصویر ہو یا کوئی بھی خانہ، لازمی/اختیاری Settings سے مالک طے کرے گا۔ v0.43.0 کی "تصویر کبھی لازمی نہیں" پابندی مالک کی وضاحت پر واپس لی گئی۔
2. **Staged تصویر:** لازمی تصویر رکاوٹ نہ بنے — نئے ریکارڈ کے فارم میں تصویر چننے کا بٹن؛ save پر ریکارڈ + تصویر ایک transaction میں، ناکامی پر دونوں واپس (نقل فائل سمیت)۔
3. **نام ہمیشہ لازمی:** گاہک/سپلائر/دوا کا نام toggle نہیں ہوگا — خالی نام بل، کھاتہ اور تلاش توڑ دیتا ہے (ایجنٹ کے مشورے پر مالک کا فیصلہ)۔
4. **Drafts مشترکہ:** Portion 5 کے drafts ہر مجاز شخص کھول کر مکمل کر سکے گا۔
5. **سپلائر-edit نہیں:** سپلائر میں ترمیم کی سہولت نہیں چاہیے؛ الگ portion نہیں بنے گا۔
6. **نیا Portion 18:** بل/خرید/اخراجات پر بھی اپنے خانے — بڑا کام، الگ portion، Portion 6 کے بعد۔

<a id="decision-d-099"></a>

### D-99 — **نئے master checklist کے چار فیصلے اور صرف Phase 1 کی اجازت** (1 نومبر 2026)

مالک نے نئے master checklist کے Urdu MCQs میں **Q1=A، Q2=C، Q3=A، Q4=C** منتخب کیے اور **APPROVE**
لکھ کر صرف **schema-first Phase 1** کی اجازت دی۔ یہ پرانے D-96/D-97/D-98 redesign phases سے الگ سات
مرحلوں والا plan ہے؛ کسی پرانی phase completion کو نئی approval نہیں سمجھنا۔

1. **Q1=A — Draft-only:** critical field خالی ہو تو incomplete Sale/Purchase صرف local draft محفوظ ہو۔
   وہ final-post، invoice، stock movement، payment، balance یا report نہیں بن سکتا۔ Owner Override میں
   critical safe-required field کو optional کرنے سے پہلے واضح risk warning اور explicit named confirmation
   لازم ہے۔ Phase 1 میں schema/typed contracts ہیں؛ بعد کی form/posting UI الگ approval چاہے گی۔
2. **Q2=C — Suppliers:** product کا ایک preferred supplier اور genuine purchase lines سے آنے والے تمام
   historical suppliers ایک directory میں ہوں۔ Preferred کے بغیر خرید history سے preferred تخمینہ نہیں لگایا
   جائے گا، اور ایک supplier کو منتخب کرنا باقی history نہیں مٹائے گا۔
3. **Q3=A — Profit definition:** sale − cost-at-sale − applicable discounts/returns، بغیر expenses allocate
   کیے۔ Phase 1 صرف visibility setting کا contract رکھتا ہے؛ نیا profit display/report ابھی نہیں بنا، اور
   existing cost snapshots مٹانے یا profit permission بچانے کا rule نہیں بدلا۔
4. **Q4=C — Sync:** manual اور automatic دونوں configurable منظور ہیں۔ Phase 1 میں format-3 dependency
   metadata/parent ordering اور setting contracts ہیں؛ automatic default OFF ہے اور scheduler/background UI
   ابھی نہیں بنا۔

**Phase 1 کا دائرہ:** native/custom field-definition contracts، local drafts، managed generic
formulas/brands، preferred+historical supplier links، later-phase print/profit/sync settings، opening/closing
Cash Drawer discrepancy records، cloud dependency order، اور **صرف marker والی isolated test copy** کا
schema rebuild جس سے پہلے automatic technical snapshot ہو۔ Demo/testing میں test data reset قابلِ قبول ہے،
مگر D-77 کا fake demo shop واپس نہیں آئے گا: کوئی invented bill، purchase، payment یا stock row نہیں۔
Genuine books میں صرف genuine transactions، اور destructive/fault tests صرف isolated copies میں۔

**ابھی غیر منظور Phases 2–7:** (2) header/navigation/product workspace، (3) central dynamic field
governance + expiry picker، (4) catalog/packaging/salts/brands/suppliers/tokenized search، (5) native
WhatsApp + prepared PDF + universal/bulk printing، (6) product/customer history + profit + Cash Drawer
details، (7) hybrid sync hardening/final baseline/full regression۔ ان میں سے کوئی بھی Phase 1 approval سے
خودکار منظور نہیں۔

**نفاذ اور evidence boundary:** v0.39.0 Tourmaline میں migration 030، پانچ نئی application tables، تین
nullable product links، supplier view، typed models، 130 settings defaults، format 3، اور unconnected
isolated-test service لکھی گئی ہے۔ **918 written cases in 71 files، 57/57 static checks (real C#
grammar/members)، 30 migrations → 42 application tables + ledger + 2 views، اور 17/17 raw SQLite rehearsal
groups** ہیں۔ .NET SDK/WPF runtime یہاں نہیں، اس لیے Windows build، **`ALL GREEN - 918 of 918`**، real
Supabase اور owner physical verification ابھی باقی ہیں؛ Cobalt 900/900 کو Tourmaline evidence نہیں لکھنا۔

<a id="decision-d-098"></a>

### D-98 — **Phase 3 packaging/variants/search کی اجازت اور پہلا محدود slice** (29 اکتوبر 2026)

مالک نے **“Phase 3 کر لو”** کہہ کر D-96 کی ترتیب کے تیسرے مرحلے کی اجازت دی۔ Actual-code review میں معلوم ہوا
کہ `products.pack_size_label` پہلے سے schema، model، create/update اور import/export میں موجود ہے، مگر Desktop
میں نظر نہیں آتا اور product discovery میں شامل نہیں۔ اس لیے پہلا slice نیا variant/stock نظام بنانے کے بجائے اسی
موجودہ field کو مکمل استعمال کرتا ہے۔

1. **Products** میں pack size / variant label load، edit، reset اور list column کے ساتھ آئے گا؛ create/update پر
   whitespace normal ہوگی، multiline/control اور 100 characters سے بڑا text مسترد ہوگا۔
2. **Products، Counter اور Purchase** میں pack/variant label سے تلاش ہوگی؛ `50ml` اور `50 mL` ایک search key
   بناتے ہیں۔ Existing name/generic/barcode/strength search کے ساتھ brand، room، category/company اور base-unit
   metadata بھی discovery میں ہے۔ Counter کے تمام active extra pack barcodes محفوظ ہیں، fuzzy fallback الگ اور
   واضح رہے گا۔
3. **Purchase picker** میں strength + pack text نظر آئے گا تاکہ ایک جیسے نام والی variants الگ منتخب ہوں۔ D-95 کے
   مطابق 10/50/100 mL variants separate products رہیں گے؛ strength descriptive ہے، stock managed base units میں
   ہے، اور product IDs نہیں ملائے جائیں گے۔
4. Box/strip/base conversion، pack-specific barcode rules، batches، quantities، prices، payments، documents،
   historical rows، financial rules اور Phase-2 custom-field governance نہیں بدلیں گے۔ اس slice میں کوئی migration
   یا replacement variant table نہیں۔
5. **Phase 4 histories/profit اور بعد کے phases اس اجازت میں شامل نہیں۔** Cobalt کے Core/Tests کا
   **`ALL GREEN - 900 of 900`** 29 اکتوبر کو مل چکا؛ Desktop/WPF build/launch اور `PHYSICAL-TESTING.md` کا PT-10 genuine walk-through الگ باقی ہے۔

**نفاذ اور evidence boundary:** v0.38.0 Cobalt میں 8 نئے focused regressions کے ساتھ inventory **900 cases in 70
files**، local static gate **55/55** اور actual ProductService search SQL کا targeted **7/7 SQLite development probe**
ہے۔ بعد میں مالک کے Windows output نے **900 passed / 0 failed / 0 skipped / 900 total، 1 منٹ 4 سیکنڈ** اور
**`ALL GREEN - 900 of 900`** ثابت کیا۔ یہ Cobalt کے `Area11.Core` / `Area11.Tests` کا Windows xUnit PASS ہے؛ supplied log `Area11.Desktop` / WPF build یا launch ثابت نہیں کرتا، اور PT-10 WPF/genuine physical PASS بھی نہیں۔
Zircon 883/883 اور Aurora کے سابقہ records الگ محفوظ ہیں۔

<a id="decision-d-097"></a>

### D-97 — **Zircon automated verification اور Phase 2 field governance/schema کی اجازت** (29 اکتوبر 2026)

مالک نے Zircon کا Windows test output بھیجا: **Failed 0، Passed 883، Skipped 0، Total 883، مدت 1 منٹ 10 سیکنڈ**
اور runner نے **`ALL GREEN - 883 of 883 cases passed, failed: 0`** دیا۔ یہ Spruce کا historical نتیجہ نہیں،
Zircon v0.36.0 کا automated ثبوت ہے؛ PT-08 کی WPF/navigation physical verification اس سے الگ رہے گی۔

اس کے بعد مالک نے **“phase 2 start now”** کہہ کر اگلے مرحلے کی اجازت دی۔ Phase 2 کا کام central field
governance/schema پر ہے: stable field identity، ایک centralized definition/value policy، محفوظ append-only
schema migration اور Own fields کی واضح guidance۔ Packaging/variants/purchasing/search، histories/profit،
Print/WhatsApp اور offline-first sync اگلے phases ہیں اور اس اجازت میں شامل نہیں۔

**نفاذ اور evidence boundary:** v0.37.0 Aurora میں migration 029، rename-safe `entity.custom.id` keys، optional
one-line help اور 9 نئے regressions شامل ہیں؛ inventory **892 cases in 69 files** اور local static gate **54/54** ہے۔
یہ written/static evidence ہے، Aurora کا Windows build/xUnit یا physical PASS نہیں۔ Custom values، historical
documents، stock quantities، prices، payment rules اور existing permissions نہیں بدلے۔

<a id="decision-d-096"></a>

### D-96 — **Global shell اور navigation: صرف Phase 1 کی اجازت** (29 اکتوبر 2026)

مالک نے موجودہ .NET 10 WPF ایپ میں **Phase 1 global shell/navigation** کی اجازت دی ہے؛ بعد کے phases ابھی
منظور نہیں۔ یہ فیصلہ layout اور رسائی کے لیے ہے، مالیاتی یا stock rules بدلنے کے لیے نہیں۔

1. اوپر expanded dark header میں product title صرف **Area11** ہوگا؛ shop name header میں نہیں، وہ receipt/settings
   کا اپنا data رہے گا۔ Login اور window title بھی Area11 رہیں گے۔
2. Primary modules clickable ہوں گے، active module کے pages contextual row میں ہوں گے، اور Settings کے چھ sections
   header controls ہوں گے۔ Settings کے دوران System کے عام pages بھی دستیاب رہیں گے تاکہ کوئی route پھنس نہ جائے۔
   بائیں sidebar اور اس کے folding controls ہٹائے جا رہے ہیں۔
3. Alert bell تقریباً **44×44** ہوگا، لیکن موجودہ count، red/yellow/green severity، tooltip اور Alerts page behavior
   برقرار رہے گا۔ Products کے لیے compact searchable/dropdown category/folder picker ہوگا؛ یہ product editor کے
   category field سے الگ filter ہے۔
4. Permissions، owner-only routes، stable page routes، user settings/sign-out، session warning، fault banner،
   empty-page hints اور POS کے موجودہ steps محفوظ رہیں گے۔ Financial، stock، schema، printing، WhatsApp اور sync
   logic میں تبدیلی نہیں۔
5. ترتیب صرف **Phase 1 shell → Phase 2 field governance/schema → Phase 3 packaging/search → Phase 4 histories/profit
   → Phase 5 Print/WhatsApp → Phase 6 offline-first sync** ہے؛ ہر اگلے phase کے لیے owner review لازم ہے۔

**Evidence boundary:** Zircon source پر 53/53 static checks پاس ہیں؛ یہ compilation یا physical WPF proof نہیں۔
مالک کے Windows پر build، **883/883** xUnit اور `PHYSICAL-TESTING.md` کا PT-08 walk-through باقی ہے۔ Spruce
`94723e5` کا 883/883 نتیجہ تاریخی proof ہے، Zircon پر منتقل نہیں کیا گیا۔

<a id="decision-d-095"></a>

### D-95 — **Physical-testing میں catalog، units، navigation، photos اور counter کے فیصلے** (27 اکتوبر 2026)

مالک نے **“fix the things”** کہہ کر درج شدہ اصلاحات کی اجازت دی۔ الگ سوالوں کے جوابات میں یہ واضح فیصلے کیے:

1. **CAT-01:** ہر medicine کی ایک **primary category** ہوگی؛ financial sales/profit totals صرف اسی سے ایک بار
   بنیں گے۔ اضافی categories **filter-only tags** ہیں، وہ sale، stock یا profit کو double-count نہیں کرتیں۔
2. **NAV-01:** company/category links اور Dashboard کے cards صرف numbers نہیں رہیں گے؛ click پر متعلقہ
   filtered product، bill، report، credit یا payable detail کھلے گی۔ Dashboard کے today cards today range پر جائیں گے۔
3. **UNIT-01:** units کی managed، editable، case-insensitive canonical list ہوگی۔ **ایک box میں 10 injections،
   ہر injection 50 mL** کا مطلب stock میں **10 injection units** ہے، 500 mL stock نہیں۔ mL الگ descriptive
   strength ہے؛ 10/50/100 mL variants الگ products رہیں گی۔ Injection جیسے whole-only units میں fractional
   stock/sale نہیں ہوگی۔ یہ quantity rule unit کے نام پر نہیں بلکہ managed row کے flag پر ہے، تاکہ rename کے
   بعد بھی safeguard نہ ٹوٹے؛ تاریخی `REAL` quantities اور documents نہیں بدلتے۔
4. **PHOTO-01:** Products اور Counter میں thumbnails ہوں گی؛ photo نہ ہو یا file missing ہو تو واضح placeholder
   ہوگا اور search/sale رکے گا نہیں۔ موجودہ gallery، put-away history اور backup photo rules برقرار رہیں گے۔
5. **SHIFT-01:** اگلے galla کا opening cash پچھلے counted closing cash سے پیش فرض ہوگا۔ Opening/closing میں
   **Rs 1 بھی فرق** ہو تو reason لازم اور red financial alert ہوگا۔ Bell میں red = financial، yellow = medium
   warning، green = ordinary reminder (مثلاً nearing expiry) ہوگا۔
6. **PRICE-01/SALE-01:** explicit discount % full retail/selling-price total پر ہے؛ special rate کے ساتھ
   stacking نہیں۔ بغیر discount کے applicable VIP/Doctor rate پر Yes/OK ہی special rate لگائے گا، **No = normal
   retail**۔ Special rates adjustable guidance ہیں، mandatory default نہیں۔ Successful sale کے بعد optional
   واضح Done/checkmark، invoice/change اور quick continuation card ہوگا؛ cost، role اور integer-paisa safeguards
   برقرار رہیں گے۔

یہ فیصلے source میں لکھے جا چکے ہیں اور **Windows build/883-case xUnit `94723e5` پر PASS** ہے؛ **WPF اور genuine physical verification الگ باقی ہیں**۔ PT02-POS-01 کے blank/dashes مسئلے کو reproduction کے بغیر fix یا reject نہیں لکھا جائے گا۔
Feature board کو شواہد کے بغیر نہیں بدلا گیا: **52 done / 5 partial / 0 unstarted**۔

<a id="decision-d-094"></a>

### D-94 — **حقیقی Excel workbook، مگر کوئی نیا package نہیں** (T-10 / D-53 کی تکمیل)

T-05 کے بعد مالک کے `next` پر T-10 کا actual-code دوبارہ جائزہ لیا گیا۔ صرف `.xlsx` writer غائب نہیں تھا:
Master Spec §24.2 کا **آٹھ شیٹ all-data workbook اور before → after bulk update** بھی غائب تھا۔

**اب کا فیصلہ/نفاذ:**

1. D-53 کا package سے بچنے والا مقصد برقرار ہے، مگر اس کا «صرف CSV» نتیجہ نئے workbook workflows کے لیے
   superseded ہے۔ .NET کے اپنے ZIP/XML ذرائع سے حقیقی Open XML `.xlsx` پڑھنا/لکھنا؛ کوئی NuGet spreadsheet
   package، Excel interop یا migration نہیں۔
2. Blank template میں Products، Customers، Suppliers اور Instructions؛ Download your data میں آٹھ
   مقررہ sheets۔ موجودہ duplicate skip، opening batches/expiry اور opening balances برقرار؛ CSV بھی رہے گا۔
3. Bulk update میں ہر تبدیلی پہلے نظر آئے، خالی cell = کوئی تبدیلی نہیں، `__CLEAR__` = جان بوجھ کر صاف۔
   Stock، balances، protected links، secrets اور counters فائل سے نہیں بدلتے۔ Settings الگ tick اور JSON type
   preservation کے ساتھ۔ Apply سے پہلے stale/current values اور cross-record rules دوبارہ جانچ، پھر ایک
   audited transaction؛ repeated upload پر 0 changes۔
4. اس کام کے لیے stock/money یا PR cancellation rules نہیں بدلے۔ Universal financial Undo شامل نہیں۔
5. یہ written implementation ہے، live proof نہیں۔ T-10 تب تک 🟡 رہے گا جب تک مالک کے Windows پر
   **`ALL GREEN - 851 of 851`** اور اصل Excel میں open/edit/preview/apply/re-import مکمل نہ ہو۔

ورژن **v0.35.14 Paprika `#842E1B`**۔ 14 نئے facts؛ 49 static checks اور 5/5 guard injection/restoration
نتائج۔ اس sandbox میں .NET SDK یا Excel نہیں، اس لیے compilation/xUnit/Excel interop کا دعویٰ نہیں۔

**تصدیقی تکمیل — v0.35.15 Quasar:** Paprika درست commit پر compile اور open ہوا، مگر حقیقی نتیجہ
**837/851 اور 14 failures** رہا؛ اسے green نہیں لکھا گیا۔ Products/Reorder اور Urdu audit کی ظاہر شدہ
خرابیوں کی repair کے ساتھ دو نئے regression facts ہیں؛ Quasar کا 853-case ہدف یہاں run نہیں ہوا۔
بعد کے Glaucous میں وہ cases شامل ہیں اور موجودہ ہدف **`ALL GREEN - 860 of 860`** ہے۔
PR stock/payment rules اور D-94 کا workbook behavior نہیں بدلا۔ صرف چار failure names دستیاب ہیں؛ مکمل
`test.log` اور اصل Excel walk-through ابھی لازم ہیں، اس لیے T-10 🟡 ہی رہے گا۔

<a id="decision-d-093"></a>

### D-93 — **Negative stock کا خاتمہ: نیا کام صفر سے نیچے نہیں** (completion plan)

**فیصلہ (25 اکتوبر 2026):** مکمل source audit کے بعد app-completion plan پر بات ہوئی۔ آپ نے negative stock کے تین
ممکنہ راستوں میں سے **«مکمل ختم کریں — تجویز کردہ»** منتخب کیا۔ یہ فیصلہ آئندہ transactions کے لیے پرانے
U-25/U-30 اصول کو بدل دیتا ہے؛ پرانے اصول تاریخی record کے طور پر اپنے مقام پر رہیں گے۔

| بات | نیا فیصلہ |
|---|---|
| نئے transactions | کوئی sale یا stock کم کرنے والا operation موجودہ stock کو صفر سے نیچے نہیں لے جا سکتا |
| اطلاق کا دائرہ | صرف sale نہیں: stock adjustment/write-off، goods drawing، supplier return، provisional-return cancellation اور ہر نیا stock-decrement path |
| پرانی negative quantities | پہلے read-only reconciliation report، پھر physical count اور audited correction؛ migration میں خاموشی سے صفر کرنا ممنوع |
| پرانے business records | تاریخی sale، return، receipt اور report حذف یا دوبارہ لکھنا نہیں؛ ان کے حساب درست رہنے چاہیئں |
| Setting / exception | retirement مکمل ہونے پر negative-stock checkbox نئے کام میں bypass نہیں ہوگا؛ owner-only exception منتخب نہیں کیا گیا |
| ناکام operation | خاموش success نہیں؛ دستیاب quantity کی واضح خبر اور فارم/کارٹ محفوظ رہے |

**ترتیب:** پہلے موجودہ Windows build/test baseline، پھر backup/migration safety، پھر ایک مرکزی stock policy اور
تمام decrement paths پر enforcement۔ Negative-stock کے حساب والی پرانی defects کو صرف checkbox بند کر کے
حل نہ سمجھا جائے گا؛ historical reads، returns اور reports کے tests بھی لازم ہیں۔

**موجودہ حالت (26 اکتوبر 2026 — v0.35.9 Onyx `#2F3640`):** D-93 کا implementation مکمل ہے۔
`StockPolicy` اب sale، write-off/count-short، owner goods drawing، supplier return اور PR cancellation —
پانچوں ordinary decrement routes — میں selected batch اور active product total کو ایک ہی immediate
transaction میں conditional atomic `UPDATE` سے محفوظ کرتا ہے۔ Legacy `stock.allowNegative` row پڑھی جا
سکتی ہے مگر کوئی production rule اُسے استعمال نہیں کرتا؛ checkbox اور owner bypass دونوں نہیں ہیں۔

Sale میں repeated products اور shared FEFO batches کی cumulative reservation invoice number لینے سے
پہلے ہوتی ہے۔ Available-versus-requested خبر کے ساتھ ناکامی ہو تو cart/form برقرار رہتا ہے اور stock،
مالیات، audit اور document number سب rollback ہوتے ہیں۔ Exact zero درست ہے، fractional `REAL` quantities
بھی۔ PR cancellation صرف اُسی batch سے stock نکالتی ہے؛ کوئی payment، drawer inflow، منفی refund/cost
cancellation row یا automatic repayment نہیں بنتی۔

کوئی نئی migration نہیں: پرانی negative batch کو صفر نہیں کیا گیا۔ Catalog، Stock minus، تاریخی sale/return
اور reports پڑھے جا سکتے ہیں، اور historical return stock بڑھا سکتی ہے۔ Reconciliation پہلے read-only
report، پھر owner-only physical stock-take ہے جس میں finite، non-negative count اور audited adjustment
ہوتا ہے۔ **814 written cases، 45 static checks، 7/7 SQLite rehearsal groups اور 500 guarded attempts**
کامیاب ہیں۔ یہاں .NET SDK نہیں، اس لیے Windows build اور xUnit ابھی مالک چلائیں گے؛ مطلوبہ نتیجہ
`ALL GREEN - 814 of 814` ہے۔ Cloud postponed ہے اور اگلے code stage کے لیے دوبارہ `next` لازم ہوگا۔

<a id="decision-d-092"></a>

### D-92 — **ایک وقت پوری دکان کا، ایک سیشن جو خود بند ہو، اور گلا بند ہو تو بل نہیں** (v0.35.0)

**درخواست (24 اکتوبر 2026):** آپ نے تین باتیں کہیں، اور تینوں ایک ہی بات سے نکلتی ہیں — **ایک کاؤنٹر جس کا کوئی
مالک نہ ہو**۔ (الف) **وقت ایک ہو، پوری دکان کا** — انٹرنیٹ ہو تو **آن لائن** سے لیا جائے، نہ ہو تو کمپیوٹر کی گھڑی سے؛
اور جب انٹرنیٹ آ جائے تو **فوراً** sync ہو۔ (ب) **سائن آؤٹ خود ہو**، اور وقت **سیٹنگز** میں چنا جائے (ایک گھنٹہ، دو،
چار، چھ، ایک دن…) مگر **12 گھنٹے ہر صورت میں آخری حد** ہو — اُس کے بعد سب بند، تاکہ اگلا شخص سائن اِن کرے اور
**گلا دوبارہ کھولے**۔ (ج) **گلا بند ہو تو کام نہ ہو** — بل ناممکن، اور **سیل کے اسی صفحے پر** سائن اِن / گلا کھولنے
کا راستہ ہو۔

**۱ — وقت (F-57):** `TimeSource` ایک ہی تصحیح رکھتا ہے: `Offset = آن لائن وقت − کمپیوٹر کا وقت`۔ `Clock.Now()` — وہ
واحد دروازہ جس سے ڈیٹا بیس کی **ہر** مہر گزرتی ہے (بل، آڈٹ، شفٹ، بیک اپ کا نام) — اب اُسی تصحیح کے ساتھ وقت دیتا ہے۔
یعنی ایک سو سے زیادہ جگہیں خود بخود سیدھی ہو گئیں، کسی سروس کو انٹرنیٹ کا پتہ بھی نہیں چلا۔ پوچھنے کا طریقہ:
UDP، تین سرور باری باری (`time.windows.com`، `pool.ntp.org`، `time.google.com`)، ہر ایک کے لیے **ڈیڑھ سیکنڈ**،
**پہلی ونڈو سے پہلے پس منظر میں** — یعنی دکان کبھی جواب کا انتظار نہیں کرتی۔ جواب نہ ملے تو **کمپیوٹر کی گھڑی**،
اور سوال **ہر 20 منٹ بعد** دوبارہ — لائن دوپہر کو آ جائے تو دوپہر ہی سے سرور کا وقت لگنا شروع ہو جاتا ہے، پروگرام
دوبارہ کھولنے کی ضرورت نہیں۔ **دو دن سے زیادہ کا فرق مسترد** ہوتا ہے: 1980 کا جواب drift نہیں، غلط جواب ہے، اور
ایک غلط سرور پوری دکان کے بل نہیں ہلا سکتا۔ سیٹنگز → دکان پر لکھا آتا ہے کہ وقت کہاں سے آیا اور دونوں گھڑیوں میں
کتنا فرق تھا۔

**۲ — سیشن (F-58):** سیٹنگز میں چھ انتخاب: **1، 2، 4، 6، 12 گھنٹے، یا "کبھی نہیں — صرف 12 گھنٹے کی حد"**۔
اصل میں **دو گھڑیاں** ہیں: **بیکاری** (کاؤنٹر کو کوئی چھوئے نہیں) اور **12 گھنٹے کی چھت** جو **سیٹنگ نہیں** — کیونکہ
جس صورت سے یہ بچاتی ہے وہی یہ ہے کہ مالک اپنی سیٹنگ بھول جائے۔ فریم میں ایک ٹائمر **ہر 30 سیکنڈ** دونوں پڑھتا ہے؛
**ہر کلک اور ہر کی پریس** بیکاری کی گھڑی آگے کرتا ہے (چھت کو نہیں)؛ آخری **15 منٹ** ٹاپ بار پر لکھے آتے ہیں اور
**بتاتے ہیں کون سی گھڑی بجے گی** — «screen چھوئیں تو رکتا ہے» یا «12 گھنٹے کی حد چھونے سے نہیں رکتی»۔ وقت پورا ہو تو
سب کچھ ویسے ہی بند ہوتا ہے جیسے سائن آؤٹ: فریم بند، اور سامنے صرف **سائن اِن ونڈو**۔

**۳ — گلا (F-59):** اصول **دو دروازوں** پر لگا ہے۔ (الف) `SaleService.Create` خود انکار کرتا ہے اگر کوئی شفٹ کھلی
نہ ہو — یعنی کوئی صفحہ، اور آئندہ کوئی نیا صفحہ بھی، ڈیٹا بیس میں بل نہیں لکھ سکتا۔ (ب) کاؤنٹر پر صفحے کے
**اوپر** ایک کارڈ آتا ہے (کارٹ پیچھے محفوظ رہتا ہے، اُڑتا نہیں) جس پر ایک ہی بٹن ہے: **«Open a galla now»**، جو
سیدھا شفٹ (گلا) صفحے پر لے جاتا ہے — آپ نے کہا تھا راستہ **اُسی سکرین** پر ہو۔

**ایک مشکل جگہ، اور اُس کا فیصلہ:** بھولا ہوا سیشن گلا **کھلا چھوڑ** جاتا ہے۔ پروگرام اُسے **خود بند نہیں کرتا** —
کیونکہ گلا بند کرنے کا مطلب ہے **نقد گننا**، اور گنتی ہاتھ کا کام ہے، پروگرام کا اندازہ نہیں۔ اگر پروگرام خود
کوئی رقم لکھ دیتا تو دن کا حساب ہمیشہ کے لیے خراب ہو جاتا (اور فرق چوری جیسا لگتا)۔ اِس لیے: ایک **نوٹ** لکھا جاتا ہے
(`SessionHandover`)، کاؤنٹر **بند** رہتا ہے، اور شفٹ صفحہ صاف کہتا ہے کہ **کتنے بجے کس نے گلا کھلا چھوڑا** اور کیا
کرنا ہے (نقد گن کر وہ گلا بند کریں، پھر اپنا کھولیں)۔ گلا بند/کھلنے یا حوالے ہونے پر نوٹ خود مٹ جاتا ہے۔

**ثبوت:** **19 نئے ٹیسٹ** (کل **769 کیس، 62 فائلیں**) — `SessionTests` (11) اور `TimeSourceTests` (8)؛ **نیا گیٹ #44**
جو ہر مشین پر تینوں اصولوں کی **شکل** جانچتا ہے (گھڑی کا `DateTime.Now` پر واپس نہ جانا، 12 گھنٹے کی چھت کا
سیٹنگ نہ بننا، بغیر گلا بل کا نہ لکھا جانا)۔ **44 چیک۔** Suit کا ہر بل اب اسی دروازے سے گزرتا ہے
(`TestData.EnsureDrawerOpen`)۔

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **یہ ابھی آپ کے کمپیوٹر پر نہیں چلا۔** یہاں .NET نہیں، اِس لیے 769 کیس اور آپ کی اگلی دوڑ ہی ثبوت ہیں۔
2. **آن لائن وقت صرف اُس وقت بدلتا ہے جب سرور جواب دے۔** اگر آپ کے روٹر میں NTP (پورٹ 123) بند ہو تو پروگرام
   خاموشی سے کمپیوٹر کی گھڑی پر چلتا رہے گا — سیٹنگز کے الفاظ («No time server answered…») ہی اُس کی خبر ہیں۔
3. **وقت بدلنے سے پرانے بل نہیں بدلتے۔** جو بل پہلے کمپیوٹر کی گھڑی سے لکھے گئے، وہ ویسے ہی رہیں گے؛ sync صرف
   اُس لمحے کے بعد کی مہروں پر اثر ڈالتا ہے (ورنہ ریکارڈ جھوٹا ہو جاتا)۔
4. **12 گھنٹے کی حد کاؤنٹر کے بیچ میں بھی بند کر سکتی ہے۔** اگر کوئی شخص 12 گھنٹے مسلسل بیٹھا ہو تو سیشن ختم ہو جائے گا؛
   کارٹ محفوظ رہتا ہے مگر اُسے دوبارہ کھولنا پڑے گا۔ یہ جان بوجھ کر ہے — ڈیڑھ دن تک ایک ہی نام سے بل نہیں بنیں گے۔
5. **گلا خود بند نہ ہونے کا مطلب یہ ہے کہ بھولا ہوا گلا کھلا رہتا ہے** جب تک کوئی انسان نقد گن کر بند نہ کرے۔
   جب تک وہ نہ ہو، **کوئی بل نہیں بن سکتا** — یعنی اگلی صبح پہلا کام گلا گننا ہوگا۔ یہی آپ کا اصول ہے، مگر مہنگا
   بھی ہے: بھولے ہوئے گلا کی صبح کاؤنٹر کھڑا رہے گا۔
6. **اگر آپ کا کمپیوٹر گھڑی کافی آگے/پیچھے کر دے** (دو دن سے کم) تو sync کا فرق اُسے درست کر دے گا، مگر sync سے
   **پہلے** بنے بل اُس پرانی گھڑی کے ساتھ رہیں گے۔

**دوبارہ نہ ہو:** Version اب **0.35.2 · Tarragon `#5A6B3B`** ہے (پچھلے Ultramarine `#3F00A0`، Raspberry `#B3446C` اور Smalt `#003399`) — سفید پر **5.8:1**، اور
پہلے استعمال شدہ قریب ترین رنگ `#57534E` سے **30.8** دور؛ گہرا `#3C4726` **9.9:1**، نرم `#ECF1CE` جس پر برانڈ متن **5.0:1**۔
**نام دہرایا نہیں جائے گا:** Ultramarine پہلے بھی استعمال ہو چکا تھا — آئندہ ایسا نہیں ہوگا۔

<a id="decision-d-091"></a>

### D-91 — **ایک پرنٹ شدہ ٹک لسٹ، جو خود بورڈ سے بنتی ہے** (v0.34.0 کے ساتھ — پروگرام کا کوڈ نہیں بدلا)

**درخواست (24 اکتوبر 2026):** مالک نے کہا: «ٹک مارک کا سسٹم بنا دو… چیٹ میں بتاتے ہو تو کسی فائل میں بھی بتا دو…
اگر ایک پرنٹڈ صفحے میں دس فیچر ہیں تو اُن کے نیچے اُن کی سب کیٹگریز بھی لکھو… جو مکمل ہو گیا اُس کے آگے نشان،
جو جاری ہے اُس کے آگے سرکل، اور جو ہاتھ نہیں لگا اُس کے آگے کراس۔»

**جو بنا:** دو فائلیں، ایک ہی مواد:
`docs/CHECKLIST-URDU.md` (ریپو میں پڑھنے کے لیے) اور `docs/CHECKLIST-URDU.html`
(**A4 پرنٹ** کے لیے؛ ہر سطر کے آگے ایک خالی خانہ ☐ جو مالک قلم سے بھرے)۔
`PRINT-CHECKLIST.cmd` ڈبل کلک کرنے پر HTML براؤزر میں کھلتی ہے اور Ctrl+P سے پرنٹ ہوتی ہے۔

**نشانے:** ✅ مکمل · 🟡 جاری (کوڈ مکمل، دکان میں ایک عمل باقی) · ❌ شروع نہیں · ☐ = مالک کا اپنا نشان۔
فہرست چار حصوں میں ہے (فیز 1 تا 4)، ہر حصے میں اُس کے فیچر، ہر حصے کے نیچے **«دکان میں کیسے دیکھیں»** کے
چار قدم، اور جہاں کچھ باقی ہے وہاں اُس کی ایک سطر۔ آخر میں وہ تین چیزیں جو فیچر نہیں مگر آزمائی نہیں گئیں
(انسٹالر، صفحات کا ہاتھ سے چلنا، دوسرا کاؤنٹر)۔

**یہ فائل ہاتھ سے نہیں لکھی جاتی۔** `tools/make_checklist.py` اُسے **بورڈ (`docs/PROGRESS.md`) سے** بناتا ہے،
اور چیکر کا نیا گیٹ **#43** اُس وقت تک commit نہیں ہونے دیتا جب تک دو چیزیں میل نہ کھائیں:
ہر فیچر کا نمبر اور نشان، اور تینوں گنتیاں (✅ / 🟡 / ❌)۔ یعنی یہ صفحہ **اُس وقت تک جھوٹ نہیں بول سکتا**
جب تک کوئی جھوٹ بولنے کے لیے گیٹ کو بھی توڑ نہ دے۔ چار طرح توڑ کر ثابت کیا: فائل میں ایک نشان ہاتھ سے بدلا، ایک فیچر کی سطر مٹائی، پرنٹ شدہ صفحے کا کل نمبر بدلا،
اور .cmd کا راستہ بگاڑا — **چاروں پکڑے گئے**۔ **43 چیک۔**

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **یہ فائل خود بخود نہیں بنتی۔** جب بورڈ بدلے، ایک کمانڈ چلانی پڑتی ہے (`python tools\make_checklist.py`)؛
   چیکر صرف یہ بتاتا ہے کہ فائل پرانی ہے — وہ خود بناتا نہیں۔
2. **✅ کا مطلب «کوڈ اور ٹیسٹ مکمل» ہے، یہ نہیں کہ آپ نے خود دیکھا۔** آپ کا اپنا نشان ☐ الگ خانے میں ہے؛
   دونوں کو ملا نہ دیں۔
3. **🟡 والے فیچر کوڈ کے لحاظ سے مکمل ہیں۔** اگر دکان میں اُس ایک عمل میں کوئی خرابی نکلے تو وہ اگلا راؤنڈ ہوگا۔
4. **کاغذ اُس دن کا سچ ہے۔** تاریخ دیکھیں؛ اگلی دوڑ کے بعد نئی فائل بنائیں، ورنہ آپ پرانی بات پڑھ رہے ہوں گے۔
5. **مخلوط اردو/انگریزی پرنٹ:** اگر پرنٹر یا ونڈوز میں اردو فونٹ (Noto / Jameel Noori) نہ ہو تو حروف ٹوٹ سکتے ہیں؛
   ایسی صورت میں HTML کو کمپیوٹر کی سکرین پر دیکھیں یا PDF بنا کر پرنٹ کریں۔
6. **یہ راؤنڈ پروگرام کا کوڈ نہیں بدلتا** — اِس لیے رنگ نہیں بدلا (D-24 اُس وقت لاگو ہوتا ہے جب پروگرام بدلے)۔
   اِس راؤنڈ کا فائدہ یہ ہے کہ آپ کو **کاغذ پر** پتہ چل جائے کہ کیا مکمل ہے اور کیا باقی ہے۔

**دوبارہ نہ ہو:** Version ابھی **0.34.0 · Smalt `#003399`** ہے (پچھلا Mauveine `#A050A0`)۔


<a id="decision-d-090"></a>

### D-90 — **دل کی دھڑکن، اور ایک بٹن جو پورے کاؤنٹر کو نہیں گرا سکتا** (v0.34.0)

**مسئلہ (23 اکتوبر 2026):** آپ سے کہا گیا کہ دوڑ کے بعد `%TEMP%\Area11\binding-errors.txt` دیکھیں۔ فولڈر موجود نہیں تھا،
اور **میں نے بھی اور آپ نے بھی** اُس عدم کو خرابی سمجھا — حالانکہ وہ **صحت مند جواب** تھا۔ خرابی یہ تھی کہ ایک خالی فولڈر
**دو متضاد باتوں** کا مطلب رکھتا تھا: (الف) کوئی خاموش بائنڈنگ خرابی نہیں ہوئی، (ب) پروگرام **چلا ہی نہیں**۔ جب ایک ثبوت
دو الٹی باتوں پر سچ ہو، تو وہ ثبوت نہیں ہوتا۔

**حل ۱ — دل کی دھڑکن (`RunTrail`):** پروگرام اب **پہلی ونڈو کھلنے سے پہلے** `%TEMP%\Area11\last-run.txt` لکھتا ہے،
جس میں پہلی آٹھ سطریں سرورق ہیں (کون سا build، کون سا Windows صارف، کون سا فولڈر، کون سا عمل)، اور پھر ہر اہم قدم کی ایک سطر:
`started`، `database ready`، `login window shown`، `signed in: <نام>`، **ہر صفحہ** جو کھلا، UI thread کی کوئی خرابی،
اور `closed - exit code N`۔ اب پڑھنا بالکل صاف ہے: **فائل مطلق نہ ہو = پروگرام شروع ہی نہیں ہوا**؛ فائل `database ready` پر رُک گئی =
پہلی ونڈو سے پہلے مرا؛ صفحے لکھے ہیں مگر کوئی خرابی نہیں = وہ صفحے **بغیر خاموش بائنڈنگ خرابی** بنے۔
یہ فائل **کبھی 140 سطر سے بڑی نہیں** ہوتی (بڑھنے پر پرانی سطریں ہٹ جاتی ہیں اور لکھا آتا ہے کہ کتنی ہٹیں)، **کبھی exception نہیں پھینکتی**
(جو دھڑکن خود کاؤنٹر گرا دے، وہ دھڑکن نہ ہونے سے بدتر ہے)، اور **دکان والے فولڈر میں کبھی نہیں لکھی جاتی** — وہ فولڈر دوسرے کاؤنٹر
کا SMB شیئر ہو سکتا ہے اور بند بھی ہو سکتا ہے۔ یہ صرف تشخیص ہے، ڈیٹا نہیں۔

**حل ۲ — ایک بٹن دکان کو نہیں گرا سکتا (`CommandGuard`):** پہلے اگر کوئی بٹن (Save، Print، Collect) اندر سے ناکام ہوتا تو
خرابی سیدھی ونڈو کے dispatcher تک جاتی اور **پورا صفحہ** خرابی والے کارڈ سے بدل جاتا — کارٹ، رقم، سب اُس لمحے غائب۔
اب دونوں طرح کے `RelayCommand` اپنا کام `CommandGuard.Run` سے گزارتے ہیں: خرابی **بٹن کے اندر** پکڑی جاتی ہے، پوری تفصیل
اُسی `CrashLog` سے لکھی جاتی ہے جو پہلے لکھی جاتی تھی، دکان کی لاگ میں ایک سطر آتی ہے، اور صفحے کے **اوپر** ایک سرخ پٹی آتی ہے:
**کون سا بٹن** مکمل نہیں ہو سکا، یہ کہ **صفحہ کھلا ہے اور باقی دکان محفوظ ہے**، دوبارہ کوشش کریں، اور دو بار ہو تو
`tools\SEND-REPORT.cmd` بھیجیں (راستہ بھی لکھا آتا ہے)۔ **صفحہ دوبارہ نہیں بنتا**، اِس لیے ناکام Save آپ کا کارٹ نہیں اُڑاتا۔
پٹی کا تعلق **اُس صفحے سے** ہے جس پر بٹن تھا: دوسرا صفحہ کھلتے ہی پٹی چلی جاتی ہے (یا **Dismiss** دبا کر)، کیونکہ صفحہ بدلنے کے بعد وہ بٹن سامنے ہی نہیں۔ پٹی **کبھی یہ نہیں کہتی کہ «کچھ بھی محفوظ نہیں ہوا»** — بٹن اپنا آدھا کام لکھ چکا ہو سکتا ہے، اور جو جملہ اندازہ لگائے وہ
اُس جملے سے بدتر ہے جو صرف وہ کہے جو وہ جانتا ہے۔ اگر کمپائلر نے بٹن کا نام `<.ctor>b__12_0` رکھا ہو تو پٹی
**«A button on this page»** کہتی ہے، مشینی نام دہراتی نہیں۔

**حل ۳ — رپورٹ خود جواب دیتی ہے:** `tools\support-report.ps1` میں نیا حصہ **THE LAST RUN** ہے جو یہ فائل اوپر سے دکھاتا ہے،
اور صاف لکھتا ہے کہ `binding-errors.txt` کا **نہ ہونا صحت مند جواب** ہے — اُس کا مطلب صرف اُس وقت ہوتا ہے جب دھڑکن ثابت کرے
کہ پروگرام چلا اور صفحے کھلے۔ یعنی آئندہ یہ سوال آپ سے پوچھا ہی نہیں جائے گا؛ رپورٹ خود بتا دے گی۔

**ایک پرانی خرابی جو اِسی راؤنڈ میں کھلی:** `docs/VERSIONS.md` کا جدول **0.2.4 کے بعد دو ٹکڑوں میں** بٹا ہوا تھا —
0.2.5 سے 0.34.0 تک کی 86 سطریں «Notes for the next agent» کے **نیچے** پڑی تھیں۔ جو شخص جدول پڑھتے ہوئے نوٹس پر رُکے،
اُسے تاریخ 0.2.4 پر ختم نظر آتی۔ اب سارا جدول ایک جگہ ہے، نوٹس اُس کے نیچے، اور چیکر **اسی راؤنڈ سے** یہ جانچتا ہے کہ جدول
کے دو حصے نہ ہوں (توڑ کر ثابت کیا)۔

**ثبوت:** **19 نئے ٹیسٹ + ایک اور جو کمپائلر کے نام کا نقص پکڑتا ہے** (کل **750 کیس، 60 فائلیں**)، **نیا گیٹ #42** اور VERSIONS کے جدول کی شرط۔
**ایک دوسری پرانی گتھی بھی یہیں کھلی:** اِس راؤنڈ میں چیکر کی گنتی **41 کی بجائے 40** پڑھی جا رہی تھی۔ وجہ کوئی گم شدہ گیٹ نہیں بلکہ **ماحول** تھا: C# کو اصل گرامر سے پڑھنے والا پیکج (tree-sitter) لکھنے والی مشین پر نصب نہیں تھا، اور چیکر اُس کی سطر تب نہیں لکھتا جب وہ نہ ملے — یعنی گنتی اِس بات پر بدلتی تھی کہ مشین پر کیا نصب ہے۔ اب وہ سطر ہر حال میں لکھی جاتی ہے (جیسے «skipped»)، سو گنتی ہر مشین پر **42** ہے۔ (اثبات: پیکج چھپا کر دوڑایا گیا — گنتی پھر بھی 42، اور WARN سطر سامنے آئی۔) **سات طرح توڑ کر** ثابت کیا: دھڑکن کی پہلی کال ہٹائی، دھڑکن کو پہلی ونڈو کے بعد سرکایا، ایک طرح کا `RelayCommand`
بغیر نگہبان چھوڑا، ونڈو کا unsubscribe ہٹایا، رپورٹ کا «صحت مند جواب» والا جملہ بدلا، جدول کے بیچ ایک پیراگراف ڈالا،
اور نوٹس کا حصہ واپس جدول کے اوپر رکھا — **ساتوں پکڑے گئے۔** **42 چیک۔**

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **یہ ابھی آپ کے کمپیوٹر پر نہیں چلا** — یہاں .NET نہیں؛ 750 کیس اور یہ پٹی آپ کی اگلی دوڑ سے ثابت ہوں گے۔
2. **دھڑکن صرف یہ بتاتی ہے کہ پروگرام کہاں تک پہنچا، یہ نہیں کہ کیوں مرا۔** اصل وجہ crash رپورٹ اور `app-*.log` میں ہے؛
   دونوں ساتھ پڑھیں۔ اکیلی دھڑکن سے علاج نہ کریں۔
3. **پٹی صرف اُن بٹنوں کو بچاتی ہے جو اِسی راستے سے گزرتے ہیں۔** پس منظر کے کام (LAN سنک، کلاؤڈ سنک) یا کوئی ایسا کوڈ جو
   براہِ راست dispatcher پر خرابی پھینکے، وہ اب بھی فریم کے عمومی خرابی والے کارڈ پر جا سکتا ہے — پروگرام نہیں گرے گا، مگر پٹی نہیں آئے گی۔
4. **پٹی نہیں جانتی کہ آدھا کام ہو چکا یا نہیں۔** اگر بٹن نے ڈیٹا کا کچھ حصہ لکھا اور پھر ناکام ہوا، تو پٹی صرف «یہ بٹن مکمل نہیں ہوا»
   کہتی ہے۔ ایسی صورت میں ریکارڈ خود دیکھیں (مثلاً Bills کی فہرست میں بل آیا یا نہیں) — اِس لیے یہ جملہ «کچھ محفوظ نہیں ہوا» نہیں کہتا۔
5. **دھڑکن ہر شروع پر نئی لکھی جاتی ہے، سو وہ ہمیشہ *آخری* دوڑ کی کہانی ہے۔** اگر آپ نے پروگرام کھولا ہی نہیں، تو فائل میں
   **پرانے دن کی دوڑ** لکھی ہوگی؛ دوسری سطر `Started :` دیکھ کر فیصلہ کریں — محض فائل کا موجود ہونا ثبوت نہیں۔

**اور ایک ٹیسٹ جو غلط تھا، اُسے ٹھیک کیا گیا (یہ اہم ہے):** «ایک بٹن کا نام اُس کے پیچھے والے متھڈ سے آتا ہے» والا ٹیسٹ `NameOf` سے `Load` مانگ رہا تھا، مگر کمپائلر لیمبڈا کا نام **جس متھڈ میں وہ لکھا گیا** اُس پر رکھتا ہے، اُس متھڈ پر نہیں جسے وہ بلاتا ہے۔ یعنی پرانی توقع غلط تھی؛ اب ٹیسٹ وہی ثابت کرتا ہے جو کوڈ کرتا ہے، اور **ایک نیا کیس** کمپائلر کے `<.ctor>b__12_0` جیسے نام کو پکڑتا ہے (10 اکتوبر کے بعد پہلی بار کسی ٹیسٹ کی توقع بدلی گئی اور وجہ یہاں لکھی گئی — قاعده یہی ہے: ہر بدلی ہوئی توقع کی وجہ لکھو)۔ **دوبارہ نہ ہو:** Version اب **0.34.0 · Smalt `#003399`** ہے (پچھلا Mauveine `#A050A0`)۔ یہ گہرا شاہی نیلا ہے،
سفید پر **10.9:1** پڑھا جاتا ہے، اور سب سے قریب پہلے استعمال شدہ رنگ سے **31.9** دور ہے۔


<a id="decision-d-089"></a>

### D-89 — **خالی صفحہ خود بتاتا ہے کہ کیوں خالی ہے** (v0.33.0)

**مسئلہ:** دکان میں سب سے زیادہ نظر آنے والی چیز خالی فہرست ہے — اور وہ کچھ نہیں بتاتی۔
«ابھی کچھ نہیں آیا» اور «آپ کی تلاش سے کچھ نہیں ملا» **دو مختلف باتیں** ہیں: پہلی میں آپ کو مال ڈالنا ہے،
دوسری میں تلاش کا خانہ کھولنا یا تاریخ بڑھانی ہے۔ ایک ہی عام جملہ دونوں کے لیے لکھا جائے تو مالک یہ سمجھتا ہے
کہ پروگرام نے ڈیٹا کھو دیا — اور یہ شبہ کبھی واپس نہیں جاتا۔

**اب ہر صفحہ اپنے الفاظ میں جواب دیتا ہے۔** ہر صفحے کے لیے ایک سطر لکھی گئی ہے کہ اُس پر **کیا چیز آئے گی**:
Products پر «پہلی دوا شامل کریں یا Excel / CSV سے فہرست لائیں»، Dashboard پر «دن کا پہلا بل اِس صفحے کو بھر دے گا»،
دوسرے کاؤنٹر پر «یہ PC اکیلا کام کر رہا ہے»۔ یہ جملہ صفحے کی **اپنی فہرست** سے بنتا ہے، کسی الگ «خالی ہے» والے
سوئچ سے نہیں — سو وہ فہرست سے کبھی الگ نہیں ہو سکتا۔ کارڈ **ایک ہی جگہ** ہے (ونڈو کے فریم میں، صفحے کے نیچے)،
چھبیس سکرینوں میں چھبیس کاپیاں نہیں — کاپی ہی وہ چیز ہے جو کہیں نہ کہیں بھول جاتی ہے۔

**تلاش کا فرق:** جہاں تلاش خود اُس صفحے کی فہرست چھانٹتی ہے (کاؤنٹر، Products، Bills، Black box) وہاں خالی نتیجہ
**«Nothing matches what you typed»** کہتا ہے اور خانے کی طرف اشارہ کرتا ہے۔ جہاں تلاش سے کوئی **ریکارڈ چنا** جاتا ہے
(واپسی کے لیے بل، رائٹ آف کے لیے دوا) وہاں صفحہ جان بوجھ کر یہ جملہ نہیں لگاتا، کیونکہ وہاں «کچھ نہیں ملا» جھوٹ ہوگا۔
**دو صفحے تحریری طور پر** کہتے ہیں کہ اُن کا کوئی خالی حال نہیں: خرابی والا کارڈ، اور وہ صفحہ جس کے تین ٹیب اپنی اپنی سطر رکھتے ہیں۔

**دوسرا نصف — بننے کے بعد کی خرابی:** پچھلے ورژن میں نگہبان صرف صفحے کے **بننے** کو پکڑتا تھا۔ اگر صفحہ بن جائے
مگر WPF اُسے **کھینچتے ہوئے** گرے (ٹیمپلیٹ، کنورٹر، یا ایسی بائنڈنگ جو خود خرابی پھینکے) تو سکرین آدھی بنی رہ جاتی
اور صرف crash فائل لکھی جاتی۔ اب ونڈو کا dispatcher وہ خرابی فریم کو دیتا ہے، اور وہی کارڈ آتا ہے مگر **الگ جملے کے ساتھ**:
«stopped while its screen was being drawn» — یعنی «صفحہ بند نہیں ہوا، سکرین بنتے وقت رُکا»۔ یہ فرق اہم ہے: ڈیٹا پڑھا جا چکا
تھا، خرابی تصویر بنانے میں تھی۔ وہ خرابی بھی لاگ اور crash رپورٹ میں لکھی جاتی ہے۔

**ثبوت:** **13 نئے ٹیسٹ** (کل **730 کیس، 58 فائلیں**)، **نیا گیٹ #41** اور گیٹ #40 میں چار نئی شرطیں۔
نو طرح توڑ کر ثابت کیا: ایک صفحے سے انٹرفیس ہٹایا، ایک صفحے کا عنوان بدلا، ایک جگہ `searched:` چھوڑا، کارڈ کی بائنڈنگ ہٹائی،
کسی سطر میں «No data» لکھا، dispatcher سے کال ہٹائی، اور بننے کے بعد والی خرابی سے لاگ/رپورٹ چھین لی —
**نووں پکڑی گئیں۔** **41 چیک۔**

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **ٹیب والے صفحے اپنا جملہ ٹیب سے لیتے ہیں، صفحے سے نہیں۔** Customers / Udhaar / Suppliers والے صفحے پر
   جو ٹیب کھلا ہو اُس کی سطر آتی ہے؛ باقی دو ٹیب اُس وقت تک کچھ نہیں کہتے جب تک آپ اُن پر نہ جائیں۔
2. **یہ صرف اطلاع ہے، ڈیٹا کا علاج نہیں۔** خالی فہرست کی اصل وجہ (اجازت، فلٹر، یا واقعی کوئی ریکارڈ نہ ہونا) یہ کارڈ
   نہیں بتاتا؛ وہ اگلے کام کا حصہ ہے۔
3. **بننے کے بعد کی خرابی صرف پہلی بار کارڈ بناتی ہے۔** اگر وہی صفحہ پھر خراب ہو تو کارڈ دوبارہ وہی جملہ دکھائے گا —
   صفحات کی مرمت خودبخود نہیں ہوتی۔
4. **یہ ابھی آپ کے کمپیوٹر پر نہیں چلا** — یہاں .NET نہیں؛ 730 کیس اور یہ کارڈ آپ کی اگلی دوڑ سے ثابت ہوں گے۔
5. **خالی صفحہ «کچھ نہیں ملا» کہے تو بھی آپ کی نظر ڈیٹا پر رہنی چاہیے۔** اگر فہرست خالی ہو مگر آپ کو یقین ہو کہ
   ریکارڈ موجود ہیں، تو کارڈ پر یقین نہ کریں — `tools\SEND-REPORT.cmd` بھیجیں، وہی سچ بتائے گا۔

**دوبارہ نہ ہو:** Version اب **0.33.0 · Mauveine `#A050A0`** ہے (پچھلا Amethyst `#69359C`)۔

<a id="decision-d-088"></a>

### D-88 — **ایک خراب صفحہ پورے کاؤنٹر کو نہیں گرا سکتا** (v0.32.0)

**خطرہ کیا تھا:** ہر مینو کی سطر جس صفحے کو کھولتی ہے، اُس کا ویو ماڈل **اُسی لمحے** بنتا ہے جب آپ اُس سطر پر کلک کرتے ہیں،
اور وہ کنسٹرکٹر **ڈیٹابیس پڑھتا ہے**۔ ایک پڑھائی ناکام ہو جائے — کوئی ایک خراب قطار، یا پرانی کاپی میں کوئی ٹیبل موجود نہ ہو —
تو وہ خرابی سیدھی ونڈو تک پہنچتی تھی، اور ونڈو بند ہو جاتی تھی۔ 22 اکتوبر کو ایسا ہی ہوا تھا (XAML کی خرابی) اور ونڈو بند ہو گئی۔
اگر یہی بات **سائن اِن** کے وقت ہو جائے تو دکان کے پاس کاؤنٹر ہی نہیں بچتا۔

**اب ہر صفحہ ایک نگہبان سے کھلتا ہے (`PageGuard.Open`)۔** نگہبان یا تو صفحہ دیتا ہے، یا **کارڈ** — یعنی صفحے کی جگہ پر
ایک سکرین جو تین باتیں کہتی ہے، اِسی ترتیب سے: **کیا ناکام ہوا** («The Bills page could not be opened.»)، **اصل خرابی کے اپنے الفاظ**،
اور **«Nothing else is affected»** — باقی صفحے، کاؤنٹر اور دکان کا حساب سلامت ہیں۔ پھر ہدایت: دوسرا صفحہ کھولیں اور ایک منٹ بعد
یہ صفحہ دوبارہ آزمائیں (ایک بار ناکام پڑھائی اکثر دوسری بار چل جاتی ہے)؛ دو بار ہو تو `tools\SEND-REPORT.cmd` چلائیں اور وہ ایک فائل بھیجیں —
کارڈ اُس رپورٹ کا **پورا نام** بھی دکھاتا ہے تاکہ آپ کو ڈھونڈنا نہ پڑے۔

**نگہبان خود کبھی ناکام نہیں ہوتا:** وہ خرابی پکڑتا ہے (جان بوجھ کر ہر قسم کی)، لاگ میں لکھتا ہے، اور وہی خرابی crash رپورٹ لکھنے والے کو دیتا ہے۔
اگر لاگ لکھنا یا رپورٹ لکھنا خود ناکام ہو جائے تو **وہ بھی پکڑا جاتا ہے** — کیونکہ نگہبان کا دوسرا نقصان وہی آفت ہو گی جسے وہ روکنے آیا ہے۔
خالی ہاتھ بن کر آنے والا صفحہ بھی ناکامی ہے (خالی سکرین کوئی وجہ نہیں بتاتی)۔

**ایک نقص جو بھیجے جانے سے پہلے پکڑا گیا:** کارڈ کی آخری سطر میں ونڈوز کا راستہ لکھتے ہوئے سلیش دو بار لکھے گئے تھے،
یعنی سکرین پر `C:` کے بعد دو سلیش نظر آتے۔ اب یہ جملہ کوڈ کے اُس حصے میں ہے جہاں ٹیسٹ اُسے پڑھ سکتا ہے، اور ایک ٹیسٹ خود
جانچتا ہے کہ کوئی دوہرا سلیش سکرین تک نہ پہنچے — جو راستہ کاپی نہ ہو سکے، وہ راستہ کسی کام کا نہیں۔

**ثبوت:** **13 نئے ٹیسٹ** (کل **717 کیس، 57 فائلیں**) اور **ایک نیا گیٹ (#40)**۔ گیٹ کو **چار طرح توڑ کر** ثابت کیا:
پرانی بغیر نگہبان سطر واپس رکھی (پکڑی گئی)، «کچھ اور متاثر نہیں ہوا» والا جملہ ہٹایا (پکڑا گیا)، تین میں سے ایک صفحہ بغیر نگہبان چھوڑا (پکڑا گیا)،
اور نگہبان کے اپنے لاگ والا حصہ صرف فائل کی غلطیوں تک محدود کر دیا (پکڑا گیا)۔ **40 چیک۔**

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **یہ صرف صفحے کے بننے (کنسٹرکٹر) کی خرابی پکڑتا ہے** — اگر خرابی بعد میں، جب WPF صفحے کی سکرین بنا رہا ہو، اُٹھے تو یہ
   نگہبان اُسے نہیں پکڑتا؛ وہ crash رپورٹ اور binding watch کے ذمے ہے۔
2. **اگر لاگ اور crash فائل دونوں لکھنے سے انکار کریں** تو پوری تفصیل صرف اُس کارڈ پر رہ جاتی ہے، اور صفحہ بدلتے ہی وہ بھی چلی جاتی ہے۔
3. **جو صفحہ ہر بار ناکام ہو، وہ صفحہ بند ہی رہے گا۔** کاؤنٹر چلتا رہے گا (یہی وعدہ ہے)، مگر اُس صفحے کا کام اُس دن نہیں ہوگا۔
4. **یہ ابھی آپ کے کمپیوٹر پر نہیں چلا** — یہاں .NET نہیں؛ 717 کیس اور یہ کارڈ آپ کی اگلی دوڑ سے ثابت ہوں گے۔
5. **«Nothing else is affected» اُس وقت سچ ہے جب خرابی اُسی صفحے کی ہو۔** اگر ڈیٹابیس کی فائل ہی بند ہو (دوسرا کاؤنٹر اُسے پکڑے ہوئے ہو)
   تو باقی صفحے بھی ناکام ہو سکتے ہیں — ونڈو پھر بھی کھلی رہے گی، مگر اُس دن کاؤنٹر چلانے سے پہلے دوسرے کمپیوٹر کو دیکھنا ضروری ہے۔

**دوبارہ نہ ہو:** Version اب **0.32.0 · Amethyst `#69359C`** ہے (پچھلا Bistre `#584204`)۔

<a id="decision-d-087"></a>

### D-87 — **697 میں سے 697 پاس**، اور وہ ٹول جو ثبوت جمع کرتے ہوئے خود ٹوٹ گیا (v0.31.2)

**آپ کی دوڑ (23 اکتوبر 2026):** `Failed: 0, Passed: 697, Total: 697, Duration: 51 s` → **`ALL GREEN - 697 of 697`**۔
یعنی وہ پوری ٹیسٹ لائن اُس بلڈ پر پاس ہوئی جس میں **171 بائنڈنگز کی مرمت** بھی شامل تھی — پچاس سے اوپر کیس، صفر ناکام۔
**مبارک ہو: پروگرام کا حساب کتاب اُس کے اپنے کمپیوٹر پر درست ثابت ہو گیا ہے۔**

**مگر اُس دن آپ نے جو پہلی چیز چلائی، وہ ناکام ہوئی:** `tools\SEND-REPORT.cmd` نے سرخ لکیر چھاپی —
*«Test-Path : Cannot bind argument to parameter 'LiteralPath' because it is null»* — اور پھر بھی ایک صاف ستھری رپورٹ لکھ دی۔
وجہ: v0.31.1 میں crash والا حصہ جب میں نے بدلا تو اُس کے ساتھ اُس کا `$logsFolder` بھی چلا گیا، اور 40 سطر نیچے لاگ والا حصہ
اُسی نام کو استعمال کر رہا تھا۔ **دو جگہ رکھا ہوا نام آخرکار کہیں کا نہیں رہتا۔** اب یہ نام **ایک ہی جگہ**، سب سے پہلے بنتا ہے۔

**اور اصل بات:** ٹول کی خرابی رپورٹ میں کہیں نہیں تھی۔ آپ ایسی فائل بھیجتے جس میں خاموش خلا ہوتا — اور خاموش خلا صحت مند مشین
جیسا لگتا ہے۔ اب رپورٹ کے آخر میں ایک حصہ ہے: **«ERRORS RAISED BY THIS REPORT ITSELF»** — اِس رپورٹ کے اپنے ہر نقص کی سطر۔

**پروگرام میں نیا: بائنڈنگ کا نگہبان (binding watch).** WPF میں اگر بائنڈنگ کسی ایسی چیز کا نام لے جو موجود نہ ہو، تو وہ
**کبھی نہیں پھینکتا** — وہ صرف ڈیبگ آؤٹ پٹ میں ایک سطر لکھتا ہے (جو دکان کے کمپیوٹر پر کوئی نہیں دیکھتا) اور خانہ خالی چھوڑ دیتا ہے۔
پھر آپ کہتے ہیں «اس صفحے میں ڈیٹا نہیں»۔ اب وہ سطریں وقت کے ساتھ `%TEMP%\Area11\binding-errors.txt` میں جاتی ہیں —
دکان کے فولڈر میں **نہیں** (وہ دوسرے کاؤنٹر کا شیئر ہو سکتا ہے)، ہر سطر 600 حروف پر کٹی ہوئی، فائل 200 KB سے بڑی ہو تو `.old` میں
رکھ دی جاتی ہے **تاکہ پہلی شکایت کبھی ضائع نہ ہو**، اور یہ کوئی استثنا کبھی نہیں پھینکتی۔
نگہبان **پہلی ونڈو بننے سے پہلے** جڑتا ہے (تاکہ تھیم کی اپنی بائنڈنگز بھی پکڑی جائیں)، اور crash رپورٹ میں اُس فائل کا نام آتا ہے،
کیونکہ دونوں ساتھ پڑھی جاتی ہیں۔

**ثبوت:** **7 نئے ٹیسٹ** (704 کیس، 56 فائلیں) اور **ایک نیا گیٹ (#39)**۔ گیٹ کو **تین طرح توڑ کر** ثابت کیا: نام ہٹایا (پکڑا گیا)،
خود-error والا حصہ بدلا (پکڑا گیا)، اور نگہبان کو ونڈو کے بعد لگایا (پکڑا گیا)۔ **39 چیک۔**

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **یہ ابھی آپ کے کمپیوٹر پر نہیں چلا** — یہاں .NET نہیں؛ 704 کیس اور نیا نگہبان آپ کی اگلی دوڑ سے ثابت ہوں گے۔
2. **بائنڈنگ فائل صرف %TEMP% میں ہے** — کوئی اسے صاف کر دے یا ونڈوز صاف کرے تو پرانی سطریں چلی جائیں گی؛ اہم بات یہ ہے کہ
   فائل میں کوئی دکان کا ڈیٹا نہیں، صرف کنٹرول کے نام اور خاصیت کے راستے ہیں۔
3. **یہ صرف اطلاع ہے، مرمت نہیں** — اگر کوئی خانہ خالی ہے تو فائل وجہ بتائے گی، مگر خود بخود ٹھیک نہیں کرے گی؛ وہ اگلے ورژن کا کام ہے۔
4. **ERRORS سیکشن پرانا `$Error` بھی دکھا سکتا ہے** — میں نے صرف اُن غلطیوں تک محدود کیا ہے جو اسی اسکرپٹ میں اُٹھی ہوں، مگر اگر
   کوئی سطر نظر آئے تو بھیجیں؛ وہ اطلاع ہے، گھبرانے کی بات نہیں۔
5. **اب بھی اصل سوال وہی ہے: ونڈو کھلتی ہے یا نہیں۔** 697/697 ثابت کرتا ہے کہ اصول درست ہیں، مگر آپ کے سامنے کھلنے والی ونڈو
   پہلی بار پچھلے ہفتے کی v0.31.1 تھی جو رک گئی — **v0.31.2 کی اگلی دوڑ ہی وہ جواب ہے۔**

<a id="decision-d-086"></a>

### D-86 — **ونڈو پہلی بار چلی**: 171 ایسی بائنڈنگز جو صرف کراش ہو سکتی تھیں، اور وہ سکرین جو کل کا رپورٹ دکھا رہی تھی (v0.31.1)

**آپ کی دوڑ (23 اکتوبر 2026):** لانچر نے پرانی کاپی بند کی، **پہلی بار پورا سولوشن کمپائل ہوا**
(`BUILD OK - the program was compiled`) — یعنی `Area11.Desktop` بھی بنا، جو پچھلے سینتالیس ورژن میں کبھی نہیں ہوا تھا۔
پھر `Starting Area11...` کے بعد **STOPPED WITH AN ERROR**، اور سکرین نے دکھایا:
`crash-2026-10-22_174207.txt` — یعنی **کل کا** رپورٹ، ورژن **0.29.0** کا، جو پہلے ہی ٹھیک ہو چکا تھا۔

**دو الگ خرابیاں تھیں، اور دونوں خاموش تھیں:**

**(1) 171 بائنڈنگز ایسی تھیں جو صرف کراش ہو سکتی تھیں۔** WPF میں `Run.Text` اور ہر `DataGrid...Column.Binding`
کا ڈیفالٹ انداز **TwoWay** ہے (یہ فریم ورک کی اپنی عادت ہے)۔ اگر ایسی بائنڈنگ کسی **حساب شدہ لیبل** پر لگے —
جیسے `QtyLabel`، `StockLabel`، `StatusLabel` — جس کا کوئی سیٹر نہیں، تو WPF لکھنے کی کوشش کرتا ہے، ناکام ہوتا ہے اور
**پوری ونڈو بند** ہو جاتی ہے۔ آپ کے رپورٹ میں یہی لکھا تھا: *«A TwoWay or OneWayToSource binding cannot work on the
read-only property 'QtyLabel'»*۔ ایسی **171** بائنڈنگز 24 اسکرینوں میں تھیں — بلوں کا صفحہ، کاؤنٹر کی ٹوکری، دراز کی
تاریخ، الرٹس بورڈ، اور ہر وہ جدول جس میں کوئی حساب شدہ کالم تھا۔ سب پر اب `Mode=OneWay` لگا ہے۔
**اِن میں سے کوئی بھی واپس لکھنے کے لیے نہیں تھی** — یہ صرف پڑھنے کے کالم ہیں، اِس لیے کچھ نہیں ٹوٹا۔

**(2) ناکامی کی سکرین دوسرے دن کا رپورٹ دکھا رہی تھی۔** لانچر سب سے نئی `crash-*.txt` چھاپ دیتا تھا — اور اِس دوڑ نے
اپنا کوئی رپورٹ `C:\ProgramData\Area11\logs` میں لکھا ہی نہیں (وہ `%TEMP%\Area11` میں گیا، جب دکان کا فولڈر
لکھنے کے قابل نہ ہو تو پروگرام وہاں لکھتا ہے)۔ اب تین چیزیں ہیں: **شروع سے پہلے ایک مارکر فائل**، پروگرام خود اپنے
نئے رپورٹ کا **پورا راستہ** `%TEMP%\Area11\latest-crash.txt` میں لکھتا ہے (یہ جگہ ہمیشہ لکھی جا سکتی ہے)، اور لانچر
**صرف اُس رپورٹ** کو چھاپتا ہے جو مارکر کے بعد لکھا گیا ہو۔ اگر اِس دوڑ نے کوئی رپورٹ نہ لکھی ہو تو سکرین صاف کہتی ہے
*«This run wrote NO crash report of its own»* اور پرانی فائل کا **صرف نام اور تاریخ** بتاتی ہے — چھاپتی نہیں۔
**ایک پرانی فائل کو آج کا ثبوت بنانا سب سے مہنگا جھوٹ ہے: مرمت غلط جگہ ہو جاتی ہے اور اصل خرابی چھپ جاتی ہے۔**

**ثبوت:** **2 نئے ٹیسٹ** (697 کیس، 55 فائلیں) اور **2 نئے گیٹ** — #37 (ایسی بائنڈنگ جو TwoWay ہو مگر ماخذ read-only ہو)
اور #38 (لانچر میں مارکر، پوائنٹر، دونوں فولڈر، اور «کوئی نیا رپورٹ نہیں» والی سچی شاخ)۔ دونوں کو **توڑ کر** ثابت کیا:
ایک `Mode=OneWay` ہٹایا تو گیٹ نے وہی لائن نامزد کی، اور لانچر میں پرانی فائل چھاپنے والی سطر ڈالی تو پکڑی گئی۔ **38 چیک۔**

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **یہ ابھی آپ کے کمپیوٹر پر ثابت نہیں** — یہاں .NET نہیں، صرف 38 چیک چلے ہیں۔ اگلی دوڑ ہی اصل فیصلہ ہے۔
2. **اگر کسی جگہ لکھنا واقعی مقصود تھا** تو `Mode=OneWay` نے وہ خاموش کر دیا ہو گا۔ گیٹ صرف اُن بائنڈنگز پر لگا ہے جن کا
   ماخذ read-only ہے (تو وہاں لکھنا ممکن ہی نہ تھا)، مگر اگر کسی خانے میں ٹائپ کر کے محفوظ کرنے پر تبدیلی نہ جائے تو
   فوراً بتائیں۔
3. **22 اکتوبر کی پرانی crash فائل** اب بھی ڈسک پر موجود ہے (میں نے کوئی فائل ڈیلیٹ نہیں کی)؛ لانچر اُسے «اِس دوڑ کا»
   نہیں کہے گا، مگر وہ وہیں رہے گی۔
4. **اگر اگلی دوڑ پھر رکے اور کوئی رپورٹ نہ لکھے** تو ہمیں وجہ پھر بھی نہیں ملے گی — اُس صورت میں `tools\SEND-REPORT.cmd`
   چلائیں؛ وہ دونوں فولڈرز کا رپورٹ، لاگ اور build سب ایک فائل میں دے گا۔
5. **کمپائل ہونا اور کھلنا دو الگ چیزیں ہیں** — ڈیسک ٹاپ بنا (F-01، F-16 ✅)، مگر ونڈو کا کھلنا آپ کی اگلی دوڑ سے
   ثابت ہو گا؛ اسی لیے F-05 اور باقی پانچ ابھی 🟡 ہیں۔

<a id="decision-d-085"></a>

### D-85 — **کون کم رہا**: ہر شخص کے دراز کا حساب، اور «کم» و «زیادہ» کبھی نہ ملائیں (v0.31.0)

**فیصلہ (23 اکتوبر 2026، v0.31.0 Loden):** اصل spec کا آخری ایسا جملہ جو *«نہیں بنا»* کہتا تھا —
*«a per-user shift report is also not built»* (Spec 7.2.7) — اب بنا دیا گیا۔ شیف کے صفحے پر تاریخ کے
نیچے ایک نیا خانہ ہے: **کس نے کتنے شیف گنے، کتنے پیسے چاہیے تھے، کتنے ملے، فرق، نمونہ («3 short, 1 over»)،
اور اُس شخص کی سب سے بڑی کمی اور سب سے بڑی زیادتی** — سب سے خراب پہلے۔

**یہ پیسے کا فیچر ہے، چارٹ نہیں:** ایک بار 20 روپے کم ملنا شور ہے (نوٹ ٹرے کے نیچے چلا گیا)۔ مگر
**ایک ہی شخص پانچ میں سے تین بار کم رہے تو یہ عادت ہے**، اور روزانہ کی رپورٹ یہ کبھی نہیں دکھا سکتی
کیونکہ ہر دن صفر سے شروع ہوتا ہے۔ صرف ایک شخص کے فرق کو مہینے بھر جمع کرنا ہی یہ ظاہر کرتا ہے۔

**سب سے اہم قاعدہ: «کم» اور «زیادہ» الگ الگ جوڑے جاتے ہیں — کبھی ملائے نہیں جاتے۔**
اگر دکان ایک بار 500 روپے کم رہی اور دوسری بار 200 زیادہ، تو جواب **«500 کم، 200 زیادہ»** ہے —
**«300 کم» نہیں**۔ پہلے میں نے فی شخص کا «خالص» فرق جمع کیا تھا، اور اصل SQLite فائل نے ایک ہی دوڑ میں
پکڑ لیا (1500/200 کی جگہ 1300/0)۔ اب جوڑ سیدھے **شیف کی سطروں** سے نکلتے ہیں۔

**ہر شخص کی اپنی سطر میں اُس کا خالص فرق پھر بھی دکھتا ہے** — کیونکہ *«یہ شخص کہاں کھڑا ہے»* اور
*«دکان کا کتنا نقصان ہوا»* دو الگ سوال ہیں، اور دونوں کے جواب سکرین پر ہیں۔

**کون دیکھ سکتا ہے:** صرف مالک یا منیجر، اور اُن کے پاس Cash کی اجازت بھی ہو۔ **کیشیئر، جسے گلا کھولنے
کی اجازت ہے، اپنے ساتھی کا فرق نہیں پڑھ سکتا** — اور اُس کی سکرین پر یہ خانہ چھپا رہتا ہے۔ سروس بھی
وہی جواب دیتی ہے، تاکہ چھپا ہوا خانہ اور انکار کبھی ایک دوسرے سے اختلاف نہ کریں۔

**دو اور باریکیاں:** کھلا دراز رپورٹ میں **نہیں** آتا (اُس کا گنا ہوا عدد ہی نہیں؛ اُسے «exact» کہنا دکان
کے حق میں جھوٹ ہوتا)۔ اور مدت 1 سے 3650 دن، ڈیفالٹ 30؛ مدت سے پرانا شیف شامل نہیں۔

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **یہ الزام نہیں، صرف حساب ہے** — کم رہنا ہمیشہ چوری نہیں ہوتا: گنتی کی غلطی، خراب نوٹ، یا ادھار کا
   غلط اندراج بھی وجہ ہو سکتا ہے۔ رپورٹ صرف وہی دکھاتی ہے جو شیف کی سطروں میں پہلے سے لکھا ہے۔
2. **جو شیف بند ہی نہ ہوا، وہ کہیں نہیں** — اگر کوئی اپنا دراز بند کیے بغیر گھر چلا جائے، اُس دن کا کوئی
   حساب اِس رپورٹ میں نہیں آئے گا۔ (یہ الگ مسئلہ ہے، مگر یہاں نظر آتا ہے۔)
3. **بند شدہ شیف بعد میں نہیں بدلتا** — رپورٹ اُس لمحے کی گنی ہوئی رقم دکھاتی ہے جب شیف بند ہوا؛ بعد میں
   کی گئی کوئی درستی اُس پرانی رپورٹ میں نہیں جھلکے گی۔
4. **صرف 30 دن کا ڈیفالٹ** — لمبی تاریخ (مثلاً چھ مہینے) کے لیے ابھی کوڈ میں مدت بدلنی پڑتی ہے؛ سکرین پر
   مدت چننے کا بٹن نہیں (یہ اگلا کام ہے)۔
5. **یہاں .NET نہیں ہے** — 9 نئے ٹیسٹ لکھے گئے اور SQL اصل ڈیٹا بیس پر چلایا گیا (7 دراز، 5 مدت کے
   اندر: 1500 کم / 200 زیادہ)، مگر **C# یہاں کمپائل نہیں ہوا**؛ اصل ثبوت آپ کی اگلی `RUN-TESTS` ہے
   جس میں **695** کیس ہونے چاہئیں۔

<a id="decision-d-084"></a>

### D-84 — **686 میں سے 686 پاس** — اور ٹول جھوٹ بول رہا تھا (v0.30.9)

**آپ کا نتیجہ (23 اکتوبر 2026):**

> `Passed! - Failed: 0, Passed: 686, Skipped: 0, Total: 686, Duration: 51 s`

**یہ پہلی بار ہے کہ اِس پروجیکٹ کے لکھے ہوئے تمام ٹیسٹ آپ کے کمپیوٹر پر ایک ساتھ پاس ہوئے** — اُن 26 سمیت
جو «کتابیں جانچیں» اور دراز کے تبادلے کے لیے لکھے گئے تھے اور v0.30.6 سے پہلے کبھی کمپائل ہی نہیں ہوئے تھے۔

**لیکن اُسی کامیاب دوڑ کے آخر میں سکرپٹ نے لکھا:**

> **Not OK is not a disaster: send the lines above and it gets fixed.**

یعنی جب سب کچھ پاس ہو گیا، ٹول نے کہا کہ کچھ ٹھیک نہیں۔ وجہ: وہ سطر **ہر** دوڑ میں چھپتی تھی، نتیجہ
دیکھنے سے پہلے۔ یہ کسی بھی پیغام سے بدتر ہے — اگلی بار جب واقعی کچھ خراب ہوگا، آپ کو یہ سطر پہلے ہی
بے معنی لگ چکی ہوگی۔

**اب نتیجہ تین چیزوں سے طے ہوتا ہے، اِسی ترتیب سے:**
1. `dotnet test` کا **exit code**؛
2. خلاصے میں لفظ **`Failed: 0`**؛
3. **کل تعداد** کا `EXPECTED` سے موازنہ۔

**اور اب تین الگ جواب ہیں، کیونکہ صورتیں تین ہیں:**

| صورت | سکرین پر |
|---|---|
| سب پاس | **`ALL GREEN - 686 of 686 cases passed, failed: 0`** |
| سب پاس، مگر تعداد کم (پرانا folder) | **`GREEN, BUT THIS IS AN OLD FOLDER`** — یعنی پل نہیں ہوا، یہ ثبوت کچھ نہیں |
| کچھ فیل | پرانی سطر (اب صرف اصل ناکامی پر) |

**ضمنی اصلاح:** اگر بلڈ فیل ہو تو لانچر اب **کس پروجیکٹ** میں خرابی ہے وہ بھی بتاتا ہے —
**«The fault is in this project: Area11.Desktop»** — تاکہ جب دکان کے قواعد کمپائل ہو جائیں اور صرف ونڈو
ناکام ہو، آپ کو چالیس سطریں نہ پڑھنی پڑیں۔

**دو نئے چیک، اور دونوں کو توڑ کر آزمایا گیا:** #34 (لانچر اُس پروگرام کا نام لے جو واقعی بنتا ہے) اور
#35 (رنر میں سچا «سبز» والا راستہ موجود ہو، اور ناکامی کی سطر اپنے لیبل کے **بعد** ہو)۔
ناکامی کی سطر جان بوجھ کر لیبل سے اوپر رکھی گئی — چیک نے نام لے کر پکڑا — واپس کرنے پر سبز۔

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **«سبز» کا مطلب یہ نہیں کہ پروگرام چل رہا ہے** — 686 ٹیسٹ صرف Core اور Tests کا کمپائل ہونا ثابت کرتے
   ہیں۔ **ونڈو (Desktop) کا پروجیکٹ اب بھی کبھی کمپائل نہیں ہوا**؛ وہ اگلی `START-AREA11.bat` ہی بتائے گی۔
2. **`EXPECTED` ہاتھ سے لکھا ہوا ہے** — اگر کبھی کوئی ٹیسٹ ملا اور یہ عدد نہ بڑھا، تو سکرپٹ غلط طور پر
   «پرانا folder» کہہ سکتا ہے (چیکر اِسے پکڑتا ہے، مگر یہ ایک کڑی ہے)۔
3. **عدد نکالنے کے لیے PowerShell استعمال ہوتا ہے** — اگر کسی مشین پر PowerShell بند ہو، تو سکرپٹ
   «ALL GREEN — every test passed» کہہ کر عدد دکھانے سے قاصر رہے گا (جھوٹ نہیں بولے گا، مگر عدد بھی نہیں دے گا)۔
4. **یہ ٹولنگ ہے، دکان کا حساب نہیں** — اِس راؤنڈ میں ایک بھی C# سطر نہیں بدلی، اِس لیے پیسے کے کسی قاعدے
   کو نہیں چھیڑا گیا۔
5. **یہاں .NET نہیں ہے** — اِن دو سکرپٹس کی اصل آزمائش آپ کی اگلی دوڑ ہے؛ میں نے صرف اُن کا منطقی ڈھانچہ
   اور چیکر سے اُن کی حفاظت جانچی ہے۔

<a id="decision-d-083"></a>

### D-83 — «BUILD FAILED» جس میں کوڈ کا کوئی نقص نہیں تھا — پروگرام کھلا ہوا تھا (v0.30.8)

**کیا ہوا (23 اکتوبر 2026):** آپ نے `START-AREA11.bat` چلایا اور چار لال سطریں آئیں:

> `MSB3027: Could not copy ... Area11.Core.dll ... Failed. The file is locked by: "Area11 (8460)"`

**اِس میں کوڈ کا کوئی نقص نہیں تھا۔** وجہ صرف یہ تھی کہ پچھلی بار کا Area11 اب بھی کھلا ہوا تھا
(پیچھے کسی ونڈو میں)۔ ونڈوز اُس فائل کو بدلنے نہیں دیتی جسے کوئی چلتا ہوا پروگرام اپنے اندر لے چکا ہو۔
یہ غلطی **ہر اگلی بار** آتی — جب بھی آپ پروگرام کھلا چھوڑ کر لانچر دوبارہ چلاتے۔ اور کوڈ بدل کر
اِسے ٹھیک نہیں کیا جا سکتا، کیونکہ یہاں کوئی کمپائلر نقص ہی نہیں۔

**اب لانچر خود پہلے پرانی کاپی بند کرتا ہے — اور پوچھ کر:**

1. چھ میں سے پانچواں قدم پروسیس لسٹ دیکھتا ہے۔
2. اگر `Area11.exe` چل رہا ہو تو دو سطروں میں صاف بتاتا ہے کہ پروگرام کھلا ہے۔
3. پوچھتا ہے: **«Close the running Area11 now? [Y=yes, N=no]»**
4. **Y** پر پرانی کاپی بند، تقریباً **2 سیکنڈ** انتظار (ونڈوز فائل تھوڑی دیر بعد چھوڑتی ہے)، پھر بلڈ۔
5. **N** پر صاف رُک جاتا ہے اور بتاتا ہے کہ کیا کرنا ہے — **آپ کی اجازت کے بغیر کچھ بند نہیں ہوتا**۔

**اور اگر پھر بھی وہی غلطی آئے** (مثلاً کوئی دوسرا ونڈوز یوزر کھلا چھوڑ دے)، تو اب وہ چالیس سطریں
MSBuild کی نہیں دکھتیں — ایک صاف سکرین آتی ہے: **«THE PROGRAM IS STILL OPEN - THIS IS NOT A CODE ERROR»**
اور تین قدم: Area11 کی ونڈو ڈھونڈیں → X سے بند کریں → لانچر دوبارہ چلائیں۔

**نیا چیک (#34) اِس حفاظت کو سچا رکھتا ہے:** وہ `Area11.Desktop.csproj` سے `<AssemblyName>` پڑھتا ہے اور
فیل ہو جاتا ہے اگر سکرپٹ کسی **اور** exe کا نام لے رہا ہو، یا `tasklist`/`taskkill` ہٹا دیا جائے، یا دونوں
ایرر کوڈ (`MSB3027` / `MSB3021`) پہچاننا چھوڑ دے۔ **جس پروگرام کا نام غلط ہو، اُسے ڈھونڈنا نہ ڈھونڈنے کے
برابر ہے۔** چیک کو جان بوجھ کر توڑ کر دیکھا گیا (سکرپٹ میں `Area11.Desktop.exe` لکھا) — چیک نے نام
لے کر پکڑا، پھر واپس کرنے پر سبز۔

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **یہ آپ کا کھلا کام بند کر سکتا ہے** — اگر آپ نے کاؤنٹر پر کوئی بل آدھا لکھا چھوڑا ہو اور **Y** دبا دیا،
   تو وہ اَدھا کام ضائع ہو جائے گا۔ (بلا اور بیچ ڈیٹا بیس میں محفوظ رہتا ہے، مگر سکرین پر لکھا ہوا نہیں۔)
2. **صرف اُس پروگرام کو ڈھونڈتا ہے جس کا نام `Area11.exe` ہے** — اگر کبھی پروگرام کا نام بدلا اور چیک #34
   ساتھ نہ بدلا، تو حفاظت خاموشی سے کام کرنا چھوڑ دے گی۔ (اسی لیے چیک ہے۔)
3. **دوسرے ونڈوز یوزر کا کھلا پروگرام** شاید نظر نہ آئے (اجازت کا معاملہ) — تب بھی وہی پرانی غلطی آ سکتی
   ہے، اِس لیے نئی صاف سکرین رکھی گئی ہے۔
4. **2 سیکنڈ کا انتظار ہمیشہ کافی نہیں** — بہت سست مشین پر فائل تھوڑی دیر مزید رُکی رہ سکتی ہے؛ اُس صورت
   میں صاف سکرین آئے گی اور دوبارہ چلانا ہوگا۔
5. **یہ کوئی کوڈ ٹیسٹ نہیں** — اِس راؤنڈ میں ایک بھی C# سطر نہیں بدلی، اِس لیے 686 ٹیسٹ ویسے ہی ہیں؛
   لاکھوں بار چیک ہو چکی بات یہ ہے: **اصل ثبوت آپ کی اگلی بلڈ ہے۔**

<a id="decision-d-082"></a>

### D-82 — آپ کے کمپیوٹر پر **پہلی اصل دوڑ**: 6 لال سطریں، اور اُن میں سے 3 پروگرام کی تھیں (v0.30.7)

**کیا ہوا (23 اکتوبر 2026):** آپ نے `tools\RUN-TESTS.cmd` چلایا۔ نتیجہ:

**کل 685 · پاس 679 · فیل 6 · 54 سیکنڈ۔**

یہ پہلی بار تھا کہ «کتابیں جانچیں» (F-54) کے 14 اور دراز کے تبادلے (F-55) کے 12 ٹیسٹ — کل **26** —
کبھی کمپائل ہوئے، اور پہلی بار چلے۔ یہی وجہ ہے کہ 6 لال سطریں آئیں۔ **ایک ٹیسٹ جو کبھی چلا ہی نہ ہو،
ثبوت نہیں ہوتا — وہ کوڈ کے بارے میں ایک اندازہ ہوتا ہے۔**

**تین لال سطریں ٹیسٹ کی غلطی تھیں، دکان کی نہیں:**

1. خریداری کا ایک ٹیسٹ **تین** یونٹ (Rs 300) بنا کر **دو** یونٹ کے حساب (Rs 200) کی توقع کر رہا تھا۔
   قاعدہ صحیح تھا، ٹیسٹ کا حساب غلط تھا۔
2. ایک ٹیسٹ CSV میں `5 missing` چاہتا تھا، جبکہ سکرین (صحیح طور پر) `Rs 5 missing` لکھتی ہے۔
3. تبادلے کا ایک ٹیسٹ بلیک باکس میں **صرف ایک** `shift_open` لائن مانگ رہا تھا، جبکہ اب دو ہیں —
   صبح کی اور تبادلے سے بنی نئی۔

**تین لال سطریں پروگرام کی تھیں، اور وہ ایک ہی نقص تھا — تبادلے کا «سیکنڈ»:**

v0.30.6 میں ہم نے تبادلے والا سیکنڈ **نئے** شیف کو دے دیا تھا۔ اِس کا مطلب یہ تھا کہ اُس ایک سیکنڈ میں
کٹا ہوا بل نئے شیف میں **دوبارہ** گن لیا جاتا، حالانکہ اُس کا پیسہ گنے ہوئے «float» میں پہلے ہی شامل
تھا — یعنی **Rs 300 ایجاد** ہو گئے۔ اور سب سے بری بات: جواب **گھڑی پر** منحصر ہو گیا — وہی اعداد و شمار
ایک بار 800 بتاتے اور ایک بار 500، صرف اِس فرق سے کہ بل اور تبادلہ ایک ہی سیکنڈ میں پڑے یا نہیں۔
**پیسے کا قاعدہ جو گھڑی پر منحصر ہو، قاعدہ نہیں ہوتا۔**

**اب قاعدہ خود قطار سے طے ہوتا ہے، کالر سے نہیں:** صرف وہ شیف جس میں `opened_from_shift_id` بھرا ہو
(یعنی جو تبادلے سے کھلا)، اپنا پہلا سیکنڈ نہیں گنتا۔ باقی ہر شیف کا حساب ویسا ہی ہے جیسا پہلے تھا —
اِس لیے **تبادلہ وہی رقم بتاتا ہے جو سادہ «بند کریں» بتاتا**، اور تبادلے والے سیکنڈ کا بل اُس شخص کے
شیف میں جاتا ہے جس کے بعد دراز گنا گیا۔

**ثبوت (اصل SQLite فائل، تمام 23 migrations، پانچ صورتیں چلائی گئیں):**

| صورت | نتیجہ |
|---|---|
| float 500 + Rs 300 کا بل، 800 گن کر سپرد | بند ہونے والا 800 «exact»، نیا 800 |
| وہی، مگر 750 گن کر سپرد | بند والا 800، **50 کم**، نیا float 750 اور صاف |
| بل ٹھیک تبادلے والے سیکنڈ میں | بند والا 300، نیا 0 — **کل 300، کبھی 600 نہیں** |
| ایک ہی سیکنڈ میں دو تبادلے | 300 / 500 / 600 — کوئی روپیہ دو بار نہیں |
| ٹیسٹ کے وقت | ٹائم سٹیمپ جان بوجھ کر -20/-15/-10/-5 سیکنڈ پر جڑے، تاکہ گھڑی فیصلہ نہ کرے |

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **ایک سیکنڈ کی غلط نسبت** — اگر بل ٹھیک اُس سیکنڈ میں کٹے جس میں دراز گنا گیا، تو وہ **پہلے** شخص کے
   شیف میں جائے گا۔ اگر وہ بل گنتی کے **بعد** کٹا تھا تو پہلے شخص کا شیف «کم» اور اگلے کا «زیادہ» دکھائے گا۔
   پیسہ نہ گم ہوتا ہے نہ ایجاد، مگر اُس ایک سیکنڈ کا الزام غلط شخص پر آ سکتا ہے۔
2. **یہ اب بھی کمپائلر کا کام نہیں** — 686 ٹیسٹ لکھے ہیں، مگر یہاں صرف 679 کا نتیجہ آپ کے کمپیوٹر سے
   آیا ہے؛ اِس راؤنڈ کے 1 نئے ٹیسٹ کا ثبوت آپ کی اگلی دوڑ ہے۔
3. **ترتیب بدلنے سے پرانا ڈیٹا نہیں بدلتا** — پہلے سے بند شدہ شیف کی `expected_paisa` ویسی ہی رہے گی
   جیسی اُس دن گنی گئی تھی؛ نیا قاعدہ صرف آگے کے لیے ہے۔
4. **تبادلے کے لیے دوسرا شخص لازمی ہے** — ایک ہی شخص اپنے آپ کو سپرد نہیں کر سکتا؛ ایک کاؤنٹر والی دکان
   پر یہ اُس وقت مسئلہ بن سکتا ہے جب ملازم چھٹی پر ہو اور مالک خود دراز بدلنا چاہے۔
5. **پرنٹر بند ہو تو رقم منتقل ہو چکی ہوگی** — سکرین صاف کہہ دے گی اور «Print the slip again» موجود ہے،
   مگر کاغذ خود بخود نہیں نکلے گا۔

<a id="decision-d-081"></a>

### D-81 — دراز **ایک ہاتھ سے دوسرے ہاتھ** میں جائے، اور ایک روپیہ دو بار نہ گنے (v0.30.6)

**فیصلہ (23 اکتوبر 2026، v0.30.6 Damson):** مالک نے کہا کہ جو کام رہ گیا ہو وہ سب کر دو۔ چیک کرنے پر
ایک ہی کام ملا جو فہرست میں **✅ لکھا ہوا تھا مگر اُس کے خانے ہی میں «بعد میں» لکھا تھا**: گلا کا
تبادلہ (handover). شیف کھولنا، گننا اور بند کرنا v0.4.0 سے موجود تھا — مگر **ایک شخص سے دوسرے کو دراز
سپرد کرنا** کبھی نہیں بنا، حالانکہ اصل ڈیٹا بیس میں اُس کے تین کالم (migration 009) شروع سے موجود تھے اور
کوئی ایک سطر اُنہیں لکھتی نہیں تھی۔

**اب ایک ہی لین دین میں تین کام ہوتے ہیں:**

1. پہلا شخص دراز گنتا ہے اور اُس کا شیف **بند** ہوتا ہے (متوقع، گنا ہوا، فرق)۔
2. اُس پر لکھا جاتا ہے کہ دراز **کس نے کس کو** دیا۔
3. دوسرے شخص کا شیف **اُسی گنے ہوئے پیسے کے ساتھ** کھلتا ہے۔

**سب سے اہم بات:** نیا شیف **گنے ہوئے** پیسے سے کھلتا ہے، «متوقع» سے نہیں۔ اگر پہلے شخص کے پاس 50 روپے
کم تھے تو وہ کمی **اُسی کے شیف پر** لکھی جاتی ہے، اور اگلا شخص صاف حساب سے شروع کرتا ہے۔ اگر نیا شیف
«متوقع» رقم سے کھلتا تو وہ 50 روپے اگلے شخص کے دن میں چلے جاتے — اور پھر کبھی نظر نہ آتے۔

**وہ بات جو نظر نہیں آتی اور پیسہ خراب کرتی ہے:** وقت یہاں **سیکنڈ** تک محفوظ ہوتا ہے۔ اگر کوئی بل اور
تبادلہ **ایک ہی سیکنڈ** میں ہو جائیں تو عام طریقے سے وہ بل **دونوں** شیفوں میں گن لیا جاتا (پیسہ ایجاد) یا
**کسی میں بھی نہیں** (پیسہ غائب)۔ اِس لیے بند ہونے والے شیف کی حد `[کھلا، تبادلے کا لمحہ]` ہے اور نئے کی
`(تبادلے کا لمحہ، اب]` — **یہ ترتیب v0.30.7 میں درست کی گئی، تفصیل D-82 میں**۔ اُس ایک سیکنڈ کا بل
**بند ہونے والے شیف** کا ہے اور کسی کا دو بار نہیں۔

**پانچ انکار (اور ہر انکار پر دراز بالکل ویسا ہی رہتا ہے):** اپنے آپ کو سپرد کرنا · بند (switched off)
اکاؤنٹ کو · جس کے پاس **Cash / shifts** کی اجازت نہ ہو · کوئی ہم مرتبہ (peer) کسی تیسرے کو دوسرے کا دراز
دے · اور جب کوئی شیف کھلا ہی نہ ہو۔

**پرچی (Spec 14.4 / 18.2.2):** دونوں نام، دراز کے نمبر، وہی آٹھ رقم کی سطریں جو سکرین پر ہیں، متوقع / گنا
ہوا / فرق **الفاظ میں** («0.50 short»)، سپرد کی گئی رقم، اور **دونوں کے دستخط کی دو لکیریں** — 58 ملی میٹر
پر 32 حروف، 80 پر 48، اُسی پرنٹ راستے سے جو پہلے ہی آزمایا ہوا ہے۔ شیف کے صفحے پر «Handover» کا کالم بھی
آ گیا، تاکہ مہینوں بعد بھی پتا چلے کہ دراز کس کے پاس سے کس کے پاس گیا۔

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **یہ نہیں جانچ سکتا کہ کمی کس کی غلطی تھی** — صرف اُسے اُس شیف پر لکھتا ہے جس میں وہ ملی۔ اگر پہلا شخص
   غلط گنے تو نقصان اُس کے نام پر جائے گا، حالانکہ اصل وجہ کوئی اور بھی ہو سکتی ہے۔
2. **دوسرے شخص کو اجازت درکار ہے** — جس کے پاس Cash / shifts کی اجازت نہ ہو وہ فہرست میں آئے گا ہی نہیں۔
   نئے ملازم کو پہلے Staff صفحے سے اجازت دینی پڑے گی، ورنہ تبادلہ نہیں ہوگا۔
3. **کارڈ اور آن لائن رقم دراز میں نہیں** — وہ کبھی دراز میں آئی ہی نہیں۔ کارڈ والے دن تبادلے پر رقم کم
   دکھے گی؛ یہ نقص نہیں، مگر بغیر سمجھے دیکھ کر ڈر لگ سکتا ہے۔
4. **پرنٹر بند ہو تو رقم منتقل ہو چکی ہوگی مگر پرچی نہیں آئے گی** — سکرین صاف لکھ دے گی، اور «Print the slip
   again» کا بٹن موجود ہے؛ مگر کاغذ خود بخود نہیں نکلے گا۔
5. **یہاں ٹیسٹ نہیں چلے** — 12 ٹیسٹ لکھے گئے ہیں اور SQL اصل SQLite فائل (تمام 23 migrations) پر آزما یا
   گیا، مگر **C# یہاں کمپائل نہیں ہوا**۔ اصل ثبوت آپ کی مشین پر `tools\RUN-TESTS.cmd` ہے۔

<a id="decision-d-080"></a>

### D-80 — کوڈ کو **اصل C# گرامر** سے پڑھا جائے، اور «کتابیں» کی فہرست فائل میں جائے (v0.30.5)

**فیصلہ (23 اکتوبر 2026، v0.30.5 Sable):** مالک نے کہا کہ **کوئی غلطی باقی نہ رہے**۔ آج تک کوڈ کی جانچ
**بریکٹ گنتی** سے ہوتی تھی: یہ دیکھا جاتا کہ `{` اور `}` برابر ہیں۔ یہ ایک بہت کمزور ثبوت ہے — ایک غلط جگہ
رکھا ہوا `else`، ٹوٹا ہوا `=>`، یا `switch` کی ایسی سطر جس میں تیر ہی نہ ہو، بریکٹ برابر رہنے کے باوجود
پروگرام نہیں بنتا۔ اور یہی وہ غلطیاں ہیں جو **پہلی بلڈ** پر آتی ہیں۔

**اب تین چیزیں:**

| کیا | پہلے | اب |
|---|---|---|
| کوڈ پڑھنا | بریکٹ گنتی | **اصل C# گرامر** (tree-sitter-c-sharp): 239 فائلیں پڑھی جاتی ہیں، اور غلط فائل **لائن نمبر** کے ساتھ بتائی جاتی ہے |
| نام جانچنا | صرف سروس کے میتھڈ اور کنسٹرکٹر | **2,021 کال اور 3,325 نام** اُس قسم کے خلاف جانچے جاتے ہیں جو اُنہیں بناتی ہے: `Money.Format`, `Calc.Round`, `AppPaths.DatabaseFile`, `Modules.Pos`, `BuildInfo.Version` وغیرہ۔ **نام غلط (CS0117) اور دلیل کی گنتی غلط (CS7036)** دونوں پہلے سے پکڑی جاتی ہیں |
| کتابیں | صرف سکرین پر | **«Save this list» → CSV فائل**: ہر دستاویز، دستاویز کیا کہتی ہے، سطریں کیا کہتی ہیں، فرق، اور فرق الفاظ میں۔ رقم **سادہ نمبر** میں، تاکہ اکاؤنٹنٹ کالم جوڑ سکے |

**رقم کا اصول (اہم):** سکرین کے نیچے رقم **فی دستاویز** گنی جاتی ہے، **فی قاعدہ نہیں**۔ ایک خراب بل کو
تین قاعدے دیکھتے ہیں (سطریں، ہیڈر، ادا+اُدھار) — اگر تینوں کی رقم جوڑ دی جائے تو 5 روپے کی خرابی
**15 روپے** لکھی جاتی، اور مالک ایسا پیسہ ڈھونڈتا جو کبھی گم نہیں ہوا۔ اِسی طرح **«کم» اور «زیادہ» دو الگ
جوڑ** ہیں، کیونکہ ایک جوڑ میں وہ ایک دوسرے کو کاٹ دیتے ہیں۔

**جانچ خود جانچی گئی:** جان بوجھ کر تین خرابیاں ڈالی گئیں — (۱) ایک بند بریکٹ غائب، (۲) `Money.Format(1, 2)`
جس میں دلیل زیادہ ہے، (۳) `AppPaths.DatabaseFolderTypo` جس کا نام وجود نہیں رکھتا۔ **تینوں پکڑی گئیں،
صحیح لائن نمبر کے ساتھ**، اور فائل واپس کرنے پر سبز۔

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **یہ کمپائلر نہیں ہے** — یہ گرامر اور نام جانچتا ہے، **قسمیں (types) نہیں**۔ `string` کو `int` میں دینا،
   یا غلط `using`، یہ نہیں پکڑ سکتا۔ اصل ثبوت پھر بھی آپ کے کمپیوٹر کی `dotnet build` ہے۔
2. **کچھ کالز نہیں جانچی جاتیں** — صرف وہ جہاں نام **پوری دکان میں ایک ہی** قسم کا ہو، اور جہاں وہی نام
   اُسی فائل میں کوئی پراپرٹی یا متغیر نہ ہو۔ باقی (مثلاً `db.Query<...>`) چھوڑ دی گئی ہیں، کیونکہ
   `db` کی قسم اندازہ لگانا وہی پرانا نقصان ہے جس نے جھوٹے عیب پیدا کیے تھے۔
3. **گرامر کی پیکج اس مشین پر نصب ہے** — اگر کسی اور مشین پر نہ ہو تو جانچ **چھوڑ دی جاتی ہے** اور
   صاف لکھ دیتی ہے کہ چھوڑی گئی (`pip install tree_sitter tree_sitter_c_sharp`)۔ خاموشی نہیں۔
4. **CSV میں رقم «305» لکھی ہے، «Rs 305» نہیں** — یہ جان بوجھ کر ہے تاکہ Excel جوڑ سکے، مگر کسی کاغذ پر
   چھاپنے کے لیے «Rs» لکھنا پڑے گا۔
5. **یہاں ٹیسٹ نہیں چلے** — 673 کیس لکھے ہیں، اِن میں 14 اِس صفحے کے؛ اصل ثبوت آپ کی مشین پر
   `tools\RUN-TESTS.cmd` ہے۔

<a id="decision-d-079"></a>

### D-79 — دکان کے پیسے **خود جانچے** جائیں: «کتابیں ملتی ہیں؟» (F-54، v0.30.4)

**فیصلہ (23 اکتوبر 2026، v0.30.4 Mazarine):** مالک کا حکم تھا کہ **کوئی غلطی باقی نہ رہے، کیونکہ یہ پیسے
اور لین دین کا معاملہ ہے**۔ اِس کا ایک حصہ وہ ہے جو ابھی تک کسی صفحے پر نہیں تھا: ایسا نقصان جو **نظر
ہی نہیں آتا**۔ اگر کسی بل کا ٹوٹل اُس کی سطروں سے نہ ملے تو کاؤنٹر، رپورٹ اور پرچی — **تینوں وہی غلط
نمبر پڑھتے ہیں**، اِس لیے تینوں آپس میں اتفاق کرتے ہیں، اور دکان کو کچھ پتہ نہیں چلتا۔ مہینے کے آخر میں
گلہ کم نکلتا ہے تو وجہ ڈھونڈنی پڑتی ہے۔

**اب کیا ہے:** SYSTEM → **Check the books**۔ ایک بٹن، **گیارہ قاعدے**، اور ہر قاعدے کے سامنے وہ جملہ جو
بتاتا ہے کہ اُس نے کیا دیکھا۔ جو دستاویز نہیں ملتی، وہ **نام سے** آتی ہے (`INV-0001`، `PINV-0003`،
`PAY-12`، گاہک کا نام) اور ساتھ لکھا ہوتا ہے: **دستاویز کیا کہتی ہے**، **اُس کی سطریں کیا کہتی ہیں**، اور
**کتنا روپیہ کم یا زیادہ ہے**۔

| # | قاعدہ | اگر ٹوٹے تو مطلب |
|---|---|---|
| ۱ | بل کی سطریں بل کے برابر ہیں | پرچی کے نمبر اور مال کے نمبر الگ ہو گئے |
| ۲ | بل کا ہیڈر خود بنتا ہے (سب ٹوٹل − چھوٹ + ٹیکس + راؤنڈ + پوائنٹس = ٹوٹل) | ٹوٹل کسی اور جگہ سے آیا |
| ۳ | ادا + اُدھار = ٹوٹل | روپیہ نہ ادا ہوا نہ کھاتے میں |
| ۴ | بل کے پیسے کی سطریں «ادا» کے برابر | گلے کا حساب نہیں بیٹھے گا |
| ۵ | کوئی بل ناممکن پیسہ نہیں رکھتا (منفی، یا چھوٹ مال سے بڑی) | کوئی چیز باہر سے لکھی گئی |
| ۶ | خریداری کی سطریں خریداری کے برابر | لاگت اور ادھار غلط |
| ۷ | خریداری: ادا + باقی = ٹوٹل | سپلائر کا کھاتہ نہیں بیٹھے گا |
| ۸ | خریداری کے پیسے کی سطریں «ادا» کے برابر | دکان سے نکلے پیسے کا ثبوت غائب |
| ۹ | کسی گاہک کا کھاتہ منفی نہیں | جس سے لیا، وہ مقروض نہیں رہ سکتا |
| ۱۱ | ہر روپیہ کسی کا ہے (بل، خریداری، گاہک یا سپلائر) | ایسا پیسہ جسے کوئی صفحہ نہ سمجھا سکے |

**سب سے اہم بات:** یہ صفحہ **کچھ ٹھیک نہیں کرتا**۔ نہ خود حساب لگاتا ہے، نہ ٹوٹل بدلتا ہے، نہ کوئی
سطریں مٹاتا ہے۔ جو پروگرام چپکے سے پیسہ درست کرے، وہ اصل خرابی کو چھپا دیتا ہے۔ فیصلہ مالک کا ہے۔

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **یہ مرمت نہیں ہے** — غلطی ملے تو وہ اُسی طرح موجود رہے گی۔ یہ صرف بتاتا ہے کہ کہاں ہے۔
2. **یہ مکمل آڈٹ نہیں ہے** — جان بوجھ کر دو چیزیں نہیں جانچی گئیں: **اسٹاک اور بیچ کا جوڑ** (کیونکہ
   منفی شیلف اور فری سیمپل قانونی حالتیں ہیں) اور **سپلائر کا بیلنس** (کیونکہ نقد واپس ملنے پر وہ
   جان بوجھ کر نہیں بدلتا)۔ اِن کو غلط طریقے سے جانچنا ہر روز جھوٹا الرٹ دیتا، اور جھوٹے الرٹ کے بعد
   اصل الرٹ بھی نظر انداز ہو جاتا ہے۔
3. **جو بل بنایا ہی نہ گیا، وہ کبھی نہیں ملے گا** — یہ صفحہ لکھی ہوئی باتوں کا حساب دیکھتا ہے، دکان کی
   یادداشت نہیں۔
4. **یہ بیک اپ کا متبادل نہیں** — فائل خراب ہو جائے تو یہ صفحہ بچا نہیں سکتا؛ بیک اپ ہی بچاتا ہے۔
5. **یہاں ٹیسٹ نہیں چلے** — اس مشین پر .NET نہیں۔ اصل ثبوت آپ کی مشین پر `tools\RUN-TESTS.cmd` ہے
   (669 کیس، اِن میں 10 اِس صفحے کے)۔ البتہ **گیارہوں قاعدے اصل SQLite ڈیٹابیس پر چلائے گئے**: وہ ڈیٹابیس
   خود اِنہی 23 مائیگریشنز سے بنایا گیا، اُس میں ایک اصل بل اور ایک اصل خریداری ڈالی گئی — گیارہوں نے
   **صفر** غلطی نکالی۔ پھر ایک ایک کر کے سات خرابیاں جان بوجھ کر ڈالی گئیں (ٹوٹل میں 500، ادائیگی کی سطر
   مٹانا، خریداری کے ٹوٹل میں فرق، کھاتہ منفی، بےمالک پیسہ، ناممکن چھوٹ) — **ہر بار وہی قاعدہ بولا اور
   دستاویز کا نام لیا**۔ صفحے کے 18 نئے بائنڈنگز بھی جانچے گئے، اور ایک بائنڈنگ جان بوجھ کر غلط لکھ کر
   دیکھا گیا کہ جانچ پکڑتی ہے۔

**صرف وہی شخص کھول سکتا ہے** جسے Reports یا Black box کی اجازت ہو (مالک کو ہمیشہ) — کاؤنٹر پر کھڑا
کیشیئر پوری دکان کا حساب نہیں پڑھ سکتا۔ اِس کی ایک ٹیسٹ موجود ہے۔

<a id="decision-d-078"></a>

### D-78 — جب کچھ خراب ہو تو **ایک فائل** بھیجیں، بیس اسکرین شاٹ نہیں (v0.30.3)

**فیصلہ (23 اکتوبر 2026، v0.30.3 Cocoa):** مالک نے کہا کہ *"کوئی ایرر باقی نہ رہے، کیونکہ یہ پیسے اور
لین دین کا معاملہ ہے"*۔ اِس کا مطلب یہ بھی ہے کہ جب کوئی خرابی آئے تو اُسے **جلد** پکڑا جا سکے۔ پرانا طریقہ
یہ تھا: MSNBuild سینکڑوں سطریں چھاپتا، جس میں اصل لائن (`error CS1234`) کہیں گم ہو جاتی، اور مالک سے
کہا جاتا کہ *"پہلی غلطی کاپی کر کے بھیجیں"* — یعنی اُسے ڈھونڈنا بھی اُس کا کام تھا۔

**اب تین چیزیں بدلی ہیں:**

| کیا | پہلے | اب |
|---|---|---|
| `START-AREA11.bat` | پوری بلڈ سکرین پر، غلطی کہیں بیچ میں | پوری بلڈ `build.log` میں جاتی ہے؛ سکرین پر **صرف غلطی والی سطریں** آتی ہیں، اور لکھا ہوتا ہے کہ **پہلی** سطر بھیجنی ہے |
| `tools\RUN-TESTS.cmd` | ناکام ٹیسٹ کا پورا متن، اور `failed: 0` والی سطر اوپر سے غائب ہو جاتی | `test.log` بنتی ہے؛ سکرین پر **نتیجے کی سطر**، **ناکام ٹیسٹوں کے نام**، اور کمپائل کی غلطیاں |
| **نیا: `tools\SEND-REPORT.cmd`** | کچھ نہیں تھا | ایک ڈبل کلک → **ایک ٹیکسٹ فائل** جس میں: بلڈ، ونڈوز، `dotnet --info`، برانچ اور بچی ہوئی تبدیلیاں، پروجیکٹ فائلیں، **دکان کا فولڈر** (نام، سائز، تاریخ — **کوئی قطار نہیں پڑھی جاتی**)، **تازہ ترین crash رپورٹ کا پورا متن**، لاگ کا آخر، اور آخری بلڈ/ٹیسٹ کا نتیجہ |

**اہم بات:** یہ تینوں صرف **پڑھتے** ہیں — کچھ بلڈ نہیں ہوتا، کچھ مٹتا نہیں، اور `C:\ProgramData\Area11`
کا ڈیٹابیس کھولا نہیں جاتا (صرف اُس کا نام، سائز اور تاریخ)۔

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **رپورٹ میں دکان کی کچھ باتیں آ سکتی ہیں** — اگر کوئی خرابی کسی گاہک کا نام یا فون نمبر چھاپ دے تو
   وہ رپورٹ میں آ جائے گا۔ بھیجنے سے پہلے فائل کھول کر پڑھ لیں؛ کوئی چیز اپنے آپ کہیں نہیں جاتی۔
2. **یہ جانچ نہیں ہے** — رپورٹ صرف **بتاتی** ہے کہ کیا ہوا۔ اصل فیصلہ تب بھی `dotnet build` اور
   `dotnet test` کرتے ہیں۔
3. **`tools\diagnose.bat` بھی موجود ہے** — وہ چھوٹی جانچ ہے اور **PowerShell کے بغیر** چلتی ہے (اگر
   آفس کمپیوٹر پر PowerShell بند ہو تو وہی استعمال کریں)۔ دو ٹول رکھنے کی وجہ صرف یہی ہے۔
4. **اِس ورژن میں دکان کا کوئی قاعدہ نہیں بدلا** — 659 ٹیسٹ وہی ہیں۔

<a id="decision-d-077"></a>

### D-77 — ڈیمو ڈیٹا **مکمل مٹا دو**، اب صرف اصل دکان (F-53 کا اختتام)

**فیصلہ (23 اکتوبر 2026، v0.30.2):** مالک نے کہا: *"جب ٹیسٹ کر کے دیکھا ہے بالکل ٹھیک کر رہا ہے تو اگلا
جو بھی ڈیمو ڈیٹا ہے سب کچھ ڈیلیٹ کر دو، اب ہم ایپ بنانے کی کوشش کر رہے ہیں جو بالکل ریل ہوگی۔"*

**یہ وہ وقت ہے جو D-76 میں محفوظ تھا** — D-76 نے کہا تھا: *"آخر میں مٹانے کا وقت مالک کا ہے"*، اور یہ وہ وقت ہے۔

**کیا مٹا:**

| کیا | حالت |
|---|---|
| `DEMO-AREA11.cmd` | **مٹا دیا** - اب کوئی فائل `--demo` سے پروگرام نہیں چلاتی |
| `--demo` سوئچ (`Program.cs`) | **مٹا دیا** - اب پروگرام اپنے راستے پر ایک ہی ڈیٹا بیس کھولتا ہے |
| **SYSTEM → Sample shop** کا صفحہ، اس کا ویو ماڈل اور ویو | **مٹا دیا** - مینو میں کوئی ڈیمو بٹن نہیں |
| `SampleShopService` (2,919 سطریں) اور `SampleShopModels` | **مٹا دیا** |
| `DemoShop.cs` (فولڈر بدلنے والا سوئچ) | **مٹا دیا** |
| `SampleShopTests` اور `DemoShopTests` (37 کیسز) | **مٹا دیے** - 696 → 659 کیسز |
| ونڈو کے عنوان میں "DEMO SHOP" اور پرچی پر "DEMO - NOT A REAL BILL" | **مٹا دیا** - ایک ہی عنوان، ایک ہی پرچی |
| `AppPaths` کا دوسرا راستہ (`RealDataRoot`، ڈیمو کا فولڈر، `shop.ini` کو نظر انداز کرنا) | **مٹا دیا** - ایک ہی فولڈر کا فیصلہ |

**اب کیا نہیں ہو سکتا:** کوئی بٹن، فائل، کمانڈ یا سیٹنگ **فرضی ڈیٹا** نہیں ڈال سکتی۔ ایک پروگرام، ایک ڈیٹا بیس۔

**آپ کے کمپیوٹر پر پرانا فولڈر:** `C:\ProgramData\Area11\demo` اگر موجود ہے تو **بے خطر مٹا سکتے ہیں** -
اب کوئی چیز اُسے نہیں پڑھتی۔ آپ کی اصل دکان `C:\ProgramData\Area11\` میں ہے اور اُسے چھونے کی ضرورت نہیں۔
(اصول وہی ہے: **`C:\ProgramData\Area11` کبھی نہ مٹائیں**، صرف اُس کا `demo` ذیلی فولڈر جاتا ہے۔)

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **نئے آدمی کو سکھانے کا نمونہ ختم ہو گیا** - اب کسی نئے کیشیئر کو سکھانے کے لیے پہلے اصل ڈیٹا پر
   مشق کرنی ہوگی، یا الگ کمپیوٹر/الگ فولڈر پر ایک آزمائشی کاپی بنانی ہوگی (بیک اپ سے)۔
2. **خالی دکان بھرنے کا کوئی خودکار راستہ نہیں بچا** - پہلی دوا، پہلا سپلائر، پہلا گاہک سب ہاتھ سے
   ڈالنے ہوں گے (یا Excel/CSV سے)۔
3. **37 ٹیسٹ کم ہو گئے** (696 → 659)۔ اُن میں سے کوئی بھی اصل دکان کے قاعدے کا ٹیسٹ نہیں تھا - سب
   نمونہ ڈیٹا کے تھے - مگر گنتی اب 659 ہے اور `tools\RUN-TESTS.cmd` یہی نمبر چھاپے گا۔
4. **کوڈ تاریخ میں محفوظ ہے** - git کی پرانی commit میں نمونہ دکان موجود ہے؛ اگر کبھی واپس چاہیں تو
   اُس commit سے نکالا جا سکتا ہے، مگر یہ ایک نیا کام ہوگا، خودبخود واپس نہیں آئے گا۔

<a id="decision-d-076"></a>

### D-76 — ڈیمو دکان **الگ** رہے، اور آخر میں مالک کے کہنے پر مٹا دی جائے

**فیصلہ (22 اکتوبر 2026، v0.29.2 Petrol):** مالک نے کہا: *"i have a demo data ... make a button when i click demo
data load ... when you finalize the app delete the demo button and data at the full end of app ask me will tell the
time"*۔ مطلب دو باتیں، اور دونوں ایک ہی فیصلے سے پوری ہوتی ہیں:

1. **ایک بٹن سے ڈیمو ڈیٹا آ جائے** — اب `DEMO-AREA11.cmd` پر ڈبل کلک کریں، پروگرام `--demo` کے ساتھ کھلتا ہے۔
2. **آخر میں ڈیمو بٹن اور ڈیمو ڈیٹا مٹا دیا جائے** — وقت مالک بتائیں گے؛ تب تک یہ کام **نہیں** ہوگا۔

**ڈیمو الگ دکان ہے، یہی اصل فیصلہ ہے:** `--demo` کے ساتھ چلنے پر Area11 اپنا **سب کچھ**
`C:\ProgramData\Area11\demo` میں رکھتا ہے — ڈیٹابیس، تصاویر، لاگ، بیک اپ۔ اصل
`C:\ProgramData\Area11\area11.db` اِس عمل میں **نہ کھلتا ہے، نہ لکھا جاتا ہے، نہ اپ ڈیٹ ہوتا ہے**، اور
`shop.ini` بھی نہیں پڑھا جاتا (ورنہ ڈیمو دوسرے کاؤنٹر کے شیئرڈ فولڈر میں فرضی بل لکھ دیتا)۔

**نشانِ شناخت (تاکہ ڈیمو کبھی اصل کتاب سمجھ نہ لی جائے):** ونڈو کا عنوان **Area11 - DEMO SHOP (invented data)**،
Sample shop کے صفحے پر اوپر ایک بینر جو فولڈر کا نام لکھتا ہے، اور **Second counter (LAN)** و
**Cloud sync** کے صفحے ڈیمو میں چھپے رہتے ہیں (وہ ڈیٹا کسی دوسرے PC یا مالک کے Supabase میں بھیجتے ہیں)۔

**مٹانے کا طریقہ (جب مالک کہیں):** ڈیمو بند کریں → `C:\ProgramData\Area11\demo` فولڈر ڈیلیٹ کریں →
`DEMO-AREA11.cmd` ڈیلیٹ کریں۔ اِس سے اصل دکان کا ایک بل بھی نہیں بدلتا۔

**اِس کام میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **4 نئے ٹیسٹ یہاں نہیں چلے** — .NET اِس مشین پر نہیں؛ اصل ثبوت `tools\RUN-TESTS.cmd` ہے۔
2. **ڈیمو میں لکھا ہوا کچھ بھی اصل دکان میں نہیں آئے گا** — یہ نقصان نہیں، اصل فائدہ ہے۔ مگر اِس کا مطلب یہ بھی ہے
   کہ ڈیمو میں کی گئی مشق (بل، واپسی، شفٹ) اصل کتاب میں شمار نہیں ہوگی۔
3. **ڈیمو میں پرنٹر، اسکینر اور پرچی** اصل PC کی سیٹنگ ہی استعمال کرتے ہیں (ہارڈویئر ایک ہی ہے)، اِس لیے ڈیمو میں
   نکلی پرچی حقیقی ہے — اُس پر "DEMO" نہیں لکھا ہوتا۔ پرچی کو اصل بل نہ سمجھیں۔
4. **ڈیمو کا بیک اپ بھی ڈیمو فولڈر میں** بنے گا، اصل بیک اپ فولڈر میں نہیں۔
5. **آخر میں مٹانے کا وقت مالک کا** — جب تک وہ نہ کہیں، `DEMO-AREA11.cmd` اور ڈیمو فولڈر موجود رہیں گے۔

**دوبارہ نہ ہو:** ڈیمو کبھی اصل ڈیٹابیس نہیں کھولتا؛ `shop.ini` ڈیمو میں نہیں پڑھا جاتا؛ ڈیمو میں LAN/کلاؤڈ صفحے
نہیں؛ عنوان میں DEMO لکھا ہے۔

Version اب **0.29.2 · Petrol `#1F4E5A`** ہے (پچھلا Indigo `#3F3D8C`)۔

<a id="decision-d-075"></a>

### D-75 — ہوم اسکرین وہی نمبر دکھائے جو باقی صفحے دکھاتے ہیں (F-12، F-11)

**فیصلہ (22 اکتوبر 2026، v0.29.0 Burgundy):** گھر کی اسکرین پر لکھا نمبر اور جس صفحے پر کلک کر کے مالک
جاتا ہے، وہاں کا نمبر **ہمیشہ ایک ہی** ہونا چاہیے۔ اِس اصول سے چار پرانی غلطیاں نکلیں، سب ٹھیک ہو گئیں:

| کیا غلط تھا | اب کیا ہے |
|---|---|
| **آج کا نفع** بل کی چھوٹ (discount) اور round-off کو نظر انداز کر کے سطروں کا جوڑ لگاتا تھا؛ آج کی واپسی بھی نہیں گھٹتی تھی | وہی چار سطریں جو رپورٹ کا صفحہ ایک دن کے لیے لگاتا ہے: بل − واپسی − لاگت + واپس شیلف پر آئی چیز کی لاگت۔ ایک ٹیسٹ ثابت کرتا ہے کہ کارڈ اور رپورٹ ایک ہی روپیہ لکھتے ہیں |
| **میعاد** سال-مہینے (YYYY-MM) سے جانچی جاتی تھی، تاریخ سے نہیں - اِس مہینے کی 3 تاریخ کو ختم ہونے والی پتی "قریبُ ال expire" گنی جاتی تھی اور "میعاد گزری" کبھی نہیں، مہینہ بدلنے تک | تاریخ (دن) سے جانچ - بالکل ویسے جیسے الرٹ بیل گنتا ہے۔ سال-مہینہ صرف اُس پرانی درآمد کے لیے بچا ہے جس میں تاریخ ہی نہ ہو |
| **نفع کا کارڈ ہر اُس شخص کو نظر آتا تھا** جو صفحہ کھول سکتا تھا - کاؤنٹر پر کھڑا کیشیئر بھی دکان کا منافع پڑھ لیتا تھا | سروس اب شخصیت وصول کرتی ہے؛ permission (`profit`) نہ ہو تو رقم **پڑھی ہی نہیں جاتی** اور کارڈ چھپ جاتا ہے (رپورٹ کے صفحے کا پرانا اصول) |
| **ہولڈ کارٹ اور void بل "آج کی سیل" میں گنے جاتے تھے** ("void نہیں" کا مطلب "بکا" نہیں) | صرف تین حالتیں گنی جاتی ہیں: paid، partial، credit - وہی جو باقی ہر جگہ گنی جاتی ہیں |

**"کم اسٹاک" کی تعریف (پہلے سے درست تھی، اب لکھی ہوئی ہے):** وہ دوا جو **ختم ہو چکی ہو، یا اپنی مقررہ حد
سے نیچے/برابر ہو** - یعنی reorder پیڈ کے **لال** حصے (Out + Critical) کے برابر۔ جس دوا کی حد ہی نہ رکھی گئی
(reorder_level = 0) مگر شیلف بھری ہے، وہ کسی فہرست میں نہیں - اُسے دیکھنے کے لیے کسی نے کہا ہی نہیں۔
**منفی شیلف "کم اسٹاک" نہیں** - وہ الگ کارڈ ہے، کیونکہ علاج الگ ہے (منگوانا بمقابلہ مال کہاں گیا)۔

**کاؤنٹر پر نیا گاہک (F-11):** گاہک سامنے کھڑا ہو اور کھاتہ نہ ہو تو کیشیئر اب کاؤنٹر ہی سے "New customer..."
سے نام (اور فون) ڈال سکتا ہے۔ **کارٹ جوں کا توں رہتا ہے**، صرف بل پر نام بدلتا ہے؛ شرطیں وہی ہیں جو Customers
کے صفحے کی ہیں (PartnerService)، اسی لیے ایک ہی فون نمبر دو کھاتے نہیں بنا سکتا۔

**اِس کام میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **20 نئی شرطیں یہاں نہیں چلیں** - اِس مشین پر .NET نہیں۔ اصل ثبوت `tools\RUN-TESTS.cmd` ہے۔
   البتہ ہر نئی SQL اصل SQLite پر 23 مائیگریشنز سے بنے ڈیٹابیس پر **چلائی** گئی: 32 میں سے 32 جانچیں پاس،
   اور اِسی جانچ نے دو اصل بگ پکڑے (چھوٹ کا نفع سے غائب ہونا، اور مہینے والی میعاد کی غلطی)۔
2. **"آج" کا مطلب کمپیوٹر کی گھڑی کا دن** ہے - رات 12 بجے کے بعد صفحہ تازہ (Refresh) کرنا ضروری ہے،
   ورنہ پرانا دن نظر آئے گا۔
3. کاؤنٹر سے بنا گاہک **normal** قسم کا بنتا ہے؛ VIP یا ڈاکٹر بنانا ہو تو Customers کے صفحے سے کریں۔
4. نفع صرف اُس شخص کو نظر آئے گا جسے `profit` کی اجازت ہو - مالک کو ہمیشہ، مینیجر کو صرف اُس وقت جب مالک
   Settings سے ٹک کرے۔

Version اب **0.29.0 · Burgundy `#6B1F3A`** ہے (پچھلا Pine `#1E4D3B`)۔

<a id="decision-d-074"></a>

### D-74 — نمونہ دکان: ایک دن کا ڈیمو نہیں، ایک چھوٹی دکان کے **ڈھائی ماہ** (F-53)

**فیصلہ (26 اکتوبر 2026، v0.28.0 Pine):** مالک نے کہا کہ نمونہ ڈیٹا ایسا ہو جیسے یہ سسٹم کسی چھوٹی دکان پر
**دو سے ڈھائی ماہ** چل رہا ہو - پرانی سیل، پرانے کلائنٹ، سپلائر، اُدھار کھاتا، پرانے ریٹرنز، خراب مال، شفٹ کھلنا
بند ہونا، چائے، پنکھا ٹھیک کرانا۔ اب *Sample shop* ایک دن کا کام نہیں، **72 دن** لکھتا ہے۔

**کیا کیا لکھا جاتا ہے:**

| کیا | کتنا |
|---|---|
| دوائیں / کیٹگریز | 44 دوائیں، **14 شیلف** (ٹیبلٹ، کیپسول، شربت، انجیکشن، ساشے، ڈراپس، انہیلر، مرہم، سکن کیئر، وٹامن، بے بی کیئر، سینیٹری، ڈریسنگ، آلات) - نئی دکان کی اپنی پانچ کیٹگریز (Medicine، Surgical، Cosmetics، General، Baby Care) جوں کی توں رہتی ہیں، اُن کے اوپر لکھا جاتا ہے |
| کمپنیاں / سپلائر | 16 کمپنیاں (ریپ کا نام، فون، وزٹ ڈے)، 6 سپلائر |
| گاہک | 20 - دو کلینک، **تین ڈاکٹر**، چودہ اُدھار پر؛ چار کے پاس Area11 سے پہلے کا بقایا |
| بل | تقریباً **700 بل** - کیش، کارڈ، آن لائن، اسپلٹ، اُدھار؛ کچھ ڈاکٹر کے نسخے پر |
| خریداری | ہر دن ایک ایجنسی (پیر تا ہفتہ)، پرانے بل، ادھار اور ادا شدہ |
| واپسی | **16 ریٹرنز** (شیلف یا قرنطینہ Q نمبر کے ساتھ)، 3 خراب/ضائع، 2 سپلائر ریٹرن |
| کھاتہ | پرانا بقایا، مہینوں بعد آنے والی وصولیاں، ریٹرن سے کم ہونے والا اُدھار |
| خرچ | کرایہ، تنخواہ، بجلی، انٹرنیٹ، **چائے**, پٹرول، شاپنگ بیگز، **پنکھا مرمت**, شٹر اسپرنگ |
| دراز | **73 شفٹ** - صبح کھلنا، رات گنتی؛ دو دن تھوڑا/زیادہ؛ **آج کی شفٹ کھلی** |

**چار اصول (جو ٹوٹنے نہیں چاہئیں):**
1. **ایک ہی ٹرانزیکشن** - سب لکھا جائے یا کچھ نہیں۔ آدھی بنی دکان کبھی نہیں۔
2. **جس دکان میں ایک بھی بل یا خریداری ہو، وہاں نمونہ ڈیٹا نہیں** - اصلی پیسے کے ساتھ ڈیمو کبھی نہیں ملتا۔
3. **ہر جمع ہمیشہ اپنے ہی پیسوں سے بنتی ہے** - دراز کی رقم `ShiftService` والے ساتوں سطروں سے دوبارہ جوڑی جاتی ہے؛
   کوئی نمبر ہاتھ سے "لکھا" نہیں جاتا۔ ایک ٹیسٹ تمام 72 بند درازوں کو روپیہ بہ روپیہ جانچتا ہے۔
4. **میعاد والا مال کبھی نہیں بکتا** - جو بیچ ایک ماہ میں ختم ہو رہا ہو، کاؤنٹر اُسے نہیں بیچتا (یہی اصل دکان کا اصول ہے)۔
   نمونے میں ایک **میعاد گزری** بوتل اور ایک **قریبُ ال expire** بوتل شیلف پر رکھی جاتی ہے تاکہ الرٹ نظر آئیں - مگر بکتی نہیں۔

**اِس کام میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **یہ 12 نئی شرطیں (tests) یہاں نہیں چلیں** - مشین پر .NET نہیں۔ اصل ثبوت `tools\RUN-TESTS.cmd` ہے۔ البتہ اِس بار
   جنریٹر کو Python میں نقل کر کے **اصل SQLite** پر چلایا گیا: 728 بل، ہر جمع = اس کی سطریں، ہر ادائیگی = ادا شدہ رقم،
   شیلف = موومنٹس، کھاتہ اور قابلِ ادائیگی روپیہ بہ روپیہ، **0 دراز mismatch**۔ اِس نقصان نے دو اصل بگ پکڑے (میعاد کی تاریخ
   کا اُلٹا نشان، اور short-dated بیچ جو وقت سے پہلے بک گئے)۔
2. **ڈیمو ڈیٹا بھرنے میں کچھ سیکنڈ لگتے ہیں** (تقریباً 7,000 قطاریں) - ایک ہی بار چلتی ہے، نیو ڈیٹابیس پر۔
3. **یہ نمبر فرضی ہیں** - ڈیمو دکان پر کوئی اصل حساب (روزنامچہ، ٹیکس، بینک) نہ لگائیں؛ یہ صرف ڈیمو ہے۔
4. **آج کے دن کے بل دوپہر تک کے ہیں** (اونر جتنے بجے چلائے گا) - رات 9 بجے چلانے پر بھی وہی دوپہر تک کی تصویر بنے گی۔

**دوبارہ نہ ہو:** میعاد کی جانچ `Day(daysAgo - 30)` ہے (اُلٹی نہیں)؛ مختصر میعاد والا مال کبھی بک نہیں سکتا؛
تمام جمع/خرچ اپنے اپنے شفٹ کے وقت کے اندر لکھے جاتے ہیں؛ بل اور موومنٹ کے بغیر ایک بھی روپیہ یا گولی نہیں۔

**۲۲ اکتوبر ۲۰۲۶ کا اضافہ (v0.29.1 Indigo) - یہ سچ ہے کہ 0.28.0 کا نمونہ کبھی نہیں چلا:**
مالک کی مشین پر پہلی بار `tools\RUN-TESTS.cmd` چلا تو **666 میں 28 فیل** ہوئے، اور Sample shop کے صفحے نے یہی
جملہ دکھایا: *UNIQUE constraint failed: categories.name* - یعنی **کوئی ڈیمو ڈیٹا لکھا ہی نہیں گیا**، اِسی لیے ملا نہیں۔
وجہ: نئی Area11 خالی ڈیٹابیس نہیں ہوتی - پہلی بار کھلنے پر پانچ کیٹگریز خود لکھی جاتی ہیں (Medicine، Surgical،
Cosmetics، General، Baby Care) اور `categories.name` پر UNIQUE پابندی ہے۔ نمونہ اپنی "General" لکھنے لگا، ٹکرا گیا،
اور پورا ٹرانزیکشن واپس ہو گیا۔ اب `WriteCategories` پہلے موجود قطاریں پڑھتا ہے، نام **بڑے چھوٹے حروف کے فرق کے بغیر**
ملاتا ہے، اور صرف غائب لکھتا ہے - نئی دکان پر نتیجہ: **18 کیٹگریز (5 پیدائشی + 13 شیلف)**، کوئی نام دو بار نہیں۔
ایک ناکام نمونہ اب یہ بھی بتاتا ہے کہ **کہاں** رُکا (*while writing the shelves / the medicines / two and a half months of days*)۔

Version اب **0.29.1 · Indigo `#3F3D8C`** ہے (پچھلا Burgundy `#6B1F3A`)۔

<a id="decision-d-073"></a>

### D-73 — بلا بل واپسی: گاہک کے پاس پرچی نہ ہو تو بل ڈھونڈا جائے، اندازہ نہ لگایا جائے (F-20)

**فیصلہ (26 اکتوبر 2026، v0.27.0 Moss):** واپسی کے صفحے پر ایک نیا خانہ **"No bill number? Find it"** — گاہک کے پاس پرچی نہ ہو
تو دکان اُس بل کو ڈھونڈ لیتی ہے جو گاہک کو **یاد** ہے۔ ایک ہی خانے میں لکھا جاتا ہے: بل نمبر، **فون نمبر**، **گاہک کا نام**،
یا **دوا کا نام**؛ اور چاہے تو **تاریخ کی حد** (کس دن سے کس دن تک)۔

**کیا کیا ڈھونڈا جاتا ہے:**

| گاہک کیا کہتا ہے | دکان کیا ڈھونڈتی ہے |
|---|---|
| "INV-0007 تھا" | بل نمبر — **آدھا** لکھا ہو تب بھی (`0007`) |
| "میرا نمبر 0300-1234567 ہے" | فون — **ڈیش کے ساتھ، خالی جگہ کے ساتھ، یا صرف ہندسے** — تینوں ایک ہی نمبر |
| "علی رضا کے کھاتے پر تھا" | گاہک کا نام — **آدھا نام** بھی (`fatima`) |
| "پیناڈول لیا تھا" | اُس بل کی **دوا** |
| "پچھلے منگل" | تاریخ کی حد (`2026-10-20` یا `20/10/2026` یا `20-10-2026`) |

**صفحے کے چار اصول:**
1. **فہرست، اندازہ نہیں** — کبھی ایک بل خود نہیں کھلتا؛ جو بل ملے وہ فہرست میں آتا ہے (نئی سے پرانی)، اور **Open this bill**
   انسان دباتا ہے۔ ایک ہی دن کے دو پیناڈول والے بل تاریخ، گاہک اور رقم سے پہچانے جاتے ہیں۔
2. **ایک ہی دروازہ** — Open دبانے پر نمبر خود خانے میں بھر جاتا ہے اور وہی پرانی جانچ چلتی ہے جو ہاتھ سے نمبر لکھنے پر چلتی
   ہے؛ الگ راستہ نہیں، اِس لیے الگ غلطی بھی نہیں۔
3. **تلاش میں کچھ نہیں لکھا جاتا** — غلط تلاش کا نقصان صفر ہے: نہ بل بدلتا ہے، نہ اسٹاک، نہ کھاتہ۔
4. **خالی تلاش رد** — بغیر کچھ لکھے سرچ نہیں چلتی (ورنہ دکان کی **ہر** بلی آ جاتی)، اُلٹی تاریخ کی حد رد، اور نہ پڑھی جانے
   والی تاریخ کا نام لے کر بتایا جاتا ہے کہ `2026-10-20` لکھیں۔

**اِس کام میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **یہ 13 ٹیسٹ کبھی چلائے نہیں گئے** — اِس مشین پر .NET نہیں۔ البتہ اِس بار SQL اصل مائیگریٹ ڈیٹابیس پر **چلا کر** دیکھا
   گیا (تین بل، ہر صورت میں درست قطاریں)، پھر بھی اصل ثبوت `tools\RUN-TESTS.cmd` ہے۔
2. **صرف نئی 100 بلیں** — فہرست 100 پر رکتی ہے؛ دکان میں سالوں کے بل ہوں تو تاریخ کی حد سے چھوٹا کرنا پڑے گا۔ صفحہ یہ
   بات خود لکھ کر بتاتا ہے۔
3. **"hold" اور "void" بل بھی فہرست میں آ سکتے ہیں** — واپسی کی اصل جانچ بل کھلنے کے بعد ہوتی ہے (جو پہلے سے ہے)؛
   فہرست صرف راستہ دکھاتی ہے، فیصلہ نہیں کرتی۔ مگر گاہک کو یہ فرق نظر نہیں آتا، اِس لیے عملے کو بتانا ضروری ہے۔
4. **دوا کا نام اُس وقت کا ہے** — بل میں دوا کا نام اُس دن کے حساب سے محفوظ ہے (`name_snapshot`)، اِس لیے آج نام بدلنے
   سے پرانا بل اُسی پرانے نام سے ملے گا۔

**دوبارہ نہ ہو:** تلاش کبھی ایک بل "منتخب" نہیں کرتی؛ فون ڈیش/سپیس سے آزاد؛ خالی تلاش رد؛ Open اور ہاتھ سے نمبر — دونوں
ایک ہی جانچ سے گزرتے ہیں؛ تلاش کچھ نہیں لکھتی۔
Version اب **0.27.0 · Moss `#4A5D23`** ہے (پچھلا Sepia `#7A5C3E`)۔

<a id="decision-d-072"></a>

### D-72 — کلاؤڈ سنک: قطار ٹیبل کے کالم سے بنتی ہے، اور سیٹنگز میں اپنا صفحہ (F-48 کی مرمت)

**فیصلہ (26 اکتوبر 2026، v0.26.0 Nimbus):** v0.21.0 کا کلاؤڈ سنک چلتا ہوا دکھ رہا تھا، مگر **اصل Supabase نے اُسے کبھی قبول
نہیں کیا**۔ چار خامیاں نکلیں، چاروں درست ہوئیں، اور اب ہر بات ٹیسٹ سے بندھی ہے۔

**کیا خراب تھا اور کیا ہوا:**

| خرابی | پہلے کیا ہوتا تھا | اب کیا ہوتا ہے |
|---|---|---|
| بھیجی جانے والی قطار | پورا Area11 دستاویز ہی بھیجا جاتا تھا، Supabase `format` کالم ڈھونڈتا اور **پورا push رد** ہو جاتا | ٹیبل کی اپنی قطار جاتی ہے: `shop_id`, `shop_name`, `sent_at`, `version`, `payload` — دستاویز `payload` کے اندر سالم |
| `sent_at` | لکھا جاتا تھا مگر SQLite کی گھڑی کا سادہ متن | دکان کی گھڑی + آفسیٹ: `2026-10-26T14:05:00+05:00` |
| `version` | متن (`0.21.0`) جبکہ کالم `int` ہے | کالم میں **دستاویز کی شکل** کا نمبر (`1`)؛ پروگرام کا ورژن `payload` کے اندر — اور صفحہ بھی وہی دکھاتا ہے |
| سیٹنگز کا صفحہ | Spec 25.3 کہتا تھا "Settings → Cloud sync"، مگر وہ صفحہ **تھا ہی نہیں** | Settings کا پانچواں ٹیب: سوئچ، ایڈریس، ٹیبل، shop id، key |

**صفحے کے چار اصول:**
1. **سوئچ پہلے** — `sync.enabled` بند ہو تو پروگرام کلاؤڈ سے بات ہی نہیں کرتا؛ صفحہ صاف کہتا ہے *"Cloud sync is switched off"*،
   نہ کہ "فارم بھرو"۔
2. **آدھا سوئچ نہیں** — ٹک لگی ہو اور کوئی خانہ خالی ہو تو **Save ہی نہیں ہوتا**؛ اسی طرح ایڈریس `https://` کے بغیر،
   shop id میں خالی جگہ کے ساتھ، یا ٹیبل کے نام میں ڈیش کے ساتھ — تینوں **SettingsService** میں رد ہوتے ہیں، صرف سکرین پر نہیں۔
3. **key دوبارہ نظر نہیں آتی** — محفوظ ہونے کے بعد صرف `eyJh********9f2c` جیسا نشان؛ نہ بلیک باکس میں، نہ Cloud sync صفحے پر،
   اور Save کے بعد خانہ خود خالی ہو جاتا ہے۔
4. **صرف مالک کا ٹکا ہوا شخص** — جسے مالک نے cloud sync کی اجازت نہیں دی، اُس کے لیے یہ ٹیب بند رہتا ہے؛ key پوری دکان کی
   کاپی کا پاس ورڈ ہے۔

**اِس کام میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **یہ 12 ٹیسٹ کبھی چلائے نہیں گئے** — اِس مشین پر .NET نہیں؛ صرف سٹیٹک چیکر (23 جانچ، 641 کیس) پاس ہوا۔ اصل ثبوت
   `tools\RUN-TESTS.cmd` ہے۔
2. **اصل Supabase سے ایک بار بھی بات نہیں ہوئی** — ٹیسٹ ایک جھوٹے تار (fake wire) پر چلتے ہیں؛ اصل اکاؤنٹ، اصل key
   اور اصل نیٹ ورک پر پہلا **Push** مالک خود کرے اور Cloud sync صفحے پر سبز جواب دیکھے۔
3. **پرانے کالم نہیں بدلے** — Supabase کی میز کا SQL ویسا ہی ہے (Spec 25.2)؛ جو دکان پہلے SQL چلا چکی ہے، اُسے کچھ دوبارہ
   نہیں چلانا۔ مگر v0.21.0 کے ناکام push کی **کوئی قطار نہیں بنی**، اِس لیے پرانا ڈیٹا وہاں موجود ہی نہیں۔
4. **خودکار سنک اب بھی نہیں** — Spec 25.7 کے مطابق یہ کام ہاتھ سے ہے؛ انٹرنیٹ آنے پر یا ہر 15 منٹ بعد سنک اِس ورژن میں نہیں آیا۔

**دوبارہ نہ ہو:** دستاویز کبھی ٹیبل کے کالموں کی جگہ نہیں بھیجی جاتی؛ `version` کالم `int` ہے؛ key کبھی سکرین یا لاگ پر
واپس نہیں آتی؛ سوئچ بند ہو تو کلاؤڈ سے کوئی بات نہیں؛ اور "Bring the cloud data here" پھر بھی پہلے بیک اپ لیتا ہے۔
Version اب **0.26.0 · Nimbus `#3D4E63`** ہے (پچھلا Verdigris `#2E7D6F`)۔

<a id="decision-d-071"></a>

### D-71 — خریداری، گاہک/سپلائر اور نمبروں کی جانچ: ٹیسٹ ہی ثبوت ہے (F-18)

**فیصلہ (26 اکتوبر 2026، v0.25.0 Verdigris):** دکان کے وہ تین حصے جو اب تک بغیر جانچ کے تھے — **خریداری (PINV)**،
**گاہک/سپلائر کا کھاتہ** اور **ہر کاغذ کا نمبر** — اب اپنے ٹیسٹ رکھتے ہیں۔ کوئی کاروباری اصول نہیں بدلا؛ صرف وہ
باتیں لکھی گئی ہیں جو پہلے سے چل رہی تھیں، تاکہ آئندہ کوئی انہیں غلطی سے نہ توڑے۔ ٹیسٹ **صرف عوامی سروس** سے گزرتے
ہیں، اسی طرح جیسے کاؤنٹر کا بٹن گزرتا ہے — کوئی اندرونی راستہ نہیں۔

**کیا پکا کر دیا گیا:**

| حصہ | جو بات اب کبھی نہیں بدل سکتی |
|---|---|
| خریداری | ایک ڈبہ (2 × 10) = **20 گولیاں** شیلف پر؛ ایک پتی = 10؛ ایک گولی = 1 |
| خریداری کا بل | سپلائر کا بقایا = **کل − ادا**؛ بل سے زیادہ ادائیگی کل تک محدود ہو جاتی ہے |
| نمونہ (bonus) سطر | مفت اسٹاک، **قیمت 0**، اور بل میں **کبھی** شامل نہیں |
| بیچ اور تاریخ | بغیر بیچ نمبر = **انتباہ**، بیچ کا نام `NO-BATCH`؛ غلط تاریخ = انتباہ، بیچ بغیر تاریخ؛ مہینہ `2027-06` کا مطلب **`2027-06-30`** |
| کیا رد ہوتا ہے | بغیر سطر کا بل، صفر مقدار، اور کیشیئر — اور کچھ نہیں لکھا جاتا |
| ایک فون، ایک کھاتہ | دوسرا گاہک اُسی فون پر رد؛ پیغام میں پہلے والے کا **نام** آتا ہے؛ فون خالی چھوڑنا ہمیشہ جائز |
| گاہک کی قسم | نامعلوم قسم خاموشی سے `normal`؛ **ڈاکٹر ڈاکٹر ہی رہتا ہے** (اُس کا ریٹ اسی سے ہے) |
| سپلائر کی ادائیگی | `PAY-nnnn`؛ بقایا سے زیادہ رد؛ **صفر یا کریڈٹ** کھاتے پر کچھ ادا نہیں ہوتا |
| سپلائر واپسی | `SR-nnnn`؛ مقدار شیلف سے کم، بقایا اُتنی ہی **credit note** سے کم؛ نقد واپس ملے تو کھاتہ **نہیں** ہلتا؛ پانچ وجوہ میں سے ایک لازم؛ صرف مالک یا منیجر |
| نمبر | ہر کاغذ کا اپنا کاؤنٹر — `INV`, `PINV`, `RET`, `PR`, `SR`, `ST`, `Q`, `H` |
| نمبر کی سیٹنگ | prefix اور ہندسوں کی گنتی **Settings** سے؛ کاؤنٹر صفر ہو تو ایک؛ انجان قسم = نمبر بنانے سے **انکار** |
| نمبر کبھی دہرایا نہیں | پروگرام بند کر کے کھولنے کے بعد بھی اگلا بل اگلا ہی نمبر لیتا ہے |

**تین اصول جو ٹیسٹ خود مانتے ہیں:**
1. **اصل دکان کو ہاتھ نہیں** — ہر ٹیسٹ اپنا الگ عارضی ڈیٹابیس بناتا ہے؛ `C:\ProgramData\Area11` کو کوئی ٹیسٹ نہیں چھوتا۔
2. **ٹیسٹ کاروبار نہیں بدلتا** — ٹیسٹ لکھنے سے کوئی رقم، کوئی اسٹاک، کوئی اجازت نہیں بدلی؛ جو تھا وہی رہا، صرف لکھا گیا۔
3. **ایک نمبر، ایک کاغذ** — ایک بار جاری ہوا نمبر واپس نہیں ہوتا؛ کاغذ ضائع ہو جائے تو نمبر پھر بھی خرچ ہو چکا۔

**اِس کام میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **یہ 36 ٹیسٹ کبھی چلائے نہیں گئے** — جس مشین پر یہ لکھے گئے وہاں .NET نہیں تھا؛ صرف سٹیٹک چیکر (23 جانچ) پاس ہوا۔
   اصل ثبوت دکان کے کمپیوٹر پر `tools\RUN-TESTS.cmd` ہے — اُس کا **Failed: 0** اور **629 کیس** ہونا ضروری ہے۔
   اگر وہاں کوئی ٹیسٹ سرخ آیا تو **پروگرام نہیں، ٹیسٹ** پہلے دیکھا جائے گا (جیسا v0.18.0 اور v0.22.1 میں ہوا)۔
2. **ٹیسٹ پرنٹ نہیں کرتا** — کاغذ، پرنٹر اور سکینر اِس جانچ میں شامل نہیں؛ وہ SYSTEM → *Printer & scanner* کے چھ اقرار سے ثابت ہوتے ہیں۔
3. **ٹیسٹ ہاتھ سے بھری ہوئی delivery نہیں ہے** — اصل ڈبوں والا بل، اصل سپلائر کا نام اور اصل پیسہ مالک خود ایک بار درج کرے، تب یہ حصہ "دیکھا ہوا" ہوگا (F-09 ابھی 🟡 ہے)۔

**دوبارہ نہ ہو:** ٹیسٹ اصل ڈیٹابیس کو نہیں چھوتے؛ نمونہ سطر کبھی بل میں نہیں؛ بقایا کا حساب ہمیشہ `کل − ادا`؛
نمبر کبھی دوبارہ جاری نہیں؛ اور ٹیسٹ پاس ہونے کا مطلب یہ نہیں کہ دکان کے پرنٹر پر بھی سب ٹھیک ہے۔
Version اب **0.25.0 · Verdigris `#2E7D6F`** ہے (پچھلا Sage `#5F7161`)۔

<a id="decision-d-070"></a>

### D-70 — غلط ہجے والی دوا بھی مل جائے، مگر اندازہ کبھی بل نہ بنے (F-50)

**فیصلہ (26 اکتوبر 2026، v0.24.0 Sage):** کاؤنٹر کا سرچ باکس اور **Products** کا صفحہ اب غلط ہجے برداشت کرتے ہیں۔
یک اصول میں: **پہلے بالکل ویسا ہی ڈھونڈو؛ نہ ملے تو قریب کی دوائیں دکھاؤ اور صاف کہو کہ یہ اندازہ ہے۔**

**کیسے کام کرتا ہے:**

| بات | فیصلہ |
|---|---|
| پہلے کیا | عام (exact) تلاش — نام، سالٹ، بارکوڈ، ریک۔ **جو مل جائے، اُسے کبھی شک میں نہیں ڈالا جاتا** |
| نہ ملے تو | صرف تب قریب کی دوائیں، اور لسٹ کے اوپر ایک سطر: *"Nothing is spelt \"panadl\". Closest: Panadol 500mg. Check the box before you bill it."* |
| کتنی غلطی معاف | 5–7 حروف: **1** غلطی؛ 8–11: **2**؛ لمبے نام: **3**؛ **5 سے کم حروف: صفر** — "zink" ایک ہی حرف سے "Zinc" ہے اور ایک ہی حرف سے ہر چار حرفی دوا |
| حروف کی جگہ بدلنا | **ایک** غلطی گنی جاتی ہے (Damerau-Levenshtein) — `augmnetin` → *Augmentin* |
| کیا نظر انداز ہوتا ہے | طاقت اور پیکنگ کے الفاظ: `500mg`, `tablets`, `syrup`, `injection` — ورنہ ہر شربت ہر شربت سے مل جاتا |
| سالٹ | سالٹ بھی ڈھونڈا جاتا ہے: `omeprazol` → *Risek* |
| ہر لفظ | ٹائپ کیا ہوا **ہر** لفظ کہیں نہ کہیں ملنا چاہیے — `panadol xyzzy` کچھ نہیں دیتا |
| دکان کے فلٹر | کیٹگری / کمپنی / کم اسٹاک کے فلٹر اندازے میں بھی برقرار رہتے ہیں |

**"اندازہ کبھی بل نہیں بنتا" — تین اصول:**
1. **Enter اب بھی بارکوڈ ہے** — سرچ باکس میں Enter دبانے سے صرف سکین ہوتا ہے؛ کوئی اندازہ ٹوکری میں نہیں جاتا۔
2. **ٹوکری میں ڈالنے کے لیے الگ بٹن** — *Add to cart* انسان خود دباتا ہے، اُس کے بعد ہی سامان بل میں آتا ہے۔
3. **صفحہ خود کہتا ہے** — اندازے والی لسٹ پر امبر (نمایاں) سطر آتی ہے، خاموشی سے نہیں۔

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **بہت غلط ہجے نہیں ملیں گے** — `amoxilin` (Augmentin کا سالٹ) 3 حروف کی دوری پر ہے، اِس لیے نہیں ملے گا۔
   یہ غلطی نہیں، **حفاظت** ہے: ڈھیلی تلاش ایک دن غلط ڈبہ پکڑا دے گی۔
2. **چھوٹے نام (4 حرف یا کم) صرف پورے ہی ملتے ہیں** — `Zinc`, `ORS` وغیرہ کے لیے ہجے درست چاہیے۔
3. **یہ "سمجھ" نہیں ہے** — پروگرام یہ نہیں جانتا کہ مریض کو کیا چاہیے؛ وہ صرف **قریب کے نام** دکھاتا ہے۔
   فیصلہ ہمیشہ اُس شخص کا ہے جو ڈبہ ہاتھ میں پکڑے کھڑا ہے — اسی لیے لسٹ پر "Check the box" لکھا آتا ہے۔
4. **اندراج کی رفتار** — نہ ملنے پر پوری فہرست ایک بار دیکھی جاتی ہے؛ ہزاروں دوائیوں والی دکان میں بھی یہ
   معمولی وقفہ ہے، مگر بہت بڑی فہرست میں پہلا حرف دیر سے لگے گا۔

**دوبارہ نہ ہو:** مل جانے والی تلاش کو کبھی اندازے سے نہیں ملایا جاتا؛ 5 سے کم حروف پر کوئی قربت نہیں؛
ہر ٹائپ شدہ لفظ لازم؛ Enter = سکین؛ بغیر انسان کے دبائے کوئی دوا بل میں نہیں آتی۔
Version اب **0.24.0 · Sage `#5F7161`** ہے (پچھلا Basil `#2F6B4F`)۔

<a id="decision-d-069"></a>

### D-69 — نمونہ دکان: نئی دکان کی ہر سکرین پر کام نظر آئے (F-53)

**فیصلہ (26 اکتوبر 2026، v0.23.0 Basil):** SYSTEM میں نیا صفحہ **Sample shop** — صرف مالک کے لیے۔ ایک بٹن
نئی Area11 کو ایک **حقیقی دکان کے ایک دن** جیسا بنا دیتا ہے، تاکہ ہر صفحہ "کچھ نہیں" کے بجائے کام کرتا نظر آئے،
اور نیا عملہ اِس پر مشق کر سکے۔

**کیا کیا لکھا جاتا ہے (ایک ہی ٹرانزیکشن میں — سب یا کچھ نہیں):**

| صفحہ | نمونہ |
|---|---|
| دوائیں | 20 دوائیں، 7 کیٹگری (گولیاں، شربت، انجیکشن، بچوں کا سامان، جِلد، سرجیکل)، ہر ایک کی کمپنی، ریٹ، ریک، بارکوڈ |
| بیچ | ہر دوا کے 1–2 بیچ: صحت مند، **قریبُ الیوم** (90 دن)، **ایک expired**، **ایک بالکل ختم** |
| کمپنیاں | 12 کمپنیاں، ہر ایک کے میڈیکل ریپ کا نام، فون اور **وزٹ کا دن** |
| سپلائر | 4 سپلائر، اور ایک خریداری کا **بقایا** (ادھار) |
| گاہک | 8 گاہک — دو کے پاس Area11 سے پہلے کا کھاتہ |
| خریداری | 4 بل (PINV)، ایک بغیر ادائیگی |
| بل | 15 دن میں **12 بل** — نقد، آن لائن، کارڈ، split اور کھاتہ؛ ایک ادھورا ادا، ایک پورا ادھار |
| واپسی | 2 — ایک **شیلف پر واپس**، ایک **قرنطینہ** اپنے Q نمبر کے ساتھ |
| باقی | سپلائر واپسی (SR)، بلا بل واپسی (PR)، اسٹاک ٹیل (ST)، ایک بند شفت، 3 خرچ، 2 drawings، 2 اپنے فیلڈ، 1 رکھی ہوئی ٹوکری |

**حساب کا اصول (یہی اِس فیچر کی جان ہے):** ہر بل کا ٹوٹل اپنی سطروں کے برابر؛ ہر بل کی ادائیگی = اُس کی `payments`
کی رقم؛ اور **شیلف پر اسٹاک = اُس کے اپنے stock_movements کا مجموعہ** — یعنی نمونہ دکان اپنی ہی تاریخ سے جھوٹ
نہیں بولتی۔ اسی لیے کوئی رپورٹ غلط نہیں آتی۔

**حفاظت کے چار اصول:**
1. صرف **مالک** — کیشیئر کے ہاتھ نمونہ پیسہ کبھی نہیں۔
2. صرف **نئی دکان** میں: اگر ایک بھی بل یا خریداری موجود ہو تو صفحہ **انکار** کرتا ہے (اصل پیسہ نمونہ سے نہیں ملتا)۔
3. **ایک ہی بار** — دوسری بار صفحہ کہتا ہے پہلے ہی موجود ہے۔
4. **ٹک لازمی** ("یہ نمونہ ڈیٹا ہے") اور بلیک باکس میں **ایک** سطر (`sample_shop`)۔

**نمبر آگے بڑھا دیے جاتے ہیں:** نمونے کے بعد دکان کا پہلا اصل بل `INV-0013` بنتا ہے — کوئی نمبر ٹکراتا نہیں۔

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **پروگرام یہ قطاریں بعد میں نہیں مٹاتا** (D-00b)۔ اگر یہ اصل دکان میں ڈال دیا جائے تو نمونہ پیسہ حساب میں شامل
   رہے گا۔ اسی لیے شرط ہے: صرف اُس دکان میں جہاں ایک بھی بل نہ ہو۔ کسی پرانی دکان کے لیے یہ صفحہ **نہ کھولیں**۔
2. **نمبر جعلی ہیں** (نام اصل برانڈز کے ہیں، قیمتیں اور بل ایجاد شدہ) — اِن سے کوئی کاروباری فیصلہ نہ کریں۔
3. **بیک اپ پہلے:** اگر واقعی پرانی دکان میں ڈالنا ہو تو پہلے *Backup & restore* سے زپ بنائیں؛ واپسی کا واحد راستہ
   وہی restore ہے۔

**دوبارہ نہ ہو:** ایک بھی بل ہو تو انکار؛ دوسری بار انکار؛ مالک کے سوا کوئی نہیں؛ ایک ٹرانزیکشن؛ ایک بلیک باکس سطر؛
نمبر کاؤنٹر آگے۔
Version اب **0.23.0 · Basil `#2F6B4F`** ہے (پچھلا Cinnabar `#A63A2B`)۔

<a id="decision-d-068"></a>

### D-68 — پرنٹر کا انتخاب، اور "code 6" کا اصل راز (F-46 کی مرمت)

**فیصلہ (26 اکتوبر 2026، v0.22.1 Cinnabar):** مالک نے دکان پر پہلی بار **Print test slip** دبایا تو پروگرام نے
کہا: **"the print job was refused by Windows (code 6)"**۔ غلطی کیبل کی نہیں تھی، **پروگرام کی** تھی: جب
Settings میں پرنٹر کا نام خالی ہو تو پرانا کوڈ ونڈوز سے "ڈیفالٹ پرنٹر" نہیں مانگتا تھا بلکہ
`OpenPrinter(NULL)` کرتا تھا — یہ **پرنٹ سرور** کا ہینڈل ہے، پرنٹر کا نہیں؛ اور اُس ہینڈل پر نوکری بھیجنے سے
ونڈوز **کوڈ 6** (غلط ہینڈل) دے کر منع کر دیتی ہے۔ اب:

| پہلے | اب |
|---|---|
| نام خالی → پرنٹ سرور کا ہینڈل → کوڈ 6 | نام خالی → ونڈوز سے **ڈیفالٹ پرنٹر کا نام** (`GetDefaultPrinter`) → اُسی نام سے پرنٹ |
| پرنٹر کا نام ہاتھ سے لکھنا (Settings میں) | صفحہ **SYSTEM → Printer & scanner** پر ونڈوز کے **تمام پرنٹروں کی فہرست** دکھاتا ہے؛ ماؤس سے چنیں، **فوراً محفوظ** |
| صرف "پرنٹر نے جواب نہیں دیا" | ہر کوڈ کا اپنا جملہ: 2 (نہیں ملا)، 5 (اجازت نہیں)، **6** (پرنٹر نہیں چنا)، 87، 1722 (spooler بند)، 1801 (نام غلط)، 3012 (پورٹ) |
| کوئی ڈرائیور نہ ہو تو خالی صفحہ | صاف جملہ + **Open Windows printers** بٹن (ونڈوز کی اپنی فہرست، جہاں ڈرائیور لگتا ہے) |

**دو اصول:** (1) پرنٹر کا نام **کبھی خود سے نہیں بدلتا** — اگر محفوظ نام اِس کمپیوٹر پر نہ ملے تو فہرست میں
دکھایا جاتا ہے تاکہ مالک دیکھ سکے؛ (2) پرنٹ ناکام ہو تو **بل پہلے ہی محفوظ ہوتا ہے** (Z-07) — کاغذ نہ نکلے تو
بیچا ہوا سامان واپس نہیں ہوتا، صرف پیغام آتا ہے۔

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **پرنٹر کی فہرست وہی ہے جو ونڈوز جانتا ہے۔** اگر ڈرائیور نہ لگا ہو تو Area11 خود پرنٹر نہیں بنا سکتا —
   پہلے ونڈوز میں ڈرائیور لگائیں، پھر Refresh۔
2. **یہ صفحہ پرنٹر کا "ٹھیک ہونا" ثابت نہیں کرتا** — یہ صرف کاغذ نکالتا ہے۔ پیمانے والی لائن، کٹائی، سکینر
   اور اصل بل — یہ چھ ٹک اب بھی مالک خود لگاتا ہے (D-65)۔
3. **ہر نئی مشین پر پرنٹر دوبارہ چننا پڑ سکتا ہے** (نام ونڈوز کے حساب سے مقامی ہوتا ہے، جیسے
   "EPSON TM-T82 Receipt")؛ اسی لیے فہرست موجود ہے، نام یاد رکھنے کی ضرورت نہیں۔

**دوبارہ نہ ہو:** `OpenPrinter(NULL)` کبھی نہیں — ڈیفالٹ پرنٹر **نام سے** مانگا جاتا ہے؛ کوڈ 6 کی سطر
صفحہ اور بلیک باکس دونوں میں جاتی ہے؛ پرنٹر بند ہو تو صفحہ نہیں رکتا (Z-07)۔
Version اب **0.22.1 · Cinnabar `#A63A2B`** ہے (پچھلا Harbour `#3B5C7F`)۔

<a id="decision-d-067"></a>

### D-67 — بلوں کی فہرست: کوئی بل ڈھونڈو، اور وہی پرچی دوبارہ چھاپو (F-52)

**فیصلہ (26 اکتوبر 2026، v0.22.0 Harbour):** SELL کے گروپ میں نیا صفحہ **Bills**۔ ایک جملے میں:
**جس بل کی پرچی گم ہو جائے، وہی بل اِسی صفحے سے دوبارہ چھپتی ہے — اور حساب بالکل وہی رہتا ہے۔**

**فہرست:** سب سے نیا بل سب سے اوپر۔ تلاش بل کے نمبر، گاہک کے نام یا فون سے؛ ساتھ تاریخ کی حد
(آج / 7 دن / 30 دن، یا دو تاریخیں خود لکھیں)، ادائیگی کا طریقہ اور بل کی حالت۔ بغیر تاریخ کے
**آخری 30 دن** دکھتے ہیں، اور ایک وقت میں زیادہ سے زیادہ **500 بل** — حد پوری ہو تو صفحہ خود کہتا ہے
"تاریخیں تنگ کریں"، خاموشی سے کچھ نہیں کٹتا۔ غلط تاریخ (جیسے `31-12-2026`) یا اوندھی حد
**جملے** میں مسترد ہوتی ہے، خالی فہرست سے نہیں۔

**ایک بل کھولو تو کیا ملتا ہے:** اُس کی ہر سطر (دوا، تعداد، ریٹ، سطر کا حساب)، آنے والا پیسہ
(ادائیگیاں، طریقہ اور وقت)، رعایت / ٹیکس / گولائی، اور کھاتے پر **باقی**۔ ساتھ وہ **واپسیاں** جو
اِسی بل سے نکلیں — ہر ایک کا اپنا نمبر (`RET-…`)، کتنی واپس ہوئی، نقد یا کھاتے سے کم، اور سامان
**شیلف** پر گیا یا **قرنطینہ** میں۔ وہیں سے واپسی کی پرچی بھی دوبارہ چھپتی ہے (Spec 14.3.2)۔

**دوبارہ پرنٹ کے چار اصول:**

1. **وہی بلڈر، وہی نمبر:** پرچی `ReceiptService` ہی بناتا ہے جو اصل پرچی بنا کر چھاپا تھا، اور
   اعداد **محفوظ قطاروں** سے آتے ہیں — آج کا ریٹ، آج کی رعایت یا آج کا اسٹاک اُس میں داخل نہیں ہو سکتا۔
   چنانچہ اگلے مہینے نکالی گئی نقل وہی کہتی ہے جو اُس دن گاہک گھر لے گیا۔
2. **پہلے دیکھو، پھر چھاپو:** "What will print" میں کاغذ **حرف بحرف** نظر آتا ہے، اُسی چوڑائی پر
   جو Settings میں ہے (**58 mm پر 32 حروف، 80 mm پر 48**)۔ آخری ہندسہ یہاں گم ہو تو پرنٹر پر بھی گم ہے — کاغذ
   ضائع ہونے سے پہلے پتہ چل جاتا ہے۔
3. **ایک پرنٹ، ایک لائن:** ہر کامیاب پرنٹ کے بعد بلیک باکس میں **ایک** لائن — `sale_reprint` (بل کا
   نمبر اور کل رقم) یا `return_reprint` (واپسی کا نمبر)۔ پرنٹ ہو جائے اور لائن نہ لکھ سکے تو صفحہ
   صاف کہتا ہے کہ بلیک باکس نے درج نہیں کیا (آدھا سچ نہیں بولتا)۔
4. **کچھ نہیں بدلتا:** یہ صفحہ نہ بل بناتا ہے، نہ بل مٹاتا، نہ اسٹاک، نہ کھاتہ، نہ ایک روپیہ۔
   پرانا بل ٹھیک کرنے کا واحد راستہ **واپسی** ہے (F-09/F-10) — تاریخ کو پیچھے سے لکھنا کوئی بٹن نہیں۔

**اجازت:** `Modules.Sales` — یعنی جو شخص کاؤنٹر پر بل بنا سکتا ہے وہ اپنے بنائے بل کی نقل چھاپ سکتا ہے؛
یہ مالک کے لیے مخصوص نہیں۔ جس کے پاس یہ اجازت نہیں، اُس کے مینو میں صفحہ ہی نہیں آتا، اور سروس
بھی اُسے سختی سے روکتی ہے (XAML چھپانا حفاظت نہیں)۔

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **نقل اصل سے بالکل ویسی ہی ہے — کوئی "نقل / DUPLICATE" کی مہر نہیں۔** ایک گاہک دو پرچیاں لے کر
   دو الگ دعوے کر سکتا ہے، یا کوئی عملہ خالی بل بنا کر بعد میں اسٹاک کے خلاف استعمال کر سکتا ہے۔
   اصل بچاؤ **بلیک باکس کی لائن** ہے (کون، کب، کتنی رقم) اور یہ کہ پرنٹ صرف اُس کے ہاتھ لگے جو
   اجازت رکھتا ہے۔ اگر آپ چاہیں کہ ہر نقل پر لکھا آئے "DUPLICATE — <تاریخ>"، یہ الگ فیصلہ ہوگا
   (پرچی کی شکل بدلے گی)۔
2. **پرانی پرچی پر پرانا ریٹ ہی چھپے گا، چاہے آج ریٹ بڑھ گیا ہو۔** یہ غلطی نہیں — یہی ثبوت ہے؛
   مگر گاہک کو سمجھانا پڑ سکتا ہے کہ آج کا ریٹ الگ ہے۔
3. **500 بل کی حد:** بہت پرانا مہینہ ایک نظر میں نہیں آئے گا؛ تاریخیں تنگ کرنی ہوں گی۔ (حد نہ رکھنے
   سے کمزور کمپیوٹر پر صفحہ منجمد ہو سکتا ہے، جو دکان میں سب سے مہنگا وقفہ ہے۔)

**دوبارہ نہ ہو:** دوبارہ پرنٹ کبھی نیا بل نہیں بناتا (نہ `sales` میں قطار، نہ نمبر کاؤنٹر آگے)۔
گاہک کا نام یا فون خالی ہو تو "Walking customer" لکھا آتا ہے، خالی خانہ نہیں۔ ادھار بل کا
"باقی" صفر ہو تو ڈیش، اور کوئی ادائیگی نہ ہو تو پیسے والا خانہ چھپتا ہی نہیں۔
Version اب **0.22.0 · Harbour `#3B5C7F`** ہے (پچھلا Ochre `#8F6400`)۔

<a id="decision-d-066"></a>

### D-66 — کلاؤڈ سنک: دکان کا ڈیٹا، گھر تک ایک نقل (F-48)

**فیصلہ (26 اکتوبر 2026، v0.21.0 Ochre):** SYSTEM میں نیا صفحہ **Cloud sync**۔ اصول ایک جملے میں:
**اِس کمپیوٹر کا ڈیٹا ہمیشہ اصل ہے؛ کلاؤڈ صرف ایک نقل ہے۔**

**تین بٹن، تین مختلف کام:**

1. **Push** — دکان کا ڈیٹا ایک دستاویز میں بنا کر بھیجتا ہے: دوائیں، بیچ، گاہک، سپلائر، کیٹگری، کمپنی **پوری**؛
   بل، خریداری، ادائیگی، خرچ **آخری 90 دن** کے۔ تصاویر نہیں جاتیں (وہ زپ بیک اپ میں ہیں)۔
2. **See what the cloud has** — کلاؤڈ کی کاپی پڑھتا ہے اور **کچھ نہیں لکھتا**؛ ہر ٹیبل کی قطاریں "کلاؤڈ / یہاں / فرق"
   کی صورت میں دکھاتا ہے، تاکہ باسی یا خالی کاپی ہاتھ لگانے سے پہلے نظر آ جائے۔
3. **Bring the cloud data here** — صرف اُس وقت چلتا ہے جب ٹک لگے؛ پہلے **بیک اپ** لیتا ہے، پھر ایک ہی
   **ٹرانزیکشن** میں لکھتا ہے۔

**حفاظت کے اصول (یہی اِس فیچر کی جان ہیں):** کوئی قطار **مٹتی نہیں** — کلاؤڈ میں نہ ہو تو یہاں والی اپنی جگہ
رہتی ہے؛ نامعلوم ٹیبل یا کالم **نظر انداز** ہوتے ہیں، اس لیے باہر سے آیا ہوا کالم نام کبھی SQL تک نہیں پہنچتا؛
ایک خراب قطار پوری کارروائی **واپس** کر دیتی ہے؛ ہر push اور pull پر بلیک باکس میں صرف **ایک** لائن
(`sync_push` / `sync_apply`)؛ Key کبھی بلیک باکس میں نہیں جاتی اور صفحہ اُس کے صرف پہلے/آخری چار حرف دکھاتا ہے۔

**اجازت:** مینیجر کو یہ اجازت بذاتِ خود نہیں ملتی — مالک **Settings → Staff** میں کسی ایک شخص کو دے سکتا ہے۔

**اس فیچر میں یہ نقصان ہے:** "Bring" کلاؤڈ کی **پرانی** قطاریں اِس کمپیوٹر کی نئی قطاروں پر لکھ دیتا ہے — پروگرام
مٹاتا نہیں، مگر ڈیٹا باسی ہو سکتا ہے؛ اصل بچاؤ بیک اپ اور ٹک ہے، اسی لیے روزمرہ کام میں صرف **Push** کرنا ہے۔
دوسرا نقصان: API key ایک پاس ورڈ کی طرح ہے — لیک ہو جائے تو کوئی دکان کا ڈیٹا کلاؤڈ سے پڑھ سکتا ہے؛ اسی لیے
**anon** key، Supabase کی row-level security، اور کسی کے ساتھ اشتراک نہ کرنا۔

**دوبارہ نہ ہو:** انٹرنیٹ نہ ہو تو دکان کا کام کبھی نہیں رکتا (Z-07)؛ URL یا key خالی ہوں تو صفحہ صرف سیٹنگز
مانگتا ہے؛ 90 دن سے پرانا ڈیٹا نہیں جاتا؛ 401 / 404 / 429 / انٹرنیٹ — ہر ایک کا اپنا سیدھا جملہ ہے۔
Version اب **0.21.0 · Ochre `#8F6400`** ہے (پچھلا Pebble `#57534E`)۔

**تکنیکی اصلاح (26 اکتوبر 2026 — v0.35.16 Glaucous؛ مالک کے بعد کے `next` پر):** اصل code review اور
SQLite rehearsal میں ثابت ہوا کہ حالیہ payment کسی 90 دن سے پرانے sale/purchase سے جُڑی ہو سکتی ہے، اور
migration 024 کے بعد provisional return سے بھی۔ پرانا document parent نہ بھیجتا تو دوسرے database پر
`FOREIGN KEY constraint failed` آتا۔ Link مٹانا یا payment چھپانا money کے اصول کی خلاف‌ورزی ہوتی، اس لیے وہ
راستہ نہیں اپنایا گیا۔

اب **format 2 / 15 tables** ہیں: حالیہ financial headers اور lines وہی 90 دن کے bulk reads سے، مگر جن
پرانے parents کا حوالہ موجود ہو وہ اپنی تمام lines کے ساتھ شامل ہیں۔ غیر متعلقہ پرانا بل صرف پرانا ہونے
کی وجہ سے نہیں جاتا۔ PR header، items اور sale-line allocations بھی سفر کرتے ہیں۔ Status، Preview اور
Push ایک ہی dependency-complete document reader استعمال کرتے ہیں؛ format 1 پڑھنا برقرار ہے، پرانا Area11 format 2 کو apply کرنے کے بجائے
اپڈیٹ مانگے گا۔ Switch/configuration/future format backup سے پہلے رد ہیں، NULL id نیا مقامی record نہیں
بناتی، اور Refresh/Push پرانی preview کو apply سے ہٹا دیتا ہے۔

D-66 کا اصل فیصلہ نہیں بدلا: مقامی database اصل ہے، ٹک + backup + ایک transaction لازم ہیں، کوئی row
نہیں مٹتی، key خفیہ رہتی ہے۔ **Cloud مکمل machine backup نہیں**؛ مکمل restore کے لیے Area11 کا zip backup
لازم ہے۔ **860 written cases، 51 static checks، 3 SQLite round-trips اور 5/5 guard injections** مقامی
ثبوت ہیں؛ اصل Supabase یا Windows/xUnit نتیجہ نہیں۔ مطلوبہ موجودہ run **`ALL GREEN - 860 of 860`** ہے۔

<a id="decision-d-065"></a>

### D-65 — پرنٹر اور سکینر کا ٹیسٹ، دکان کے اپنے کاغذ پر (F-46)

**فیصلہ (26 اکتوبر 2026، v0.20.0 Pebble):** SYSTEM میں نیا صفحہ **Printer & scanner**۔ یہ صفحہ کوئی بل نہیں بناتا؛
یہ ایک **ٹیسٹ پرچی** پرنٹ کرتا ہے جس پر پیمانہ (ruler) پوری لائن بھرتا ہے — **58 mm پر 32 حروف، 80 mm پر 48 حروف** —
تاکہ آخری ہندسہ گم ہوتے ہی پتا چل جائے کہ کاغذ کی چوڑائی غلط ہے، بغیر پیمائش کے۔ یہی چوڑائی کا اصول ہر بل استعمال کرتا ہے
(`ReceiptService.ColumnsForMillimetres`)، اس لیے پرچی کبھی ایسی چوڑائی ثابت نہیں کر سکتی جو بل استعمال نہ کرتے ہوں۔

**سکینر:** ایک خانہ جس میں سکینر خود لکھتا ہے (USB سکینر کی بورڈ کی طرح کام کرتا ہے)۔ کوڈ کاؤنٹر والے
`BarcodeService.Find` سے ڈھونڈا جاتا ہے، اس لیے وہ سکینر کبھی پاس نہیں ہو سکتا جسے کاؤنٹر مسترد کرے۔ دکان کی فہرست میں
نہ موجود کوڈ بھی **"سکینر نے لکھا"** کے طور پر محفوظ ہوتا ہے — ٹیسٹ سکینر کا ہے، دوا کا نہیں۔

**چھ باتیں** جنہیں صرف آنکھ سے دیکھا جا سکتا ہے، اور صرف وہی شخص ٹک کرتا ہے جو پرنٹر کے پاس کھڑا ہے: پرچی چھپی،
کچھ کٹا نہیں، کاغذ کٹا، سکین ٹائپ ہوا، دوا ملی، اور ایک **اصل بل** ٹھیک چھپا۔ **ٹک نہ لگے تو ایک سطر لکھنا لازمی ہے** —
پرنٹر کا خراب ہونا ایک حقیقت ہے، غلطی نہیں؛ اگلا پڑھنے والا جاننا چاہیے کہ کیا ٹھیک کرنا ہے۔

**محفوظ:** تاریخ، شخص، چوڑائی اور ٹک — پانچ سادہ سیٹنگز (`hardware.testedAt` / `testedBy` / `note` / `testedWidth` /
`passed`) میں، اور بلیک باکس میں صرف **ایک** لائن (`hardware_test`)۔ کاغذ 58 سے 80 ہو جائے تو پرانا ریکارڈ **باسی**
ہو جاتا ہے اور صفحہ خود کہتا ہے کہ پرچی دوبارہ چھاپیں (کیونکہ وہ ٹک دوسرے کاغذ کے تھے)۔

**اس فیچر میں یہ نقصان ہے:** ٹک **اُس لمحے** کی گواہی ہے۔ ایک پرنٹر جو آج ٹھیک چھاپ رہا ہے، کل رول یا کٹر خراب کر سکتا ہے —
صفحہ اُسے نہیں پکڑ سکتا۔ اصل امتحان ہر روز کا پہلا اصل بل ہے، اور اسی لیے بل چھپنے کے بعد ہی **پرچی سنبھالنے** کو کہا گیا ہے۔

**دوبارہ نہ ہو:** پرنٹر بند ہو یا کاغذ ختم ہو تو صفحہ کبھی رُکتا نہیں (Z-07)؛ کوئی بل، کوئی اسٹاک، کوئی پیسہ نہیں بدلا۔
Version اب **0.20.0 · Pebble `#57534E`** ہے (پچھلا Sangria `#8A1C4B`)۔

<a id="decision-d-064"></a>

### D-64 — انسٹالر: ایک ڈبل کلک، پروگرام Program Files میں، ڈیٹا ProgramData میں (F-47)

**فیصلہ (25 اکتوبر 2026، v0.19.0 Fern):** اب Area11 ایک **انسٹالر** سے لگتی ہے۔ بلڈ کمپیوٹر پر ایک بار
`tools\MAKE-INSTALLER.cmd` چلائیں — وہ خود کو ساتھ لے کر چلنے والی (self-contained) کاپی بناتا ہے اور
`dist\Area11-setup` فولڈر (اور اُسی کا `.zip`) تیار کرتا ہے۔ دکان کے کمپیوٹر پر اُس فولڈر میں
**`INSTALL-AREA11.cmd`** پر ڈبل کلک، ونڈوز کی اجازت پر **Yes** — بس۔

| بات | فیصلہ |
|---|---|
| پروگرام کہاں | `C:\Program Files\Area11` — اپ ڈیٹ پر بدلتا ہے، اَن انسٹال پر جاتا ہے |
| دکان کا ڈیٹا کہاں | `C:\ProgramData\Area11` — **کبھی نہیں** بدلتا، **کبھی نہیں** مٹتا (D-19) |
| اپ ڈیٹ | وہی انسٹالر دوبارہ چلائیں — پروگرام کی فائلیں بدلتی ہیں، بل اور کھاتے ویسے ہی رہتے ہیں |
| .NET؟ Python؟ | کچھ نہیں چاہیے — دونوں پروگرام کے اندر سفر کرتے ہیں، انٹرنیٹ بھی نہیں چاہیے |
| آئیکن | ڈیسک ٹاپ اور سٹارٹ مینو پر، اور اُس کمپیوٹر پر **ہر** شخص کے لیے (Public desktop) |
| اَن انسٹال | "Add or remove programs" میں Area11، یا سٹارٹ مینو کا `Uninstall Area11`، یا `UNINSTALL-AREA11.cmd` |
| اَن انسٹال پر ڈیٹا | **نہیں مٹتا۔** اَن انسٹالر آخری سطر میں ڈیٹا کا راستہ لکھ کر چلا جاتا ہے |
| صرف تین چیزیں روک سکتی ہیں | ونڈوز build 17763 (1809) سے پرانی · 600 MB سے کم جگہ · نہ پروگرام نہ .NET SDK |
| انسٹالر خود ٹھیک کرتا ہے | پرنٹ اسپولر چالو · پرنٹر نہ ہو تو **Microsoft Print to PDF** · `Users` کو دکان کے فولڈر کی لکھنے کی اجازت |
| پرنٹر نہ ہونا | انسٹال **نہیں** رکتا — پرچی PDF میں بھی نکل سکتی ہے (Z-07) |
| چلتا ہوا کاؤنٹر | انسٹالر زبردستی بند نہیں کرتا؛ کہتا ہے "Area11 بند کریں، پھر Enter دبائیں" |
| پرانا پورٹیبل طریقہ | `START-AREA11.bat` بھی ویسے ہی چلتا ہے — دونوں ایک ہی دکان کا فولڈر پڑھتے ہیں |

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**

1. **اجازت والی لائن سب سے اہم ہے۔** انسٹالر `C:\ProgramData\Area11` پر `Users` کو لکھنے کی اجازت دیتا ہے۔
   اگر یہ لائن ناکام ہو جائے اور کیشیئر اپنے الگ ونڈوز اکاؤنٹ سے Area11 کھولے، تو پروگرام اُس کے اپنے
   `%LocalAppData%` میں نیا ڈیٹابیس بنا لے گا — یعنی **ایک دکان، دو ڈیٹابیس**۔ اِس لیے انسٹالر یہ لائن ہر بار
   چلاتا ہے اور ناکام ہونے پر صاف لکھتا ہے؛ شک ہو تو انسٹالر دوبارہ چلانا کافی ہے۔
2. **پرنٹر ڈرائیور خودکار نہیں۔** کسی کمپنی کا ڈرائیور اُس کمپنی کے پیکج کے بغیر خاموشی سے نہیں لگایا جا سکتا؛
   پرنٹر ونڈوز میں لگائیں، Area11 اُسی پر چھاپے گا۔ بارکوڈ اسکینر کو ڈرائیور کی ضرورت ہی نہیں۔
3. **اَن انسٹال ڈیٹا نہیں مٹاتا** — یہ جان بوجھ کر ہے (D-19)۔ جگہ خالی کرنی ہو تو فولڈر خود دیکھ کر مٹانا پڑے گا۔
4. **پہلی بار دو منٹ لگ سکتے ہیں** (اگر صرف سورس اور .NET SDK موجود ہو تو انسٹالر خود بلڈ کرتا ہے)۔ اگلی بار فولڈر
   تیار ہوتا ہے اور انسٹال سیکنڈوں میں ہوتا ہے۔
5. **ونڈوز SmartScreen** غیر دستخط شدہ انسٹالر پر "Windows protected your PC" دکھا سکتا ہے — **More info → Run anyway**۔
   کوڈ سائننگ سرٹیفکیٹ (سالانہ فیس) ابھی نہیں خریدا گیا۔
6. **دوسرا کاؤنٹر (D-62)** اب بھی اپنا شیئر `SHARE-AREA11.cmd` سے بناتا ہے؛ انسٹالر وہ فائل پروگرام فولڈر میں
   ساتھ لے جاتا ہے تاکہ انسٹال شدہ کمپیوٹر پر بھی یہ کام ہو سکے۔

**دوبارہ نہ ہو:** Version اب **0.19.1 · Sangria `#8A1C4B`** ہے (پچھلا Fern `#2F5D3A`)۔

<a id="decision-d-063"></a>

### D-63 — ٹیکس رپورٹ، وصولی کی پرچی اور ماہانہ بیان (F-49)

**فیصلہ (25 اکتوبر 2026، v0.18.0 Brass):** تین کاغذات جو دکان ہر مہینے دیتی ہے — **ٹیکس رپورٹ** (اکاؤنٹنٹ کے لیے)،
**PAY- پرچی** (گاہک کے پیسے لینے پر) اور **ماہانہ بیان** (گاہک کے کھاتے کا ایک مہینہ)۔ کوئی نیا ٹیبل نہیں، کوئی پرانا
ریکارڈ نہیں بدلا — صرف وہی اعداد پڑھے جاتے ہیں جو پہلے سے بلوں میں محفوظ ہیں۔

| بات | فیصلہ |
|---|---|
| ٹیکس کہاں سے | ہر بل کا اپنا `sales.tax_paisa` — آج کی شرح پرانا مہینہ دوبارہ نہیں لکھتی |
| مہینہ | Previous / Next سے؛ رپورٹ اُس مہینے کی تاریخوں سے بنتی ہے جو بل پر لکھی ہے |
| کون سیں بل | صرف **paid / partial / credit** — ہولڈ اور void بل فروخت نہیں، اِس لیے گنتی میں نہیں |
| ٹیکس بند ہو تو | صفحہ پھر بھی کھلتا ہے اور صاف لکھتا ہے کہ Settings میں ٹیکس بند ہے؛ پرانے بلوں کا ٹیکس ویسے ہی دکھے گا |
| اکاؤنٹنٹ | **Copy for the accountant** = وہی جدول tab سے الگ، پیسٹ کرنے کے لیے |
| واپسی (refund) | الگ لائن میں دکھتی ہے، ٹیکس سے نہیں گھٹتی — وجہ نیچے نقصان نمبر 1 |
| PAY- پرچی | `PAY-nnnn`، گاہک، طریقہ، **اُدھار پہلے** اور **اُدھار بعد** — دونوں اُس پرچی کے دن کے حساب سے |
| دوبارہ پرنٹ | پرانی پرچی آج پرنٹ کریں تو بھی وہی پرانا «بعد» دکھاتی ہے، آج کا کھاتہ نہیں |
| ماہانہ بیان | مہینہ لکھیں (`2026-10`)؛ خالی چھوڑیں تو پورا کھاتہ — **ابتدائی اُدھار، مہینے کی لائنیں، آخری اُدھار** |
| پرنٹ | `printer.autoPrint` آن ہو تو وصولی کی پرچی خود پرنٹ ہوتی ہے (D-26)؛ ورنہ **Receipt** بٹن سے |
| منافع | گاہک کے بیان پر **نہیں** — وہ مالک کی رپورٹ ہے (F-44)؛ بیان پر صرف خریداری اور اُدھار |
| اجازت | ٹیکس رپورٹ: `reports` · پرچی: `customers` · بیان: پہلے کی طرح |

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**

1. **واپسی کے ٹیکس کا حصہ نہیں نکلتا۔** ڈیٹابیس میں واپسی ایک رقم (`refund_paisa`) ہے، اُس میں سے ٹیکس اور چھوٹ الگ
   نہیں لکھی جاتی۔ رپورٹ واپسی الگ لکھتی ہے اور ٹیکس نہیں گھٹاتی — اکاؤنٹنٹ کو ہاتھ سے ایڈجسٹ کرنا ہوگا۔
   (اگر یہ چاہیے تو نیا کالم اور نیا فیصلہ درکار ہوگا۔)
2. **ٹیکس صرف اُس وقت لگتا ہے جب Settings میں آن ہو۔** رپورٹ پرانا ٹیکس دکھا سکتی ہے، مگر بند ٹیکس والے بلوں
   میں ٹیکس صفر ہی ہوگا — یہ رپورٹ کی غلطی نہیں۔
3. **مہینہ بل کی تاریخ سے بندھا ہے۔** اگر کسی کمپیوٹر کی گھڑی غلط ہے تو بل اگلے/پچھلے مہینے میں گا ہو سکتا ہے؛
   دوسرے کاؤنٹر پر گھڑی ملانا پہلے ہی D-62 میں لکھا ہے۔
4. **ڈسکاؤنٹ ٹیکس سے پہلے ہے۔** «قبل از ٹیکس» کالم = سب ٹوٹل − چھوٹ؛ اگر کوئی بل چھوٹ کے بعد ٹیکس لگاتا تو اُس بل کا
   اپنا tax_paisa ہی سچ ہے، اور رپورٹ وہی دکھاتی ہے۔
5. **ٹیکس رپورٹ میں ادھوری واپسی کی کوئی زد نہیں** — پوری واپسی ہو یا آدھی، refund وہی رہتا ہے جو گاہک کو دیا گیا۔

**دوبارہ نہ ہو:** Version اب **0.18.0 · Brass `#8A6A2B`** ہے (پچھلا Wisteria `#6B5B95`)۔

<a id="decision-d-062"></a>

### D-62 — دوسرا کاؤنٹر: ایک ہی ڈیٹابیس، دکان کے نیٹ ورک پر (F-45)

**فیصلہ (24 اکتوبر 2026، v0.17.0 Wisteria):** دوسرا کاؤنٹر **اسی `area11.db`** کو کھولتا ہے جو مین کمپیوٹر
پر ہے — کوئی نیا سرور، کوئی انٹرنیٹ، کوئی کلاؤڈ نہیں۔ مین کمپیوٹر اپنا فولڈر ونڈوز کے **Share** سے دیتا ہے،
دوسرا کمپیوٹر `\\MAIN-PC\Area11` لکھ کر جوڑ دیتا ہے۔

**سپیک §34.9 کیا کہتی ہے، اور ہم نے کیا چنا؟**

| سپیک | آج کا فیصلہ | کیوں |
|---|---|---|
| مین کمپیوٹر پر چھوٹا `Area11.Server`، کاؤنٹر HTTP سے بولے | ونڈوز شیئر پر وہی فائل | دکان میں دو کاؤنٹر ہیں؛ سرور ایک نیا پروجیکٹ، نیا پورٹ، نیا فائر وال اور ایک اور چیز ہے جو خراب ہو سکتی ہے |
| سرور ہر لکھائی کو ترتیب دے | SQLite خود فائل لاک کرتا ہے | ہر بل ایک مختصر transaction ہے (Spec 5.1.4) — یا پورا لکھا جاتا ہے یا کچھ نہیں |
| نیٹ ورک ٹوٹے تو کیا؟ | بل بنتا ہی نہیں، صاف پیغام | آدھا بل کبھی محفوظ نہیں ہوتا؛ §16.1.1 کا اصول: کریش نہیں، صاف انکار |

**کیسے چلتا ہے (کوڈ میں کیا ہے):**

| بات | فیصلہ |
|---|---|
| ترتیب کہاں | `%ProgramData%\Area11\shop.ini` — `mode=single` یا `main` یا `second`، اور `data=<فولڈر>` |
| کب پڑھی جاتی ہے | ایپ شروع ہونے پر **ایک بار** — چلتے ہوئے بدلنا نہیں، **ری اسٹارٹ لازمی** |
| مین کاؤنٹر | اپنی لوکل ڈسک پر فائل رکھتا ہے؛ ایک بار **Prepare** کرنے سے WAL بند اور rollback journal آن |
| دوسرا کاؤنٹر | صرف `\\PC\share` شکل قبول؛ میپ شدہ ڈرائیو (`Z:\`) اور اکیلا نام (`\\PC`) مسترد |
| جڑنے کا ثبوت | فائل کھول کر، `settings` میں دکان کا نام دیکھ کر، **اصلی رائٹ لاک** لے کر بلیک باکس میں ایک لائن (`lan_connect`) |
| کون بدل سکتا ہے | صرف مالک؛ ہر عمل `lan_prepare` / `lan_connect` / `lan_test` میں درج |
| تصاویر | ڈیٹابیس کے **ساتھ** اسی شیئر والے فولڈر میں — دونوں کاؤنٹر ایک ہی تصویر دیکھتے ہیں |
| بیک اپ | مین کمپیوٹر پر؛ شیئر والا فولڈر اصل ہے، دوسرے کی لوکل کاپی نہیں |
| گھڑی | ہر کمپیوٹر اپنی گھڑی سے وقت لکھتا ہے — دونوں کی گھڑی ایک جیسی ہونی چاہیے |

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**

1. **صرف دو کاؤنٹر، صرف تار والا نیٹ ورک۔** تین یا زیادہ کاؤنٹر، یا دوسری عمارت سے وائی فائی پر آنے والا
   کاؤنٹر، اِس طریقے کے لیے نہیں۔ وائی فائی کے جھٹکوں پر فائل کا لاک دیر سے ملتا ہے اور بل دیر سے بنتا ہے؛
   اُس صورت میں §34.9 والا سرور لازمی ہوگا — یہ الگ کام ہے، سیٹنگ نہیں۔
2. **شیئر کی اجازت سب سے بڑا خطرہ ہے۔** اگر شیئر صرف **Read** ہو تو دوسرے کاؤنٹر کی ہر فروخت ناکام ہوگی۔
   `tools\SHARE-AREA11.cmd` **Change** اجازت دیتا ہے؛ یہ پوری دکان کے نیٹ ورک پر کھلا ہے، اس لیے دکان کا
   نیٹ ورک باہر سے بند ہونا چاہیے (Public network پروفائل نہ ہو)۔
3. **ایک بل پر دو کاؤنٹر بیک وقت نہ بیٹھیں۔** فائل دو کمپیوٹر کا لکھنا باری باری قبول کرتی ہے، مگر
   **ایک ہی بل کو دونوں طرف سے کھولنا** آپ کی اپنی غلطی ہوگی — ایک ہی بل دو جگہ ادھورا رہ سکتا ہے۔
   اصول: ایک بل، ایک کاؤنٹر۔
4. **مین کمپیوٹر بند = دوسرا کاؤنٹر بند۔** یہ جان بوجھ کر ہے: دوسرا کاؤنٹر اپنی خالی ڈیٹابیس **کبھی**
   نہیں بنا کر بیچ نہیں کرتا۔ مین کمپیوٹر پہلے آن کریں۔
5. **مین کمپیوٹر کی ڈسک خراب ہوئی تو دکان رک گئی۔** بیک اپ اب بھی مین کمپیوٹر پر ہے — روزانہ بیک اپ
   اُسی طرح ضروری ہے جیسے پہلے تھا (F-34)۔
6. **پرانے بلوں میں کوئی تبدیلی نہیں۔** شیئر پر جانے سے کوئی رقم، بل یا اسٹاک نہیں بدلتا؛ صرف فائل کا
   راستہ بدلتا ہے، اور وہ بھی ری اسٹارٹ کے بعد۔
7. **دو گھڑیوں کا فرق رپورٹ میں دکھے گا۔** اگر دوسرے کمپیوٹر کی گھڑی آگے/پیچھے ہے تو اُس کے بل رپورٹ میں
   اُسی وقت کے ساتھ آئیں گے جو اُس نے لکھا — دونوں کو ونڈوز کے Time Sync پر رکھیں۔

**دوبارہ نہ ہو:** Version اب **0.17.0 · Wisteria `#6B5B95`** ہے (پچھلا Juniper `#3F5E5A`)۔

<a id="decision-d-061"></a>

### D-61 — میڈیکل ریپ، ڈاکٹر کا نسخہ اور گاہک کا آخری منافع (F-44)

**فیصلہ (23 اکتوبر 2026، v0.16.0 Juniper):** تین باتیں ایک نئے صفحے **CUSTOMERS & SUPPLIERS → Doctors & reps**
پر، کیونکہ تینوں کا ایک ہی سوال ہے: **یہ sale کس کی وجہ سے ہوئی؟**

| بات | فیصلہ |
|---|---|
| کمپنی کا ریپ | نام، فون اور **وزٹ ڈے** (پیر سے اتوار) — مائیگریشن **023** کے تین کالم `companies` پر |
| وزٹ ڈے | نمبر 1 = پیر … 7 = اتوار؛ خالی = کوئی مقررہ دن نہیں — فہرست ہفتے کی ترتیب سے پڑھی جاتی ہے |
| ریپ ہٹانا | نام خالی کر دیں — ریپ ہٹ جاتا ہے، پرانی لائن بلیک باکس میں رہتی ہے (D-00b) |
| ڈاکٹر کون ہے | وہ **گاہک** جس کی category **Doctor** ہے (یہ category پہلے سے موجود تھی اور اسی کا rate tier بھی) |
| ڈاکٹر الگ ٹیبل نہیں | ایک ہی فون بک، ایک ہی ریٹ — دو فہرستیں ایک ہی آدمی کے بارے میں جھگڑ نہیں سکتیں |
| بل پر ڈاکٹر | کاؤنٹر پر اختیاری **Doctor (prescription)** — `sales.doctor_id` میں محفوظ؛ ہر بل کے بعد خود خالی |
| غلط ڈاکٹر | جو گاہک Doctor نہیں، اُس کا انتخاب مسترد — بل بنتا ہی نہیں |
| منافع کا فارمولا | sales − cost of goods − refunds + cost of goods that came back — وہی جو رپورٹ (Spec 21.6) استعمال کرتی ہے |
| ہولڈ بل | sale نہیں، کسی کے کھاتے میں نہیں |
| منیجر | ڈاکٹر دیکھ سکتا ہے، **منافع نہیں** — کالم میں ڈیش (—) آتا ہے، صفر نہیں |
| لائف ٹائم منافع | صرف مالک (`profit` اجازت) — ہر گاہک کے تمام بل، واپسی گھٹا کر |
| اجازت | ریپ بدلنا: `products` · ڈاکٹر فہرست: `customers` · منافع: `profit` (مالک) |
| بلیک باکس | `company_rep_update` — پرانا ریپ → نیا ریپ، کمپنی کے نام کے ساتھ |

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **ایک کمپنی = ایک ریپ۔** اگر ایک کمپنی کے دو ریپ آتے ہیں تو دونوں کے نام ایک ہی لائن میں لکھنے پڑیں گے؛
   الگ الگ ریپ رکھنے کے لیے نیا ٹیبل اور نیا فیصلہ درکار ہوگا۔
2. **ڈاکٹر بنانے کے لیے گاہک بنانا پڑتا ہے۔** اُسے Customers میں category **Doctor** کے ساتھ شامل کریں؛
   نقصان یہ ہے کہ گاہک گنتی میں ڈاکٹر بھی شامل ہیں (اور اُس کا اپنا کھاتہ بھی بن سکتا ہے)۔
3. **پرانے بلوں پر ڈاکٹر نہیں۔** 0.16.0 سے پہلے کے بلوں میں `doctor_id` خالی ہے، اس لیے پرانا منافع کسی ڈاکٹر
   کے کھاتے میں نہیں آئے گا — ڈاکٹر رپورٹ صرف نئے بلوں سے بھرتی ہے۔
4. **لائف ٹائم منافع میں واپسی گھٹتی ہے، مگر مہنگائی/ریٹ کی تبدیلی نہیں** — حساب اُس وقت کے
   `cost_paisa_at_sale` سے ہوتا ہے، جیسا رپورٹ کرتی ہے۔
5. **ریپ سے رابطہ خودکار نہیں۔** فون نمبر محفوظ ہے، مگر کال/واٹس ایپ کا بٹن ابھی نہیں (جوڑنا نیا فیصلہ ہوگا)۔

**دوبارہ نہ ہو:** Version اب **0.16.0 · Juniper `#3F5E5A`** ہے (پچھلا Nightshade `#2E1065`)۔

<a id="decision-d-060"></a>

### D-60 — ایک دوا کے کئی بارکوڈ: ایک کوڈ، ایک پیک (F-43)

**فیصلہ (22 اکتوبر 2026، v0.15.0 Nightshade):** ایک دوا پر **کئی بارکوڈ** ہو سکتے ہیں، اور ہر کوڈ اپنے
**پیک** کا ہے — گولی (base)، پتی (strip)، ڈبہ (box)، کمپنی کا کارٹن۔ کاؤنٹر پر اسکین کرنے پر دوا خود
منتخب ہو جاتی ہے اور **جس پیک کا وہ کوڈ ہے، وہی** کارٹ میں جاتا ہے: ڈبے کا کوڈ ایک ڈبہ لگاتا ہے، پتی کا کوڈ
ایک پتی — ملازم کو یاد نہیں رکھنا کہ کون سا کوڈ کیا ہے (Spec 8.1.5 اور 8.4.2 کا 35.6)۔

| بات | فیصلہ |
|---|---|
| کوڈ کہاں رہتے ہیں | نیا ٹیبل `product_barcodes` (مائیگریشن 022): دوا، کوڈ، پیک، نوٹ، `active` |
| پرانا کالم | `products.barcode` **بدلا نہیں** — پرانی `area11.db` ویسے ہی کھلتی ہے؛ 022 پرانے کوڈ اسی ٹیبل میں کاپی کرتی ہے |
| پیک کی قسمیں | **base · strip · box** — تین ہی، کیونکہ کاؤنٹر کے Units بھی یہی تین بولتے ہیں |
| کوڈ کی شکل | 3 سے 64 حروف، شروع/آخر کے خالی حرف ہٹا دیے جاتے ہیں، **بیچ میں خالی جگہ نہیں** (اسکینر خود Enter دباتا ہے) |
| ناممکن دوا | بند (inactive) دوا پر کوڈ شامل نہیں ہوتا — پہلے دوا واپس آن کریں |
| ایک کوڈ، ایک مطلب | جو کوڈ پہلے سے کسی **زندہ** دوا کا ہے، دوبارہ قبول نہیں — چاہے وہ نئے ٹیبل میں ہو یا پرانے کالم میں۔ ایک کوڈ کے دو مطلب = غلط بل |
| کاؤنٹر پر اسکین | سرچ خانے میں **Enter** — دوا منتخب، پیک سے unit، مقدار **1**، کارٹ میں ایک لائن، پیغام: "Panadol 500 · box added." |
| سرچ | پرنٹ شدہ نام کے علاوہ دوا **کسی بھی کوڈ** سے مل جاتی ہے |
| مٹانا | **نہیں** (D-00b): **Put away** کوڈ کو کاؤنٹر سے چھپا دیتا ہے، قطار رہتی ہے؛ **Bring back** واپس لاتا ہے |
| واپس لانے سے انکار | اگر وہی ہندسے اب کسی **دوسری** دوا کے ہیں تو واپسی مسترد — پہلے اُس دوسری جگہ سے کوڈ ہٹائیں |
| اجازت | **اسکین**: کاؤنٹر کی اجازت (`pos`)۔ کوڈ شامل/ہٹانا/واپس لانا: **مالک یا مینیجر** (`products`) |
| بلیک باکس | `barcode_add`, `barcode_off`, `barcode_on` — کوڈ، پیک اور دوا کے ساتھ |
| کہاں سے کھلتا ہے | دوا کے کارڈ پر **Barcodes of this medicine…** بٹن (Save کے ساتھ، Photos کی طرح) |

- **نوٹ اختیاری ہے:** "the 10s box"، "blue carton" — ملازم کو فرق یاد رکھنے میں مدد، حساب میں کوئی کردار نہیں۔
- **ایک ہی کوڈ دو جگہ نہیں:** کوڈ کو نئے ٹیبل اور پرانے کالم دونوں میں رکھنے کی کوشش مسترد ہوتی ہے۔
  پرانے کالم کا کوڈ استعمال کرنا ہے تو پہلے اُسے خالی کریں، پھر نیا کوڈ شامل کریں۔
- **ڈیٹا بیس میں تبدیلی صرف ایک ٹیبل:** کوئی پرانا کالم نہیں ہٹایا گیا، کوئی پرانی قطار نہیں چھیڑی گئی۔

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **ایک کوڈ صرف ایک دوا کا۔** اگر کمپنی غلطی سے ایک ہی بارکوڈ دو ادویات پر لگا دے، تو دوسری دوا کا کوڈ
   مسترد ہوگا۔ یہ جان بوجھ کر ہے — دو مطلب والا کوڈ غلط بل بناتا ہے — مگر مالک کو ہاتھ سے نام سے بیچنا پڑے گا۔
2. **بارکوڈ لیبل چھاپنا ابھی نہیں۔** Spec Q-12 میں یہ شروع میں نہیں رکھا گیا؛ فی الحال صرف **پڑھنا** ہے،
   اپنے لیبل بنانا نہیں۔
3. **پرانا ایک کالم اب بھی زندہ ہے۔** جو دکان پرانے کالم میں کوڈ رکھتی آئی ہے، اُسے دونوں جگہ دیکھنا پڑ سکتا ہے؛
   نیا کوڈ صرف نئی ونڈو سے شامل کریں تاکہ ایک جگہ رہے۔
4. **ایک اسکین = ایک پیک = ایک عدد۔** دو ڈبے چاہیں تو اسکین کے بعد مقدار بدلنی پڑے گی؛ فی الحال "مسلسل تین
   اسکین = تین ڈبے" نہیں (ڈبل اسکین سے زیادہ مقدار کا خطرہ نہیں)۔

**دوبارہ نہ ہو:** Version اب **0.15.0 · Nightshade `#2E1065`** ہے (پچھلا Brick `#B91C1C`)۔

<a id="decision-d-059"></a>

### D-59 — اپنے خانے (کسٹم فیلڈز): مالک خود سوال بناتا ہے (F-42)

**فیصلہ (22 اکتوبر 2026، v0.14.0 Brick):** SYSTEM کے نیچے نیا صفحہ **Own fields**۔ وہاں مالک تین فارم میں سے
ایک چنتا ہے (Medicines / Customers / Suppliers)، خانے کا نام لکھتا ہے، جواب کی قسم چنتا ہے اور بتاتا ہے کہ
جواب **لازمی** ہے یا نہیں۔ محفوظ کرنے کی دیر ہے — وہ سوال اُسی فارم پر آ جاتا ہے، کوئی rebuild نہیں، کوئی
restart نہیں (Spec 8.4.3)۔

| بات | فیصلہ |
|---|---|
| جواب کی قسمیں | **متن (text) · عدد (number) · رقم (amount) · تاریخ (date) · فہرست (list) · ہاں/نہیں (yes/no) · تصویر (photo)** |
| کہاں رہتے ہیں جواب | `custom_values` — ہر ریکارڈ اور ہر خانے کی ایک قطار؛ نیا خانہ کوئی ٹیبل نہیں بدلتا |
| رقم | **پیسہ (paisa)** میں محفوظ (D-00a)؛ اسکرین پر روپے — 1,200.50 = 120050 |
| لازمی جواب | پورا save رک جاتا ہے اور **خانے کا نام** آتا ہے: "CNIC is required." — ادھا ریکارڈ کبھی محفوظ نہیں ہوتا |
| فہرست | کم از کم **دو** انتخاب؛ فہرست سے باہر کا جواب مسترد |
| تاریخ | `2026-10-22` یا `22/10/2026` — دونوں قبول، محفوظ ہمیشہ `2026-10-22` |
| تصویر | خانہ خود کچھ محفوظ نہیں کرتا؛ تصویر اُس ریکارڈ کی گیلری (F-41) میں رہتی ہے — ایک ہی کاپی، ایک ہی بیک اپ |
| مٹانا | **نہیں** (D-00b): خانہ "put away" ہوتا ہے، جواب محفوظ رہتے ہیں، واپس آنے پر وہی جواب ملتے ہیں |
| ترتیب | اوپر/نیچے کے تیر — فارم اُسی ترتیب سے پوچھتا ہے |
| اجازت | خانہ بنانا/بدلنا: **مالک یا مینیجر** (Settings اجازت)۔ جواب بھرنا: اُس فارم کی اپنی اجازت (products / customers / suppliers) |
| بلیک باکس | `custom_field_add`, `custom_field_update`, `custom_field_off/on`, `custom_field_order`, `custom_value_set` — پرانی → نئی قدر |

- **جلدی کے بٹن:** CNIC، Shelf / almari، Salt / formula، Discount group، Date of birth، Prescription photo،
  Delivery charge، Commission % — ایک کلک سے نام اور قسم بھر جاتے ہیں، باقی مالک بدل سکتا ہے (Spec 8.4.1)۔
- **اپنا Save بٹن (یہی D-59 کا اہم حصہ):** یہ پینل اپنے جواب **اپنے** بٹن سے محفوظ کرتا ہے، کیونکہ دوا، گاہک
  اور سپلائر تین الگ صفحات ہیں جن کا اپنا save ہے۔ اِس طرح کسی ایک صفحے کا save ادھا نہیں لکھا جاتا۔
- **خانہ بند ہو تو پینل غائب:** جس دکان نے کوئی خانہ نہیں بنایا، اُسے پہلے جیسا ہی صاف فارم نظر آتا ہے۔

**اِس فیچر میں یہ نقصان ہے (مالک کو معلوم ہونا چاہیے):**
1. **جواب دینا ایک الگ قدم ہے۔** دوا محفوظ کرنے کے بعد "Save extra fields" دبانا پڑتا ہے؛ ایک ہی بٹن سے دونوں
   نہیں ہوتے۔ (وجہ اوپر لکھی ہے — تین الگ transactions۔)
2. **قسم بدلنے پر پرانا جواب خود نہیں بدلتا۔** متن سے رقم کر دیں تو پرانا "abc" ویسا ہی رہتا ہے اور اگلی بار
   save انتباہ دیتا ہے؛ مالک کو خود ٹھیک کرنا ہوگا۔
3. **خانے کی کوئی حد نہیں** — سو خانے بنائیں تو فارم لمبا ہو جائے گا اور ہر ریکارڈ پر اتنے ہی جواب لکھنے
   پڑیں گے۔ سوچ سمجھ کر بنائیں۔
4. **لازمی خانہ پرانا ریکارڈ روک دیتا ہے:** آج لازمی کیا، تو پرانے گاہک/دوا بغیر جواب کے محفوظ نہیں ہوں گے
   جب تک وہ جواب نہ لکھا جائے — یہی تو مقصد ہے، مگر پہلے دن سب ریکارڈ ادھورے لگیں گے۔
5. **تصویر والا خانہ گیلری پر منحصر ہے:** گیلری سے تصویر ہٹا دیں تو لازمی تصویر والا خانہ پھر ناکام ہوگا۔
6. **یہ تلاش/رپورٹ میں شامل نہیں:** فی الحال جواب صرف فارم پر نظر آتا ہے؛ اُس پر filter یا report بعد کا کام ہوگا۔

**دوبارہ نہ ہو:** Version اب **0.14.0 · Brick `#B91C1C`** ہے (پچھلا Deep Sea `#0C4A6E`)۔


## 3. کردار اور اجازتیں (ڈیفالٹ)

| صلاحیت | مالک | مینیجر | سیل مین | کیشیئر |
|---|---|---|---|---|
| بل بنانا، کارٹ ہولڈ، گاہک | ✔ | ✔ | ✔ | ✔ |
| رعایت کی حد | لامحدود | 20% | 5% | 5% |
| قیمت سے کم میں بکری | ✘ | ✘ | ✘ | ✘ |
| واپسی (بل کے ساتھ) | فوراً اسٹاک | فوراً اسٹاک | قرنطینہ | قرنطینہ |
| قرنطینہ کا فیصلہ | ✔ | ✔ | ✘ | ✘ |
| الرٹ ختم کرنا (وجہ لازمی) | ✔ | ✘ | ✘ | ✘ |
| خریداری، سپلائر، اسٹاک | ✔ | ✔ | ✘ | ✘ |
| رپورٹس | ✔ | ✔ | ✘ | ✘ |
| خالص منافع | ✔ | ✘ (بدل سکتا ہے) | ✘ | ✘ |
| آڈٹ لاگ (بلیک باکس) | ✔ | ✘ (بدل سکتا ہے) | ✘ | ✘ |
| بیک اپ / بحالی | ✔ | ✘ | ✘ | ✘ |
| سیٹنگز، عملہ، اجازتیں | ✔ | جزوی | ✘ | ✘ |

> ہر خانہ **Settings → Staff** سے ہر شخص کے لیے الگ بدلا جا سکتا ہے (D-03)۔

---

## 4. اصل 136 اصول

`AREA11-MASTER-SPEC.md` کا **حصہ 3** (U-01…U-36، R، E، S، P، B، Z، T، M، Q) ہر ماڈیول پر لاگو ہے۔
ان سب کا ایک صفحے پر خلاصہ: [`docs/PORT-PLAN.md`](PORT-PLAN.md) اور `docs/WPF-STATUS.md`۔
**کوئی اصول چھوڑا نہیں جائے گا** — ہر ماڈیول کے ساتھ "اصول → ماڈیول → ٹیسٹ" کا میٹرکس رکھا جائے گا (Spec §30.1.4)۔

---

## 5. فیز پلان (چار فیز — ہر فیز کے آخر میں چلنے والا، ٹیسٹ شدہ بلڈ)

### Phase 1 — بنیاد اور بکری
نیا سولوشن (Core / Desktop / Tests) · اصل ڈیٹابیس 001–015 · 71 سیٹنگز · بلیک باکس ·
لاگ اِن + رول + **ہر شخص کی اجازتیں** · پروڈکٹ / کیٹیگری / کمپنی / **تصاویر** · سپلائر + خریداری `PINV` + بیچ + ایکسپائری · **POS بلنگ `INV`** (FEFO، Box/Strip/گولی، رعایت کی حفاظت، راؤنڈ آف + لاگت کی حفاظت، نقد → باقی، ادھار) · رسید + **فوری پرنٹ**۔
**آخر میں:** دکان اس فیز سے اصل بکری کر سکتی ہے۔

### Phase 2 — واپسی اور اسٹاک
`RET` واپسی (سخت جانچ) · `PR` بغیر بل واپسی · **قرنطینہ `Q` + مالک/مینیجر کا فیصلہ (D-02, D-22)** ·
الرٹس (منفی اسٹاک، میعاد، قرنطینہ) + **مالک کا وجہ لکھ کر ختم کرنا** · رائٹ آف / ایڈجسٹ · گنتی `ST` · گاہک + ادھار کی حد + **کھاتہ `PAY-` اور بیان**۔

### Phase 3 — کھاتے، رپورٹس، بیک اپ
گلّا/شفٹ + ہینڈ اوور (نقد واپسی `SR` کی قطاریں بھی گنے) · اخراجات · مالک کی نکاسی · گاہک کی وصولی ·
رپورٹس (آج / 7 / 30 دن، ٹاپ 10، ڈیڈ اسٹاک، منافع) · آڈٹ ویور · بیک اپ ZIP + بحالی · ایکسل · ری آرڈر + واٹس ایپ · اسٹاک مائنس رجسٹر۔

### Phase 4 — باقی سب
ادھورے فیچر (Spec §33.2) · ~~لائلٹی (D-57)~~ ✓ · ~~تصاویر + کیمرہ (D-58)~~ ✓ · ~~کسٹم فیلڈز (D-59)~~ ✓ · ~~چند بارکوڈ (D-60)~~ ✓ · ~~میڈیکل ریپ + ڈاکٹر + آخری منافع (D-61)~~ ✓ ·
~~دوسرا کاؤنٹر (D-62)~~ ✓ · ~~ٹیکس رپورٹ + پرچی + ماہانہ بیان (D-63)~~ ✓ · ~~انسٹالر (D-64)~~ ✓ · اصل پرنٹر/اسکینر ٹیسٹ · آخری جائزہ + صفائی۔

## 6. سوالات کی حالت

| # | سوال | حالت |
|---|---|---|
| Q-01 | ایک یا تین پروجیکٹ؟ | ✅ **تین** (D-17) |
| Q-02 | کون سا .NET؟ | ✅ **.NET 10 self-contained** (D-10, D-18) |
| Q-03 | انسٹالر؟ | ✅ آخری مرحلے میں خود انسٹال کرنے والا (D-19) |
| Q-04 | فیز؟ | ✅ **چار فیز** (D-20) |
| Q-05 | تصاویر؟ | ✅ پروڈکٹ 2–3 + سپلائر + گاہک + کیمرہ (D-21) |
| Q-06 | قرنطینہ فیصلہ؟ | ✅ مالک یا مینیجر (D-22) |

**باقی کوئی سوال نہیں — کام جاری ہے۔**

## 7. تبدیلی کی تاریخ

| تاریخ | کیا |
|---|---|
| 3 دسمبر 2026 | **پوائنٹ G — v0.174.0 Hibiscus (کوئی نئی ریلیز/مائیگریشن نہیں):** ایک چناؤ میں کئی تصاویر (حد پر رکنا، باقی کی گنتی صاف، خراب فائل باقیوں کو نہیں روکتی)؛ کسٹمر کا نوٹ + «مزید» تدوین میں؛ سپلائر کا پتہ نئے و Edit کارڈ پر؛ دوائی کا ایکسپائری ٹک؛ نئے کسٹمر کا «— no place —»؛ **170/170 گیٹ (+۸ منفی probes)، 4497/4497 Windows CI (47199988429)**۔ |
| 3 دسمبر 2026 | **پوائنٹ F — v0.174.0 Hibiscus (کوئی نئی ریلیز نہیں):** مالک کے پانچ شہر مائیگریشن 046 سے (`WHERE NOT EXISTS` — ہٹایا نام واپس نہیں آتا)؛ خریداری صفحے پر بھی شہر ڈراپ ڈاؤن + Add؛ دونوں صفحے ایک `PlaceService.Ensure`؛ «پرانا نام منتخب» صاف پیغام؛ `places` سِنک کی سیڈ فہرست میں (خالی دکان خود push نہ کرے)؛ **169/169 گیٹ (+۴ منفی probes)، 4488/4488 Windows CI (47193893112)**۔ |
| 3 دسمبر 2026 | **پوائنٹ E — v0.174.0 Hibiscus (کوئی نئی ریلیز نہیں):** سپلائر کو شہر (مائیگریشن 045) + لِمیٹ + نوٹ/مزید؛ **`UpdateSupplier` نیا دروازہ** (ترمیم کبھی پیسہ نہیں ہلاتی، null=چھیڑو نہیں، 0=صاف)؛ دو ہم نام کھلے مگر انتباہ؛ تصاویر 6؛ **168/168 گیٹ (+۴ منفی probes)، 4482/4482 Windows CI (47188423443)**۔ |
| 3 دسمبر 2026 | **پوائنٹ D — v0.174.0 Hibiscus (کوئی نئی ریلیز نہیں):** نئی جدول `places` (مائیگریشن 044) + `customers.place_id`؛ ایک نام ایک ہی بار (reuse، put-away واپس، دونوں فہرستوں میں کھلا)؛ نیا کسٹمر کارڈ: جگہ+Add، لِمیٹ (انتباہ، روک نہیں)، نوٹ+مزید؛ تدوین جگہ نہیں مٹاتی؛ تصاویر کسٹمر ۳ / دوائی ۶، پرانی نہیں ہٹتیں؛ `places` کلاؤڈ میں؛ **167/167 گیٹ (+۵ منفی probes)، 4474/4474 Windows CI (47182598149)**۔ |
| 3 دسمبر 2026 | **پوائنٹ C — v0.174.0 Hibiscus (کوئی نئی ریلیز نہیں):** ہر فہرست پر ایک ہی New سرے پر، Refresh بائیں؛ دوسرا بڑا بٹن صرف واقعی خالی فہرست پر (`OneNewButton`، Core)؛ «تلاش سے کچھ نہ ملا» دوبارہ دروازہ نہیں کھولتا؛ پرانا B2 دو-بٹن اصول ہٹایا؛ **166/166 گیٹ (+۳ منفی probes)، 4460/4460 Windows CI (47067427169)**۔ |
| 3 دسمبر 2026 | **پوائنٹ H — v0.174.0 Hibiscus (کوئی نئی ریلیز نہیں):** تاریخ والی ونڈو از سرِ نو — شروع کا ڈبہ کبھی بند نہیں (پرانا متن ہی جھوٹی «دونوں درست تاریخیں» کی وجہ تھا)، تین صورتوں کے تین جملے، ڈیفالٹ ایک دن = آج / سات دن = آخری سات / مہینہ = ۱ تاریخ سے آج، اور خالی مدت پر «کوئی پرچیز/سیل نہیں» (تاریخ کی غلطی نہیں)؛ فیصلہ ڈیٹموں میں `FromBoxes` میں؛ **165/165 گیٹ (+۴ منفی probes)، 4454/4454 Windows CI (47052579253)**؛ پہلی CI نے `using System.Windows.Controls;` کی کمی پکڑی — درست۔ |
| 10 نومبر 2026 | **لفظوں والی تلاش — v0.51.0 Coffee `#4B3621`**: ایک ہی ٹوکن اصول تینوں صفحوں پر، ہر لفظ لازم، ترتیب آزاد، «50 ml» = «50ml»، ایک لفظ پہلے جیسا، تجویز صرف مکمل ناکامی پر؛ **1070 written cases، 57/57 static**؛ Windows/xUnit/physical pending |
| 10 نومبر 2026 | **ہر جگہ پرنٹ + بلک — v0.52.0 Espresso `#3B2314`**: پیڈ/رپورٹ/شیٹ/انوائس/واؤچر، ٹک-کر-پرنٹ تین صفحوں پر، `defaultBulk`/`bulkFormat` سیٹنگز، preview ونڈو، ہر پرنٹ read-only؛ **1086 written cases، 57/57 static**؛ Windows/xUnit/physical pending |
| 10 نومبر 2026 | **واٹس ایپ + PDF — v0.53.0 Midnight `#1B2A4A`**: مشترکہ لنک + اپنی PDF، ساتوں صفحوں پر ٹرگر، مالک خود فائل لگائے اور Send دبائے، ہر شیئر read-only؛ **1102 written cases، 57/57 static**؛ Windows/xUnit/physical pending |
| 10 نومبر 2026 | **تاریخ + نفع سوئچ — v0.54.0 Dusk `#3D315B`**: دوائی کی خرید/فروخت تاریخ (پرنٹ/واٹس ایپ/CSV)، ایک عالمی نفع سوئچ، گاہک نفع لیک بند، تعریف ہر جگہ آڈٹ؛ **1116 written cases، 57/57 static**؛ Windows/xUnit/physical pending |
| 10 نومبر 2026 | **سپلائر + فلٹر — v0.50.0 Walnut `#4E3B2C`**: برانڈ کے ساتھ اختیاری کمپنی، ایک پسندیدہ سپلائر صرف چننے سے (تاریخ سے اندازہ نہیں)، پسندیدہ + اصل تاریخ پر فلٹر، ایڈیٹر میں چناؤ + Clear + تاریخ کی سطر؛ **1055 written cases، 57/57 static**؛ Windows/xUnit/physical pending |
| 10 نومبر 2026 | **نمک + برانڈ فہرستیں — v0.49.0 Mahogany `#5C2E1F`**: مرکزی CRUD، ایک درست ہجے، صرف چننے سے لنک (اندازہ کبھی نہیں)، نام صرف جڑی rows پر، ہٹانے پر لنک ٹوٹے متن رہے، 4 خانوں والی Catalogs کھڑکی، ایڈیٹر میں چناؤ + اضافہ + Unlink + hint؛ **1040 written cases، 57/57 static**؛ Windows/xUnit/physical pending |
| 10 نومبر 2026 | **پیکنگ، اکائیاں اور variants — v0.48.0 Russet `#80461B`**: ایک ہی box/strip/unit حساب ہر راستے پر، ساتوں خانوں میں «unit»، رسید/history میں «unit» (پرانی «base» بھی چلے)، گاہک + بلا-بل واپسی میں whole-only انکار، ایک ہی نام پر variants بتا کر انتباہ، stock-take تلاش میں strength + pack؛ **1025 written cases، 57/57 static**؛ Windows/xUnit/physical pending |
| 10 نومبر 2026 | **D-100 / دستاویزات پر اپنے خانے — v0.47.0 Moss `#4A5D23`**: بل/خرید/اخراجات کے الگ فارم (تصویر انکار — گیلری نہیں)، جواب post کے ساتھ atomic، لازمی چھوٹے تو نام بتا کر انکار، drafts ساتھ رکھیں، بل history + اخراجات فہرست میں نمائش؛ **1010 written cases، 57/57 static**؛ Windows/xUnit/physical pending |
| 10 نومبر 2026 | **Expiry picker — v0.46.0 Rust `#B7410E`**: خرید صفحے پر مہینہ/سال + کیلنڈر، لکھنا/خالی ویسے ہی، زندہ stored-form لائن، `MM/YY` ہمیشہ 2000–2099، پرانی صورتیں بعینہ؛ **996 written cases، 57/57 static**؛ Windows/xUnit/physical pending |
| 10 نومبر 2026 | **D-100 / محفوظ مشترکہ drafts — v0.45.0 Sienna `#A0522D`**: بل اور خرید دونوں کے مسودے (save/open/update/discard/final-post)، مسودہ رہنے تک کوئی مالی/اسٹاک/sync اثر نہیں، حتمی post وہی guarded Create، دوہرا post ناممکن، ناکام post پر بحالی، مشترکہ visibility، وجہ+audited discard؛ **988 written cases، 57/57 static**؛ Windows/xUnit/physical pending |
| 10 نومبر 2026 | **D-100 / ہر خانے کا اختیار مالک کا + staged تصویر + مشترکہ drafts — v0.44.0 Henna `#7A3B1F`**: لازمی تصویر definable، نئے ریکارڈ فارموں میں staged-photo picker (atomic attach، rollback پر نقل صاف)، نام ہمیشہ لازمی، drafts مشترکہ، سپلائر-edit نہیں، بل/خرید/اخراجات کے خانے نیا Portion 18 (Portion 6 کے بعد)؛ **976 written cases، 57/57 static**؛ Windows/xUnit/physical pending |
| 1 نومبر 2026 | **D-99 / Master checklist Phase 1 — v0.39.0 Tourmaline `#7A1F5C`**: مالک نے **Q1=A / Q2=C / Q3=A / Q4=C + APPROVE** سے صرف schema/data contracts کی اجازت دی۔ Migration 030، local drafts، managed catalog/supplier/drawer contracts، format 3، 130 settings اور guarded isolated-test rebuild + technical snapshot؛ **918 written cases، 57/57 static checks، 17/17 raw SQLite groups**۔ Windows/xUnit/WPF/real cloud/physical pending؛ Phases 2–7 غیر منظور، fake demo shop واپس نہیں۔ |
| 29 اکتوبر 2026 | **Cobalt Windows verification — v0.38.0**: مالک کے test output میں **900 passed / 0 failed / 0 skipped / 900 total، 1m4s** اور runner کا **`ALL GREEN - 900 of 900`** موصول ہوا۔ Current Cobalt build/xUnit PASS؛ PT-10 WPF/genuine physical verification pending۔ کوئی code/test count/version change نہیں، Phase 4 غیر منظور۔ |
| 29 اکتوبر 2026 | **D-98 / Phase-3 authorization + first packaging/search slice — v0.38.0 Cobalt `#315C8C`**: مالک نے Phase 3 کی اجازت دی۔ Existing pack label اب Products editor/list اور Products/Counter/Purchase search میں؛ Purchase picker strength+pack دکھاتا ہے۔ Separate product IDs، base-unit stock، conversion، rates اور extra barcodes محفوظ؛ کوئی migration نہیں۔ **900 written cases، 55/55 static checks، 7/7 targeted SQLite search groups**؛ Cobalt 900/900 Windows xUnit verified، PT-10 pending، Phase 4 غیر منظور۔ |
| 29 اکتوبر 2026 | **D-97 / Zircon verification + Phase-2 authorization — v0.37.0 Aurora `#5B4B8A`**: Zircon Windows xUnit **883/883، 1m10s** موصول؛ مالک نے Phase 2 شروع کرنے کی اجازت دی۔ Central field policy، stable keys، guidance اور migration 029؛ **892 written cases، 54/54 static checks**، Aurora Windows/physical evidence pending۔ |
| 29 اکتوبر 2026 | **D-96 / Phase-1 global shell — v0.36.0 Zircon `#3E5C76`**: fixed Area11 title، expanded dark header، clickable modules/contextual pages، header Settings sections، Products category picker، 44×44 bell اور user/version popup؛ sidebar/folding retired۔ Permissions، routes، alerts اور financial/stock/schema rules محفوظ؛ **53/53 static checks**، Windows build/xUnit/PT-08 pending۔ بعد کے phases غیر منظور۔ |
| 27 اکتوبر 2026 | **D-95 / CAT-01, NAV-01, UNIT-01, PHOTO-01 source batch**: primary+filter tags، managed units، descriptive strength، rename-safe whole-only quantity rule (migration 028)، thumbnails/fallbacks اور filtered Dashboard/category/company drill-downs لکھے گئے۔ Box 10 × 50 mL = 10 injection units؛ mL strength ہے، stock division نہیں۔ **883 written cases in 68 files، 52 static checks؛ Windows xUnit 883/883 `94723e5` پر PASS**؛ WPF/genuine physical verification باقی، feature counts 52/5/0 برقرار۔ |
| 27 اکتوبر 2026 | **Physical-testing repairs — v0.35.19 Spruce `#175E54`**: مالک کے «fix the things» authorization پر backup/shift/alert کے بعد PRICE-01/SALE-01 code۔ Explicit discount ہمیشہ full retail/selling-price total پر؛ پرانا margin mode inert، discount کے ساتھ special-rate stacking نہیں۔ Zero discount پر VIP/Doctor کے لیے Yes/No، default No = retail۔ Actual cart rate Owner/Manager custom override کے ساتھ، hold/resume پر محفوظ؛ cashier bypass اور below-cost lock کے ساتھ batch cost سے کم line مسترد۔ Successful commit کے بعد optional non-blocking Done/invoice/change card، الگ auto-print اور persisted Settings key۔ **877 written cases، 52 static checks**؛ Windows build/xUnit اور genuine-sale/isolated-restore verification باقی۔ Reported `AlertKindTests` scope error `aedb65d` میں fix۔ دوبارہ نہ ہو: کوئی test یا financial safeguard ہٹانے کے بجائے نئے regression cases؛ Obsidian کا 860/860 صرف پرانا owner-verified evidence ہے۔ |
| 26 اکتوبر 2026 | **مالک کی حقیقی جانچ — v0.35.18 Obsidian `#27323A` مکمل کامیاب**: درست commit `cb2e321` پر **Failed 0، Passed 860، Skipped 0، Total 860، مدت 1 منٹ 17 سیکنڈ** اور runner کا **`ALL GREEN - 860 of 860`** نتیجہ آیا۔ موجودہ xUnit gate مکمل ہے؛ دونوں workbook fixture repairs اور محفوظ PR reconciliation repair اب owner-run میں ثابت ہیں۔ نتیجہ محفوظ کرنے پر کوئی code، test count، schema یا business rule نہیں بدلا۔ Real Excel، Z-05، E-12/S-05 اور optional real Supabase جانچ الگ باقی ہیں؛ انھیں green tests سے خودکار مکمل نہیں لکھا گیا۔ |
| 26 اکتوبر 2026 | **تصدیقی اصلاح — v0.35.18 Obsidian `#27323A`**: Eclipse کا حقیقی نتیجہ **858 passed / 2 failed / 860 total** رہا، یعنی PR reconciliation repair سے گیارہ مزید tests کامیاب ہوئے۔ باقی shared-string/date test کا ZIP stream اب expandable ہے؛ protected bulk-update test میں active pack اور edited base barcode اب **مختلف medicines** کے ہیں اور zero ready changes کی assertion بھی ہے۔ Production workbook/barcode/stock/account/PR rules نہیں بدلے، کوئی test نہیں ہٹا: **860 cases، 52 static checks، 2/2 fixture injections**۔ پہلی failure کا اصل error متن نہیں ملا تھا، اس لیے مکمل Obsidian rerun اور `ALL GREEN - 860 of 860` ابھی لازم ہیں؛ real Excel/Supabase proof الگ ہے۔ |
| 26 اکتوبر 2026 | **تصدیقی اصلاح — v0.35.17 Eclipse `#3C4148`**: Glaucous کا حقیقی نتیجہ **847 passed / 13 failed / 860 total** رہا؛ صرف دو failure names بھیجی گئیں۔ دونوں میں PR allocation INSERT کو `@provisionalItemId` اور `@saleItemId` نہیں ملے کیونکہ anonymous object کے names Pascal-case تھے۔ Eclipse اب دونوں exact names explicitly bind کرتا ہے؛ quantity، paisa، stock، payment، refund، cancellation اور transaction کا اصول نہیں بدلا۔ **860 cases برقرار، 52 static checks، 1/1 injection/restoration**؛ باقی گیارہ failures کو خودکار طور پر fixed نہیں لکھا گیا۔ Eclipse کا `ALL GREEN - 860 of 860` اور مکمل log ابھی لازم ہے؛ کوئی migration نہیں۔ |
| 26 اکتوبر 2026 | **D-66 follow-up — v0.35.16 Glaucous `#4F6D7A`**: cloud format 2 میں 15 tables؛ 90 دن کے financial rows کے ساتھ referenced older parents اور complete lines، PR headers/items/allocations، غیر متعلقہ پرانے documents نہیں۔ Format 1 readable؛ switch/format guards backup سے پہلے، NULL id محفوظ، stale preview ختم۔ **860 written cases، 51 static checks، 3 SQLite round-trips، 5/5 injections**؛ real Supabase/Windows proof باقی۔ Local truth، tick، backup، no-delete اور key secrecy نہیں بدلی؛ cloud مکمل zip backup کا بدل نہیں۔ |
| 26 اکتوبر 2026 | **D-94 / T-10 implementation — v0.35.14 Paprika `#842E1B`**: D-53 کا package-free مقصد برقرار، مگر native Open XML `.xlsx` کے ساتھ «صرف CSV» نتیجہ نئے workflows کے لیے superseded۔ چار شیٹ template، native list downloads، آٹھ شیٹ all-data workbook، before → after preview، خالی cell/no change، `__CLEAR__`، protected stock/balances/links، الگ tick والی type-preserving Settings، stale-row recheck، ایک audited transaction اور repeat upload پر 0 changes۔ CSV اور opening batches/balances برقرار؛ کوئی package/migration نہیں۔ **851 written cases، 49 static checks، 5/5 guard outcomes**۔ Windows/xUnit اور real Excel proof باقی، اس لیے T-10 🟡؛ Cloud شروع نہیں ہوا۔ |
| 26 اکتوبر 2026 | **Z-05 implementation — v0.35.12 Azure `#005A9C`**: Black box میں منتخب row کی مکمل پہلے/بعد کی حالت، context، details اور محفوظ correction راستہ۔ Raw old/new اور CSV نہیں بدلتے؛ JSON صرف پڑھنے کے لیے indented، Unicode/لمبا متن محفوظ، خراب JSON جوں کا توں۔ Refresh پر پرانا panel غائب، recorded-new کو live state نہیں کہا گیا۔ **Universal financial Undo جان بوجھ کر نہیں**: کوئی sale/payment/return/stock/PR rollback یا نیا payment نہیں۔ PR cancellation same batch سے stock-only، original financial effect کی reversal نہیں؛ Settings/master-data کی درستی نئی audited save سے۔ **834 written cases، 47 static checks، 4/4 guard injection/restoration outcomes**؛ Windows/xUnit اور live walk-through باقی، اس لیے Z-05 🟡۔ E-12/S-05 اور Merlot کے ثبوت الگ باقی؛ charts، native `.xlsx` اور cloud کام شروع نہیں کیا گیا۔ |
| 26 اکتوبر 2026 | **E-12/S-05 implementation — v0.35.11 Topaz `#8A5A00`**: Settings → **App words** میں app کے 32 supported section labels؛ stable keys سے navigation/permissions/page resolution محفوظ، save پر menu، 26 page headings، Cloud sync tab اور Own fields panel heading فوراً بدلتے ہیں۔ پرانے database میں صرف missing defaults، کوئی migration نہیں۔ Unicode، trimming، non-empty/single-line/60-character validation، Settings permission، atomic old/new audit، direct-write guards اور دو clicks والا صرف labels کا reset۔ خراب blank stored row پر default واپس، receipts/عام sentences/history/document numbers نہیں بدلتے۔ **827 written cases، 46 static checks، 6/6 SQLite storage groups**؛ Windows/xUnit اور live walk-through باقی، اس لیے completion کا دعویٰ نہیں۔ Merlot log review پر positive total کے ساتھ legacy minus batch ہونے کی صورت میں physical stock-take guidance ٹھیک کی گئی؛ ordinary shortage کا پیغام اور stock/money قواعد نہیں بدلے، 3/3 guidance checks مکمل۔ پہلی Topaz build میں `AppLabelTests.cs(42)` پر CS1674 آیا کیونکہ Database قابلِ disposal type نہیں؛ plain-variable repair اور injection-checked static guard مکمل، rebuilt run باقی۔ Merlot rerun اور D-93 قواعد برقرار۔ |
| 26 اکتوبر 2026 | **E-04 implementation — v0.35.10 Merlot `#722F37`**: Products میں category/company management؛ create، rename، order، soft put-away/restore، category parent کی دو سطحیں اور parent filter میں children۔ Migration 026 صرف company ordering جڑتی ہے۔ Put-away صرف current product link الگ کرتا ہے، کوئی product/batch/bill/stock row نہیں مٹتی، restore پرانا link خود نہیں بناتا؛ company کے phone/notes/rep/visit-day محفوظ۔ Core permission، case-insensitive uniqueness اور audit۔ **820 written cases، 45 static checks، 8/8 SQLite rehearsal groups**؛ Windows build/xUnit مالک کے لیے باقی، D-93 financial/stock rules برقرار۔ |
| 26 اکتوبر 2026 | **D-93 implementation — v0.35.9 Onyx `#2F3640`**: پانچوں decrement routes پر مرکزی `StockPolicy`، cumulative cart/FEFO reservation، atomic refusal اور exact-zero success؛ legacy checkbox/owner bypass ختم، historical minus کو silent zero نہیں، physical stock-take audited correction، PR cancellation stock-only۔ **814 written cases، 45 static checks، 7/7 SQLite groups + 500 guarded attempts**؛ Windows build/xUnit مالک کے لیے باقی۔ |
| 25 اکتوبر 2026 | **D-93 — Negative stock کا خاتمہ**: مالک نے مکمل retirement منتخب کی؛ نئے transactions صفر سے نیچے نہیں، ہر decrement path پر اطلاق، پرانی negatives کی physical/audited reconciliation، تاریخی rows کو خاموشی سے صفر نہیں کرنا۔ ابھی decision-only؛ v0.35.2 کا code اور رنگ نہیں بدلا۔ |
| 24 اکتوبر 2026 | **D-92 — ایک وقت پوری دکان کا، سیشن خود بند، گلا بند تو بل نہیں**: `TimeSource` + `NtpTime` (آن لائن پہلے، کمپیوٹر بطور بیک اپ، ہر 20 منٹ، دو دن سے زیادہ کا جواب مسترد)، `SessionPolicy` + `SessionWatch` (سیٹنگز میں 1/2/4/6/12 گھنٹے، مگر **12 گھنٹے کی چھت ہر صورت**)، `SaleService` کا گلا گیٹ + کاؤنٹر پر کارڈ اور «Open a galla now»، `SessionHandover` کا نوٹ؛ 19 ٹیسٹ (769 کیس)، گیٹ #44 · **v0.35.0 Raspberry `#B3446C`** |
| 24 اکتوبر 2026 | **D-91 — مالک کے ہاتھ میں پرنٹ شدہ ٹک لسٹ**: `docs/CHECKLIST-URDU.md` اور `.html` (A4، قلم سے ٹک لگانے والے خانے)، `PRINT-CHECKLIST.cmd`، اور `tools/make_checklist.py` جو اُسے بورڈ سے بناتا ہے؛ نیا گیٹ #43 تینوں گنتیاں میل کرواتا ہے · کوئی کوڈ نہیں بدلا، اِس لیے رنگ وہی **Smalt `#003399`** |
| 23 اکتوبر 2026 | **D-90 — دل کی دھڑکن اور بٹن کی حفاظت (v0.34.0)**: پروگرام اب پہلی ونڈو سے پہلے `%TEMP%\Area11\last-run.txt` لکھتا ہے (ڈیٹابیس، سائن اِن، ہر صفحہ، خرابی، بند ہونے کا کوڈ؛ 140 سطر کی حد؛ کبھی exception نہیں)، اور ہر بٹن `CommandGuard` سے گزرتا ہے — ناکام بٹن صفحے کے اوپر ایک سرخ پٹی دکھاتا ہے، صفحہ اور کارٹ سلامت رہتے ہیں۔ **اسی دوڑ میں مالک کی تصدیق بھی ریکارڈ ہے:** v0.33.0 پر **730 میں سے 730 پاس (53 سیکنڈ)**، build میں 0 warning / 0 error، اور `app-2026-10-23.log` میں `13:53:31 Signed in: Owner` — **سائن اِن ونڈو پہلی بار کھلی رہی** (F-05 ✅) · **Smalt `#003399`** |
| 26 اکتوبر 2026 | **D-66 — کلاؤڈ سنک (F-48)**: SYSTEM → *Cloud sync*؛ Push (فہرستیں پوری، پیسہ 90 دن، تصاویر نہیں)، See what the cloud has (کچھ نہیں لکھتا)، Bring (ٹک + بیک اپ + ایک ٹرانزیکشن + کچھ مٹتا نہیں + نامعلوم کالم نظر انداز)، Key آڈٹ میں نہیں، مینیجر کو اجازت نہیں۔ رنگ **Ochre `#8F6400`**۔ |
| 26 اکتوبر 2026 | **D-65 — پرنٹر اور سکینر کا ٹیسٹ (F-46)**: SYSTEM → *Printer & scanner*، ٹیسٹ پرچی جس کا حاکم پوری لائن بھرتا ہے (58 mm = 32 حروف، 80 mm = 48)، سکینر کا امتحان کاؤنٹر والے ہی کوڈ سے، چھ ٹک باٹ، ٹک نہ لگے تو ایک سطر لازمی، ریکارڈ میں تاریخ/شخص/چوڑائی، کاغذ بدلنے پر پرانا ریکارڈ باسی، بلیک باکس میں ایک لائن، کوئی بل یا اسٹاک نہیں بدلا۔ رنگ **Pebble `#57534E`**۔ |
| 26 اکتوبر 2026 | **v0.19.1 — چھ سرخ ٹیسٹوں کی مرمت (کوئی کاروباری اصول نہیں بدلا)**: مالک کے کمپیوٹر پر `479 میں سے 6 فیل` آئے۔ چھوں کو کوڈ کے سامنے کھڑا کیا گیا — **چھوں میں غلطی ٹیسٹ میں تھی**، پروگرام میں نہیں (17 دن پرانا مائنس `fresh` ہے، `old` مہینے کا رنگ ہے؛ بہت کم قیمت کا تالا بند نہ ہونے سے پوائنٹس کی حد لاگت پر رکی؛ ٹیکس متن کا موازنہ غلط فارمیٹ سے؛ مہینے کا ٹوٹل Rs 10 تک نیچے گول ہوتا ہے؛ پرانا اُدھار عمروں کے کالموں میں نہیں بلکہ اُن کے ساتھ گنا جاتا ہے؛ آڈٹ کی پہلی لائن کے بجائے آخری لائن دیکھنی تھی)۔ فال نمبر 4 نے ایک **اصل خلا** کھولا: اسکرین کے تین بڑے نمبر (ٹیکس سے پہلے + ٹیکس = بلوں کا ٹوٹل) نہیں ملتے تھے — اب `RoundOffPaisa` اسکرین پر اور اکاؤنٹنٹ کے متن میں لکھا جاتا ہے۔ 505 ٹیسٹ۔ رنگ **Sangria `#8A1C4B`**۔ |
| 25 اکتوبر 2026 | **D-64 — انسٹالر (F-47)**: ایک ڈبل کلک میں نصب، پروگرام `C:\Program Files\Area11`، ڈیٹا `C:\ProgramData\Area11` (کبھی نہیں مٹتا)، ڈیسک ٹاپ + سٹارٹ مینو + اَن انسٹال، .NET اندر، پرنٹ اسپلر/Print-to-PDF/Users-اجازت خود ٹھیک، اپ ڈیٹ = وہی انسٹالر دوبارہ · v0.19.0 (Fern) |
| 22 اکتوبر 2026 | **D-59 — اپنے خانے (F-42)**: SYSTEM → Own fields، سات اقسام (متن/عدد/رقم/تاریخ/فہرست/ہاں-نہیں/تصویر)، رقم پیسہ میں، لازمی جواب پورا save روکتا ہے، خانہ put away (مٹانا نہیں)، ترتیب، صرف مالک/مینیجر، پینل کا اپنا Save · v0.14.0 (Brick) |
| 25 اکتوبر 2026 | **D-63 — ٹیکس رپورٹ، وصولی کی پرچی اور ماہانہ بیان (F-49)**: نئی صفحہ MONEY → Tax report (مہینہ، دن بہ دن، totals، refunds، copy برائے اکاؤنٹنٹ)، `PAY-` پرچی (اُدھار پہلے/بعد، پرانا پرنٹ بھی اپنا دن یاد رکھے)، ماہانہ بیان (ابتدائی/آخری اُدھار)، بیان سے منافع ہٹایا · v0.18.0 (Brass) |
| 24 اکتوبر 2026 | **D-62 — دوسرا کاؤنٹر (F-45)**: ایک ہی `area11.db` دکان کے شیئر پر، `shop.ini` میں `main`/`second`، شیئر پر WAL بند، دوسرا کاؤنٹر خالی ڈیٹابیس کبھی نہیں بناتا، بلیک باکس میں `lan_connect`، ری اسٹارٹ لازمی، صرف مالک · v0.17.0 (Wisteria) |
| 23 اکتوبر 2026 | **D-61 — ریپ، ڈاکٹر اور آخری منافع (F-44)**: کمپنی پر ریپ کا نام/فون/وزٹ ڈے (مائیگریشن 023)، کاؤنٹر پر ڈاکٹر کا انتخاب (`sales.doctor_id`)، ڈاکٹر = Doctor category والا گاہک، منافع رپورٹ کے فارمولے سے، منیجر کو صرف ڈیش، لائف ٹائم منافع صرف مالک · v0.16.0 (Juniper) |
| 22 اکتوبر 2026 | **D-60 — کئی بارکوڈ (F-43)**: ہر پیک کا اپنا کوڈ (base/strip/box)، نیا ٹیبل `product_barcodes` (مائیگریشن 022)، پرانا کالم برقرار، کاؤنٹر پر Enter = اسکین → پیک کے مطابق unit، ایک کوڈ کا ایک ہی مطلب، Put away / Bring back (مٹانا نہیں)، کیشیئر اسکین کر سکتا ہے · v0.15.0 (Nightshade) |
| 22 اکتوبر 2026 | **D-58 — تصاویر اور کیمرہ (F-41)**: فائل `data\photos` میں، ڈیٹابیس میں صرف نام، کاپی (منتقلی نہیں)، 12 MB حد، 6 فی ریکارڈ (webp نہیں - ونڈوز خود نہیں پڑھ سکتا)، غلط تصویر "ہٹا دیں" (نہ مٹانا)، کیمرہ Windows Camera ایپ سے، اجازت ریکارڈ کے ساتھ · v0.13.0 (Deep Sea) |
| 22 اکتوبر 2026 | **D-57 — لائلٹی (F-40)**: سیٹنگز سے آن/آف، 1 پوائنٹ فی N روپے، خرچ 1 پوائنٹ = 1 روپے، منفی `loyalty` لائن، لکیریں جوڑ کھاتی ہیں، تین حدیں (انکار نہیں)، خطاب: New…VIP · v0.12.0 (Mocha) |
| 22 اکتوبر 2026 | **D-56 — اسٹاک مائنس رجسٹر (F-39)**: ہر مائنس شیلف، "کب سے" تحریک سے، لاگت پر قیمت، ماہانہ جائزہ = بلیک باکس لائن (نیا ٹیبل نہیں)، نوٹ لازمی (3 حرف)، جائزہ اسٹاک نہیں بدلتا · v0.11.0 (Blackberry) |
| 22 اکتوبر 2026 | **D-55 — ری آرڈر پیڈ (F-38)**: تین درجے ایک ہی کم از کم سے، تجویز = دو گنا، آخری سپلائر، ایک پیغام ایک سپلائر، `wa.me` مفت، مقدار الفاظ میں، کم از کم کی تبدیلی بلیک باکس میں · v0.10.0 (Petrol) |
| 22 اکتوبر 2026 | **D-54 — پرانا ادھار**: `customers.opening_balance_paisa` (مائیگریشن 020)، کھاتے کی پہلی لائن، گنتی میں شامل — "Books match" پہلے دن سے سچ · v0.9.0 |
| 22 اکتوبر 2026 | **D-53 — ایکسل کی جگہ CSV**: کوئی نیا پیکج نہیں (بلڈ نہ ٹوٹے)، ایکسل CSV کھولتا اور محفوظ کرتا ہے؛ نقصان: ایک فائل = ایک فہرست · v0.9.0 |
| 22 اکتوبر 2026 | **D-52 — بیک اپ (F-36)**: ایک زپ (ڈیٹابیس + تصاویر)، `VACUUM INTO` سے محفوظ کاپی، خودکار روزانہ، صرف اپنی فائلیں ہٹانا، بحالی سے پہلے جانچ + حفاظتی کاپی + پرانی WAL ہٹانا، بحالی پر خودکار ری اسٹارٹ · v0.8.0 (Violet) |
| 22 اکتوبر 2026 | **D-51 — سکرین کی ترتیب**: Area11 چھوٹا، دکان درمیان میں (کلک → سیٹنگز)، گھنٹی اُس کے ساتھ، شخص بائیں بار میں (اپنا مینو: سیٹنگز، سائن آؤٹ)، ہر گروپ کھل/بند اور یاد رہے، "Keep every group open" ٹک، fold بلیک باکس میں نہیں · v0.7.0 (Cobalt) |
| 22 اکتوبر 2026 | **D-50 — سکرین آسان**: سائیڈ بار 176 پکسل، پانچ گروپ، سرخ پٹی ختم، اوپر ایک گھنٹی (گنتی کے بیج کے ساتھ)، **دو قسم کے الرٹ** (یاد دہانی کوئی بھی ہٹائے؛ مسئلہ صرف مالک وجہ لکھ کر)، نام → سیٹنگز، شخص → اسٹاف، گاہک+سپلائر+ادھار ایک صفحہ، اور **نیا گاہک** فارم (پہلے کبھی نہیں بنا تھا) · v0.6.0 (Peacock) |
| 19 اکتوبر 2026 | D-01…D-16 درج · اصل schema 001–013 بنا اور جانچا · 014 اجازتوں کا ٹیبل · فیز پلان |
| 19 اکتوبر 2026 (شام) | D-17…D-23: تین پروجیکٹ، ونڈوز 10، انسٹالر، چار فیز، تصاویر (مائیگریشن 015)، مینیجر کا قرنطینہ فیصلہ · Phase 1 کا کوڈ لکھا گیا |
| 19 اکتوبر 2026 (رات) | Phase 1: **خریداری `PINV`** اور **کاؤنٹر `INV`** مکمل · FEFO · رعایت کی حفاظت · راؤنڈ آف + لاگت · نقد → باقی · ادھار · 56 ٹیسٹ |
| 21 اکتوبر 2026 | **نیٹ ورک کی رکاوٹ**: `Failed to connect ... port 443` — چیکر `tools\CHECK-NETWORK.cmd`، رہنما `docs/GITHUB-NETWORK.md`، بغیر git ZIP کا راستہ · v0.4.2 (Violet) |
| 21 اکتوبر 2026 | **خاموش خرابی کا خاتمہ**: اپنا `Main`، `crash-*.txt` رپورٹ، بیچ خود چھاپے، `SHOW-LOG.cmd`، 21واں چیک · v0.4.6 (Graphite) |
| 21 اکتوبر 2026 | **پہلا حقیقی ٹیسٹ رن**: 259/270 پاس؛ 11 خرابیاں — 3 پروگرام کی (وصولی پرچی، پرچی پر Change، WAL سے پہلے انتظار)، 8 ٹیسٹوں کی · v0.4.7 (Aubergine) |
| 21 اکتوبر 2026 | **دوسرا رن**: 270/271؛ آخری فیل ٹیسٹ کا وقت کا فرض؛ رفتار کی اصل وجہ ہر کنکشن پر WAL فائل · v0.4.8 (Denim) |
| 21 اکتوبر 2026 | **رپورٹس (F-34)**: چار مدت، KPI، یومیہ چارٹ، ٹاپ 10، کیٹیگری، ڈیڈ اسٹاک، بہترین/بدترین دن؛ منافع صرف مالک کا · v0.4.9 (Iris) |
| 21 اکتوبر 2026 | **282/283، 27 سیکنڈ**: Dapper کے کالم کا نام غلط تھا (منافع صفر دکھ رہا تھا)؛ چیکر کی 22ویں شرط · v0.4.10 (Mulberry) |
| 21 اکتوبر 2026 | **بلیک باکس (F-35)**: تلاش، فلٹر، وقت، CSV؛ صرف مالک، کوئی ترمیم نہیں · v0.5.0 (Ultramarine) |
| 21 اکتوبر 2026 | **F-33 مکمل**: پرانی اُدھار کی عمر (FIFO)، چار خانے، `PAY-nnnn` وصولی پرچی، روڈ میپ کا `SR` غلط نام درست · v0.4.5 (Orchid) |
| 21 اکتوبر 2026 | **F-32 مکمل**: اخراجات اور مالک کی نکاسی — خرچ خریداری نہیں، نقد گلہ کم کرے، مال لاگت پر · v0.4.4 (Rust) |
| 21 اکتوبر 2026 | **F-31 مکمل**: گلہ — کھولیں، کام کریں، گنیں اور بند کریں؛ متوقع نقد تاریخ سے، exact/over/short، ایک وقت میں ایک گلہ · v0.4.0 (Pink) |
| 21 اکتوبر 2026 | **§9.3.6 مکمل**: سپلائر واپسی کی آخری تاریخ — 180 سے 90 دن کے بیچ الرٹ، آخری تاریخ کے ساتھ، سیٹنگ سے · v0.3.12 (Cocoa) |
| 21 اکتوبر 2026 | **F-11 مکمل**: گاہک کی درستی — نام/فون/زمرہ/کریڈٹ لمٹ، ادھار اَن چھوا، لمٹ صرف مالک یا مینیجر، خبردار کر کے محفوظ · v0.3.11 (Wine) |
| 21 اکتوبر 2026 | **F-29 مکمل**: میعاد کی تین سطحیں سیٹنگز سے — لیبل، ڈیش بورڈ کا کارڈ، دو برابر سطحوں کا انکار، خراب فہرست کی مرمت · v0.3.10 (Ink) |
| 21 اکتوبر 2026 | **F-28 مکمل**: سپلائر کا کھاتہ + واپسی `SR-` — payable کی دوبارہ جوڑ توڑ، زیادہ ادائیگی مسترد، کریڈٹ نوٹ یا نقد واپسی، میعاد ختم بیچ ایک کلک سے · v0.3.9 (Tangerine) |
| 21 اکتوبر 2026 | **F-27 مکمل**: گاہک کا کھاتہ — وصولی `PAY-`، ادھار سے زیادہ مسترد، کتاب/تاریخ کا ملاپ، بیان 58/80 mm، لائلٹی بند · v0.3.8 (Teal) |
| 21 اکتوبر 2026 | **بلڈ فکس 3**: CS0037/CS1061 — `ServiceResult<int>.Value` null نہیں ہو سکتا؛ Desktop پہلی بار کمپائل · v0.3.7 (Lime) |
| 21 اکتوبر 2026 | **بلڈ فکس 2**: CS0136 (`method` دو بلاکس میں) — نام بدلا، چیکر میں خارجی/داخلی نام کا قانون · v0.3.6 (Sky) |
| 21 اکتوبر 2026 | **بلڈ فکس**: CS0509 (`ItemRow : sealed ReturnLineOption`) — سیل ہٹایا، چیکر میں نیا قانون · v0.3.5 (Ruby) |
| 21 اکتوبر 2026 | **F-26 مکمل**: گنتی `ST-` — کتاب جمی، گنتی/فرق/قیمت، صرف مالک ایک بار Apply · v0.3.4 (Cyan) |
| 21 اکتوبر 2026 | **F-22 مکمل**: بنا بل واپسی `PR-`، بل بعد میں منسلک، کینسل وجہ کے ساتھ · v0.3.2 (Plum) |
| 21 اکتوبر 2026 | **F-24 مکمل**: الرٹ بورڈ + ہر صفحے پر سرخ پٹی، صرف مالک وجہ لکھ کر ختم کرے · v0.3.1 (Bronze) |
| 21 اکتوبر 2026 | **F-21 + F-23 مکمل**: واپسی `RET-` (سخت حدوں کے ساتھ) اور قرنطینہ `Q-` · v0.3.0 (Olive) |
| 20 اکتوبر 2026 | **F-14 + F-15 مکمل**: کارٹ پارک کرنا (`H-0001`, ڈیٹابیس میں) اور تقسیم شدہ ادائیگی (نقد + آن لائن/کارڈ/کھاتہ) · v0.2.5 (Fuchsia) |
| 20 اکتوبر 2026 | **F-17 مکمل**: سیٹنگز اسکرین بن گئی — دکان، پرنٹنگ، رعایت/ٹیکس، عملہ و اجازتیں · v0.2.4 (Slate) |
| 20 اکتوبر 2026 | **D-26**: دونوں کاغذ (58/80) + پرنٹ آٹو یا مینوئل سیٹنگ سے · v0.2.1 (نیلا/انڈیگو) |
| 20 اکتوبر 2026 | **D-24 رنگ = ورژن** اور **D-25 ہر چیز دستاویز میں** · v0.2.0 (جامنی): رسید + فوری پرنٹ |
| 20 اکتوبر 2026 | **ایک لنک کا نظام (U-13)**: `HANDOFF.md` · `AGENTS.md` · `docs/PROGRESS.md` · `docs/RULES-MATRIX.md` (116 اصول) · مکمل سپیک ریپو میں · `tools/check_repo.py` · GitHub پر خودکار ونڈوز بلڈ (`.github/workflows/build.yml`) |

- **Windows CI 46711014159 (commit `cba0bb1`) — سبز؛ Release build + synthetic tests ✓؛ `Test synthetic databases only` قدم سبز؛ Artifact `windows-validation-results` (id 15522931867) محفوظ۔ لوگس کا بلاک EOF پر ناکام رہا اس لیے کل تعداد **ظاہر نہیں** — صرف **4383 متوقع** (2 نئے assertions: `QuietSettingsTests` fullscreen gate + `FullscreenSaveOutcomeTests` FullscreenKey) ہی لکھی جا سکتی ہے، نقل نہیں۔ چھیڑی گئی غلطیاں جو سبز ہونے سے پہلے درست ہوئیں: `PersonCardView` میں نیا `x:Name=` / duplicate `Style=` (MC3079/StaticResource) اور `DisplayName` rename۔ حصہ ۷ کی مالی حدود برقرار۔
