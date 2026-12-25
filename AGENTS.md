# AGENTS.md - how to work in this repository

**موجودہ release candidate identity (2026-12-18): v17 (Chai Naan) · visible wordmark `Chai Naan POS` · brand `#9A3412` (white-text contrast 7.31:1; dark `#7C2D12`; soft `#FFEDD5`).** Owner instruction: ہر نئی feature/test release میں version، visible app wordmark اور brand color/hex اپ ڈیٹ کریں؛ existing owner-customized `brand.appName` values کبھی overwrite نہ ہوں۔ Push source changes only to the active branch when requested; do not upload a distributable package until the owner has tested and approved that package. People hub کے پانچ حصے ایک row میں Customers/Udhaar recovery/Suppliers/Doctors & Prescriptions/CL Profit ہیں (CL Profit کا tooltip Customer lifetime profit ہے)؛ Settings اب System کے بعد top-level navigation item ہے اور اس کے eight sections کی ترتیب برقرار ہے؛ parent access refresh پر revoked children detach اور selected section first allowed پر fallback ہوتا ہے۔ Doctor/reps/Profit visibility اور actions اپنی الگ Customers/Products/Profit service gates برقرار رکھتے ہیں؛ Dashboard credit/payable shortcuts اور Products-only standalone medical-reps route بھی برقرار ہیں۔ Returns کھلتے ہی Take a return منتخب ہوتا ہے، Quarantine دوسری اور Online refunds تیسری selectable tab ہے۔ جاری release work کے لیے Windows build/xUnit/WPF proof تبھی لکھیں جب CI واقعی چل چکی ہو؛ پرانی v0.175.2 CI صرف تاریخی ثبوت ہے۔
> نیچے کے پرانے version/code name/branch/CI entries تاریخی ریکارڈ ہیں؛ صرف اوپر والی v17 (Chai Naan) identity موجودہ ہے۔ پرانی identities کی فہرست: [docs/VERSIONS.md](docs/VERSIONS.md#old-history-list-not-current-identity)۔

**✅ آن لائن پیسہ — حصہ ۱: بنیاد (2026-12-06، v0.174.0 Hibiscus برقرار؛ مائیگریشنز 050+051):** مالک کے تئیس نکات، صرف ڈھانچہ/سیٹنگ/پرمیشن — کوئی حساب نہیں بدلا۔ نئی `online_entries` (**`balance` کالم نہیں**)، `payments.online_entry_id` آئینہ، `sale_returns.online_refund_paisa`+`refund_method`، `expenses`/`owner_drawings` کا `paid_method` (پرانا `type` اچھوتا)، `customers.is_owner` (**VIP نہیں**)، نیا `shift_difference_settlements` + `shift_notes` (030 کا `difference<>0` CHECK **اچھوتا**؛ CI نے ثابت کیا کہ 050+ 030 کی میز چھو نہیں سکتا)، حوالگی میں ٹرانسفر کے دو کالم (051)؛ `credit.blockOverLimit` ڈیفالٹ **true**، `reconcile.cashLimit=500`/`onlineLimit=500` **الگ**؛ چار نئی پرمیشنز (پورا متن، **عہدے سے نہیں**، اسٹاف میں الگ حصہ)۔ ۱۶ نئے facts؛ **4540 → 4556**؛ گیٹ **174 OK**۔ CI ہری `47603751719` (4556/4556)؛ مالک کے ۳ PC چیک باقی۔ [رپورٹ](docs/PHASE-01-ONLINE-FOUNDATION-URDU.md) · [فیصلہ۱۵۴](docs/OWNER-DECISIONS.md#decision-d-154)۔

**🔧 آن لائن پیسہ — حصہ ۲: ایک راستہ (2026-12-06، v0.174.0 برقرار):** `OnlineLedgerService` — `online_entries` کی سطر، `payments` کا آئینہ (`online_entry_id`) اور فیس کی الگ سطر، **سب کالر کی ٹرانزیکشن** میں (بغیر Tx انکار)۔ بیلنس کبھی محفوظ نہیں؛ «کبھی منفی نہیں» **رقم اور فیس دونوں کے بعد** کے بیلنس پر۔ فروخت کا آن لائن حصہ اسی دروازے سے (ناکامی = پورا بل رول بیک)؛ `SalePaymentInput.Tag` + کاؤنٹر کا «Wallet (online part)» (فہرست `SaleService.KnownOnlineTags()` سے)؛ رسید «Online, Easypaisa» — **گاہک کا نام/نمبر نہیں**؛ **وقت درستی اب `online_entries` کو بھی ہلاتی ہے** (پہلے ایک روپیہ دو دنوں میں گنتی)؛ BookCheck کا ۱۲واں قاعدہ «An online payment is in the book and on the bill» (دونوں سمت، پرانی بغیر ٹیگ سطریں دانستہ باہر)۔ **دو بگ اسی حصے میں پکڑے/بند:** فیس دو بار گھٹنا؛ بیلنس کا خاموشی سے منفی ہونا۔ ۱۵ نئے facts؛ **4556 → 4571**؛ گیٹ **174 OK**؛ پرانا `BookCheckTests` 11 → 12 وجہ کے ساتھ (کوئی قاعدہ ہٹایا نہیں)۔ **CI ہری `47605917747` — 4571/4571، 15/15** (پہلی رن `47605453058` سرخ: میری ٹیسٹ غلطی — `Money.Format` «Rs 100» لکھتا ہے نہ کہ «100.00»؛ کوڈ درست تھا)۔ [رپورٹ](docs/PHASE-02-ONLINE-ONE-ROAD-URDU.md) · [فیصلہ۱۵۵](docs/OWNER-DECISIONS.md#decision-d-155)۔

**🔧 آن لائن پیسہ — حصہ ۳: ٹرانزیکشن آئی ڈی (2026-12-06، v0.174.0 برقرار):** مالک کا **دو قدمی اصول**: پہلے **نرم** وارننگ (ٹائپ کرتے ہی خانے کے نیچے، بل نہیں رکتا)، Save پر **سخت** (بل نہیں بچتا، **وجہ + حل**، ٹوکری سلامت) — «600+400» ٹھیک، «600+600» غلط۔ `OnlineReference` ریفرنس کے **ہندسے** پڑھتا ہے (`,` `+` `|` `-` سب ایک)، محض حروف کا کوڈ ایک ریفرنس، ۴۰ حرف کی حد، دہرا ہندسہ کبھی محفوظ نہیں۔ **اصل خلا بند:** `BillIdentity` میں `Tag`/`TransactionRef` شامل (ورنہ درست شدہ آئی ڈی پر پرانا بل ری پلے ہوتا)۔ **دائرہ مالک نے خود مقرر کیا:** حصہ ۳ = **صرف آن لائن فروخت**؛ واپسی (`online_refund`+`refund_method`) حصہ ۴۔ **۱۷ نئے ٹیسٹ؛ 4571 → 4588؛ گیٹ 174 OK؛ CI `47609354460` — 4588/4588، 15/15۔** [چیک لسٹ](docs/PHASE-03-PC-THREE-TESTS-URDU.md) · [فیصلہ۱۵۶](docs/OWNER-DECISIONS.md#decision-d-156)۔

**✅ پوائنٹ B — ترتیب کا آخری نقطہ (2026-12-03، v0.174.0 Hibiscus برقرار؛ مائیگریشن 047):** Companies ٹیب میں کمپنی کی اپنی **ریپ** اور **ڈاکٹر** فہرستیں (دن + ہر ہفتہ/دوسرا/تیسرا؛ ڈاکٹر = Customers کی قسم Doctor، نئی `company_doctors` جدول، ہٹانا صرف غیر فعال)؛ ایک ہی دن = **انتباہ نہ کہ انکار** (`SameDayWords`، دونوں طرف سے سچ)؛ Doctors صفحہ اچھوتا۔ `check_repo.py` **171/171** (+`check_company_sheet_point_b`، دو منفی probes)، ۱۰ نئے کیس — **متوقع 4507**، **CI ہری: 47205942436 (6d58222) — 4507/4507**۔ [رپورٹ](docs/PART-B-COMPANY-SHEET-URDU.md)۔

**✅ پوائنٹ G (2026-12-03، v0.174.0 Hibiscus برقرار):** گیلری «Add several…» — ایک Core اصول `MultiPhotoAdd` (ترتیب، حد، باقیوں کی گنتی، خراب فائل باقیوں کو نہیں روکتی، تین جملے)؛ کسٹمر کا نوٹ Edit میں + «مزید»؛ سپلائر کا پتہ نئے و Edit کارڈ پر؛ دوائی کا ایکسپائری ٹک؛ نئے کسٹمر کا «— no place —»۔ `check_repo.py` **170/170** (+`check_multi_photo_and_edit_point_g`، آٹھ منفی probes)، ۹ نئے کیس — **متوقع 4497**، **CI ہری: 47199988429 (4232063)**۔ [رپورٹ](docs/PART-G-MULTI-PHOTO-AND-EDIT-URDU.md)۔

**✅ پوائنٹ F (2026-12-03، v0.174.0 Hibiscus برقرار):** مائیگریشن 046 مالک کے پانچ شہر (`WHERE NOT EXISTS` — ہٹایا نام واپس نہیں آتا)؛ خریداری صفحے پر بھی شہر ڈراپ ڈاؤن + Add؛ دونوں صفحے ایک `PlaceService.Ensure`؛ «پرانا نام منتخب» پیغام؛ `places` `SyncTables.Seeds` میں (خالی دکان خود push نہ کرے)۔ `check_repo.py` **169/169** (+`check_supplier_city_point_f`، چار منفی probes)، ۶ نئے کیس — **متوقع 4488**، **CI ہری: 47193893112 (38a4e36)**۔ [رپورٹ](docs/PART-F-SUPPLIER-CITY-URDU.md)۔

**✅ پوائنٹ E (2026-12-03، v0.174.0 Hibiscus برقرار):** مائیگریشن 045 (`suppliers.place_id` + `credit_limit_paisa`)؛ **`UpdateSupplier` نیا** (اجازت/موازنہ/جگہ/UPDATE/آڈٹ ایک Tx میں؛ بیلنس کو چھو ہی نہیں سکتا؛ null=چھیڑو نہیں، 0=صاف)؛ نام دوہرا ہو تو **انتباہ** نہ کہ پابندی (UNIQUE index ہٹایا — آپ کی ڈیٹابیس تک روک دیتا)؛ صفحے پر Edit کارڈ + شہر/لِمیٹ/نوٹ+مزید؛ تصاویر سپلائر 6۔ `check_repo.py` **168/168** (+`check_supplier_edit_point_e`، چار منفی probes)، ۸ نئے کیس — **متوقع 4482**، **CI ہری: 47188423443 (9d1c85f)**۔ [رپورٹ](docs/PART-E-SUPPLIER-EDIT-URDU.md)۔

**✅ پوائنٹ D (2026-12-03، v0.174.0 Hibiscus برقرار):** نئی جدول `places` (مائیگریشن 044) + `customers.place_id`؛ `PlaceService.Ensure` ایک اصول (reuse / put-away واپس / دونوں فہرستوں میں کھلا، کبھی حذف نہیں)؛ نیا کسٹمر کارڈ: جگہ+Add، لِمیٹ (انتباہ، F-11 اجازت)، نوٹ+مزید؛ `UpdateCustomer` null=چھیڑو نہیں/0=صاف؛ تصاویر کسٹمر ۳ دوائی ۶ (پرانی نہیں ہٹتیں)؛ `places` کلاؤڈ میں۔ `check_repo.py` **167/167** (+`check_customer_place_point_d`، پانچ منفی probes)، ۱۴ نئے کیس — **متوقع 4474**، **CI ہری: 47182598149 (a2dec56)**۔ [رپورٹ](docs/PART-D-CUSTOMER-PLACE-URDU.md)۔

**✅ پوائنٹ C (2026-12-03، v0.174.0 Hibiscus برقرار):** Customers/Suppliers کے عنوان پر **ایک ہی** New — قطار میں Refresh پہلے، New آخر (RTL میں آخری = سب سے دائیں/سرے پر)؛ دوسرا بڑا بٹن صرف واقعی خالی فہرست پر `ShowEmptyListDoor` سے؛ اصول Core `OneNewButton.OnlyWhenNothingMatches` (تلاش/ٹک دروازہ واپس نہیں لاتے)؛ `Load()` کے بعد اطلاع۔ `check_repo.py` **166/166** (+`check_one_new_button_point_c`، تین منفی probes)، ۴ نئے کیس — **متوقع 4460**، **CI ہری: 47067427169 (43ed4e7)**۔ [رپورٹ](docs/PART-C-ONE-NEW-BUTTON-URDU.md)۔

**✅ پوائنٹ H (2026-12-03، v0.174.0 Hibiscus برقرار):** تاریخ والی ونڈو — شروع کا ڈبہ **کبھی بند نہیں** (بند ڈبے کا پرانا متن ہی جھوٹی «دونوں درست تاریخیں» کی وجہ تھا)؛ ایک دن/سات دن میں اختتام سے خود لکھا جاتا ہے؛ تین صورتوں کے تین جملے `ExternalPeriodWords` (Core)؛ ڈیفالٹ ایک دن = آج، سات دن = آخری سات، مہینہ = ۱ تاریخ سے آج (الگ بٹن)؛ خالی مدت پر «کوئی پرچیز/سیل نہیں» (`NothingInPeriod`)؛ فیصلہ `ExternalDocumentPeriod.FromBoxes`/`Defaults`/`MonthDefaults`۔ `check_repo.py` **165/165** (+`check_external_period_point_h`، چار منفی probes)؛ ۷ نئے کیس — **متوقع 4454**، **CI ہری: 47052579253 (908b45f)**۔ [رپورٹ](docs/PART-H-STATEMENT-DATES-URDU.md)۔

**✅ پوائنٹ A آخری حصہ (2026-12-03، v0.174.0 Hibiscus برقرار):** `LinePricingWindow` میں «Save this price permanently?» **ڈیفالٹ بند**؛ `LineMoneyDisplay.ShelfPriceFromUnitRate` (Core) منتخب اکائی → فی بیس یونٹ؛ `ProductService.SetRetailPrice` صرف retail_paisa، Tx میں اجازت + `product_edit`/`price_change` آڈٹ؛ `PosViewModel` میں `canSaveShelf = CanManage && CurrentAllowance.EditRate` اور **پہلے شیلف سیو، پھر کارٹ**؛ چار خانے الگ سطروں پر، Original ہمیشہ `SavedRatePaisa`۔ `check_repo.py` **164/164** (+`check_shelf_price_save_part_a`، تین منفی probes)؛ ۷ نئے کیس — **متوقع 4447**، **CI ہری: 47033905982 (01244a3)**۔ باقی H/C/D/E/F/G/B مالک کی ترتیب سے باقی۔ [رپورٹ](docs/PART-A-SHELF-PRICE-SAVE-URDU.md)۔

**⏳ پوائنٹ ۳ / حصہ ۳ (2026-12-02، v0.174.0 Hibiscus برقرار):** کاؤنٹر بِل کو مستقل شناخت — `SaleService.Create(..., operationId)` + نیا عمل `sale.create`؛ Tx A pending، Tx B میں بل + committed **ایک ساتھ**؛ وہی شناخت = وہی بل نمبر (نیا بل نہیں)، مواد بدلا = انکار، interrupted = مالک کی تصدیق تک انکار۔ `DraftService.PostSale` شناخت اپنے ٹرمینل draft سے (`sale.post.<draftId>`)؛ **UI/API اور save-link-post/CAS جوں کے توں** (پرانی چوکیاں `Save` کے اندر شناخت مکمل کرنے سے برقرار)۔ `check_repo.py` **163/163** (`check_sale_identity_portion3`، دو منفی probes)؛ پہلی CI کے دو حقیقی نقص درست (پرانی pending سطر کی بازیابی؛ دو بل ایک ساتھ کا انکار)؛ ۶ نئے کیس — **متوقع 4440**، **CI ہری: 47023177629 (af8154b)**؛ خریداری/اسٹاک گنتی باقی۔ [رپورٹ](docs/PART-P3-BILL-IDENTITY-URDU.md)۔

**⏳ پوائنٹ B3 (2026-12-02، v0.174.0 Hibiscus برقرار):** کمپنی کے کئی REPs — نئی جدول `company_reps` (مائیگریشن `043`: `visit_day` + `visit_weeks` ۱/۲/۳ یا NULL + `note` + `active`)۔ `RepService.ListCompanyReps/SaveCompanyRep/RemoveCompanyRep` — ایک ہی نام دوبارہ = اُسی سطر کی اصلاح، نیا نام = دوسرا REP، ہٹانا = **غیر فعال نہ کہ حذف** (`DELETE` گیٹ سے منع)، audits `company_rep_update/remove`؛ **پرانا `SaveRep` + تینوں `companies` کالم بدستور** (Excel/CSV درآمد، پروڈکٹس صفحہ)۔ Doctors صفحہ: «All reps of this company» (نام·نوٹ·`Monday · every 2nd week`·فون) + Remove + چھوٹا فارم (Visits on/How often/+ Add this rep)؛ دایاں کالم اسکرول + ۴۰۰ چوڑا۔ `check_repo.py` **162/162** (نئی `check_company_multi_reps_b3`، دو منفی probes)؛ ۶ نئے کیس — **متوقع 4434**؛ **CI 47017613381 سبز** (پہلی 47016724573 سرخ تھی: نئے REP پر audit سطر غائب)۔ [رپورٹ](docs/PART-B3-MULTI-REPS-URDU.md)۔

**⏳ پوائنٹ B1/B2 (2026-12-02، v0.174.0 Hibiscus برقرار):** سپلائرز میں **«+  Add supplier»** سرے پر اور فہرست کے اوپر (FontSize 15، Primary) + درمیان میں «New supplier» کارڈ (Name/Phone/Agency، `CustomFieldsEditorView`، Add/Cancel)؛ محفوظ کرنا وہی `Partners.CreateSupplier` + `PostingAttemptGuard`؛ `CanAddSupplier => _user.CanManage && CanWork` (ناجائز شخص کو بٹن نظر نہیں آتا)؛ کھلتے ہی کھاتہ/SR چھپتے ہیں۔ کسٹمر کا «+  New customer» کھاتہ کے عنوان پر (FontSize 15) اور فہرست میں 11→14۔ `check_repo.py` **161/161** (نئی `check_add_supplier_and_customer_buttons`، دو منفی probes سرخ)؛ کوئی نیا C# کیس نہیں، **متوقع 4428** برقرار؛ **B3 (کئی REPs + الگ دن/ہفتے) باقی — نئی جدول درکار**۔ [رپورٹ](docs/PART-B-SUPPLIER-CUSTOMER-BUTTONS-URDU.md)۔

**⏳ پوائنٹ A (2026-12-02، v0.174.0 Hibiscus برقرار، کوئی نئی ریلیز نہیں):** کاؤنٹر پر ریٹ بدلنے سے **اصل قیمت نہ بدلے**۔ `PosCartLine.SavedRatePaisa` (لینے کے وقت کاپی، held/recovery دونوں راستوں میں قائم، کیٹلاگ سے دوا نکلے تو park شدہ ریٹ)؛ `Area11.Core/Utils/LineMoneyDisplay` میں `OriginalPaisa`/`DiscountPaisa`/`DiscountPercentText`؛ `Recalculate` اب `priced.GrossPaisa` **استعمال نہیں** کرتا (۵۰۰ بگ)؛ گرڈ میں نیا **Discount %** کالم (`PosView.xaml`)؛ ایڈٹ ڈائلاگ Apply سے پہلے «Original · Discount (%) · Final»؛ بِل پر «Below shelf price: −Rs N» صرف ٹائپ ڈاؤن ہونے پر — بِل کا Discount خانہ ۰ ہی رہتا ہے۔ `check_repo.py` **160/160** (نئی `check_pos_original_price_part_a`)؛ ۶ نئے کیس — **متوقع 4428**؛ مالک کی مثال Original 300 · −50 · 16.7% · 250؛ **عملی قبولیت کھلی**۔ [رپورٹ](docs/PART-A-ORIGINAL-PRICE-URDU.md)۔

> **⏳ پوائنٹ ۲ کی تین اصلاحیں (2026-12-02، v0.174.0 Hibiscus برقرار، کوئی نئی ریلیز نہیں):** مالک نے پوائنٹ ۲ قبول نہیں کیا۔ (۱) اکٹھی لائن پر **ساری دوائیں** (نیا `AlertItem.ProductIds`، `AlertService.Distinct`، `ProductsViewModel.FocusProductGroup` گروپ کو اوپر لاتا ہے — کچھ حذف نہیں، صرف ترتیب + سب سے خراب منتخب)؛ (۲) لائیو قطار کے رائٹ کلک مینو میں **صرف** «End this alert (owner, with a reason)» — «put away» اور «open» نکلے، «واپس لائیں» برقرار، کھولنا ڈبل کلک/دائیں بٹن سے؛ (۳) «بلیک باکس» **آخری ۳۰ دن** پر کھلتا ہے، اوپر `RangeLabel` (جملہ) اور دو `DatePicker` (سے/تک، nullable؛ خالی = کوئی حد)، «Show these dates»/Enter؛ چار پرانے بٹن اُنہی خانوں کو بھرتے ہیں؛ الٹی تاریخیں کوئی پڑھائی نہیں۔ ۴ نئے C# کیس — **متوقع 4422**; `check_repo.py` **159/159** (نئی `check_alert_point2_corrections`)؛ **Windows CI 46958511185 سبز (4422/4422)**؛ پہلی سرخ داڑ 46957482938 کی وجہ صرف میرے نئے ٹیسٹ (بیچ گنتی، seed سطریں) — `37f6792` میں درست؛ **عملی قبولیت کھلی**؛ **پوائنٹ ۳/۶ نہیں چھیڑے**۔ [رپورٹ](docs/POINT-2-CORRECTIONS-URDU.md)۔
> **تازہ داخلی مرجع:** پہلے [HANDOFF.md](HANDOFF.md) پڑھیں؛موجودہ اجازت/برانچ/اگلاکام صرف وہاں سے۔ آئندہ ترتیب [۱۶حصوںکےمنصوبے](docs/REMAINING-16-PORTIONS-URDU.md)،حالت/ثبوت [مخصوص رپورٹ](docs/CURRENT-STATUS-AND-EVIDENCE-URDU.md)،فیصلے [رجسٹر۱۲۴](docs/OWNER-DECISIONS.md#decision-d-124) میں ہیں۔ **عمومی قواعد برقرار؛نیچےپرانےورژن/دوسریبرانچ/next/UNRUN/ورکفلونہہونےکیعبارتاپنےتاریخیوقتکیہے،موجودہحکمنہیں۔** اصل تاریخ/متن برقرار؛غیرحل شدہ تضاد پر پہلے پوچھیں۔ اس دستاویزی حوالگی سے کوئی نیا حصہ شروع نہیں۔

> **⏳ تین POS سرچ لے آؤٹ (PT-137 / D-131) — ۲ دسمبر ۲۰۲۶، v0.174.0 Hibiscus برقرار (کوئی نئی ریلیز نہیں):** مالک کا فرمان — تینوں لے آؤٹ بنانے ہیں، Settings میں owner-only «POS layout» چناؤ؛ `side` موجودہ reserved pane (ڈیفالٹ، منظور شدہ رویہ برقرار)، `dropdown` فل کارٹ+ٹاپ سرچ 50% تفصیلی لسٹ، `fullscreen` فل کارٹ+ٹاپ سرچ پوری اسکرین فوٹو-کارڈ گرڈ؛ choice فوری لاگو + Save کے بعد persist (reopen پر بھی)؛ غیر مالک save dictionary میں key owner-gate؛ corrupt/missing⇒side؛ migration 042؛ cart rebuild نہیں — in-flight bill محفوظ؛ پرافٹ میتھڈ/ڈسکاؤنٹ/کارٹ کالم reorder/رسید·PDF **برقرار**؛ ہر لے آؤٹ میں photo/نام/Generic/strength/pack/موجودہ اسٹاک (ReorderLevel پر WarningBrush)/ریٹ/فارمولا/کارٹ؛ check_repo **157/157** (1 additive pin)؛ کوئی نیا C# assertion نہیں — **متوقع کل 4383 برقرار**؛ **Windows CI رن 46805982782 سبز** (`26c3081`)؛ **عملی قبولیت کھلی**۔ [رپورٹ](docs/POS-SEARCH-LAYOUTS-URDU.md)۔
> **⏳ پوائنٹس ۴ و ۵ (PT-136 / D-130) — ۲ دسمبر ۲۰۲۶، v0.174.0 Hibiscus برقرار (کوئی نئی ریلیز نہیں):** مالک کے براہِ راست دو نمبر والے پوائنٹس؛کارٹ ڈائیلاگ کا باگ درست — Rate/Percent خانے میں ٹائپ کی گئی رقم Mode dropdown «normal» رہنے پر **خاموشی سے بے اثر** (`RatePaisa`/`DiscountPercent` صرف متعلقہ mode پر بھرتے تھے) — اب ٹائپ کرتے ہی mode خود `manual`/`discount`؛ Preview «Saved as: …» سطر؛ **کارٹ میں Qty کے بعد تین نئے کالمز** (Original/Discount/Final — فی سطر کل؛ نارمل لائنوں پر بل ڈسکاؤنٹ کا فی لائن حصہ)؛ counter-access loss پر «—»؛ کالمز دائیں-بائیں drag **برقرار**؛ پرافٹ میتھڈ/allowed-basis/below-cost رولز **برقرار**؛ رسید/PDF نہیں چھیڑی گئیں؛ `check_repo.py` 156/156؛ کوئی نیا C# assertion نہیں — **متوقع کل 4383 برقرار**؛ **Windows CI رن 46796505484 سبز** (`4862043`)؛ **عملی قبولیت کھلی**۔ [رپورٹ](docs/CART-ITEM-PRICING-COLUMNS-URDU.md)۔ حصہ ۷ قبولیت اب بھی کھلی۔

> **✅ حصہ ۱ — ۳۰ نومبر ۲۰۲۶ — وینڈوز تصدیق:** مالک کے «نیکسٹ» پر صرف حصہ ۱؛کوئی کوڈ/ورژن/گائیڈ تبدیلی نہیں۔ محفوظ تقابل `3ca46eb→a914549` = صرف دستاویزی فائلیں؛۹۴ فائل/سطر حوالے ۰ غلط؛۱۲ محفوظ/حساس فائلوں کے SHA-256 ریکارڈ؛compiler warnings مقامی محفوظ نقل میں ۱۴، تازہ رن کے ساتھ اتحاد ۱۶ (≈۱۶ اب بھی غائب)؛بندش راستے درج۔ اسی درخت پر اصل وینڈوز رن **46480810277** (جاب 142067302085،head `be00e72`):۰ خرابیاں/۳۲ انتباہات؛۴۲۹۳ کامیاب/۰ ناکام/۰ چھوڑے گئے (۱m۴۲s)؛۱۱/۱۱ WPF صفحہ ساز PASS؛کل ۳m۲۲s؛Repository checks کامیاب۔ [حصہ ۱ رپورٹ](docs/PORTION-1-SAFE-FOUNDATION-URDU.md)۔ ⏳ عملی قبولیت (row-click/دوسرا کاؤنٹر/اصل پرنٹر اورآلات) کھلی برقرار؛حصہ ۲ صرف مالک کے «نیکسٹ» پر۔


> **✅ حصہ۵ کے نئے براہِ راست راستوں کی خودکار تصدیق — نسخہ۰٫۱۶۶٫۰:** بارہ الگ ونڈوز/اے فور اعمال،منتخب شناختیں محفوظ،ڈائیلاگ کے بعد تازہ اجازت/ریڈر؛رپورٹ/ہسٹری میں لازمی بیرونی مدت+انتباہ۔ اصل ونڈوز رن۴۶۴۵۴۳۴۴۱۰۶: صفر خرابیاں/۳۲ انتباہات؛۴۲۹۳ کامیاب،صفر ناکام/چھوڑے گئے،۲ منٹ۱۵ سیکنڈ؛الگ۱۱جانچوں والا صفحہ ساز قدم کامیاب۔ ۱۴۱پائتھن/۱۵۶سورس جانچیں،۳۲نئی منفی تبدیلیاں مسترد۔ [اصل ثبوت،فہرست اورحدود](docs/WINDOWS-DIRECT-PRINT-PART5-CONTINUATION-URDU.md)۔ ⏳ اصل بٹن/پرنٹر/ڈرائیور کی عملی قبولیت باقی؛پرانے۳۱۵سروس/ٹیسٹ/SQL اور۲۰۲ڈیسک ٹاپ طریقے اصل؛تھرمل/مالی حساب محفوظ۔ اس قدم کے بعد رک گئے؛حصہ۶/مقدار/انسٹالرنہیں۔


> **⏳ حصہ ۵ کا محدود پہلا قدم — نسخہ ۰٫۱۶۵٫۰؛خودکار جانچ کامیاب:** موجودہ بل/کھاتے کے پیش نظارے میں ونڈوز/اے فور،اجتماعی اے فور کا حقیقی ڈرائیور راستہ،ڈائیلاگ کے بعد تازہ اجازت/دستاویز؛تھرمل اصل۔ حتمی اصل ونڈوز رن۴۶۴۴۹۸۳۲۲۰۷: صفر خرابیاں/۳۲ انتباہات؛۴۲۶۵ کامیاب،صفر ناکام/چھوڑے گئے،۱ منٹ۵۲ سیکنڈ؛الگ۱۱جانچوں والا اصل ونڈوز صفحہ ساز قدم بھی کامیاب۔ ۱۴۰ پائتھن/۱۵۵ سورس جانچیں کامیاب۔ [ثبوت اورکھلی حدود](docs/WINDOWS-PAGE-PRINT-PART5-URDU.md)۔ باقی براہِ راست صفحات اوراصل پرنٹر قبولیت ابھی کھلے؛پورا حصہ۵مکمل نہیں،حصہ۶/انسٹالرشروعنہیں۔ اس محدود قدم کے بعد رک گئے۔


> **✅ حصہ ۴ کی خودکار تصدیق — نسخہ ۰٫۱۶۴٫۰:** کھلی ہسٹری میں موجودہ اجازت/سیشن کے مطابق لاگت،منافع اور مجموعوں کا کیش صاف؛کالم کی بائنڈنگ درست۔ اصل حتمی ونڈوز رن۴۶۴۰۸۶۶۷۰۰۷: صفر خرابیاں/۳۴ انتباہات؛۴۲۴۲ کامیاب،صفر ناکام/چھوڑے گئے،۲ منٹ۲۰ سیکنڈ۔ ۱۳۹ پائتھن،۱۵۴ سورس جانچیں؛۲۷ نئی منفی تبدیلیاں مسترد۔ [اصل لاگ،ابتدائی فکسچر ناکامی اورحدود](docs/PRODUCT-HISTORY-LIVE-MASK-PART4-URDU.md)۔ ⏳ اصل ونڈوز/دوسرے کاؤنٹر کی دستی قبولیت باقی؛دوسرے کاؤنٹر کی جانچ ایک سیکنڈ کے وقفے سے،صفر تاخیر کی ضمانت نہیں۔ پہلے تین حصے،اصل مالی حساب،گائیڈ اورانسٹالر محفوظ؛اس حصے کے بعد رک گئے۔


> **✅ PT-123 — حصہ۳ کی خودکار تصدیق، v0.163.0 Hoya:** بیرونی ڈیٹا الگ،profit/lifetime fields نہیں؛پہلے کا بقایا صرف عدد،منتخب مدت کی مکمل انٹریز/اشیا اورالگ مجموعے،بعد سےآج تک صرف خالص تبدیلی کا عدد۔ ہرaccount/report/historyoutputپر مدت+وارننگ؛singlebillاصل،مدت نہیں۔ اصل Windows run46404867029: صفرخرابیاں/۳۴انتباہات،۴۲۰۳کامیاب/صفرناکام/صفرچھوڑے گئے،۱منٹ۴۱سیکنڈ؛نئے۴۴casesشامل۔ ۱۳۸Python اور۱۵۳staticجانچیں کامیاب۔ [اصل لاگ،ابتدائیcompilerدرستگی اورحدود](docs/EXTERNAL-DOCUMENTS-PART3-URDU.md)۔ ⏳ اصلWindowsUI/پرنٹرعملیقبولیت الگ باقی۔ پہلےدوحصےاورتمامپرانےtests/services/SQL/گائیڈاصل۔ فوری کھلیhistorymaskingاگلاالگکام؛اسحصےکےبعدرکگئے۔


> **✅ PT-122 — صرف حصہ۲ کی خودکار تصدیق:** v0.162.0 Peperomia،منفرد پی ڈی ایف نام،exclusive عارضی فائل اورمکمل بند ہونے کے بعد no-replace حتمی نام۔ اصل Windows run46383370656: صفرخرابیاں/۳۴انتباہات؛۴۱۵۹کامیاب/صفرناکام/صفرچھوڑے گئے،۱منٹ۴۷سیکنڈ۔ ۱۳۶Python جانچیں اور۱۵۲static checks کامیاب۔ [نفاذ،لاگ اورحدود](docs/PDF-UNIQUE-EXPORT-PART2-URDU.md)۔ پہلاcartحصہ قبول،بالکل اصل؛حصہ۳شروعنہیں کیا۔ باہرprofit/lifetime خریداری نہیں،singlebillپرمدت نہیں،کھاتےپرہربارمدت+warning؛مقدارکاقدم۱اورtypeddecimal کی تازہ ہدایات رپورٹ میں درج،ابھینافذ نہیں۔ اس حصے کے بعد رک گئے؛اگلاحصہ خودسےشروعنہ کریں۔


> **⏳ PT-121 — مالک کے دس فیصلوں کا مشترک منصوبہ؛صرف پہلا محدود حصہ:** v0.161.0 Fittonia میں Remove صرف منتخب cart row ہٹاتا ہے؛null/stale/busy/current-access پر انکار،اصل quote اورتمام185 C# testfiles/4131cases/39SQL/81services محفوظ۔ [رائے،ترتیب،باقی سوال اورجانچ](docs/TEN-DECISIONS-PLAN-AND-CART-REMOVE-URDU.md)۔ Guide content/design اصل؛نیا Next/Previous/right-click صرف آئندہ محدود اجازت،ابھی نہیں بنایا۔ ✅ نئی Windows run46375735074 کامیاب:0errors/34warnings،4131PASS/0FAIL/0SKIP؛135Python checks کامیاب۔ ⏳ اصل WPF row-click قبولیت الگ باقی۔ اس حصےکےبعدرکیں،باقیحصےخودسےشروعنہکریں۔


> **✅ PT-120 — نئی اصل Windows Release build/tests کامیاب:** 0 errors/34 warnings؛4131 PASS/0 FAIL/0 SKIP،2m17s؛run46370028069۔ مالک کی گائیڈ قبولیت برقرار؛134 Python scripts بھی کامیاب۔ [نتیجہ،باقی جامع کام اور403 کی وضاحت](docs/COMPLETION-AND-403-CLARIFICATION-URDU.md)۔ Settings endpoint کا403 workflow چلانے کی رکاوٹ نہیں؛⏳ پوری ایپ کی آخری تکمیل/عملی قبولیت اورinstaller ابھی باقی۔


> **✅ PT-119 — مالک نے گائیڈ مکمل آزما کر منظور کر دی؛ مزید گائیڈ تبدیلی نہیں چاہیے۔** v0.160.1 کے 4131/4131 Windows tests بھی PASS ہیں۔ [قبولیت اور ٹیسٹ انسٹالر کی حیثیت](docs/GUIDE-ACCEPTED-INSTALLER-READINESS-URDU.md)۔ ⏳ یہاں Windows/.NET/Inno دستیاب نہیں اور کوئی فعال build workflow نہیں؛ Setup.exe نہیں بنی۔ باقی ایپ کی جانچ اور production launch الگ ہیں۔ صرف documentation بدلی ہے۔


> **✅ PT-118 — مالک کا اصل Windows v0.160.1 Calathea:4131 PASS/0 FAIL/0 SKIP/4131،7m35s؛ALL GREEN۔** [اصل نتیجہ اور باقی حدود](docs/GUIDE-CALATHEA-WINDOWS-VERIFIED-URDU.md)؛چھ پرانی GuidePreference failures اب اس suite میں باقی نہیں،4131 کو UNRUN نہ کہیں۔ ⏳ نئی Desktop/UI theme-switch crash/DPI قبولیت،34 سابق warnings اور binding review الگ باقی؛یہ پورے app/installer کی منظوری نہیں۔ صرف docs؛code/tests/version اصل،نیا feature یاportion6/installer نہیں۔


> **⏳ PT-117 — اصل Windows v0.160.0:4125PASS/6FAIL/4131،7m30s؛Core/Tests/Desktop build کامیاب،34 warnings/0 errors:** چھ failures صرفGuidePreferenceTests،الگ اصلtheme-switch frozen-brush crash؛v0.160.1 Calathea میںIsValid پرJsonIgnore،Read میںexplicit InvalidDataException catch اورguide-local brush replacement/live DynamicResource consumers۔ [وجہ،اصل نتیجہ،محدود اصلاح،rerun](docs/GUIDE-PREFERENCES-WINDOWS-FIX-URDU.md)؛تمام185 testfiles/4131cases/39SQL/81 business services/layout اصل۔ نیاWindows rerun UNRUN،warnings/UI-DPI قبولیت باقی؛نہ نئےfeatures/portion6/installer۔


> **⏳ PT-116 — v0.160.0 Maranta، منظور شدہ guide حصہ2:** «next» پر clickable measured path/دو قطاریں+مزید راستہ،بائیں overlay/pin،article title+outline اسی scroll میں،صرف guide کی PC-local per-login پسند (columns/text/theme/reset)۔ [نفاذ،identity کی حد،Windows قبولیت](docs/GUIDE-APPROVED-PART2-URDU.md)؛183 پرانے testfiles/39SQL/81 business services/اصل guide محفوظ،32 additive public cases،4131 متوقع UNRUN۔ Window1020×740 اصل؛260/sidebar اورheader/DPI fit ابھی Windows پر ناپنا باقی۔ دونوں code حصوں کے بعد رکے؛نہ portion6/durable identity/installer،نہ نیا runtimePASS۔


> **⏳ PT-115 — v0.159.0 Myosotis، منظور شدہ guide حصہ1:** تازہ اجازت کے مطابق صرف compact LTR toolbar، الگ X/label–gap–Home–Back اور بائیں`>>`؛چھ bilingual icon cards،actual desired-width columns/max2 pinned۔ [نفاذ،عبوری فرق،Windows قبولیت](docs/GUIDE-APPROVED-PART1-URDU.md)؛182 پرانے testfiles/39SQL/guide/business source اصل،20 additive public cases،4099 متوقع UNRUN۔ Windows/WPF/DPI measurements باقی؛حصہ2 (clickable path/left sidebar/article/preferences) شروع نہیں،منظوری پر رکے۔ پچھلاWindows4038PASS/21FAIL تاریخی نتیجہ برقرار،نیاPASSنہیں۔


> **⏳ PT-114 — v0.158.4 Lunaria،Startup recovery source blocker:** «next» پر receipt verification میںReadسےRequireEditکےwrite-Txguardکاتضادملا؛صرفMatchesStartupRecoveryمیںTx،generalguard/اصلreceipt/DB-firstmanual+audit/Windowsbest-effort/replaypolicyاصل۔ [وجہ/محدودثبوت/باقی](docs/STARTUP-RECOVERY-TRANSACTION-URDU.md)؛پرانیغلطstaticReadexpectationدرست،نہbypass۔ تمام182C#testfiles/39SQL/StartupService/Database/Desktopاصل،4079casesبرقرارUNRUN۔ اصلWindowsv0.158.1نتیجہ4038PASS/21FAIL/4059ہی؛نئےfixسے20Startupfailuresحلشدہنہیںکہے،Windowsrerun/fullerrorsدرکار۔ Guidegridروکا،نہ6/installer۔

> **⏳ PT-113 — اصل Windows v0.158.1 Primula:4038PASS/21FAIL/0skip/4059،7m50s:** یہنیاactualنتیجہہے،نہfullgreen؛commit/SDK/Desktopproofنہیں۔ GuideاگلاgridقدمروککرصرفProvisionalMoneytestکیgappedfixtureدرست:001–023پھر024–039،اصل4INSERTs/مالیassertionsبرقرار؛productionSQL/runner/startup/guideاصل۔ [وجہ/ثبوت/باقی](docs/PROVISIONAL-MIGRATION-FIXTURE-URDU.md)؛نیاv0.158.3Nerine/4079casesبرقرار،WindowsrerunUNRUN۔ StartupRecovery19+StartupClose1ابھیکھلے؛اگلےboundedreviewکیلئےاصلErrorMessage/stackیاfulltest.logدرکار،نہاندازےسےpolicyfix،نہ6/installer۔

> **⏳ PT-112 / D-123 — v0.158.2 Scilla،guide Step3:** «next» پر sidebar ہر نئی view میں بند،arrow سے zero-reservation overlay،Pin سے260+16 جگہ؛کم width/height پر temporary overlay،جگہ واپس تو Pin بحال،Unpin overlay۔ Search/tree state اصل؛Step1/2 برقرار۔ Shell کی صرف guide-entry focus call بدلی تاکہ hidden search sidebar نہ کھولے؛Docs Loaded بھی visible entry۔ [نفاذ/ثبوت/Windows باقی](docs/GUIDE-REDESIGN-STEP3-URDU.md)؛20 نئے public tests،4079 متوقع **UNRUN**،181 پرانے testfiles/39 migrations/guide content اصل۔ Measured Auto/2/3 grid/preferences/themes/search/resume بعد کےsteps؛نہ WPF/runtime PASS،نہ پرانےfailuresحل،نہ6/installer۔

> **⏳ PT-111 / D-123 — v0.158.1 Primula،guide Step2:** «next» پر چھ homecards برقرار،الگ compact direct-child directory اور مکمل article کے اوپر clickable heading outline سورس میں؛heading jump نیا Back درجہ نہیں۔ Directory کے تمام authored blocks/tables «اس حصے کی مکمل رہنمائی» سے دستیاب،ایک main scroll؛Step1 Back/Esc/directClose/breadcrumb برقرار۔ [نفاذ/جانچ/Windows باقی](docs/GUIDE-REDESIGN-STEP2-URDU.md)؛14 نئے public tests،4059 متوقع **UNRUN**،180 پرانے testfiles/39 migrations/guide content اصل۔ Sidebar overlay/pin،measured grid،preferences/themes/search/resume بعد کے steps؛نہ full WPF/Windows PASS،نہ پرانے failures حل،نہ6/installer۔

> **⏳ PT-110 / D-123 — v0.158.0 Freesia،guide Step1:** مالکنےپورانقشہاورقدم وارcodeمنظورکیا؛ابصرفstructuralBack/Esc،homeسےclose،بڑاگولdirectCloseاورdisplay-onlybreadcrumbسورس میں؛thirdHomebuttonنہیں۔ [حتمیفیصلے/نفاذ/باقی](docs/GUIDE-REDESIGN-STEP1-URDU.md)؛12نئےpublictests،4045متوقع،نیاWindows/WPFUNRUN۔ تمام179پرانےtestfiles/39migrationsاصل۔ چھبڑےحصے،scrollکمکرنا،فیloginlocalpreferencesاورباقیhybrid/overlay/pin/grid/theme/search/resumeآئندہقدموںمیں؛ابھیمکملنہیں۔ نئیصریحguideاجازتپچھلےProvisionalMoneyاگلےکامکیترجیحبدلتیہے،ناکامیاںحلنہیںہوئیں؛6/installerنہیں۔


> **⏳ PT-109 — v0.157.4 Nigella:** صرفCatalogmigrationtestکیgappedlegacyfixtureدرست:001–025پھر026–039؛پہلے031–039بھیچلنےسے039کوunitsنہیںملتاتھا۔ [اصلوجہ/محدودثبوت/حدود](docs/CATALOG-MIGRATION-FIXTURE-URDU.md)؛اصلcompany/link/unitassertionsبرقرار،exactledger/idempotency/integrityاضافی؛39productionmigrations/servicesاصل،4033casesبرقرار۔ Ownerv157.1اصل4009PASS/24FAIL؛نیاWindowsrerunباقی۔ اگلیاجازتپرفقطProvisionalMoneymigrationfailure؛Startup19+Close1کھلے،6/installerنہیں۔


> **⏳ PT-108 — v0.157.3 Ixia:** صرف GuideLibrary opening test کی staleR3expectation کوreviewedR7کیا؛چھroots/date/samplecontentبرقراراورexactIDs/orderاضافی۔ مرکزیguide/nativeJSON/offlinebookاورservice/migrationsاصل؛4033casesبرقرار۔ [اصلثبوت/محدودجانچ/باقی](docs/GUIDE-R7-TEST-EXPECTATION-URDU.md)؛v157.1مالکنتیجہ4009PASS/24FAILہے،v157.2/v157.3Windowsrerunباقی۔ اگلیاجازتپرفقطCatalogmigrationmissingunitsfailure؛Startup19+Close1اورProvisionalmigrationبھیکھلے،6/installerنہیں۔


> **⏳ PT-107 — اصل Windows v0.157.1 نتیجہ:** Core/Tests build ہوئی؛**4009 PASS/24 FAIL/0 SKIP/4033 total،7m37s**،نہUNRUNنہfullgreen۔ v0.157.2 Salvia میں صرف پہلے CustomDefinition Move test کی early revoked-session expectation درست،owner-denial/state/receipt assertions برقرار اور revoked replay coverage اضافی؛service/policy/migrations اصل۔ [اصل24failures/محدوداصلاح/حدود](docs/WINDOWS-V1571-TEST-FAILURES-URDU.md)؛نیاWindowsrerunباقی۔ اگلی اجازت پر صرف GuideLibrary R3/R7 failure؛Startup19+Close1 اورmigration2 کھلے،6/installerنہیں۔


> **⏳ PT-106 — v0.157.1 Lobelia source patch:** مالککااصلv0.157.0Windowsbuild **FAIL:1CS7036/3Corewarnings/30.07s**؛CaptureCountEditکیReadSheetcallمیںلازمیتیسراargumentغائب،ابexplicit`false`۔ [اصلثبوت/اصلاح/حدود](docs/WINDOWS-V1570-BUILD-FAILURE-URDU.md)؛پچھلاsourceauditcompilerنہیںتھااورarityغلطیچھوٹگئی۔ تمام179C#testfiles/4033cases/39migrationsاصل؛148staticاور7نئیin-memorymutationsصرفمحدودثبوت،نیاWindowsbuild/testsUNRUN۔ 3دکھائیwarningsحلنہیںہوئیں؛3418PASSتاریخیثابت،6/installerنہیں۔ اگلاقدمv0.157.1کااصلrerun،نہنیاpolicyسوال۔

> **⏳ PT-105 — StockTake source audit،runtime closure نہیں:** ✅22 public routes/6 observed writers/12 Desktop call-sites کی inventory،37 محدود source assertions؛کوئی نیا bounded-source blocker نہیں ملا۔ [مجموعی audit/باقی](docs/STOCKTAKE-SOURCE-CLOSURE-AUDIT-URDU.md)؛[Windows acceptance checklist](docs/STOCKTAKE-WINDOWS-ACCEPTANCE-URDU.md)۔ v0.157.0/4033 C#/Windows-WPF-printer UNRUN؛9 StockTake files کے305 cases اسیsuiteکاحصہ،PASSنہیں۔ Code/tests/39 migrations/version/guide اصل؛3418 PASS تاریخی ثابت۔ اگلاblocker مالککےcurrentWindowslogs،نہنیاMCQ/جعلیsourcefix؛D-120/A/D-121/A/D-122/Aبرقرار،باقی1تا5کھلے،6/installerنہیں۔

> **⏳ PT-104 — v0.157.0 Cosmos:** StockTake print auth/cost/sheet کی ایک read snapshot،verified-empty-only hint اور pinned local Print read guard سورس میں؛input/stock posting guard اصل۔ ✅147 static،38 نئی lexical mutations/24 نئے Python SQL plans محدود؛⏳26 نئے public C# cases/4033 suite/Windows-WPF-printer UNRUN،3418 PASS تاریخی ثابت۔ [نفاذ/ثبوت/حدود](docs/STOCKTAKE-PRINT-READ-OUTCOME-URDU.md)؛D-120/A،D-121/A،D-122/A اور39 migrations برقرار۔ اگلی اجازت پر صرف StockTake source closure audit/Windows checklist reconciliation،نیاpolicyسوالیا6/installerنہیں۔ نیچے PT-103 کے unimplemented خلا اب تاریخی review ہیں۔

> **⏳ PT-103 — صرف read/print/reset جائزہ:** checked Desktop failure کو verified empty نہیں بناتا،مگر print auth/cost/data کی shared snapshot اور پہلی read failure کے empty hint میں خلا باقی۔ ✅14 current SQL probes +2 الگ DESIGN-ONLY snapshot controls؛[اصل حد/ثبوت/اگلا محدود منصوبہ](docs/STOCKTAKE-READ-PRINT-RESET-REVIEW-URDU.md)۔ Code/tests/39 migrations/version اصل،v0.156.0/4007 C#/Windows UNRUN،3418 PASS تاریخی ثابت۔ اگلی اجازت پر صرف print-snapshot/verified-empty-hint/local-read-guard اصلاح؛D-120/A،D-121/A،D-122/A برقرار،نیاD-123سوالیا6/installerنہیں۔

> **⏳ PT-102 — v0.156.0 Zinnia / D-122-A:** مالک نے A منتخب کیا؛ہر counted ordinary/Found دوا کے لیے current active/stored scope کی whole-set Apply preflight،zero شامل،uncounted/history/math اصل۔ ✅146 static،23 نئی lexical mutations اور166 نئے Python plans صرف محدود ثبوت؛⏳36 نئے public C# cases/4007 suite/Windows UNRUN،3418 PASS تاریخی ثابت۔ [نفاذ/فیصلہ/ثبوت/باقی](docs/STOCKTAKE-SCOPE-APPLY-OUTCOME-URDU.md)؛D-120/A،D-121/A،39 migrations برقرار؛اگلی اجازت پر باقی StockTake sheet/history read/refusal-reset review،6/installer نہیں۔ نیچے PT-101 کا جوابباقی اور اسguardکاunimplemented ہونا اب تاریخی ہے۔

> **⏳ PT-101 — صرف scope/active lifecycle جائزہ:** ✅96محدودcurrentSQLplans؛room/categoryبدلنےسےoldApplytokenنہیںبدلتا،productinactiveپرoldtokenرکتامگرفریشreviewکےبعدApplyممکن۔ [اصلحد/ثبوت/ایکA-Bسوال](docs/STOCKTAKE-SCOPE-ACTIVE-LIFECYCLE-REVIEW-URDU.md)؛D-122ابھیمنتخبنہیں،Aکیcurrentcountedmembershipشرطصرفتجویز۔ Code/version/tests/39migrationsاصل؛v0.155.0/3971C#/WindowsUNRUN،3418PASSتاریخیثابت۔ اگلاعملجواباورنئیاجازتکےبعد؛D-120/AاورD-121/Aبرقرار،6/installerنہیں۔

> **⏳ PT-100 — v0.155.0 Aster:** savedcountedFoundکیany-batch(inactive/zeroبھی)preflight،اصلD-120کےبعداورپہلیpostingwriteسےپہلےsharedApplyمیں؛zeroشامل،uncounted/history/مالیحساباصل۔ ✅145static،19نئیlexicalmutations/56نئےPythonplansمحدود؛⏳28نئےC#cases/3971suite/WindowsWPFUNRUN،3418PASSتاریخیثابت۔ [نفاذ/ثبوت/حدود](docs/STOCKTAKE-FOUND-APPLY-PREFLIGHT-OUTCOME-URDU.md)۔ D-120/A/D-121/A/39migrationsبرقرار؛اگلیاجازتپرscope/active-lifecyclereview،باقی1تا5کھلے،نیاD-122یا6/installerنہیں۔ نیچےPT-99کاunimplementedguardابصرفتاریخیجائزہہے۔

> **⏳ PT-99 — صرف پرانیFound/legacyApplyکاجائزہ:** ✅40محدودcurrent/historical-rowSQLplansاور8الگDESIGNONLYcontrols؛oldinvalidFoundrowکافریشreview/stockguardاسکیeligibilityثابتنہیںکرتا،10+GINTI12=22خطرہباقی۔ [ثبوت/اگلامحدودpreflightمنصوبہ](docs/STOCKTAKE-LEGACY-FOUND-APPLY-REVIEW-URDU.md)۔ Code/tests/39migrations/versionاصل؛v0.154.0/3943C#/WindowsUNRUN،3418PASSتاریخیثابت۔ اگلیاجازتپرcountedFoundکیno-batchwhole-setApplypreflight؛D-120/A/D-121/A/uncountedcontractبرقرار،scope/active-lifecycleالگباقی،نیاD-122یاMCQنہیں؛6/installerنہیں۔

> **⏳ PT-98 — v0.154.0 Dahlia / D-121-A:** مالک نےAمنتخبکیا؛نئیFoundrowsکیلئےsharedno-batch(inactive/zeroبھیمنع)/storedscope/any-sheetpredicate،currentwrite-Txrecheck،checkedsearchfailure≠emptyاورguardedDesktoplistسورس میں۔ ✅144static،40نئیlexicalmutations/68نئےPythonplansصرفمحدودثبوت؛⏳38نئےC#cases/3943suite/WindowsWPFUNRUN،مالککا3418PASSثابت۔ [تفصیل/گزشتہتینcheckpoints/باقی](docs/STOCKTAKE-FOUND-ELIGIBILITY-OUTCOME-URDU.md)۔ D-120/A/39migrations/مالیحساباصل؛پرانیغلط-eligibleFoundrowsخوددرستنہیںہوئیں،اگلیاجازتپرانکیlegacyApplyreview؛باقی1تا5کھلے،6/installerنہیں۔ نیچےPT-97کاجوابباقیابصرفتاریخیہے۔

> **⏳ PT-97 — صرف Found eligibility/legacy جائزہ:** ✅36 محدود extracted-SQL plans؛fresh search سے پہلے آئی batch بھی Found/GINTI بن سکتی ہے،scope اور picker fail-empty کی حدود درج۔ یہ fix یا C#/WPF PASS نہیں۔ [جائزہ،ثبوت اور ایک A/B سوال](docs/STOCKTAKE-FOUND-ELIGIBILITY-REVIEW-URDU.md)؛inactive batch history کے لیے A بالکل no-batch (تجویز)،B no-active-batch؛جواب باقی،D-121 منتخب نہیں۔ Code/tests/39 migrations/version اصل،v0.153.0/3905 UNRUN؛مالک کا3418PASS ثابت۔ اگلا حصہ صرف جواب اور نئی اجازت کے بعد bounded eligibility/read اصلاح؛D-120/A برقرار،باقی1تا5/Windows کھلے،6/installer نہیں۔ نیچے پرانے checkpoints تاریخی ہیں۔

> **⏳ PT-96 — v0.153.0 Clematis:** Apply کا الگ displayed-sheet/unit CAS،اسی Tx کی exact stored receipt،coherent review اور آخری callback تک retained Desktop guard سورس میں؛✅143 static،60 نئی lexical mutations/82 نئے Python plans صرف محدود ثبوت۔ ⏳47 نئے public C# cases/3905 suite اور Windows/WPF UNRUN؛مالک کا3418PASS ثابت۔ [تفصیل/باقی حد](docs/STOCKTAKE-APPLY-INTENT-OUTCOME-URDU.md)۔ D-120/A/39 migrations/مالی حساب اصل؛Found eligibility/legacy اور باقی Settings/guideUI/1تا5 کھلے،6/installer نہیں۔ نیچے PT-95 صرف تاریخی جائزہ ہے۔


> **⏳ PT-95 — صرف Apply/read-reset کا جائزہ:** دوسری نئی Count/Clear/found row کے بعد Apply میں دیکھی ہوئی sheet کا compare نہیں؛partial review اور آخری status سے پہلے guard کھلنے کی حد بھی درج۔ ✅30 محدود Python SQL plans؛یہ fix یا C#/WPF execution نہیں۔ [خطرات/اگلا محدود منصوبہ](docs/STOCKTAKE-APPLY-INTENT-REVIEW-URDU.md)۔ v0.152.0/3858 suite UNRUN برقرار،code/tests/39 migrations اصل؛مالک کا3418PASS ثابت۔ اگلی اجازت پر bounded Apply intent/receipt اور متعلقہ read/reset اصلاح؛D-120/A برقرار،باقی1تا5 کھلے،6/installer نہیں۔


> **⏳ PT-94 — v0.152.0 Periwinkle:** Open/AddFound/Cancel کے current writer checks،observed outcome،session/found CAS اور exact defensive receipt/shared Desktop guard سورس میں؛✅142 static،63 نئی lexical mutations اور44 نئے Python SQL plans صرف محدود ثبوت۔ ⏳40 نئے public C# cases/3858 suite اور Windows/WPF UNRUN؛مالک کا3418PASS ثابت۔ [تفصیل/تین checkpoints/باقی](docs/STOCKTAKE-SESSION-MUTATION-OUTCOME-URDU.md)۔ D-120/A/39 migrations برقرار؛Apply displayed intent،broader read/reset،باقی Settings/guideUI کھلے،6/installer نہیں۔ نیچے PT-93 صرف تاریخی جائزہ ہے۔


> **⏳ PT-93 — صرف Open/AddFound/Cancel کا جائزہ:** اپنے observed outcomes/UI guard،returned session/line کے بجائے عمومی reload اور Cancel کے displayed-count intent میں خلا درج؛16 محدود Python SQL plans،اصلاح یا C# execution نہیں۔ [خطرات/اگلا محدود منصوبہ](docs/STOCKTAKE-SESSION-MUTATORS-REVIEW-URDU.md)۔ Code/tests/migrations/version/runners اصل؛v0.151.0/3818 suite UNRUN،مالک کا3418PASS ثابت۔ اگلی اجازت پر ان تین راستوں کی bounded implementation؛باقی StockTake/1تا5/Windows کھلے،6/installer نہیں۔


> **⏳ PT-92 — v0.151.0 Campanula:** Count/Clear کے loaded row/pack/unit revisions،write-Tx current authorization/CAS،observed outcome/exact receipt اور Desktop pinned-input/shared guard سورس میں؛73 نئی lexical mutations/44 نئے Python plans محدود ثبوت۔ ⏳40 نئے C# cases/3818 suite/Windows UNRUN؛مالک کا3418PASS ثابت۔ [تفصیل/تین checkpoints/باقی](docs/STOCKTAKE-COUNT-EDIT-OUTCOME-URDU.md)۔ Legacy sessions-disabled unversioned API اور باقی StockTake/Settings/guideUI کھلے؛D-120/A برقرار،6/installer نہیں۔ نیچے PT-91 کا صرف review والا نوٹ تاریخی ہے۔


> **⏳ PT-91 — صرف Count/Clear کا جائزہ:** پرانی اسکرین سے نئی گنتی یا note مٹنے،pack بدلنے اور timestamp اکیلا کافی نہ ہونے کی 12 محدود synthetic SQL مثالیں/controls؛یہ اصلاح یا C# نتیجہ نہیں۔ [جائزہ اور اگلا محدود منصوبہ](docs/STOCKTAKE-COUNT-CLEAR-REVIEW-URDU.md)۔ ایپ v0.150.0/3778 suite UNRUN برقرار؛مالک کا3418PASS ثابت۔ اس حصے میں code/tests/migrations/version/runners نہیں بدلے؛اگلی اجازت پر checked Count/Clear،باقی StockTake/1تا5/Windows کھلے،6/installer نہیں۔


> **⏳ موجودہ5 — v0.150.0 Hyacinth/D-120-A:** مالکنےAمنتخبکیا؛متعلقہcountedstockبدلےتوپوراApplyقبلstockwriteروک،پرانیsheetمحفوظ/cancel/new/recount۔ migration038کیstockrevisionevidenceاورOpen/AddFoundbaseline؛legacyunknownبھیrefuse،Count/Refreshسےrebaseنہیں۔ ✅140static/47source-negative scripts/41نئیlexicalmutations/44نئےPythonplansمحدود؛⏳30نئےC#cases/3778suite/WindowsproviderWPFباقی،مالککا3418PASSثابت۔ [PT-90/حدود](docs/STOCKTAKE-STOCK-GUARD-URDU.md)؛staleCount/Clear/باقیStockTakeاورSettingsruntime/guideUIکھلے،6/durableoperationidentity/installerنہیں۔ نیچےPT-89کاجوابباقی/historicalcountsاباسفیصلےسےمتروکہیں۔


> **⏳ PT-89 — StockTake جائزہ، اصلاح ابھی نہیں:** موجودہbuildv0.149.0/3748suiteبرقرار؛productioncode/tests/versionنہیںبدلے۔ StaleCount/ClearاوربعدکیstockchangeکےساتھApplyکےfrozenmovementفرقکی8syntheticSQLreproductionsملیں،یہfixیاC#PASSنہیں۔ [خطرہ،SettingsکیباقیحداورA/Bسوال](docs/STOCKTAKE-CONCURRENCY-SCOPE-URDU.md)؛مالککاجوابباقی،کوئیD-120فرضنہیں۔ 3418PASSپچھلاثابتنتیجہ؛Windows/guideUI/باقی1تا5کھلے،6/installerنہیں۔


> **⏳ موجودہ5.1 — v0.149.0 Gentian:** sessionکےcurrentsharedmarkers،startupstamps+previousauditایکtransaction،heartbeat/exitکےatomicstampsاورcheckedنتائج؛unknownپرlocalpause،login/shellمیںstickywarning۔ ✅139static/46source-negative scripts/66نئیlexicalmutations/34PythonSQLplansصرفمحدودثبوت؛⏳31نئےC#cases/3748suiteاوراصلWindows/provider/WPFباقی۔ مالککا3418PASSثابت۔ [PT-88/حدود](docs/SESSION-TELEMETRY-OUTCOME-URDU.md)؛یہkill/PC/userproofیاexactly-onceنہیں،StartupC/FocusAبرقرار؛StockTake/guideUIاور1تا5کیباقیتصدیقکھلی،6/installerنہیں۔ نیچےپرانےcountsتاریخیہیں۔


> **⏳ موجودہ5.1 — v0.148.0 Harebell:** مالککاD-119/Cفیصلہ:startupmodeکیcurrentreadخرابہوتوعارضیmanual+warning،محفوظmode/الگFocusGuardنہیںبدلتے؛loginownedkioskواپس،currentclose/verifiedShift۔ CompatibilitySetModeمیںcheckeddispatch/exactDBreceipt/retainedguard؛legacybridgeمیںno-guessed-restore،partialWindowsنتیجہاورDB-onlyno-changewording۔ ✅138static/45source-negative scripts/65نئیlexicalmutationsمحدود؛⏳47نئےC#cases/3717suiteاوراصلWindows/provider/WPFباقی۔ مالککا3418PASSثابت،pendingنہیں۔ [PT-87/حدود](docs/STARTUP-RUNTIME-COMPATIBILITY-URDU.md)؛legacyboolexactness/installer/telemetry/StockTake/guideUIعملیجانچکھلی،6شروعنہیں۔ نیچےپرانےcountsتاریخیہیں۔


> **⏳ موجودہ5.1 — v0.147.0 Cowslip:** Shift-recoveryمیںmanualmode+systemauditایکobservedDBtransaction؛exactpartialreceipt،ackقبلالگcheckedWindowscleanup،stuck/unknown/changed/legacyentryکیwarningsاورlocalretainedguard،Appپراصلنتیجہ۔ ✅137static/44source-negative scripts/50نئیlexicalmutations/8نئےPythonSQLplansمحدود؛⏳27نئےC#cases/3670suiteاوراصلWindows/provider/WPFباقی۔ مالککا3418PASSثابت،pendingنہیں۔ [PT-86/حدود](docs/STARTUP-RECOVERY-OUTCOME-URDU.md)؛compatibilitySetMode/runtimeStartup/telemetry/StockTake/guideUIعملیجانچکھلی،6/installerنہیں۔ نیچےپرانےcountsتاریخیہیں۔


> **⏳ موجودہ5.1 — v0.146.0 Meadowsweet:** مالککاD-118/Aفیصلہ:FocusGuardکیcurrentDBread؛خرابیپرآخریverifiedOn/Off،ابتدائیunknownپرOnاورvisiblewarning۔ Login/shellevents+تقریباً5schecks/cleanup،savedchromeکاeventقبلproperty/statuscallbacks،Shift/telemetryکیhonestlimits۔ ✅136static/43source-negative scripts/60نئیlexicalmutationsمحدود؛⏳31نئےC#cases/3643suiteاوراصلWindows/provider/nativeWPFباقی۔ مالککا3418PASSثابت،pendingنہیں۔ [PT-85/حدوداورگزشتہتینحصوںکیرپورٹ](docs/FOCUS-GUARD-READ-OUTCOME-URDU.md)؛legacyStartup/telemetry/StockTake/guideUIعملیجانچکھلی،6/installerنہیں۔ نیچےپرانےcountsتاریخیہیں۔


> **⏳ موجودہ5.1 — v0.145.0 Valerian:** MainSettingsSaveکاpersistentoutcomeguard،ack/returnedreceiptکےبعدcredential+confirmationconsumeقبلcallbacks؛pinnedstartup/focusintent،الگcommitsکیpartialSAVEDحیثیت،نامعلوم/ادھوریsequenceپرRefresh/Resetسےreplayنہیںاورstickyhint۔ ✅135static/42source-negative scripts/53نئیlexicalmutations،پرانے24PythonSettingsSQLplansمحدود؛⏳25نئےC#cases/3612suiteاوراصلWindows/provider/WPFباقی۔ مالککا3418PASSثابتہے،pendingنہیں۔ [PT-84/تفصیل](docs/MAIN-SETTINGS-SAVE-OUTCOME-URDU.md)؛FocusGuardکاتفصیلیreview/legacyStartup/StockTake/guideUIعملیجانچکھلی،6/installerنہیں۔ نیچےپرانےcountsتاریخیہیں۔


> **⏳ موجودہ5.1 — v0.144.0 Primrose:** Restoreoriginalwordsکاnonnullcheckedreset،32labelsکیloadedCAS/exactpartialreceipt؛دو-clickpinnedform،ackقبلrow/shellcallbacks،retainedguardاورstickyhint؛unknown/SAVEDhandofffailureپرmainSaveسےبھیreplayنہیں۔ ✅134static/41source-negative scripts/44نئیlexicalmutations،پرانے24PythonSettingsSQLplansمحدود؛⏳30نئےC#cases/3587suiteاوراصلWindows/provider/WPFباقی۔ مالککا3418PASSثابتہے،pendingنہیں۔ [PT-83/تفصیل](docs/APP-LABEL-RESET-OUTCOME-URDU.md)؛mainSettings/focus/legacyStartup/StockTake/guideUIعملیجانچکھلی،6/installerنہیں۔ نیچےپرانےcountsتاریخیہیں۔


> **⏳ موجودہ5.1 — v0.143.0 Tansy:** Settings startup کا الگcheckedراستہ؛rawcommand/kind/presenceکےimmutable snapshots،compare-before-write/readback،معلومDBrollbackپرconditionalrestore،unknownپرکوئیcompensationنہیں؛verifiedabsentmachineکےساتھہیfallback،Desktoppinnedintent/ack/retainedguard۔ ✅133static/40source-negative scripts/71نئیlexicalmutations محدود؛⏳41نئےC#cases/3557suiteاوراصلWindows/registry/provider/WPFباقی۔ مالککا3418PASSثابت ہے،pendingنہیں۔ [PT-82/تفصیل/گزشتہتینcheckpoints](docs/STARTUP-REGISTRY-OUTCOME-URDU.md)؛پراناSetMode/installer/recoveryراستہاورباقیSettings/StockTake/guideUIعملیجانچکھلے؛6/installerنہیں۔ نیچےپرانےcountsتاریخیہیں۔


> **⏳ موجودہ5.1 — v0.142.0 Vervain:** Counter کاautoPrint ابDB-loaded baseline/currentPOS+session/checkedSave اور exactreceiptکےبعدlocalchoice؛معلومno-commitپرپچھلاانتخاب،unknownپرautomaticoff/retainedguard؛صرفprintchoiceپڑھنےکاالگبٹن،کارٹ/مالیحساب/دستیReprintبرقرار۔ ✅132static/39source-negative scripts/41نئیlexicalmutations محدود؛⏳24نئےC#cases/3516suiteاوراصلWindows/provider/WPFباقی۔ مالککاv0.138.0کا3418PASSثابت ہے،pendingنہیں۔ [PT-81/ہوااورباقی](docs/COUNTER-AUTOPRINT-EDIT-URDU.md)؛startupregistryکےexactrestore/unknowncompensationمسائلصرفدرج،حلنہیں؛باقیSettings/StockTake/نئیguideUIعملیجانچکھلی،6/installerنہیں۔ نیچےپرانےcheckpointcountsتاریخیہیں۔


> **⏳ موجودہ5.1 — v0.141.0 Fritillary:** Move کا observed checked outcome،bounds سے پہلے current Owner/entity CAS،پوری list کی اصل renumbering اور exact receipt؛Add/Update/OnOff/Move کا ایک retained guard،ack کے بعد input/callbacks اور کامیابی پر نیا انتخاب۔ ✅131static،38source-negative scripts،47نئیlexical mutations اور56PythonSQLplans؛⏳39نئےC#cases/3492suite،اصلWindows/provider/WPF باقی۔ مالک کاv0.138.0کا3418PASS ثابت ہے،pending نہیں۔ [PT-80/ہوا اور باقی](docs/CUSTOM-DEFINITION-MOVE-OUTCOME-URDU.md)؛باقیSettings writers/startup registry/StockTake اورنئیguideUIکیعملیجانچکھلی ہیں؛6/installerنہیں۔ نیچےMoveباقی/countsپرانےcheckpointہیں۔


> **⏳ موجودہ5.1 — v0.140.0 Agrimony:** نیاCustomFieldAdd ابobservedTx،currentOwner/duplicate،اصلstoredrow+exactentityreceipt؛Add/Update/OnOffکاایکguard،ackپہلے،پھرinput/callbacks،کامیابیپرblankeditor۔ ✅130static/40نئیlexical/40PythonSQLplansمحدود؛⏳35نئےC#cases/3453suiteاوراصلWindows/WPFیہاںUNRUN۔ مالککاپچھلاv0.138.0کا3418PASS/0FAIL/0skipثابت ہے۔ [PT-79/کیاہوا/باقی](docs/CUSTOM-DEFINITION-ADD-OUTCOME-URDU.md)؛Moveاباگلاالگکام،باقی5.1/1تا5اورنئیguideUIکیعملیجانچباقی؛6/installerنہیں۔ نیچےپرانےAddباقی/countsاپنےcheckpointکیحیثیتہیں۔


> **⏳ موجودہ guide UI — v0.139.0 Anemone:** مالک کااصلv0.138.0Windows/.NET10Core+Tests **3418PASS/0FAIL/0skip،6m50s** ثابت ہے،pendingنہیں۔ مالک کیUIاصلاح پرپورےGuidelinesکارڈکاdouble-click،nestedcategorytree،اوپرذیلیcards،breadcrumbsاورنرمreaderstyling؛موادR3/96موضوعاتبرقرار۔ ✅129repo/3149guide/309navigation source/data checks؛⏳نئیDesktopbuild/WPFشکل،double-click/focusاورمالککیپسندکیعملیجانچباقی۔ [نتیجہ/تبدیلی/جانچ](docs/GUIDE-UI-HIERARCHY-URDU.md)۔3418suitecountبرقرار؛5.1Add/Moveاسحصےمیںنہیںبدلے،6/installerنہیں۔ نیچےUNRUNاورمحدودUIکےبیاناتپرانےcheckpointہیں۔


> **⏳ موجودہ گائیڈ R3 — v0.138.0 Speedwell:** مالک کی منظوری سے تمام96 موضوعات کا مواد چھ اصل حصوں میں؛مشترکہ authored JSON سے native data اورخودکفیل offline کتاب۔ ✅3149 static/data اور205offline-browser assertions؛⏳اصل Windows/WPF اور3418C#suite UNRUN،یہاںSDKنہیں۔ پچھلاv0.136.2کا3397PASS الگ ثابت نتیجہ ہے۔ [موجودہ مواد/حدود/جانچ](docs/GUIDE-R3-CONTENT-URDU.md)؛گائیڈکےبعد5.1CustomAdd/Moveکاreviewواپس،باقی1تا5/Windowsابھیبند نہیں؛6/installerنہیں۔ نیچےمحدودR2کیمنظوری/counts/sourceپرانےcheckpointہیں۔


> **⏳ موجودہ منظورشدہ محدود گائیڈ — v0.137.0 Amaranth:** مالک نےnative WPF(A) منتخب کیا؛چھ حصے،تین موجودہ مکمل نمونے،باقی مخصوص placeholders۔ Dashboard utility سطح اورRight-click Help/الگ owned modeless Docs؛نیاtab نہیں،.NET10 برقرار۔ ✅129repo static اور919guide static/data assertions،42browser prototype+12offline-book checks؛یہ WPF ثبوت نہیں۔ ⏳19نئےC#facts/3416suite اورنئیWindows/WPF جانچ باقی؛SDK یہاں نہیں۔ مالک کاپچھلاv0.136.2Windows3397PASS/0FAIL/0skip اورDebug0errors/30warnings ثابت الگ نتیجہ ہے،pending نہیں۔ [دائرہ/طریقہ/باقی](docs/NATIVE-GUIDE-INTEGRATION-URDU.md)۔ 5.1کےباقی کام/1تا5ابھیبند نہیں؛6/installer نہیں۔ نیچےپرانیحیثیتیںتاریخی ہیں۔


> **⏳ تازہ اصل ٹیسٹ نتیجہ/محدود اصلاح — v0.136.2 Campion:** مالک کاv0.136.1Windows/.NET10run:Core/TestsDebugcompile،3397total/3395PASS/2FAIL/0skip،5m59s۔ Native-requiredfixtureمیںجائزOwnerackwriterاورglobalclockبدلنےوالیTimecollectionکیnonparallelisolation؛اصل4000drawerassertion/SQL/constraint/3397casesبرقرار۔129static/13newlexical/8PythonSQLreferencecasesمحدود؛اصلنیاWindowsrerunباقی۔ [دونوںوجوہ/حدود](docs/WINDOWS-V1361-TEST-REPORT-URDU.md)۔ پچھلاCS0619compileblockerاسrunمیںحلثابت؛نہFull5.1نہWindows/WPFمکمل،6/installerنہیں۔ نیچےپرانےنتائجتاریخیہیں۔


> **⏳ تازہ build اصلاح — v0.136.1 Betony:** مالک کےv0.136.0WindowsrunمیںCoreاورDesktopDebugcompile؛TestsمیںCS0619،1error/30warnings،72.16s۔ RecordSaveOutcomeTestsکیthrowlambdaابexplicit synchronous Action؛72parentcases/3397suiteبرقرار۔ اصلنیاWindowsbuild/testsابھیباقی؛پرانےCS0411کیcompileرکاوٹاسrunمیںدوبارہنہیںآئی،warningsحلنہیںہوئیں۔ [وجہ/حدود](docs/WINDOWS-V1360-BUILD-FAILURE-URDU.md)۔ اگلاکامیہیrerun؛5.1باقی،6/installerنہیں۔ نیچےپرانےcheckpointاپنےوقتکےثبوتہیں۔


> **⏳ تازہ5.1 — v0.136.0 Comfrey:** CustomFieldOn/OffکاcheckedobservedTx،Owner/entityCASقبلno-op،exactdefensiveentityreceipt؛Update/OnOffکاوہیsharedpersistentguard،pinneddisplayedintent،ackقبلinputconsumption/callbacks،normalblankeditorشامل۔ [PT-78/حدود](docs/CUSTOM-DEFINITION-ACTIVE-OUTCOME-URDU.md)؛[پچھلاUpdate/PT-77](docs/CUSTOM-DEFINITION-UPDATE-OUTCOME-URDU.md)۔24نئےC#cases/3397suiteUNRUN؛128static/37نئیlexical/32PythonSQLplansمحدود،اصلWindows/provider/WPFنہیں۔ CustomAdd/Move،imperativeSettings/registry/StockTakeباقی؛v0.134.0اصلbuildFAIL/CS0411fixکاrerunاور3warningsابھیباقی؛1تا5بندہونےسےپہلے6/installerنہیں۔ نیچےپرانےcheckpointاعداد/pauseاپنےوقتکےتاریخیہیں۔

> **⏳ تازہ اصل build blocker — v0.134.1 Borage source fix:** مالک کےv0.134.0WindowsrunمیںCorecompileFAIL،1CS0411/3warnings،36.79s؛tests/appنہیںچلے۔ Product.UpdateکےobservedTxمیںexplicitobject?اورno-op/finalreturnnullکی3محدوداصلاحات؛[اصلثبوت/وجہ/حدود](docs/WINDOWS-V1340-BUILD-FAILURE-URDU.md)۔126static/3نئیlexicalregressionsمحدود؛3347C#suiteاوراصلWindowsrerunابھیباقی۔ CustomFieldimplementationpaused؛پہلےیہblocker،پھر1تا5باقی؛6/installerنہیں۔ نیچےv0.134.0/docs-onlyاورپرانےنتائجتاریخیہیں۔

> **⏳ D-117 — موجودہ مکمل حالت پہلے یہاں پڑھیں:** [ہوا/باقی کام،دیر اور عارضی اندازہ](docs/COMPLETE-STATUS-AND-DECISIONS-URDU.md)؛[تمام117 فیصلے + پانچ بنیادی اصول](docs/DECISION-REGISTER-INDEX-URDU.md)؛[اگلا CustomField Update جائزہ شروع](docs/CUSTOM-FIELD-NEXT-SCOPE-URDU.md)۔ Code v0.134.0/3347suiteUNRUN؛اس documentation turn میں production code نہیں بدلا۔ نیچے پرانے checkpoint کے نتائج اور “شروع نہیں” والے جملے اپنے وقت کے تاریخی ہیں،موجودہ منظوری/نتیجہ نہیں؛پہلے1تا5 بند،پھر6۔

## ✅ گفتگو اور حصوں کی تازہ ہدایت

ہر جواب/وضاحت/خلاصہ سادہ پاکستانی اردو۔ ایک وقت میں صرف ایک منظورشدہ حصہ؛ہر اگلے حصے سے پہلے نئی اجازت۔ ہر ٹاسک/حصے پر صرف3–4 لائنوں کا خلاصہ؛تفصیلی رپورٹ ہر3 مکمل حصوں کے بعد یا مالک کے مطالبے پر۔ [⏳ نیا14حصوں کا منصوبہ](docs/REMAINING-14-PORTIONS-URDU.md) پر عمل کریں؛پرانے3–6roundsاندازے اس منصوبے کی جگہ نہیں لیتے۔ ✅حصہ1کیCore/TestsDebugcompileتصدیقمالککےv0.120.1runسےملی۔ ⏳حصہ2کے22failurefixesکاWindowsrerunباقی؛بعدکےnextسےصرفحصہ3کیاجازتملی،اسکیsourceپیشرفتذیل،اصلجانچباقی؛⏳تازہNextسے5.1Settings؛نامکملحصےکیذیلیگنتی،1تا5کےباقیکام+تصدیقسےپہلے6نہیں۔ ✅صحت مندsourcecheckکوکامیاب.NETbuildنہکہیں۔


## ⏳ تاریخی Native-field checkpoint — v0.134.0 Eglantine

**5.1 جاری؛1تا5 کے باقی کام اور ضروری تصدیق سے پہلے6 نہیں۔** Native Required/Optional میں loaded-baseline prepare،modal کے بعد دوبارہCAS،observed outcome اور exact saved row handoff؛Save خود پوری فہرست تازہ نہیں کرتا۔ Unknown/SAVED-callbackfailure پر invalidation،automatic timer/regrant سے نہیں کھلتا؛Explicit Refresh Fields سے موجودہ حالت دیکھ کر نیا ارادہ،نہ durable identity۔ Owner/risk/financial rules برقرار۔ ⏳21 نئے C# cases/3347 suite UNRUN؛✅125 محدود static،45 نئی lexical mutations،30 Python WAL/DELETE plans؛اصل .NET/provider/WPF ثبوت نہیں۔ [⏳ جائزہ/PT-76/باقی5.1](docs/NATIVE-FIELD-OUTCOME-REVIEW-URDU.md)؛[⏳14حصے](docs/REMAINING-14-PORTIONS-URDU.md)۔ Remaining custom/imperative writers،startup registry اور Windows تصدیق باقی؛StockTake بعد میں اسی5 میں۔ ❌6/installer شروع نہیں۔

## ⏳ تاریخی حصہ4/14 — v0.122.0 Larkspur

تازہNextسےصرفحصہ4منظور؛D-116میںمالکنےpassword/PINresetپرnext-actionfreshloginمنتخبکیا،محفوظریکارڈبرقرار/ممکنہunsavedlossقبول۔ Database-boundproof،Desktoporigin/inputguards،sharedcurrentreadersاورCounterfull-outputdeny/freshrestoreکاsource؛ownertargets/parentpickersکےجائزراستےبرقرار۔ ⏳22newC#cases/3057suiteیہاںUNRUN؛113static/52newlexicalnegativesصرفمحدودثبوت۔ [⏳ جائزہ/PT-64](docs/AUTHENTICATED-SESSION-REVIEW-URDU.md)؛[⏳14حصے](docs/REMAINING-14-PORTIONS-URDU.md)۔ حصہ2کے22fixesاورحصہ3کے72testsکانیاWindowsrunبھیباقی؛پرانےحصہ4غیرمنظورکےحوالےتاریخی۔ FullPhase4OPEN؛❌حصہ5شروعنہیں،installerنہیںبنا۔

## ⏳ تازہ حصہ3 — v0.121.0 Hawthorn

نئےnextنےصرفحصہ3منظورکیا۔ Parent Product/Customer Create+Edit،Counter quickcustomer/Purchase quicksupplier،4quickcatalogsاورCatalog/Unit SaveابexistingPostingAttemptGuardسےguarded؛16CoreoperationsobservedTx،ackقبلcallbacks،successcleanup/selectedID-verdictکےبعدہیreset؛unknown/SAVED-refreshfailureRefresh/regrantسےreleaseنہیں۔ مالیSQL/policy/37migrationsاورتمامtrackedC#testsبرقرار۔ ⏳72newC#cases/3035suiteUNRUN؛112static/45lexicalnegative/15extractedSQLplansکے30faults+1brandpartialprobeصرفمحدودثبوت۔ [⏳ جائزہ/PT-63](docs/PARENT-RECORD-SAVE-OUTCOME-REVIEW-URDU.md)۔ حصہ2کے22fixesکانیاWindowslogبھیباقی؛نہاسےgreenنہحصہ3کومکملWPFجانچکہنا۔ Localguardنہdurableidentityنہverifiedreopen؛non-Savegallery/toggle/remainingcallers/provider/session/CASOPEN۔ ❌حصہ4شروعنہیں؛حصہ6کینئیdesignالگمنظوریسے؛❌installerNOTBUILT۔

## ⏳ تازہ حصہ2 — v0.120.2 Willow

مالککااصلv0.120.1Windows/.NET10run:CoreاورTestsDebugکمپائل،2963total/2941PASS/22FAIL/0skip،5m20s؛Desktop/Release/installerکیسندنہیں۔ ✅22ناکامیوںکےمتعلق14testfilesمیںfixtureاصلاح؛productionservices/permissions/financialSQL/37migrationsاور2963testcaseشناختیںبرقرار۔ ⏳نیاWindowsrunیہاںنہیں(.NETSDKغائب)؛[نتائج/حدود](docs/WINDOWS-V1201-TEST-REPORT-REVIEW.md)،[14حصے](docs/REMAINING-14-PORTIONS-URDU.md)۔ اگلاحصہصرفنئیاجازتسے؛ابھیحصہ2کیrerunتصدیقکاانتظار۔

## ✅ Current reporting instruction — owner selected in portion37

Every report/answer must mark each feature/point:✅ only100%complete;⏳ ongoing/partial;❌ not started. Label source completion separately from runtime/full-scope completion. Never use✅ for a whole feature merely because source/tests are written;all required current evidence matters. Existing historical checkpoint wording is not current certification.



## ⏳ Latest — v0.120.0 Shale: portion42 / stable17–19,23–25 ledger outcomes

⏳ Customer Collect/Supplier Pay now observe existing Tx no-commit evidence;unknown COMMIT/rollback never promises Nothing changed. Customers/Recovery Receive/Suppliers Pay use existing PostingAttemptGuard:before service,ack before callbacks,only explicit no-commit retries;unknown/SAVED cleanup failure survives Refresh/regrant until verified page reopen.Consumed amount/note cleared after reload/callbacks;legitimate fresh partial payments remain allowed.47newC#source cases/2963suite ALL UNRUN. [⏳ PT-62](docs/POS-PHASE4-PART42-URDU.md),[⏳ trace](docs/POS-PHASE4-LEDGER-OUTCOME-REVIEW.md),[⏳ stable1–36](docs/NUMBERED-WORK-STATUS-URDU.md). ✅ New local probe:37 migrations/12 actual ledger-SQL rollback/retry plans+6 synthetic ack/refresh/reopen-boundary cases;31 lexical mutations rejected/restored. NOT C#/provider/WPF proof. ✅ Financial SQL/Tx callback bodies,settlement/SupplierB/current-access policy,RecoveryService read/slip/accounting and old tests retained. ⏳ No durable request key or cross-page/restart/cross-PC dedup;parent creation UI/other gallery writes/remaining callers/session/CAS/provider/parallel/powercut/restore-cloud/Windows-build-results-hardware-isolation/FullPhase4 OPEN. ❌ Installer binary NOT BUILT. ⏳ Eachportiondocs+samebranchpublication+independentactualremoteverification;36categories≠36Nexts. Earlier checkpoints historical.

## ⏳ Latest — v0.119.0 Moraine: portion41 / stable12,23–25,28 photo file faults

⏳ Photo Add and staged Product/Customer/Supplier creation now track the exclusively created bounded copy before writes; GUID names never overwrite collisions. Cleanup uses each existing transaction's observed outcome: confirmed no-commit only; unknown keeps/logs copy and returns verify-before-retry. Gallery Add has window-local unknown/ack-refresh latch, not reset by Refresh/regrant.28newC#source cases/2916suite ALL UNRUN. [⏳ PT-61](docs/POS-PHASE4-PART41-URDU.md),[⏳ trace](docs/POS-PHASE4-PHOTO-FILE-FAULT-REVIEW.md),[⏳ stable1–36](docs/NUMBERED-WORK-STATUS-URDU.md). ✅ New local reference:17 Python file cases+37 migrations/3 actual photo INSERT rollback plans+1 synthetic lost-ack retention;23lexical mutations rejected/restored. NOT C#/provider/WPF proof. ✅ Financial SQL/current access/other services and old tests retained. ⏳ Parent creation UI retries,other gallery actions,session/CAS/provider COMMIT/parallel/powercut/global identity,recovery financial paths,restore-cloud/Windows-build-results-hardware-isolation/FullPhase4 OPEN. ❌ Installer binary NOT BUILT. ⏳ Eachportiondocs+samebranchpublication+independentactualremoteverification;36categories≠36Nexts. Earlier checkpoints historical.

## ⏳ Latest — v0.118.0 Sedge: portion40 / stable5–7,17,21,23 current PR boundaries

⏳ PR Page/Get/Lines/Search/receipt require current stored active/same-parsed-role Returns reader;Create/Link/Cancel resolve stored actor inside observed Tx,decisions current Owner/Manager,stored audit name. Explicit Page verdict replaces UI empty-on-error;complete authorized receipt header+lines prevents header-only success. Action/nominal3s Loaded timer clears denied page/form/tray/lookup,stable allowed inputs retained,regrant fresh Load;detached decision/lookup refused,P39 SAVED/unknown guards retained.99newC#sourcecases/2888suite ALL UNRUN. [⏳ PT-60](docs/POS-PHASE4-PART40-URDU.md),[⏳ trace](docs/POS-PHASE4-PROVISIONAL-CURRENT-REVIEW.md),[⏳ stable1–36](docs/NUMBERED-WORK-STATUS-URDU.md). ✅ PR financial SQL/helpers and receipt Compose retained;two old tests only add explicit Owner actors;no new financial/discount policy. ✅ New local probes:35Python actor/grant denials+actual readonlySQL and27lexical mutations rejected/restored,NOT C#/WPF/security proof. ⏳ Local read gate is not external coherent snapshot/session/same-role-ID/CAS/instant prepared-output recall;remainingcallers/provider/parallel/durableidentity/recovery-files/restore-cloud/Windows2888-build-results-hardware-isolation/FullPhase4 OPEN. ❌ Installer binary NOT BUILT. ⏳ Eachportiondocs+samebranchpublication+independentactualremoteverification;36categories≠36Nexts,3–6rounds conditional notdeadline/cap. Earlier checkpoints historical.

## ⏳ Latest — v0.117.0 Bracken: portion39 / stable17,19,23–25 PR posting fault/retry

⏳ PR Create/Link/Cancel now observe explicit per-call no-commit evidence;unknown COMMIT/rollback/throw is not a blanket Nothing changed. Page reuses P38 local guard across all three writes and tray edits;acknowledges success before callbacks,clears both decision fields/lookup,forgets old target before refresh AND the automatically selected next pending row after Load.45newC#source cases/2789suite ALL UNRUN. [⏳ PT-59](docs/POS-PHASE4-PART39-URDU.md),[⏳ trace](docs/POS-PHASE4-PROVISIONAL-POSTING-REVIEW.md),[⏳ stable1–36](docs/NUMBERED-WORK-STATUS-URDU.md). ✅ Financial SQL/private helper tail/Link+Cancel Tx bodies preserved;Link has no duplicate money/stock,Cancel does not invent cash-in;no PR draft/new financial policy. ✅ New local probes:36SQL statement faults+retry and29lexical mutations rejected/restored,NOT C#/WPF/providerCOMMIT/allocation-algorithm proof. ⏳ PR current actor/reader/search/receipt/read-verdict review remains5–7/17/21;localflag is not durable identity/restart/cross-PC exactly-once. ⏳ Remainingprovider/parallel/session/CAS/recovery-files/restore-cloud/currentWindows-build-results-hardware-isolation/FullPhase4 OPEN. ❌ Installer binary NOT BUILT. ⏳ Eachportiondocs+samebranchcommit/push+independentactualremoteverification;36categories≠36Nexts,3–6rounds conditional notdeadline/cap. Earlier checkpoints historical.

## ⏳ Latest — v0.116.0 Tarn: portion38 / stable20,23–25 expense and stock fault/retry

⏳ Expense/cash+goods drawing/write-off/stock-take Apply now observe explicit transaction outcome: only definite preflight/no-COMMIT rollback permits local retry. Unknown/throw blocks reuse; acknowledged success is latched before callbacks and says SAVED if cleanup fails. Old Apply session consumed before refresh; five stock-take edits blocked while Apply uncertain.59newC#source cases/2744suite ALL UNRUN. [⏳ PT-58](docs/POS-PHASE4-PART38-URDU.md),[⏳ trace](docs/POS-PHASE4-EXPENSE-STOCK-FAULT-REVIEW.md),[⏳ stable1–36](docs/NUMBERED-WORK-STATUS-URDU.md). ✅ Financial SQL/private helper tails and once-only Apply preserved;no expense auto-draft/new policy. ✅ New local probes:34SQL statement fault rollbacks+retry and33lexical mutations rejected/restored,NOT C#/WPF/providerCOMMIT proof. ⏳ Local guard is not durable identity/restart/cross-PC exactly-once;provider/parallel/session/CAS/remainingrecoveryPR-files/restore-cloud/currentWindows-build-results-hardware-isolation/fullPhase4 OPEN. ❌ Installer binary NOT BUILT. ⏳ Eachportiondocs+samebranchcommit/push+independentactualremoteverification;36categories≠36Nexts,3–6rounds conditional notdeadline/cap. Earlier checkpoints historical.

## ⏳ Latest — v0.115.0 Cairn: portion37 / stable15,16,23,24,25 automatic shared draft handoff

✅ Owner selected ordinary Counter/Purchase Save through existing shared Drafts and refusal of all draft-to-Hold copies;three reporting symbols recorded. ⏳ UI now saves/links before posting the SAME draft,unknown initial-save latch prevents blind new copies,Hold outcome/ack-cleanup and Purchase commit-reset/reconstruction guards added.41newC#source cases/2685suite UNRUN. [⏳ PT-57](docs/POS-PHASE4-PART37-URDU.md),[⏳ trace](docs/POS-PHASE4-AUTOMATIC-DRAFT-REVIEW.md),[⏳ stable1–36](docs/NUMBERED-WORK-STATUS-URDU.md). Initial draft-save unknown means no document creator ran;possible open draft must be checked,not a guaranteed posting marker. Current draft payload/current-reader rules retained. ⏳ FullPhase4/providerCOMMIT/parallel/globalidentity/directCoreCreatecallers/session/CAS/remainingstock-expense-recoveryPR-filefaults/restore-cloud/Windows2685-build-hardware-isolation OPEN. ❌ Installer binary NOT BUILT. ✅ Old source-board ticks no longer masquerade as100%certification in generated checklist:57started features remain ⏳ pending current evidence;source board preserved. ⏳ Eachportiondocs+samebranchcommit/push+actualremoteverification;36categories NOT36Nexts,3–6rounds conditional notdeadline/cap. Earlier checkpoints historical.

## Latest — v0.114.0 Lichen: portion36 / stable15,23,24,25 recovery and draft faults; Windows OPEN

Owner approved atomic linked Sale recovery draft on held Resume and verification marker on unknown draft-post outcome. Resume creates draft+held link/consume+two audits in one Tx; Counter links before callbacks, blocks partial reconstruction/missing-product shortened saves, confirms Clear leaves saved work; linked recovery cannot repark a duplicate. Explicit per-call no-commit observation: only no work or confirmed pre-COMMIT rollback restores; COMMIT-attempt/throw/unknown stays marked. Restore failures/no-ops honestly reported; finalize failures return SAVED+no-repost warning in document/envelope/UI.29newC#source cases/2644suite ALL UNRUN. [Trace](docs/POS-PHASE4-RECOVERY-FAULT-REVIEW.md),[PT-56](docs/POS-PHASE4-PART36-URDU.md),[stable1–36](docs/NUMBERED-WORK-STATUS-URDU.md).103static and synthetic probes are not C#/provider/WPF proof. Separate draft transactions, legacy resumed rows no backfill, ordinary active-draft Hold policy, direct non-draft unknown retries/global identity/session/CAS/actualCOMMIT/powercut/parallel remain OPEN. Next23–25 otherstock/expense/recoveryPR/filefaults+durableidentity,5/6/7quickadd/fullPOS/session/preparedoutputs,26–29restore/cloud,2/4/30–35Windows2644/build/results/hardware/isolation,36authorizedinstallerNOTBUILT. Pricing/refunds/SupplierB/Blackbox/BookCheck unchanged. FullPhase4OPEN;eachportiondocs+samebranchcommit/push+actualremoteverification. No fake live-shop posts.36categories NOT36Nexts;3–6rounds conditional,notdeadline/cap. Earlier checkpoints historical.

## Latest — v0.113.0 Dune: portion35 / stable5,6,7,15,16,23,25 current drafts/held carts; Windows OPEN

Draftsave/update/open/list/discard currentstoredactive/sameparsedrole/module;shared normalized reader keeps Purchase list/discard page-only,Purchase payload Cost+main. Discard type-onlyprobe insideTx before authority/payload,no pre-readfullJSON. Storedcreator/audits,Purchasefinalauditcurrentreader. HeldList/CountcurrentPOS,explicitcountverdict,Hold/Resume/DiscardTxstoredwriter beforetarget/number/mutation. Draftdrawer/parkedlist action+nominal3stimers clear deniedlists/selections,failedlistnotempty,modalrecheck/detachedrowguard;Draftpost/discardackSAVED. FullunsavedPOScartnoterased.136newC#sourcecases/2615suiteUNRUN. [Trace](docs/POS-PHASE4-DRAFT-HELD-CURRENT-REVIEW.md),[PT-55](docs/POS-PHASE4-PART35-URDU.md),[stable1–36](docs/NUMBERED-WORK-STATUS-URDU.md). Draftpremark/Create/finalizeseparateTx,heldResumeconsume-before-UIreconstructionunchanged;NOTsession/same-role-ID/CAS/whole-draftatomicity/globalexactlyonce/COMMIT/WPFproof. Remainingquickadd/fullPOS/session/preparedoutputs,otherstock/expense/recoveryPR/draft/filefaults/heldreconstruction/COMMIT/concurrency/durableidentity,26–29restore/cloud,2/4/30–35Windows2615+build/results/hardware/isolation,36authorizedinstallerNOTBUILT. FullPhase4OPEN;eachportiondocs+samebranchcommit/push+actualremoteverify;no fake live shop posts;36IDsNOT36Nexts,3–6roundsconditional/canincrease. Earlier checkpoints historical.

## Latest — v0.112.0 Shore: portion34 / stable5,6,7,17,20,23,24,25 current quarantine; Windows OPEN

Quarantine Pending/History/Count require current active/same-parsed-role Returns actor;Count now explicit ServiceResult,read failure not zero. Dispose current stored Returns Owner/Manager resolved insideTx before target/mutation;stored disposed_by/movement/auditactor,existingAddBack/SQL/outcomes/note/financialrules retained. ValidReturnsreadonly readers remain allowed. UIdecisioncapability follows currentaccess+successfulload;detachedrow refused,committedrow/note consumed before reload,SAVED on postcommitfault,existingReturn3stimer/deniedpagecleanup retained.79newC#sourcecases/2479suiteUNRUN including20BEFORE/AFTERstatementfaults+retry/repeatrefusal. [Trace](docs/POS-PHASE4-QUARANTINE-CURRENT-REVIEW.md),[PT-54](docs/POS-PHASE4-PART34-URDU.md),[stable1–36](docs/NUMBERED-WORK-STATUS-URDU.md). NOT authenticatedsession/same-role-ID/CAS/provider/WPF/actualCOMMIT/globalexactlyonceproof. Alertscannerseparatepathunchanged;remainingdraft-save-open/held/quickadd/fullPOS/session/preparedoutputcallers,otherstock/expense/recoveryPR/draft/files/COMMIT/concurrency/durableidentity,26–29restore/cloud,2/4/30–35Windows2479+build/results/hardware/isolation,36authorizedinstallerNOTBUILT. FullPhase4OPEN;eachportiondocs+samebranchcommit/push+actualremoteverify;no fake live shop posts;36IDsNOT36Nexts,3–6roundsconditional/canincrease. Earlier checkpoints historical.

## Latest — v0.111.0 Inlet: portion33 / stable5,6,7,15,17,21,23,24 receipt and sales history; Windows OPEN

Receipt/return builders require current actor; explicit Counter purpose retains POS/Returns grants, History purpose requires Sales, invalid purpose denied. History current account/role/Sales gates before payload; bulk all-or-none; reprint audit insideTx with stored actor, real return existence and surfaced audit failures. History next-action/nominal3sLoaded timer clears rows/details/preview/totals/multiselect on denial/read failure; stable allowed tick preserves selection; regrant fresh Refresh.95newC#sourcecases/2400suiteUNRUN. [Trace](docs/POS-PHASE4-RECEIPT-CURRENT-REVIEW.md),[PT-53](docs/POS-PHASE4-PART33-URDU.md),[stable1–36](docs/NUMBERED-WORK-STATUS-URDU.md). Pricing/Extra/ReturnB/SupplierB/main/Cost/Profit unchanged;receipt Compose tails and all monetary posting services unchanged. NOT authenticatedsession/same-role-ID/CAS/provider/WPF/spooler proof;already opened preview/exported file/printed paper not recalled. Remainingquarantine/draft-save-open/held/quickadd/fullPOS/session callers,otherstock/expense/recoveryPR/draft/files/COMMIT/productionjournal/concurrency/durableidentity,26–29restore/cloud,2/4/30–35Windows2400+build/results/hardware/isolation,36authorizedinstallerNOTBUILT. FullPhase4OPEN;eachportiondocs+samebranchcommit/push+actualremoteverify;no fake live shop posts;36IDsNOT36Nexts,3–6roundsconditional/canincrease. Earlier checkpoints historical.

## Latest — v0.110.0 Sandbar: portion32 / stable5,6,7,15,17,23 current Sale/Return access; Windows OPEN

Current active/same-parsed-role stored account+POS/Returns gates on warnings/quotes/required-actorReturnFindSearchLines;Create reader resolved insideTx beforeSave and stored audit actor. Sale draft preflight/premark/finalizecurrentactor,existingseparateTxterminalpolicy retained. Returnaction/nominal3sloadedtimer clears deniedbill/form/search/quarantinerows,editingdisabled/regrantfreshread;POSpreflight/print+failedquotederivedmoneycleanup,NO fullPOScarttimer/maskingclaim.74newC#cases/2305suiteUNRUN;financialSale/ReturnSave/Compute/Plantails exact,165otherCore service-data-models unchanged;Pricing/Extra/ReturnB/SupplierB/mainfinancialrules retained. [Trace](docs/POS-PHASE4-COUNTER-CURRENT-ACCESS-REVIEW.md),[PT-52](docs/POS-PHASE4-PART32-URDU.md),[stable1–36](docs/NUMBERED-WORK-STATUS-URDU.md). Pythonownsidentitypolicy/Tx;NOTauthenticatedsession/same-roleIDproof/CAS/provider/WPF. Remainingreceipt/history/quarantine/draft-save-open/held/quickaddcallers/fullPOSstaleUI,otherstock/expense/recoveryPR/draft/files/realCOMMIT/productionjournal/concurrency/durableidentity,26–29restore/cloud,2/4/30–35Windows2305+build/results/hardware/isolation,36authorizedinstallerNOTBUILT. FullPhase4OPEN;everyportiondocs+samebranchcommit/push+actualremoteverify;no fake shop posts.36IDsNOT36Nexts;3–6roundsconditional/canincrease. Earlier checkpoints historical.

## Latest — v0.109.0 Harbour: portion31 / stable15,17,19,23–25 Sale/customerReturn; Windows OPEN

Sale acknowledgedcommit cart/draft/tender/Extra cleanup before receipt/modal,SAVED on later faults,local committed-reset block refuses sale/draft/hold reuse after cleanupfailure;explicitClearcart releases. CustomerReturn localreentry/billIDinvalidate/formcleanup-before-print/quarantine readverdict/SAVED;printerfailure notoverwritten. CoreSale unknown-drawerread nowrefuses plus same-Txconnection recheck beforeSave;SaleSave/Compute/Plan financialtail exact and167otherCore service/data/models unchanged.55newC#cases/2231suiteUNRUN:18Sale+26Returnfaults,5methods,2drawer,2seconditem,redeemrollback,ExtraReturnB560then540. [Trace](docs/POS-PHASE4-COUNTER-POSTING-INTEGRITY-REVIEW.md),[PT-51](docs/POS-PHASE4-PART31-URDU.md),[stable1–36](docs/NUMBERED-WORK-STATUS-URDU.md). Pythonownsplan/guards/Tx;notC#/provider/WPF/session/durableidentity/commitproof. RemainingSaleReturncurrent-session/module boundaries,otherstock/expense/file/draft/COMMIT/productionjournal/concurrency,5/6/7caller/CAS,26–29restore/cloud,2/4/30–35Windows2231+build/results/hardware/isolation,36authorizedinstallerNOTBUILT. FullPhase4OPEN;everyportiondocs+samebranchcommit/push+actualremoteverify;no fake shop posts.36IDs NOT36Nexts;3–6roundsconditional/canincrease. Earlier checkpoints historical.

## Latest — v0.108.0 Headland: portion30 / stable16,18,23,24,25 Purchase/SupplierReturn; Windows OPEN

Purchase Save/SupplierReturn PostReturn local reentry/finally,acknowledged-commit consumed input/draftID before print/reload,SAVED/do-not-post-or-return-again;explicit purchase lookups and SR expired-list verdict,callback access recheck.50new real-schema C#cases/2176total UNRUN:18Purchase+26SR BEFORE/AFTER statement faults+retry/snapshots/numbering/stock/payment/audit/books/drawer,3methods,sample,2late-line faults. All168Core service/data/model files unchanged;SupplierB/Cost+main/sample/paidclamp/returnsettlement/Draft policy preserved. [Trace](docs/POS-PHASE4-STOCK-POSTING-INTEGRITY-REVIEW.md),[PT-50](docs/POS-PHASE4-PART30-URDU.md),[stable1–36status](docs/NUMBERED-WORK-STATUS-URDU.md). Python owns Tx/plan/guards;local UI latch not durable identity. Draft terminal premark/finalize separate Tx;no whole-draft rollback claim. Next23–25 Sale/customerReturn and remaining commit/draft/fault/retry/concurrency,5/6/7real-session/CAS/callers,26–29files/restore/cloud,2/4/30–35Windows2176+build/results/hardware/isolation,36authorized installer NOT BUILT. FullPhase4 OPEN;everyportiondocs+samebranchcommit/push+actualremoteverify,no fake shop posts.36IDs NOT36Nexts;3–6integratedrounds conditional/canincrease. Earlier checkpoints historical.

## Latest — v0.107.0 Breakwater: portion29 / stable23,24,25 ledger-pair integrity; Windows OPEN

Customer Collect/Supplier Pay acknowledged-success UI now has local reentry latch/finally release,postcommit amount/note clear,reload verdict/callback/current-access/receipt catch,SAVED/do-not-receive-or-pay-again;Supplier failed/null ReloadKeeping no longer certified empty,stale inputs clear on denial.32new real-schema C#cases/2126total UNRUN:12 statement-stage faults+retry,3 methods/books/receipt/drawer,4 same/separate-Database competitions,settlement/read/permission/parent/partial-repeat boundaries. 96static PASS/418grammar4631calls9413refs0issues,20syntheticSQL,23new+49catalog+30record lexicalnegative/exactrestore,Pythonbackup6roundtrips24negative PASS;NOT C#/WPF/provider execution. All Core services/data/models unchanged;no new financial/idempotency policy. [Trace](docs/POS-PHASE4-LEDGER-POSTING-INTEGRITY-REVIEW.md),[PT-49](docs/POS-PHASE4-PART29-URDU.md),[stable1–36status](docs/NUMBERED-WORK-STATUS-URDU.md).736baselinepaths/all168Core service-data-model files exact. Python SQLite owns guards/transactions/threads,not C# execution;local UI latch not global exactly-once. Actual ambiguous COMMIT/I/O,partial repeat request identity,broader Sale/Purchase/Return/SR/file fault+postcommit paths OPEN. Next23–25 remaining integrated fault/retry/concurrency and5/6/7caller/session reconciliation,then26–29files/restore/cloud,2/4/30–35Windows2126+results/hardware/isolation,36authorized single installer NOT BUILT. FullPhase4 OPEN;everyportiondocs+samebranchcommit/push+actualremoteverify,no fake shop posts. Earlier checkpoints historical;36items NOT36Nexts,conditionalrounds notdeadline.

## Latest — v0.106.0 Estuary: portion28 / stable5,6,7 Catalog and Units; Windows OPEN

All16 Category/Company/Salt/Brand/Unit writers now resolve active same-role stored Products Owner/Manager inside Tx before reads/no-op/mutation;stored audit actor and generic provider-safe failures. Current catalog capability retains legitimate Products read-only readers,no financial grant/main requirement. Catalog/Unit windows clear stale rows/selection/parent/company IDs/names/orders/WholeOnly on denial/failed list;CanEdit follows current capability+explicit successful load,failed read not empty,regrant explicit Refresh. Access-only nominal3s Loaded/Closed timer preserves allowed authored text;fresh actions/detached selection guards. Catalog/unit postcommit reload/target/exception failures SAVED;Brand name/link remain separate commits with partial-success warning. Product manager-return current-access check.49new C#cases/2094total UNRUN;95static PASS/417grammar4616calls9383refs0issues,19syntheticSQL,49new+30p27+32p26lexicalnegative/exactrestore,Pythonbackup6roundtrips24negatives PASS;not compilation/session/WPF/runtime proof. [Trace](docs/POS-PHASE4-CATALOG-CURRENT-REVIEW.md),[PT-48](docs/POS-PHASE4-PART28-URDU.md),[stable1–36status](docs/NUMBERED-WORK-STATUS-URDU.md).731baselinepaths/167otherCore service-data-model files exact;34oldProduct multiline literals and product record-write block exact. OtherCore/accounting/backup/Blackbox/BookCheck unchanged. Items5/6/7 remaining sessions/callers/CAS/othercaches/Windows;next integrated23–25fault/retry/concurrency,then26–29files/restore/cloud,2/4/30–35Windows2094+results/hardware/isolation,36authorized single installer NOT BUILT. FullPhase4 OPEN;everyportiondocs+samebranchcommit/push+actualremoteverify;no fake shop posts. Earlier checkpoints historical,36items NOT36Nexts,no conditionalroundestimate deadline.

## Latest — v0.105.0 Harbor: portion27 / stable5,6,7 current record writes and stale editors; Windows OPEN

Customer Update resolves current active same-role Customers writer before SaveCustomer even with null custom map; stored audit name, Cashier phone/name correction and manager limit rules retained. Product Create/Update/Deactivate resolve current Products manager inside Tx before mutation/no-op, stored actor audit; missing/nonpositive targets denied, already-hidden authorized no-op without invented audit. Stored-cost patch requires fresh DB main+PurchaseCost; non-cost Core patches/new-product authored cost remain unchanged. Customer editor pins intended ID and clears authored/custom state on selection/cancel/denial; Product modal fresh preflight/nominal3s timer/Closed stop, stale cost/form/lookups cleanup, disabled Save/explicit reopen, failed full Get cleanup, SAVED postcommit reload/exception verdicts.36newfacts/2045C#cases UNRUN;94static PASS/416grammar4592calls9329refs0issues,18syntheticSQL,30new+32previous lexical-negative/exactrestore,Pythonbackup6roundtrips24negatives PASS;NOT C#/WPF/runtime proof. [Trace](docs/POS-PHASE4-RECORD-WRITE-CURRENT-REVIEW.md),[PT-47](docs/POS-PHASE4-PART27-URDU.md),[stable1–36status](docs/NUMBERED-WORK-STATUS-URDU.md).726baselinepaths retained/166otherCore service-data-models byte-identical;old8Partner+34Product multiline literals exact. Other Core services/accounting/schema/backup/Blackbox/BookCheck unchanged. Same IDs5/6/7 still need remaining callers/authenticated sessions/Windows/other caches;23–25 integrated fault/retry/concurrency,26–29files/restore/cloud,2/4/30–35Windows2045+results/hardware/isolation,36single authorized installer NOT BUILT. FullPhase4 OPEN. Everyportiondocs+samebranchcommit/push+actualremoteverify. Earlier checkpoints historical;36items NOT36Nexts,conditional3–6rounds notdeadline. No fake shop posts.

## Latest — v0.104.0 Knot: portion26 / stable work item8 custom-definition manager; Windows OPEN

Current management read controls CanManage;failedread clearslist/selectedID/editmode/label/options/help/required/type,Fieldsnotloaded notcertifiedempty. Fresh selected persisted-definition comparison before New/Cancel/Save/Move/Toggle/Suggestion;wrong-tab/detachedselection refused,unchangedticks preserveunsavedtext,changedtarget clears editor+explicitreviewwarning. All3writecommandpaths shareSAVEDpostcommitloadverdict;Loadednominal3s/Unloadedstop,existing shellRefresh route,no duplicatebutton. Core4definitionwriters+managementlist reject suppliedinactive/nonpositiveOwner;existingstoredOwnerTx/SQL/keys/history/validation unchanged,genericprovidererrors. Pure11component snapshothelper NOTatomicCAS/session/authentication.32facts/2009C#casesUNRUN;93static/415grammar4564calls9248refs0issues,17syntheticSQLprobes,32source-negativechecks+PythonbackupreferencePASS,notruntimecertification. [Trace](docs/POS-PHASE4-CUSTOM-MANAGER-CURRENT-REVIEW.md),[PT-46](docs/POS-PHASE4-PART26-URDU.md),[stable36-numbertracker](docs/NUMBERED-WORK-STATUS-URDU.md).721baselinepaths/115otherCoreServiceData exact;accounting/Photo/Native/backup/Blackbox/BookCheck/parentservices unchanged. Item8 boundedsource done,Windows/timers/check-use/CAS/othereditorssyncOPEN. Next5/6/7remainingrecord/sessioncallers,then23–25fault/retry/concurrency,26–29files/restore/cloud,2/4/30–35Windows2009+results/hardware/isolation,36authorizedsingle-doubleclickinstallerNOTproduced. FullPhase4OPEN;3–6furtherintegratedroundsconditional/canincrease,36itemsNOT36Nexts. Everyportiondocs+samebranchcommit/push+actualremoteverify;no fake shop posts. Earliercheckpointshistorical.

## Standing owner communication instruction — stable numbered completion/remaining report

Owner explicitly wants **each completed and remaining task explained in full detail, individually numbered**, after every Next. Preserve the same1–36IDs in [numbered status](docs/NUMBERED-WORK-STATUS-URDU.md);not36Nexts. Report(1)numbersworked,(2)whatdoneinsource,(3)actualexecutedevidencevsUNRUN,(4)whatremainswithinthosesamenumbersandwhy,(5)nextnumbers/docs/actualGitpublication/installerdoors. Do not say whole item8/Phase4 complete when only bounded source repair is done. Avoid repeating an indefinite short3–6estimate as a deadline;Windows/results can add rounds. SupplierB is settled;oldpendingdecisiontext is historical,do not re-ask. Latest continue completed bounded5/6/7/15/17/23 current Sale/Return readers/writers and Return stale UI source. Next remainingreceipt/history/quarantine/draft-save-open/held/quickadd/fullPOSstale/session callers,thenotherstock/expense/draft/file/realCOMMIT boundaries;C#/Windows/durableidentity remain open.

## Latest — v0.103.0 Turnstone: portion25 custom values / Native metadata; Windows OPEN

Current active same-role actor resolved inside shared custom-value writer before parent/definition reads,stored custom-value audit;public Values/DescribeValues require positive existing parent,historyinactive retained/activewrite rule unchanged. Internal module policy deliberately caller-owned: no new Customers grant for POS quick-create;public editor/read/save keep own-module gates. Editor denial drops rows/stagedpath-name/edit-loadedstate,visible failure status,freshoutput/picker/save checks,nominal3sLoaded/Unloadedtimer,no silent edit reload,SAVEDonpostcommitrefreshfailure. Native suppliedactivepositive preflight plus existing storedOwner;failedmetadata clearsselection/rows,currentdefinitionbeforeriskprompt,Loadedtimer/SAVEDfailure.32newfacts/1977casesUNRUN;92staticPASS/413grammar4542calls9157refs0issues,17syntheticSQLprobes,28source-negative checks+PythonbackupreferencePASS,notC#/WPF/Windows execution. [Trace](docs/POS-PHASE4-CUSTOM-VALUES-CURRENT-REVIEW.md),[PT-45](docs/POS-PHASE4-PART25-URDU.md).716baselinepaths/114otherCoreServiceData retainedexact;creators/accounting/Shift/Photo/backup/Blackbox/BookCheck unchanged. Parent updateswithoutcustommap can skip writer;allparentcommands/sessions/adminstaledefinitions/free-textfinancialclassification notcertified. Nextcustom-definitionmanager/remainingrecordcallers/session,thenfault/retry/concurrency/files/cloud/restore/newPC,Windows1977+DesktopWPF/hardware/results/fixes,authorizedsingle-doubleclicktestinstaller. GlobalPhase4/installerOPEN;3–6furtherintegratedroundsconditional/canincrease. Everyportiondocs+sameactivebranchcommit/push+actualremoteverify;no fake shop posts. Earliercheckpoints historical.

## Latest — v0.102.0 Whimbrel: portion24 current photo access / stale gallery cleanup; Windows OPEN

PhotoService current active/same-role gallery/module/existingparent checks for List/PathOf and Add/Hide/Restore/Cover;writes audit stored actor,staged parent failure throws beforecopy. Product covers retain cross-workflow decoration with currentactor only;ownavatar currentactor/noStaffgrant;nonproductcovers currentmodule. Existing inactive-parent historical reads/visibility retained,activeparent requiredonlyAdd,bulkcovers not perIDrefiltered. Gallery drops selected/preview/thumbnailrows/recordtitle/count/hidden captions onfailedread/denial,Photosnotloaded notcertifiedempty;freshPathOfbeforefullpreview/actions,nominal3swindowtimerstopsClosed,regrantfreshread,SAVEDonpostcommitrefreshfailure.30newfacts/1945casesUNRUN;91static/411grammar4522calls9036refs0issues,16syntheticSQLprobes,21source-negative checks+PythonbackupreferencePASS,not .NET/Windows certification.713baselinepaths retained/115otherCoreServiceData unchanged;Native/custom/creators/accounting/Shift/backup/Blackbox/BookCheck untouched. ExistingPhotoSQL/CoverPath/ValidateSource/filecleanuptail and Decode unchanged. [Trace](docs/POS-PHASE4-PHOTO-CURRENT-REVIEW.md),[PT-44](docs/POS-PHASE4-PART24-URDU.md). Initial Native/custom review found existing checks but NOT complete:remaining fieldvalue/record callers/staleeditors/realsessions,thenfault/retry/concurrency/cache/files/cloud/restore/new-PC,Windows1945+DesktopWPF/camera/hardware/results,thenauthorizedsingle-doubleclicktestinstaller. FullPhase4/installerOPEN;3–6furtherintegratedroundsconditional,canincrease. CoverPathnotauthorization,extension/size notcodecproof,filecleanup/collision/symlink/crossinstance/returnedpaths/externalviewerlimitsremain. Everyportiondocs+samebranchcommit/push+actualremoteverify;no fake shop posts. Earlier checkpoints historical.

## Latest — v0.101.0 Dunlin: portion23 current Settings / quiet-key allowlist / future credential audit; Windows OPEN

Settings SetMany now verifies current active/same-role module writer insideTx before any settings writes/audits;stored audit name. Exact POS-only autoPrint and Backup-only3key exceptions preserve ordinary workflows;cloud-only Sync/mixedSettings+Sync. Shared Owner-key classification for direct+workbooksettings,security/startup/legacycaps protected. SetUiOnly allows exactly17runtime keys,not configuration;fixed internal installerauto/emergencymanual startup paths,manualpersistfailurepropagates,currentOwnerpreflightbeforeSetModeregistry. Future sync.key audit old/new redacted,NO historicalaudit rewrites/storage-encryption claim. ExistingSettings active-viewtimer now currentSettings/cloud checks;deniedtabs hidden/Save disabled,typedcloud/staffPINrecovery/pricing/labelscleared,cloud-onlyloss preserves ordinary edits,no savedkeyfragments;SettingsSAVED on laterstartup/focusfailure.36newfacts/1915casesUNRUN;90static/410grammar4494calls8921refs0issues,16syntheticSQLprobes,23source-negative checks+PythonbackupreferencePASS,not .NET/Windows/securitycertification.710baselinepaths retained;113otherCoreServiceData unchanged;Database/Permission/Auth/native/custom/photo/financialSQL/Shift/backup/Blackbox/BookCheck unchanged. [Trace](docs/POS-PHASE4-SETTINGS-CURRENT-REVIEW.md),[PT-43](docs/POS-PHASE4-PART23-URDU.md). NEXT native/custom/photo/record+real-session boundaries,then crossservicefault/retry/concurrency/cache/files/cloud/restore/new-PC,Windows1915+DesktopWPF/hardware/results,then authorized single-doubleclicktestinstaller. FullSettings/session/globalPhase4/installerOPEN;3–6furtherintegratedrounds conditional,can increase. Samebranchdocs+commit/push+actualremoteverifyrequired;no fake shop posts. Earlier checkpoints historical.

## Latest — v0.100.0 Sanderling: portion22 transaction-owned commands / current permission reads; Windows OPEN

Database's five command wrappers now select a transaction only for its exact owning connection. Synchronous Read borrows current same-thread Tx connection or owns/disposes a new one; a reentrant per-instance monitor serializes Read/Tx/commands and preserves nested-Tx rejection. Permission Can/financial/assignment map read through it, including pending grants/revokes; ordinary grant read errors deny, successful absent grants retain defaults. Ordinary Owner bypass, independent financial/main and MapFor historical UI default/error projection retained; NOT global session/current-account authentication. No async callbacks, retained connections or cross-thread waits inside callbacks; not cross-instance/process locking, snapshot/retry/idempotency or power-loss certification. Settings cache/reload unchanged; returned Fail still commits unless callback throws.27new facts/1879cases UNRUN;89static/409grammar4433calls8799refs0issues,16syntheticSQLprobes,19source-negative checks and Pythonbackupreference PASS,NOT .NET/Windows evidence.707baselinepaths retained/114otherCoreServiceData byte-identical;all accounting service SQL/formulas,Shift,Blackbox/BookCheck,Audit writer,backup/schema and UI viewmodels unchanged. [Trace](docs/POS-PHASE4-TRANSACTION-PERMISSION-REVIEW.md),[PT-42](docs/POS-PHASE4-PART22-URDU.md). NEXT remaining Settings/native/custom/photo/secrets/session/record boundaries;cross-servicefault/retry/concurrency;files/cloud/restore/new-PC;Windows1879+DesktopWPF/hardware/results;then authorized single-doubleclick test installer. GlobalPhase4/installer OPEN;3–6further integrated rounds conditional,can increase. Everyportiondocs+same-active-branchcommit/push+actualremoteverify;no fake shop posts. Earlier checkpoints below are historical.

## Latest — v0.99.0 Curlew: portion21 current Cash / transactional drawer / unknown-state reads; Windows OPEN

Shift Page(user) replaces actorless Current/LastCounted/History/Discrepancies;failed Page != certifiedclosed/zero. Same-connection current active/same-role Cash+bound grant reader for Page/ByPerson/writes;scoped Cash grant-error failclosed,Ownerautomatic/roledefaults retained when valid. Open/Close now Tx;Handover current actor+recipient insideTx,stored names,postwrite missingrows throw/rollback. All13ShiftSQL/helperFillDrawer-tail exact;115otherCoreServiceData unchanged/703baselinepaths retained. Status-only Cash-or-POS DrawerState for Counter/session;unknownblocksCounter,expiryopen/unknown conservativecountnote,nofalseopenclaim. Stale totals/history/recipient/lastsnapshot cleanup,nominal3s existingtimer;freshCashbeforecachedslipprint/share,SAVEDonpostcommitrefreshfailure. Pure handover renderer unchanged,notfreshDBreconstruction.35newfacts/1852C#casesUNRUN;88static/408grammarfiles4402calls8718refs0issues;19source mutations rejected/restored;16syntheticSQLprobes+Pythonbackupreference PASS,not runtime. [Trace](docs/POS-PHASE4-SHIFT-CURRENT-REVIEW.md),[PT-41](docs/POS-PHASE4-PART21-URDU.md). **NEXT priority: shared Database._transaction/PermissionService.Can opens another connection in OTHER transactional services;source hazard,not globally fixed/tested.** Current Shift uses same connection;don't certify previous grants/rollbacks from static evidence. RemainingSettings/native/custom/photo/session/record/crossservicefault/retry/concurrency/files/cloud/restore/Windows/installer/globalPhase4 OPEN;3–6furtherrounds conditional,can increase. Blackbox/BookCheck/D-115/SupplierB/backupA unchanged. Everyportiondocs+samebranchcommit/push+actualremoteverify. No fake shop posts/installer.

## Latest — v0.98.0 Godwit: portion20 current parent tabs / staff roster / Cash picker; Windows OPEN

New current-reader Customers-or-Suppliers navigation projection;parent detaches revoked branches/unwatches handlers,keeps allowed child forms,clamps physical selection/fallback/-1 and hints;regrant fresh children. Auth.ListUsers(actor) current active Owner-only;separate current-Cash active-other-person picker,no secret columns. Settings checks owner before staff target/actions,clears roster/selection/permission/pricing/authored staff secrets on denial/failure;nominal3s Partners/Settings/Shift roster timers with Unloaded stops.697baselinepaths retained;114otherCoreServiceData exact;Authlogin/logoutprefix and credential/write/recoverytail exact;oldrosterSELECT retained;ShiftService/VMfinancialcommands/Shell/Blackbox/BookCheck/backup/accounting/migrations unchanged.28newfacts/1817C#casesUNRUN;87static/407grammarfiles4387calls8594refs0issues;17source mutations rejected/restored;15syntheticSQLiteprobes+Pythonbackupreference PASS,not runtime. [Trace](docs/POS-PHASE4-PARENT-ROSTER-REVIEW.md),[PT-40](docs/POS-PHASE4-PART20-URDU.md). FullSettings/galla monetaryreads/postingatomicity/session/record/fault/concurrency/files/cloud/Windows/installer/fullPhase4 OPEN;3–6furtherintegratedrounds conditional. Permission defaults/cache/check-queryraces/oldobjects/output limits retained;picker membership not recipientCash proof. D-115 unchanged,no new BookCheck scope. Everyportion docs+samebranchcommit/push+actualremoteverify required;no fake shop posts/installer. Earlier checkpoints historical.

## Latest — v0.97.0 Lapwing: portion19 current Recovery / stored monthly report outputs; Windows OPEN

Recovery Report/Slip now require current active stored same-role Customers before data reads;monthly Tax Report current Reports. Ordinary account/report totals require no Cost/Profit/main;no new tax setting/rule. Fresh copy/read failure clears setting/rows/totals;Recovery clears cached rows/selection/amount/phone/age/opening/books/status/last-slip. Real non-null document only goes to printer;post-save refresh failure explicitly says SAVED/do not receive again. Both active views nominal3s Loaded/Unloaded checks.693baselinepaths retained;113otherCoreServiceData exact;4Recovery+2TaxSQL blocks,RecoveryBuild/SlipDocument-tail and TaxToText-tail exact. Blackbox/BookCheck/Audit/Shell/CustomerLedger/financialposting/backup/schema unchanged.24newfacts/1789C#cases UNRUN;86static/404grammarfiles4378calls8531refs0issues;15source mutations rejected/restored;14syntheticSQLiteprobes+independentPythonbackupmodel PASS,not runtime. [Trace](docs/POS-PHASE4-RECOVERY-MONTHLY-REVIEW.md),[PT-39](docs/POS-PHASE4-PART19-URDU.md). SuppliedID/session/defaults/cache/check-query-outputraces/oldpaperclipboard remain limits. Parentadmin/session/record/fault/concurrency/files/cloud/Windows/installer/fullPhase4 OPEN;3–6furtherintegratedrounds conditional. Samebranchdocs+commit/push+actualremoteverify mandatory. No fake shop posts/installer. Earlier notes chronological.

## Latest — v0.96.0 Grebe: portion18 current Customer collection / doctor-profit / rep access; Windows OPEN

Customer Collect and rep Save now resolve current active same-role own-module actor INSIDE existing Tx before record lookup/write/Audit;stored actor name. Current Customers before doctor/lifetime-profit query,Profit/main independent;Products for companyrep. Ordinary collection/statement needs no Cost/Profit/main. Fresh Page account/profile,typed collection receipt preserved,current reader label;stale selection/receipt/status cleanup,profit cachedraw masks and nominal3s Loaded/Unloaded timers for Customer/Doctors. Only relevant flag reloads;profit-only changes preserve authored edit/rep forms.689baselinefiles/112otherCoreServiceData hashes exact;8Customer+5Rep SQLblocks exact;CustomerBalanceAt/month/loyalty/movements/types tail exact. Blackbox/Audit/BookCheck/Shell/Tax/backup/stock/returns/pricing/permissiondefaults unchanged.24newfacts/1765C#casesUNRUN;85static/403grammarfiles4328calls8434refs0issues;13negative mutations rejected/restored;13syntheticSQLiteprobes and Pythonbackupmodel6roundtrips24negatives PASS,not runtime. [Trace](docs/POS-PHASE4-CUSTOMER-CURRENT-REVIEW.md),[PT-38](docs/POS-PHASE4-PART18-URDU.md). SuppliedID not authenticatedsession;settingscache/defaults/check-queryraces/oldfile limits remain. D-115 only focused menu request retained;no new BookCheck work. Remainingoutputs/Tax/parentadmin/session/fault/concurrency/files/cloud/Windows/installer/fullPhase4 OPEN;rough3–6furtherintegratedreview/result rounds conditional,not guarantee. Samebranchdocs+commit/push+actualremoteverify required. No fake live-shop posts/installer.

## Latest — v0.95.1 Plover: D-115 focused Black box menu visibility

Owner requested only the small menu change, not BookCheck/Audit internals. Shell uses existing AuditHistory.CheckAccess successful+true (current Audit + Cost + Profit + mainON), not Audit checkbox alone;permission help updated. BookCheck/allAuditservices/SQL/records/backup/layout unchanged. Menu rebuild on new sign-in;no instant live-menu rebuild/force-close added. One regression fact/all8grantcombinations/mainOFF/restore/deactivation;1741C#cases/Windows UNRUN;84static PASS,3menu source mutations rejected/restored;existing2syntheticAudit/BookCheckSQLprobes PASS,not runtime. [Scope/Windows steps](docs/BLACK-BOX-MENU-VISIBILITY.md). FullPhase4/installer open;SupplierD-114 unchanged;everyportion docs+samebranchcommit/push/remoteverify required. Earlier status entries historical.

## Latest — v0.95.0 Avocet: portion17 Supplier accounting exception B / D-114; Windows/fullPhase4 OPEN

Owner chose B: Suppliers module allows account purchases/paid/payable, statements/sharing, Pay and SR accounting even Cost/main OFF; purchase inference explicitly accepted (500+1500=2000, including SR total/quantity). Direct item/batch cost previews still Cost+main; separate masked quantity/pack SR preparation, CostKnownfalse not known0. Product Search/Get only SupplierReturn skips raw-cost prerequisite; Stock.PrepareBatchCost raw gate unchanged. Pay/Return resolve current active same-role Supplier actor INSIDE existing Tx; current stored audit name. Private SaveReturn-to-EOF exact;16originalSupplierSQL preserved+2prepSELECTs;684baselinefiles retained/112otherCoreServiceData hashes exact. Failed reads/module denial clear stale screen/selection/tray;cost-state change masks/rebinds retained quantity tray,nominal3s Loaded/Unloaded timer;profile sharing fresh Page.24newfacts/1740C#cases UNRUN;84static/402grammarfiles4293calls8353refs0issues;13negative mutations rejected/restored;12syntheticSQLiteprobes and Pythonbackupmodel6roundtrips24negatives PASS,NOT runtime. No secret/backup/schema/StockPolicy/Audit-writer change;nonfinancial permission defaults/cache/session/oldfile limitations remain. [Trace](docs/POS-PHASE4-SUPPLIER-ACCOUNTING-REVIEW.md),[PT-37](docs/POS-PHASE4-PART17-URDU.md). Remaining outputs/BookCheck/session/record/fault/concurrency/files/cloud/Windows/installer/fullPhase4 OPEN;estimated3–6further integrated review/result rounds,conditional. Board51/57done6partial NOT audit progress. Samebranch docs+commit/push+actualremote verification required;prose not publication proof. No installer/live-shop fake posts. Earlier status notes below are chronological; Supplier unanswered/known-cost-only tray notes superseded by D-114.


## Latest — v0.94.0 Cormorant: portion16 Stock Minus valuation/review gates; Windows/fullPhase4 OPEN

Current active same-role Stock reader before registry queries; independent Cost/main masks row raw valuation and aggregate with known/hidden labels. Raw ReviewNote is Audit details: BOTHfinancial/main or null/hidden; review date/person/state retained. Review keeps existing Stock delegation/no new cost prerequisite, rechecks current account inside Tx before bound product lookup/audit, records stored name. No stock/cost/episode/money mutation;4SQL blocks and FindEpisodes/helper tail exact. Active-view nominal3s small access/flag check, full reload only on relevant change; selected/details/totals cleared on denial, unsaved authored note retained.680baselinefiles/114otherCoreServiceData hashes exact; encrypted backup/Audit writer/migrations/financial posting unchanged.24newfacts/1716C#cases UNRUN;83staticchecks,401grammarfiles/4253calls/8282refs0issues;12negative source mutations rejected/restored (initial weak duplicate-CostKnown guard repaired);11syntheticSQLiteprobes+independentPythonbackupmodel PASS,NOT C#/Windows proof. [Trace](docs/POS-PHASE4-STOCK-MINUS-REVIEW.md),[PT-36](docs/POS-PHASE4-PART16-URDU.md). Source gates not session authentication/coherent settings snapshot/instant recall; existing nonfinancial permission defaults/error policy retained. Supplier policy/otheroutputs/session/fault/files/cloud/Windows/fullPhase4 OPEN. No installer/live-shop fake posts. Samebranch docs+commit/push/actualremote verification required; estimated3–6review/result rounds conditional on Windows findings. Board51/57done6partial is NOT audit completion.


## Latest — v0.93.0 Shearwater: portion15 password-encrypted backup SOURCE IMPLEMENTED; Windows gate OPEN

D-113 password A now wired through manual/automatic/full pre-restore safety/public SafetyCopy/rollback: bounded chunked platform AES-256-GCM .a11bak, fixed PBKDF2-SHA256600000, authenticated header/order/length/final SHA256. Current stored Owner setup/change+confirmation, unbound password controls; host current-user DPAPI under LocalAppData outside DB/settings/backup/audit. Missing/inaccessible credential fails with sign-in/page warning, no plaintext fallback. Original password prompt/new-PC file picker; local safety password independent of old source password, rotation preserves old packages. Authenticate/checksum before bounded ZIP/SQLite/staged photos/safety/live swap; sidecar guarantees retained, encrypted rollback. Explicit current-Owner-only UNVERIFIED legacy ZIP/DB; legacy/manual/safety copies retained, strict encrypted-auto retention namespace. Filename/date hints not authenticated; private plaintext staging best-effort cleanup NOT secure erasure; DB+photos not atomic snapshot, restore requires stopped shop activity.Board51/57 done,6partial (encrypted-backup F-36 deliberately reopened for PT-35);not audit progress.51new written cases/1692total C# UNRUN;82static checks and independent Python model6roundtrips/24negatives PASS, NOT C#/DPAPI/Windows/new-PC/crypto certification. Ten existing syntheticSQLiteprobes rerun; financial posting/Audit writer/bulk grants/migrations unchanged. [Trace](docs/POS-PHASE4-ENCRYPTED-BACKUP-REVIEW.md), [PT-35](docs/POS-PHASE4-PART15-URDU.md). No SDK/Windows/Inno, installer or live-shop fake posts. Supplier policy/session/StockMinus/other outputs/fault/files/cloud/fullPhase4 OPEN. Same-branch commit/push and actual remote verification required; this prose is not publication proof. Remaining estimate3–7review/result rounds, conditional on findings.


## Latest — v0.92.0 Bittern: portion14 explicit bulk-file gate / Audit metadata; password backup still NEXT

D-113 owner custom decision: reuse existing `import` key with checkbox “Allow Excel/CSV Bulk Export & Import”; owner default only, manager/staff need explicit owner grant (old explicit grants retained). Current active same-role Import reader;Products-page fallback removed. Editable products require Cost/main,mixed shop workbook both Cost+Profit/main;whole-file refusal,not masked0. Mandatory actorful upload previews before decode/lookups;fresh checks inside4Import Apply transactions and Workbook Apply. Explicit staff delegation replaces workbook rank-only exclusion;protected columns/settings/fingerprints/SQL preserved. Audit current reader returns metadata without entity/old/new/details unless BOTH financial grants/main;page+count exclude hidden fields from search. Fresh bound snapshot/CSV,not cached raw DTO;dedicated Import gate at all4CSV doors (lists/Audit/History/Books). History/Audit CSV remain projected report snapshots,not bulk-update templates. BooksCSV rereads current full report under bulk+bothfinancial+Reports-or-Audit;Books page policy separately OPEN. Nominal3s Loaded/Unloaded Audit/Import timers clear stale derived previews/refresh metadata;not continuous session/Settings coherency/oldfile recall.13Import+1Workbook+11BookCheck verbatimSQL exact;Audit writer/money-posting/Backup unchanged;105otherCore service/data baseline hashes exact,664baselinefiles retained.32newfacts/1641C#cases UNRUN;81staticchecks,393grammarfiles/4191calls/8125refs0issues;12negative source mutations rejected/restored;new actualAuditSELECT memorySQLiteprobe+9priorprobes PASS. GuideMD/HTML/PT-34 and D-113 updated. Owner chose A backup password;NO secret supplied/requested in chat. Encryption/credential store/authenticated format/manual-auto-safety-rollback/legacy recovery are approved NEXT,NOT implemented;current ZIP/DB backups are NOT confidential/tamper-evident. Supplier policy/StockMinus/otheroutputs/session/fault/files/cloud/Windows/fullPhase4 OPEN. No installer/live-shop fake posts. Docs+samebranch commit/push required;actualremote result proves publication. Expanded-scope estimate4–8rounds conditional on Windows findings.

## Latest — v0.91.0 Kingfisher: Phase4 portion13 purchase preparation/drafts; global rollout OPEN

Purchase Create requires current stored active same-role Purchases reader + independent Cost/main inside existing transaction before unchanged Save. CheckEntryAccess returns only ServiceResult;not a token. Draft purchase open checks before ReadRow/deserialization,save/update checks inside both transactions,post checks early/before terminal premark/again in Create even with supplied current input. No editable masked-zero input;cost denial refuses preparation. Summary list/discard remain current Purchases-only,type recheck on discard. Successful PurchaseResult CostKnowntrue/TotalLabel;default unknown hidden. VM masks retained unsaved line totals/cost/paid/status and disables saves/entry on next interaction or nominal3s Loaded/Unloaded timer;no permission-triggered clear/zero,restore shows original work with review message,not automatic save/reprice or mandatory confirmation. Fresh product selection/current pack read;failed selection cannot inherit previous medicine's rate. Purchase8/Draft8verbatimSQL exact;private PurchaseSave/helper tail exact;109otherCore service/data hashes exact,660baselinefiles retained.30newfacts/1609C#cases UNRUN;80staticchecks,391grammarfiles/4135calls/7986refs/0issues;12negative source mutations rejected/restored. New syntheticmemory `tools/check_purchase_preparation_sqlite.py`:36migrations/8actualdraftSQL,payload/boundID/marker/restore/finalize/discard/read-only/FK PASS;not C#authorization/transactionwrapper/duplicate/concurrency/WPF execution. EightpriorSQLprobes PASS. [Trace](docs/POS-PHASE4-PURCHASE-PREPARATION-REVIEW.md) and [PT-33](docs/POS-PHASE4-PART13-URDU.md),guideMD/HTML updated. Supplier paid+payable/PaySR policy still unanswered;StockMinus/audit/genericexports/session/fault/files/backup/cloud/Windows/fullPhase4 OPEN. Settings lifecycle/cache and dispatcher delay limit freshness;old objects/files/clipboard not recalled. No installer/live-shop fake posts. D-112 docs+samebranch commit/push required;actualGitresult proves publication. Remaining estimate3–7rounds conditional on Windows findings.

## Latest — v0.90.0 Dipper: Phase4 portion12 expense/goods outputs; global rollout OPEN

ExpenseService.List(user)/Today(user)/BuildVoucherDocument use current active same-role Cash reader before monetary queries. Goods drawing AmountKnown/GoodsCostKnown independently follows CostPolicy/main;denied raw goods amounts0/hidden labels in list/today/new voucher/result. Ordinary module-authorized cash expense/drawing amounts remain readable;CashOut total still expense+cash only,goods excluded. Failed Today uses CashKnownfalse hidden labels,not certified0. Bound voucher kind/type prevents goods→cash ID confusion;generic DB error safe. AddExpense/AddCashDrawing require current Cash account inside existing transaction before writes;AddGoodsDrawing resolves reader/cost inside Tx before unchanged SaveGoods then projects only returned result. Owner-only drawing policy retained;no new cost prerequisite to legitimate goods posting. UI consumes AmountLabel and clears old selected row on Load. Expense stock-category remains label-only,no stock receiving/payable. All12verbatim SQL blocks unchanged,SaveGoods exact;110other Core service/data hashes unchanged,656baseline files retained.28newfacts/1579C#cases UNRUN;79staticchecks,390grammarfiles/4098calls/7898refs/0issues;10negative source mutations rejected/restored. New synthetic memory `tools/check_expense_visibility_sqlite.py`:36migrations/extracted list/today/typed voucher SQL,cash32000 vs goods37035,entry3,kind/boundID/read-only/FK PASS;not C#/mask/VM/posting execution. SevenpriorSQLprobes PASS. GuideMD/HTML,PT-32 `docs/POS-PHASE4-PART12-URDU.md`,trace `docs/POS-PHASE4-EXPENSE-VISIBILITY-REVIEW.md` synchronized. Purchase entry/draft/results,ordinary Supplier paid+payable/PaySR policy,StockMinus/audit/generic exports/session/fault/files/cloud/Windows/fullPhase4 OPEN. Free-form notes/custom answers/prepared files not scrubbed/recalled. No installer/live-shop fake posts. D-112 docs+current-branch commit/push required;actual Git result proves publication.

## Latest — v0.89.0 Redstart: Phase4 portion11 stock/frozen valuation outputs; global rollout OPEN

Stock.History(user)/LossTodayPaisa(user) now require current active same-role Stock reader; row rawmoney0/hidden known flag, nullable today denied/errornull vs authorized0. StockTake.Current/History/Sheet/NotOnSheet require explicit current StockTake reader; independent CostPolicy/main masks raw line/session aggregates, found raw cost and new document net while preserving quantity/filter/status/pack metadata. BuildSheetDocument uses gated same-connection throwing private ReadSheet, not fail-empty public Sheet; generic DB error safe. No separate stock-take CSV builder exists; generic CSV/workbook still OPEN. Open/Apply/WriteOff wrappers check reader/cost inside transaction before writes and project only returned session/result, not internal frozen accounting; Apply remains owner-only. UI consumes known labels and clears stale session/history/rows on failed refresh. Exact unchanged Stock Save/helper tail and StockTake OpenInside/AddFound/Count/ClearCount/ApplyInside/Cancel/RefreshTotals/LoadSession;all9+18SQLblocks unchanged.109other Core service/data hashes unchanged,652baseline files retained.30new facts/1551written C#cases UNRUN;78static checks,389grammarfiles/4066calls/7764refs/0problems;12negative source mutations rejected/restored. New synthetic memory `tools/check_stock_valuation_sqlite.py`:36migrations/actual freeze-count-total/read SQL, frozen12345 despite later live99999,short37035/extra400/net-36635,read-only/FK PASS;not C#/projection/Apply execution. Six earlier SQLite probes PASS. Guide MD/HTML and PT-31 `docs/POS-PHASE4-PART11-URDU.md` synchronized;trace `docs/POS-PHASE4-STOCK-VALUATION-REVIEW.md`. Next expense/drawing history/results/vouchers,purchase entry/draft/results;Supplier paid+payable/PaySR policy still unanswered. StockMinus/audit/generic exports/session/fault/files/cloud/Windows/fullPhase4 OPEN. No installer/live-shop synthetic posts. D-112 docs+same-branch commit/push required; actual Git result proves publication.

## Latest — v0.88.0 Skylark: Phase4 portion10 batch read/fresh preparation; GLOBAL ROLLOUT OPEN

StockService.Batches now requires User + supported WriteOff/Expense/SupplierReturn purpose and current active same-role account/module before query. Independent CostPolicy/main masks raw CostPaisa and batch aggregate with CostKnown/hidden labels; operational metadata/expiry bands retained. New read-only PrepareBatchCost gates current reader/module/cost before reading active product + selected same-product active batch; no silent null-selection→first batch, supplier requires batch; positive-batch-else-product preview fallback retained. WriteOff/Expenses previews and manual supplier AddLine use fresh cost/stock/pack, refuse/hidden before tray mutation on failed/revoked/stale selection. No posting authorization token/reservation or recall of old rows/trays. Entire Stock WriteOff/History/LossToday/Save/helper tail unchanged;all7old SQL blocks retained;110other Core service/data hashes unchanged,648baseline files retained.28new facts/1521written cases UNRUN;77static checks,388grammarfiles/4034calls/7636refs/0problems;10negative source mutations rejected/restored. New synthetic in-memory `tools/check_batch_read_sqlite.py`:36migrations/extracted SELECTs,filter/order/zero/ID/read-only/next-read/FK PASS;not C#/permission/projection/VM execution. Existing5probes PASS. Guide MD/HTML updated, safe PT-30 `docs/POS-PHASE4-PART10-URDU.md`,trace/limits `docs/POS-PHASE4-BATCH-READ-REVIEW.md`. Stock History/today/results and expense history/vouchers/results still expose their unchanged monetary workflows; whole pages NOT certified private. Frozen stock-take outputs, purchase entry/drafts/results,supplier whole-account money/PaySR,session/fault/files/cloud/Windows/fullPhase4 OPEN. Supplier payment policy unanswered; settled separate grants unchanged. D-112 docs+current-branch commit/push required; report actual push result. No installer/runtime or production claim.

## Latest owner instruction — GitHub sync each portion / remaining work / test installer (2026-11-10)

Every future portion must update docs AND commit/push the current Arena branch; confirm actual Git success, never merely promise remote availability. Owner now authorizes a test installer, not production certification. Current remaining-work estimate is6–9 code-review portions plus1–2 Windows result/fix rounds (roughly7–11, not an upper bound); board52/57 is NOT audit90% completion. Financial routes/Supplier paid-payable policy/session-record/fault-concurrency/files-backup-cloud/full guide/Windows remain open. Detailed Urdu plan and safe installer prerequisites: `docs/REMAINING-WORK-AND-TEST-INSTALLER-URDU.md`. This Linux checkout has no dotnet/Windows/Inno; no active workflow and Actions run count0, Actions settings API403. Updated `tools/ci/build.yml` is a non-active Windows build/test/optional installer-artifact template, NOT an executed pipeline or produced exe. No installer artifact or production safety claim. Source checkpoint f36a349 and history-preserving merge ce1e543 successfully pushed to origin/arena/b4b7bf7b-area11a. Remote formerly1ec8220;57 overlapping historical conflicts resolved to the already checked cumulative v0.87 snapshot, merge tree exactly equals f36a349; no force-push, no branch switch. Whole-branch publication includes accumulated prior source/docs changes, no generated binaries/shop data.

## Latest — v0.87.0 Waxwing: Phase4 portion9 purchase invoice / expired-stock reads; global rollout OPEN

PurchaseService.BuildInvoiceDocument now requires current active same-role Purchases reader before record lookup; independent CostPolicy/main switch masks line amount AND Total/Paid/Due (no Paid+Due reconstruction), retaining identity/quantity/batch/date. SupplierLedgerService.ExpiredBatches retains current Suppliers gate and masks raw CostPaisa/valuation with CostKnown; authorized genuine0 remains known. SuppliersViewModel.AddExpired re-reads bounded500 current selection and refuses failed/missing/unknown-cost before tray mutation. Prepared trays/files are not revoked, manual SR/ledger/Pay/Return and supplier payment policy unchanged/open. No posting/schema/formula changes: Purchase8/Supplier16 SQL blocks unchanged; Purchase Create/Save tail and Supplier code outside ExpiredBatches exact;44 data/financial hashes unchanged,643 baseline files retained.24 new facts/1493 written C# cases UNRUN;76 static checks,387grammarfiles/3993calls/7539refs/0problems;10 negative source mutations rejected/restored. New synthetic in-memory `tools/check_purchase_read_sqlite.py`:36 migrations/actual invoice/expired SELECTs,filter/boundID/read-only/FK PASS; independent Python display model is NOT C# projection/permission execution. Existing BookCheck/permission-inspector/Extra/time SQL probes PASS. Guide MD/HTML lessons08/17/31/35 synchronized; `docs/POS-PHASE4-PURCHASE-READ-REVIEW.md` trace/limits and `docs/POS-PHASE4-PART9-URDU.md` PT-29. Purchase entry/drafts/results,generic batches,supplier whole-account money,stock/expense/audit/workbook/exports/stale/session/Windows/fullPhase4 OPEN. Settled independent Profit/Cost checkboxes remain. No installer/live-shop fake posts/commit/push; updated source not promised via remote Pull.

## Latest — v0.86.0 Reedling: owner-requested permission inspector UI (D-111); backend rollout OPEN

New custom response requests dedicated financial/ledger group, hover summaries, double-click scope and live per-permission assignment list. D-110 independent Profit/Cost keys retained, not combined by example label. Sensitive group: existing Profit,PurchaseCost,Suppliers,Customers keys; all other modules separate and each appears once. All modules have shared PermissionDocumentation summary/scope/prerequisites/explicit rollout limits. Owner-only PermissionInspectionService uses narrow users/grants/settings SELECTs, active supplied/current owner, parameterized key, local deferred transaction with explicit Dapper transaction; no secrets/writes. Shows assigned grant/source vs inactive/main-switch blockers, eligible financial grant still needs relevant page. Modal refresh nominal3s/manual, clears stale people on failed/revoked-owner refresh and detaches timer on close. Checkbox pointer single-click delayed by Windows GetDoubleClickTime; double-click cancels toggle and opens details; native Space + Details fallback, old-selection pending objects cannot save. Existing audited Set path persists grant; no grant semantics/default/schema/financial service changes. 20 new facts/1469 written C# cases UNRUN;75 static checks,386grammarfiles/3962calls/7465refs/0problems;10 negative mutations rejected/restored. New isolated `tools/check_permission_inspector_sqlite.py`:36 migrations,actual SELECTs,read-only/nullable defaults/parameter/FK and coherent2connection snapshot/next-read changes PASS, not C#/Dapper/WPF/session.110 pre-existing Core service/data hashes unchanged,632 baseline files retained; BookCheck/Extra SQLite PASS. Updated guide MD/HTML, safe PT-28 `docs/POS-PHASE4-PART8-URDU.md`; trace/limits `docs/POS-PHASE4-PERMISSION-INSPECTOR-REVIEW.md`. Main OFF does NOT disable entire ledger module; supplier financial masking/payment-policy question not answered by new UI request. D-110 invoice/ledger/batch/stock/expense/audit/workbook/export/stale/session/fullPhase4 rollout OPEN. Actual old Windowsv80 four failures all identified, newer patched Windows run pending. No installer/live-shop fake posts/commit/push; newer files not claimed on remote Pull.

## Latest evidence update — complete v0.80.0 log received

All FOUR failures now confirmed: CounterAvailability cashier False→True; BookCheck total-vs-lines count3→4; MissingAndTooMuch expected500→0; CSV rows4→5. Existing v0.85.1 fixes cover the corresponding source issues; no further old log request needed. Reported run4failed/1333passed/1337total,1m46s belongs to old v0.80.0, not a successful patched rerun. Updated1449-case Windows run remains pending; newer source unpushed. Full evidence `docs/WINDOWS-V080-TEST-REPORT-REVIEW.md`. Supersedes earlier 'two omitted failures' notes below; D-110 rollout/Phase4 still OPEN.

## Latest — v0.85.1 Stonechat: actual Windows v0.80 failure response; D-110 rollout still OPEN

Owner supplied actual Windows/net10.0 v0.80.0 run:4failed/1333passed/0skipped/1337total,1m48s. Visible only BookCheck CSV stack (line368) and CounterAvailability cashier quote False→True (line87); other two failures UNCONFIRMED pending full original test.log. Count matches that build, not a short-count stale-DLL diagnosis. Source fixes: Counter fixtures used owner ID1 relabelled staff; now genuine rows/explicit manager EditRate grant, stock tests grant rates before stock denial. PricingAllowanceService.Read now refuses inactive caller and stored-role mismatch before grants/defaults (NOT session authentication). BookCheck snapshot mismatch was Expected0/Found whole bill, inflating WorstPerDocument; now final vs original-minus-Extra, correct Rs5/Rs3 gap/direction. New snapshot bills have four findings/five CSV rows; legacy NULL still three. Detector retained, exact monetary expectations not relaxed; no posting/schema/history change. Runner findstr now accepts indented test failure names.4 new facts/1449 written cases UNRUN here;74 static checks,379 grammar files/3931calls/7334refs/0problems. New `tools/check_bookcheck_snapshot_sqlite.py`:36 migrations/actual SQL,new-vs-legacy counts,Rs5/Rs3,Rs1 snapshot-only,valid Extra/FK PASS on synthetic memory only; not C#/CSV/.NET. SQL bug mutation and role-gate mutation rejected/restored; Extra/time SQLite scripts PASS. No .NET SDK/Windows here. Full report `docs/WINDOWS-V080-TEST-REPORT-REVIEW.md`. Preserve owner's original log before rerun overwrites it; ask full four failure blocks. No commit/push/installer/live-shop fake entries; newer workspace is NOT promised on remote Pull. D-110 everywhere rollout/Phase4 pending unchanged; historical notes below remain chronological.

## Latest — v0.85.0 Plover: phase4 portion7 — D-110 financial visibility checkpoint, GLOBAL ROLLOUT OPEN

Owner's latest explicit **“keep both seprat checkbox”** supersedes D-109: separate View Profit (`profit`) and View Purchase Cost (`purchasecost`); common existing `profit.showMargins` switch gates BOTH, plus relevant page module. Only owner administers; manager/Reports alone no cost. Manager default-deny both; owner financial overrides honored/editable while other owner modules stay protected. Financial reads resolve current active/same-role DB account and deny on DB failure; not session authentication. Main switch owner-only before/inside Settings transaction, UI-only denied, workbook locked, manager ordinary Settings save omits key. Named routes catalog/History/Reorder/DeadStock/ReportTotals/quote use independent cost/profit raw projections and known flags/hidden labels. Product margin projected before rawcost0 (no fake100%); item editor uses fresh separate quote flags. Product preparation missing cost/main ON refuses rather than feeding fake0; masked catalog cost cannot open edit form. **NOT everywhere complete**: purchase invoice/supplier-ledger/batches, stock-take/stock-minus/expense/audit/workbook/other exports/stale objects remain to migrate. Do not claim global cost secrecy or re-ask settled checkbox policy.24 new facts/1445 written C# cases UNEXECUTED;73 static checks,379 grammar files/3921 calls/7318 refs/0 problems;12 negative mutations rejected/restored; isolated Extra/time SQLite checks PASS (not C#/Windows).6 services' verbatim SQL blocks unchanged; Sale Create/posting/compute tail unchanged;40 migration/posting/time/Database hashes unchanged;626 baseline files retained. Current guide MD/HTML reconciled, PT-27 `docs/POS-PHASE4-PART7-URDU.md`; full trace/remaining routes `docs/POS-PHASE4-FINANCIAL-VISIBILITY-REVIEW.md`. Phase4/session/finance/stock/files/cloud/Windows/full36-lesson audit OPEN. No installer/live-shop fake posts/commit/push; prior dirty work retained. Historical notes below describe former policies, D-110 is authoritative now.

## Latest — v0.84.0 Lapwing: phase4 portion6 — definitions/time correction, audit IN PROGRESS

Existing owner-only rule enforced: CustomField Add/Update/SetActive/Move resolve live active owner INSIDE transaction before duplicate/target/no-op and audit stored owner name. Public List/Values/DescribeValues resolve current account/module; management/inactive list verifies owner. Public SaveValues revalidates in transaction and passes resolved reader to audit/helper; normal permitted cashier answers retained. Delegated internal parent answer helpers intentionally unchanged: parent authorizes/owns transaction; full parent review OPEN. TimeCorrection.CanFix/ListBills validate current DB owner; Apply revalidates owner and reads/plans/writes/audits in ONE immediate Database.Tx, removing detached pre-write planning window. Offset/minute/legacy/payment shift policy, created_at and money unchanged; no UI signatures changed.20 new facts,1421 written UNEXECUTED;72 static checks,12 negative source mutations rejected/restored;377 grammar files/0 reported member problems. No .NET SDK/Windows/xUnit/WPF/hardware execution. New `tools/check_time_correction_sqlite.py` independently executes36 migrations/actual source SQL in synthetic TEMP DB: immediate-lock second-writer refusal, audit-fault atomic rollback, created_at/money/old-new audit/FK preservation; not C# concurrency/session proof. Existing Extra SQLite history/BookCheck/B560540/FK PASS.12+4 verbatim SQL blocks unchanged,36 migrations/Sale/Return/Purchase/Database hashes unchanged;622 baseline files retained. Main36-lesson Urdu MD/HTML exact parity; PT-26 `docs/POS-PHASE4-PART6-URDU.md`; matrix/limits `docs/POS-PHASE4-DEFINITION-TIME-REVIEW.md`. Next SAME phase: delegated parent/write/session/record boundaries, Reports DeadStock valuation policy (D-109 only History/Reorder; do not silently expand), finance/stock/concurrency/fault/files/backup/cloud/full guide/Windows. Not arbitrary-ID authentication, full DB-error fail-closed, instant session/in-flight/preview/file revocation or whole audit PASS. Prior dirty work preserved; same branch, no reset/stash/checkout/commit/push, installer or fake live-shop posts.


## Latest — v0.83.0 Snipe: phase4 portion5 — historical cost/snapshot readers, audit IN PROGRESS

Owner explicitly chose management-only History purchase rate/total and Reorder last cost after everyday example (D-109); do not re-ask. Existing page module still required. ProductHistory masks denied raw purchase rate+total+aggregate, exposes known flags/hidden labels, and applies to VM/print/WhatsApp/PDF/CSV (both numeric CSV cells empty). Reorder LastCostKnown distinguishes unknown/denied from authorized actual zero; stock/minimum/suggestions/messages unchanged. SnapshotReadAccess resolves current active DB account/role-kind/module for History.Load,Reorder.Report,Dashboard.GetSnapshot,Report.Build/Days; Dashboard preserves Pos OR Reports. Actorless public Days bypass now requires reader/ServiceResult and global+Profit gate; no compatibility bypass.24 new facts,1401 written UNEXECUTED;71 static checks,12 negative source probes rejected/restored.376 grammar files,0 reported member problems; no .NET SDK/Windows/xUnit/WPF/hardware run.2/3/14/10 verbatim SQL blocks unchanged,36 migrations and Sale/Return/Purchase source hashes unchanged,618 baseline files retained; isolated SQLite history/BookCheck/B560540/FK PASS, not C# runtime. Main36-lesson Urdu MD/HTML reconciled, safe PT-25 `docs/POS-PHASE4-PART5-URDU.md`, evidence `docs/POS-PHASE4-SNAPSHOT-REVIEW.md`. Report DeadStock.ValuePaisa remains existing Reports-authorized batch-cost valuation: explicit next policy/review item, NOT closed by D-109; Dashboard supplier/customer aggregates and report purchase totals unchanged. Reorder SetLevel/RecordOrder writes, CustomFields/TimeCorrection/session/finance/concurrency/files/cloud/full guide/Windows remain OPEN. Not arbitrary-ID authentication, full error fail-closed, immediate in-flight/session/preview/file revocation or absolute cost secrecy. Operational receiving/SR/stock/expense costs and existing profit grants unchanged. Preserved prior extensive dirty work; same branch, no reset/stash/checkout/commit/push, installer or fake live-shop posts.


## Latest — v0.82.0 Godwit: phase4 portion4 — catalog reader/cost projection, audit IN PROGRESS

Same approved phase4. ProductService Search/SearchSmart/Get now require current active reader and purpose/module; exact/token/fuzzy/Get share projected results. Counter/PR hide raw catalog cost; Catalog cost requires management; existing module-authorized receiving/SR/stock/expense preparation keeps necessary cost. Margin additionally requires global+Profit permission and labels retail denominator. Desktop callers pass _user; masked zero cannot open product editor. ReportTotals masks denied raw sale/restock cost without changing monetary SQL.20 new facts,1377 total written UNEXECUTED;70 static checks;9 negative source probes rejected/restored. No .NET SDK/Windows/xUnit/WPF/hardware execution.34+14 verbatim SQL blocks,36 migrations,SaleService/ReturnService unchanged from portion start; isolated SQLite history/BookCheck/B560540/FK PASS, not C# runtime. Main36-lesson Urdu MD/HTML reconciled with exact body parity; safe PT-24 `docs/POS-PHASE4-PART4-URDU.md`; evidence `docs/POS-PHASE4-CATALOG-REVIEW.md`. NOT arbitrary-ID authentication, new capability grants, full DB-error fail-closed, immediate session/in-flight/preview/file revocation or absolute cost secrecy. Operational costs remain available under existing authorized modules, whose policies are unchanged. Next SAME phase: Reorder.LastCost/ProductHistory purchase rows/Dashboard/report/export projections, CustomField/TimeCorrection/session, then finance/stock/concurrency/fault/files/backup/cloud/full guide/Windows. All613 portion-start files retained; prior extensive dirty work preserved, no reset/stash/checkout/commit/push. No installer or fake live-shop posts. Full phase4 remains OPEN.


## Latest — v0.81.0 Curlew: phase4 portion3 — ledger readers/profit boundary, audit IN PROGRESS

Same authorized phase4. Customer/Supplier ledger List/Page/Statement/month/bulk/expired read APIs require User first; no actorless public fallback. New LedgerReadAccess resolves current active DB account, rejects snapshot-role mismatch, checks Customers/Suppliers using current User. Customer PAY receipt revalidates reader. Customer List/Page mask denied raw profit with ProfitKnown under global+permission policy. Existing UI print/PDF/WhatsApp/month/bulk callers now propagate _user; existing tests preserve explicit owner context and financial expectations. No posting/monetary SQL/schema/history/Extra B/cost-floor policy changed.20 new facts,1357 cases written UNEXECUTED;69 static checks; no .NET SDK/Windows runtime here. Narrow evidence `docs/POS-PHASE4-LEDGER-REVIEW.md`, Urdu PT-23 `docs/POS-PHASE4-PART3-URDU.md`, main36-lesson MD/HTML updated. Per-module grants/defaults and Permission error policy unchanged; an owner Suppliers grant remains supported. NOT arbitrary-caller authentication, full DB-error fail-closed, instant in-flight/session/preview/file revocation or whole-layer cost secrecy. Next SAME phase: actorless catalog safe-vs-authorized cost data/callers, raw report/reorder/product-history/Dashboard projections, custom fields/time correction/session, then finance/stock/fault/files/cloud/guide/Windows. At turn start HEAD was base805626e with prior0.80 source262 changed/untracked paths; preserved all pre-existing work, no reset/stash/checkout. New changes saved on current branch; no commit/push claim for this portion. No installer authorized.


## Latest — v0.80.0 Ibis: phase4 portion2 — Settings/native fields/profit projections, audit IN PROGRESS

Same approved phase4, not an installer. Fixed missing Settings App name & icon section0 and SelectedTabIndex stale clamp6 (Fields7 opened App words); all eight existing contents/indices retained, WPF proof pending. NativeFieldPolicy List/SetRequired verify live active DB owner; write check inside transaction BEFORE no-op; current stored owner name used in acknowledgement/audit (existing fixture assertions updated accordingly). Critical confirmation and rollback remain. Doctors now use ProfitPolicy global+permission, ProductHistory.Load zeroes denied raw sale profit rows/aggregate instead of only hiding UI/export; stored snapshots and all financial arithmetic unchanged. **1337 written cases (+12),68 static checks; no SDK/C#/Desktop/WPF execution here.** Method-specific matrix `docs/POS-PHASE4-ACCESS-REVIEW.md` explicitly leaves HIGH PRIORITY actorless CustomerLedger/SupplierLedger/catalog reads, raw costs, stale sessions, CustomFields/time-correction, finance/concurrency/files/cloud and full guide/Windows evidence OPEN. No mathematical-secrecy/authenticated-session/full-audit claim; no Permission read-error/HasOpenDrawer/factory-recovery/compatibility policy changes. Updated main36-lesson offline MD/HTML for bounded actions; Urdu test steps `docs/POS-PHASE4-PART2-URDU.md`. Next portion of SAME phase prioritizes actorless read contracts/callers and cost/profit projections, not a repeat of Settings repair. No installer authorized.


## Latest — v0.79.0 Tern: phase4 portion1 — owner/secret/photo boundaries, comprehensive audit IN PROGRESS

Owner's next authorized phase4, not an installer. This portion traces26 routes (25 AddPage + Dashboard wordmark),8 Settings contents including nested Fields, and all36 guide lessons in `docs/POS-PHASE4-EVIDENCE.md`, with T=trace/F=focused review and explicit15-dimension remaining work; NOT a full audit PASS. Fixed live active-owner DB checks inside Auth CreateStaff/SetSecret/SetActive, Permission Set/Reset, recovery save and protected brand/icon/focus/basis settings transactions; audit uses current owner name for Auth/Permission. Reset clears alternate password/PIN; missing targets refuse, all owner deactivation blocked. Recovery hash+nonsecret audit atomic/cache after success; generic recovery-key writes blocked, factory area11 recovery unchanged. Shared photo filename resolver now protects thumbnails/gallery/bulk covers/full-size/avatar/cover choice, no historical row/file deletion; not a symlink/reparse-point guarantee. TestDatabase seed confirms existing owner fixtures remain legitimate. **1325 written cases (+25),67 static checks; no .NET SDK or C#/Windows execution here.** SQLite proof separate and memory-only. Approved finance/Extra B560+540, actual-cost floor, legacy HasOpenDrawer/Permission read-error defaults, compatibility data unchanged. Next SAME phase: Settings index0 has no shell section (reachability discrepancy), direct-service/stale-session/cost projection matrix, finance/stock/duplicate faults, inputs/backup/cloud, full tutorial action reconciliation + Windows. No full security/runtime certification. Urdu test/remaining guide: `docs/POS-PHASE4-TEST-URDU.md`. No installer authorized.


## Latest — v0.78.0 Avocet: approved phase 3 — sale-level Extra Discount, return policy B (Windows pending)

Owner's `next` authorized phase3; after an everyday example owner explicitly chose **B**: A560+B560=1120, Extra20, paid1100; first item refunds560, last is capped540, never proportionally reprice original products. Owner alone configures each person's separate enabled flag/rupee cap (no automatic grant even owner); current active-account allowance re-read on quote/post. Extra is one absolute amount AFTER all ordinary line/bill discounts, rounding and points. It is NEVER spread into rates/quantities/sale-item discounts or line totals; those remain unchanged. Existing per-line actual-cost floor remains, and final sale-level payable must also cover total allocated purchase cost, owner included. More / split → Extra Discount → Apply/Remove; owned confirmation shows pre-extra/extra/final, repeated Apply replaces not adds; changed-but-unapplied entry blocks completion. Hold/draft preserve/revalidate; new cart after clear/post/park starts0. Migration036 additive with historical pre-extra NULL/extra0, historical money unchanged. Transaction stores pre-extra/extra/final, final payment/credit/change/points earning and dedicated audit. Receipt/reprint/Bills show separate amounts (Extra is mandatory even with ordinary discount line hidden). Overall/day/shift/cash/profit use final total; customer aggregate subtracts Extra once; category report has a separate negative unallocated allowance row. Product/top-item figures explicitly BEFORE bill Extra; no invented allocation. Books check reconciles sum of unchanged items minus Extra and the header/snapshots. Return preview/save both use original item value then remaining final bill/collected-money cap, with explicit Extra/earlier-refund warnings. Existing already-paid no-bill PR workflow retained, linked-bill warning added, later invoice refund cap preserved; no universal no-bill overpayment certification. **1300 written cases (+30), 66 static checks; no .NET SDK, no Core/xUnit/Desktop/WPF runtime here.** Independent Python SQLite proof executes all36 scripts and actual BookCheck SQL on synthetic memory-only data, verifies historical preservation and deliberate snapshot-corruption detection. PT-22 and phase3 Urdu test/disable guide added; main36-lesson guide updated. Phase4 full page/15-point audit is NEXT, NOT completed. No installer authorized.


## Latest — v0.77.0 Sandpiper: approved phase 2 — per-person pricing/item editor (Windows pending)

Owner's next authorized ONLY phase 2 of `docs/POS-NEXT-REVIEW-PLAN-URDU.md`. Dedicated owner-only per-person panel in Settings → Staff saves independent manual rate-edit/reduction, profit-discount, selling-total-discount and one-bill basis-override allowances. Existing/new non-owner accounts with no row start denied (manager role is not a grant); owner can configure self too. Core reads current active account/allowances per quote/post, caps line and bill adjustments, audits owner changes; UI-only settings and native workbook bypasses are blocked for protected pricing policy. New `discount.billBasis` defaults to profit for existing shops' future bills (035), ignores retired inert `discount.mode`; owner Settings may choose retail. Allowed Counter basis override prompts and resets to Settings default after clear/park/post; retail bill >5% asks BEFORE every post, Core requires and consumes transient confirmation, JSON drafts never retain it. Cart remains read-only deliberately; double-click/Enter opens an owned proposal editor, quoted by Core before Apply. Normal / manual final rate / profit item % / retail item % are mutually exclusive; adjusted rows never receive bill %; reset returns normal, further Add creates/merges only normal lines. Manual cap is against current reference selected-unit retail (1200,20% → max240/min960); without catalog reference, explicit rate permission still required and cost floor applies, but there is no percentage reduction to measure. Actual FEFO batch cost is mandatory even for owner/legacy lock-off; excessive percentage now REFUSES instead of silent clamp. Rounding/points redistribution also protects each allocation's cost. Authorized owner/manager sees actual allocated cost/gross profit/selling-margin in editor, direct hidden-cost quote fields masked. Profit-based totals can inherently imply cost to someone granted that discount; visibility is not mathematical secrecy. Migration035 is additive: sale/line pricing snapshots and held-cart modes/basis, old monetary rows unchanged; drafts keep metadata and revalidate, returns continue from stored net. **1270 written cases (+30), 65 static checks; no .NET SDK, no xUnit/Desktop/WPF execution here.** Actual SQLite migration scripts checked independently. Existing historical retail/clamping/optional-floor test expectations updated to approved policy, not blindly retained. Phase 3 NEXT: sale-level Extra Discount without rewriting product rates/line discounts. Phase 4 full page/15-point review is NOT done. Full guide, phase-2 test/rollback steps and PT-21 updated. No installer authorized.


## Latest — v0.76.0 Osprey: approved plan phase 1 — POS space/keyboard (Windows proof pending)

Owner approved the consolidated four-phase plan with “next”; ONLY phase 1 implemented. Owner selected the reserved compact search pane (B), not A. Removed Counter's duplicate title/subtitle/cashier block (shell identity/navigation unchanged); Refresh moved into fixed footer actions. Quiet 32-DIP-minimum, 9-DIP-rounded, softly tinted buttons include a visible keyboard-focus cue. Initial active/unblocked view load focuses search; successful Add gestures restore search without refocusing on every property change. Results row Enter/double-click use the same AddCommand once (repeat Enter ignored, photo buttons/headers/empty space excluded), cell focus avoids accidentally opening the photo gallery. Search textbox Enter is STILL exact-barcode-only. Shift+arrows move through ordered visible sections (search entry → matches when present → cart → optional details/parked → customer/payment/discount → cash/complete → actions); hidden sections skipped, cart edits committed first, open combos closed. Native caret/list/grid arrows and Tab remain; button arrows stay within their section; Enter toggles AutoPrint without invoking Complete. Esc in an open ComboBox belongs to that list first, and hiding focused results returns to search. **No financial ViewModel, Core service/model/migration, receipt or pricing calculation changed.** **1240 written cases unchanged, 64 static checks; Windows build/xUnit/keyboard/DPI/PT-20 pending.** A dedicated source gate covers phase 1; source gates are not WPF runtime proof. Phase 2 NEXT: per-person owner-only permissions, item editor (including cart double-click/Enter) and profit/retail/line exclusion calculation. Phase 3: sale-level Extra Discount (do NOT rewrite product rates/discounts). Phase 4: page-by-page 15-point review and guide reconciliation. All approved detail is in `docs/POS-NEXT-REVIEW-PLAN-URDU.md`; the plan does not override immutable old releases, it supersedes earlier draft questions. Current discount still uses full-selling-total legacy behavior; new financial decisions are NOT implemented by this UI release. No installer authorized.


## Latest — v0.75.0 Kestrel: POS layout trial B (final choice and Windows proof pending)

Owner explicitly requested “tryal b”. Search now has a permanently reserved narrow pane BESIDE the wider Cart, not an overlay. Its width is responsive (1* capped at 340 DIPs vs Cart 2.4*); blank search and successful Add/scan leave the pane empty with a prompt, never a whole catalog. Matches are one-column stacked cards (photo/name/strength/pack/stock/rate/salt/rack), so the narrow pane needs no nine-column horizontal table. Optional details/held carts open temporarily over the cart area, constrained to its width, not as a third permanent width-consuming pane. Compact fixed actions, customer/payment/discount, total/cash/change/F4, open-draft indicator and success modal are retained. Search/scan/permissions/financial ViewModel and Core service/model/migration code are unchanged from A. **1240 written cases unchanged, 63 static checks; Windows build/xUnit and visual PT-19 pending.** Trial A remains v0.74.0 Marlin (`cfbc68d`); no owner preference or PASS for either has been supplied. Next: owner compares A/B and chooses final (or requests adjustments). Profit/total discount setting, future-bill profit default for existing shops and total-basis >5% before-save confirmation are approved but STILL QUEUED. THIS release still uses the former full-selling-total discount; historical bills unchanged. Installer only on بنا دو.


## Latest — v0.74.0 Marlin: POS layout trial A (not final; Windows/owner proof pending)

Owner wants to TEST BOTH layouts, first transient search results now, then a small standing search panel on next, and choose the final layout later. Trial A removes the always-visible catalog column: blank query shows no products or hidden selection, typing opens a bounded in-window results overlay, and successful Add/scan clears it. Barcode Enter remains exact-only; fuzzy results are labelled and require human Add. Cart owns the main area; fixed compact actions (Park / Save draft / Open drafts / Parked carts / Reprint / More) sit with routine customer/payment/discount and total/cash/change/F4 outside scrolling content. Optional doctor/points/extra answers/new customer and held carts open mutually-exclusive side details; split selection opens its inputs. Search returning no rows does not mistake a deliberately blank query for an empty shop. Failed barcode adds retain their real refusal status. Existing stock, permissions, sale modal and printing remain; **NO discount calculation/default change in this UI trial**. Core service code is unchanged. **1240 written cases (unchanged), 63 static checks; no Windows build/xUnit or visual pass here.** Next on owner's next: trial B; then final layout choice. Discount decisions are approved but QUEUED: owner-selectable profit/total basis, switch existing shop's FUTURE bills to profit, total-basis >5% confirmation before each save; historical bills untouched. Current release still calculates the former full-selling-total discount. Installer only on بنا دو.


## Latest — v0.73.0 Laurel: reachable checkout, real F4, owned success popup (Windows pending)

Owner's Heather screenshots show the checkout controls below the 1366px-wide short screen and an almost invisible cart. Confirmed cause: the payment ScrollViewer lived in an Auto-height row and measured its whole long stack, starving the cart's star row. Fixed: narrower catalog/wider checkout, two bounded star rows for cart/options, and a separate fixed footer with total/cash/change/Complete sale/status. All other controls remain scrollable. F4 previously existed ONLY as button text; now a preview key handler commits rate edits, suppresses repeat keys and invokes the SAME guarded command. Re-entry is blocked through special-price dialogs, printing and confirmation. Owner selected an owned modal success window: tick, invoice, total, cash received, very large change, paid/due and honest print status. Done/× only dismiss; they cannot save/print twice. Existing sale.successPopup and AutoPrint choices stay independent. Core result adds committed cash-tender/assumption metadata (blank tender retains legacy exact-cash assumption; online/card/credit never pretend to be cash). Receipt, stock, discount and real product data unchanged. Replaced the small obsolete inline confirmation state, not an unrelated program. Product strength/pack/base-unit explanation with four examples added to the Urdu guide; product fields/values were NOT changed. **1240 written cases (+6), 62 static checks; no Windows build/xUnit or visual pass here.** Next: owner rebuild/reinstall, full 1240-case Windows log and PT-17 short-screen/F4/modal/print proof. Installer only on بنا دو.


## Latest — batch 2, portion 4: Urdu tutorial delivered (documentation only)

Owner's `next` authorized the final tutorial portion. [Offline, printable Urdu tutorial](docs/USER-GUIDE-URDU.html) and [editable Markdown source](docs/USER-GUIDE-URDU.md): **36 lessons**, all navigation pages and Settings groups, with the complete option summary FIRST and separate step-by-step detail SECOND. Source-reviewed against v0.72.0 views/view-models and relevant services; not a claim of observed Windows behavior or owner comprehension/acceptance. Covers cashier/owner workflows, missing price vs stock, no availability text on receipts, mixed supplier-payment recording, Fields' real scope, stock reconciliation, backup/restore risk, cloud limits and deferred LAN. HTML is self-contained RTL, mobile/print styled, has lesson links, no scripts or network assets. No application/build/color/test-count change: source remains v0.72.0 Heather, **1234 written cases**; its Windows run and physical checks remain pending. Next: owner reads/asks about lessons and provides Windows/physical evidence; setup/production Phase 6 ONLY on explicit بنا دو. Earlier “tutorial queued” notes are history, not the current task.


## Latest — v0.72.0 Heather: batch 2, portion 2 (Windows/physical pending)

Final clarified owner decision supersedes the earlier negative-stock answer: zero/insufficient stock blocks EVERY role, including owner and manager (D-93 remains unchanged). Both missing price and unavailable stock trigger ONE Counter-only popup per live bill. Clearing, posting, parking or loading another cart resets it; price is not repeated in the warning. If stock exists, an owner/manager may enter the existing custom rate even when catalog retail is missing; cashiers cannot. No receipt/chit warning or layout change; discounts unchanged. Core reads live stock, excludes expired stock, and combines repeated products and pack units. Quote/Create independently retain stock and below-cost checks. Seven new Core facts, **1234 written cases; 61 static checks**. No .NET SDK here: Windows build/xUnit and physical proof pending. Next on owner's "next": batch-2 portion 4, full Urdu tutorial. Installer only on explicit بنا دو. v0.70.0's 1227/1227 is prior evidence, not proof of this version.


> **WIP handoff, 12 Nov 2026:** Read [`INCOMPLETE-WORK-HANDOFF.md`](INCOMPLETE-WORK-HANDOFF.md) first on branch [`arena/b4b7bf7b-area11a`](https://github.com/Dr-Adil-Abdullah/AREA11a/tree/arena/b4b7bf7b-area11a). Owner batch 2 portion 2/4 - Counter-only popup in v0.72.0 Heather (1234 cases, Windows/physical pending; final answer retains D-93 for every role; receipts unchanged); portion 4 Urdu tutorial next; Purchase crash repaired in v0.71.0 Heron (Windows/physical pending); v0.70.0 Claret Fields warn-once save Windows GREEN 1227/1227; v0.69.0 Mallard de-workshop (Windows/physical pending); v0.68.0 Jasper wrong-clock batch fix (Windows/physical pending); v0.67.0 Charcoal true tabs + lockdown chrome + v0.66.0 Crimson kiosk + v0.65.0 Gold cleanup + v0.64.0 Pine installer + v0.63.0 Copper failures + v0.62.0 Moss money audit + v0.61.0 Taupe dead-code/passwords + v0.60.0 Basalt lockdown + v0.59.0 Aegean fixes (Windows/physical pending); v0.66.0 Windows 1206/1206 green, v0.58.0 was 1163/1163; all master portions 4-18 code-complete; physical verification pending. Older status and approval statements below are historical. This branch is not a tested release.


## Latest handoff — v0.54.0 Dusk

Production Phase 2 shipped (dead-code review + password doors, owner's word) — removed 5 dead methods + 14 dormant keys (`QuietSettingsTests` retarget, workbook leg to `expiry.levels`); kept `discount.mode`/`stock.allowNegative`/`stock.warnNegative` (legacy retention); Staff-tab PIN/password reset via `SetSecret`; login `RecoveryWindow` + `RecoverOwner`/`SetRecoveryWord` (factory area11, hashed own word, shared throttle, word never in black box). **1189 written cases, 57/57 static; Windows build/xUnit and physical checks pending.** v0.60.0 + v0.59.0 also pending. v0.58.0 Windows 1163/1163 green. All master portions 4-18 code-complete; production plan in `docs/PRODUCTION-PLAN.md` (phases 1-2 done, 3-6 gated).


## Latest handoff — v0.43.0 Umber

Portion 4 code complete: photo-never-required decision implemented across definition, validation, creation and UI layers; legacy rows untouched and non-blocking; workbook reviewed safe. **974 written cases, 57/57 static; Windows build/xUnit and physical checks pending.** Portion 5 approved next; Portion 17 paused.


## Latest handoff — v0.42.0 Kyanite

Owner approved master Portion 3. A list projection omits tag IDs; the product editor now fetches the complete product before editing, so an ordinary save does not silently remove tags. ProductService refuses creating/replacing nonempty tags without a primary while allowing no-category/no-tag and untouched legacy tag-only records. Primary-only financial reports, genuine data and quantities remain unchanged. **929 written tests, 57/57 static; Windows build/xUnit and PT-14 WPF/owner proof pending.** A raw SQLite tag-only/Uncategorised scenario is not the owner's exact reproduction. Workbook category changes recheck tags on preview/apply; CSV import creates products without tags. Category put-away intentionally unlinks the primary and can leave other tags; owner review remains pending. Baltic owner 921/921 is previous evidence; portions 4–15 need approval.


## Latest handoff — v0.41.0 Siderite

Owner approved Portion 2 via NEXT and selected both Edit button/double-click; lack of Counter permission now selects Dashboard, not Baltic's first permitted page. Product editor is modal, uses existing ProductService, protects unsaved form/extra answers with explicit default-No close/put-away warnings, and keeps a created ID after save. **922 written cases, 57/57 static checks; Windows build/xUnit and PT-13/PT-12 WPF checks pending.** Owner's Baltic 921/921 Core/Tests is prior evidence only. Portions 3–15 await separate approval; do not treat PT02-POS-01 as fixed.


**Latest owner evidence:** Baltic v0.40.0 Windows Core/Tests **921 passed / 0 failed / 0 skipped / 921**, 1m14s, ALL GREEN. This does not prove Desktop/WPF build or PT-12. Owner selected Dashboard as fallback without Counter permission; existing Baltic code needs adjustment. For Portion 2, owner selected both an Edit Product button and row double-click; coding approval remains separate.

## Latest handoff — v0.40.0 Baltic, master Portion 1

Owner approved Portion 1 via NEXT. Counter-first selection is permission-filtered; fallback is first permitted ordinary page, then Dashboard (owner confirmation pending). Dashboard remains accessible by Area11 wordmark, not a standalone module. Returns/Partners/Doctors/Import-Export page tabs use header controls over the original tab items; Settings was already hosted. 921 cases written; 57/57 static checks pass. **No Windows/WPF build, 921-case run or PT-12 owner verification here.** Owner reported 918/918 without identifying the build; do not attribute it to a version. Remaining portions 2–15 require approval; retain later testing feedback and prioritize safety. Roadmap: `docs/MASTER-CHECKLIST-ROADMAP.md`.


## Latest handoff — v0.39.1 Admiralty

Owner Windows Tourmaline Core/Tests: **916/918 passed, 2 failed, 0 skipped**. Two test-only fixes correct the 029+030 migration count/ledger and `@id` binding in the draft constraint test; production rules remain unchanged. **57/57 static checks pass; Windows 918/918 rerun and PT-11 remain pending.** Owner permits proceeding on an approved portion while physical results arrive later; urgent financial/data-loss risks take priority. Part 1 header/navigation is next, but the exact new checklist requirements are missing and must be clarified; do not invent UI changes.


This file is for **any AI coding agent** that is given only the repository link (the owner's rule
U-13). Read it fully before touching code; it is short on purpose.

Owner: Dr. Adil Abdullah (does not program). Product: **Area11**, an offline pharmacy POS +
inventory for Windows. Language: talk to the owner in **Urdu or English matching his message -
never Roman Urdu**. Code, database and UI stay in **English**.

---

## 1. Start here (10 minutes)

0. **[`TAKEOVER.md`](TAKEOVER.md) - the complete brief for a new agent.** State, what is left, the
   non-negotiables, the eight-file release bump, the traps, and the first message to send the owner.
1. [`HANDOFF.md`](HANDOFF.md) - orientation, next tasks, traps.
2. [`docs/PROGRESS.md`](docs/PROGRESS.md) - every feature: ID, state, files, test, "done when".
3. [`docs/OWNER-DECISIONS.md`](docs/OWNER-DECISIONS.md) - the owner's decisions (Urdu, authoritative).
4. [`docs/RULES-MATRIX.md`](docs/RULES-MATRIX.md) - his 116 numbered rules and where each lives.
5. [`docs/AREA11-MASTER-SPEC.md`](docs/AREA11-MASTER-SPEC.md) - the blueprint. Sections 3 (rules),
   5 (data), 11 (pricing), 12 (billing), 14 (printing), 15 (returns), 34 (rebuild protocol).
6. [`docs/BUILD-ON-WINDOWS.md`](docs/BUILD-ON-WINDOWS.md) - how the owner builds it.

Then run the checkers (below) and pick the first ⬜ or 🟡 task from `HANDOFF.md` §4.

## 2. Hard rules

0. **Document every change, and change the colour with it.** Two standing orders from the owner:
   (a) anything a future session would need to know goes into this repository - `HANDOFF.md`,
   `docs/PROGRESS.md`, `docs/VERSIONS.md`, the doc comment above the code - so that the app can be
   dropped at any moment and any agent can continue from the link alone;
   (b) every code change ships with a **new brand colour** (`docs/VERSIONS.md`), because the owner
   tells builds apart by colour on his own screen.

These come from the spec (§3, §5) and from bugs already paid for. A change that breaks one of them is
rejected even if it "works".

1. **Money is `long` paisa**; quantities are **`double`** (the schema stores REAL). Never `decimal` -
   Microsoft.Data.Sqlite turns it into TEXT and `SUM()` breaks.
2. **Bill total = sum of line totals.** Round once (`Money.RoundDownWithCostGuard`), then spread the
   difference over the last allocation. Never re-round the total afterwards.
3. **Round down only, never below purchase cost** (Z-11).
4. **Negative stock is retired by D-93 (implemented in v0.35.9 Onyx), superseding U-25/U-30 for new transactions.**
   Every ordinary decrement must use `StockPolicy.Decrease` inside its immediate transaction; never add a raw
   subtraction, settings bypass or owner bypass. Sales reserve repeated products/shared FEFO batches
   cumulatively, exact zero is valid, and failures roll back completely. Historical negatives stay readable
   and are reconciled only through finite physical counts and audited corrections, never silent zeroing.
5. **Permissions are enforced in `Area11.Core`**, keyed on the signed-in `User`. Hiding a button is not
   a permission. Owner-only actions: dismissing alerts, applying stock-take, restoring backup.
6. **Never delete business rows.** Use `active = 0`. Audit rows and sales are permanent.
7. **Migrations are append-only**, run inside `BEGIN IMMEDIATE`, and re-check `_migrations` after the
   lock is taken. Add `029_*.sql` for the next change; never edit an existing file.
8. **Views contain no SQL and no business logic.** Services own every rule and every transaction; a
   service method takes `User` when the rule depends on permissions.
9. **Never modify the original Next.js app** (`Dr-Adil-Abdullah/Area11`) - it is only a behaviour
   reference.
10. **Everything editable** (E-01): no hard-coded shop name, discount limit, printer width, wording or
    colour. Settings come from the `settings` table via `SettingsService`. **Release identity:** the shell
    wordmark and sign-in build label must visibly identify each release; `BuildInfo.WindowTitle` is the
    release wordmark (`Area11` + code name), not the shop alias. D-96 originally fixed the wordmark to
    `Area11`; the owner's later standing instruction to change the visible release name supersedes that
    fixed-label rule. `brand.appName` remains owner-customizable: seed new shops from the release wordmark,
    but never overwrite an existing shop's saved alias during a release bump.

## 3. Layout you must respect

```
dotnet/Area11.Core/      no UI references - Data, Models, Services, Utils
dotnet/Area11.Desktop/   WPF + MVVM only - Views, ViewModels, Resources, AppServices
dotnet/Area11.Tests/     xUnit; TestDatabase = in-memory SQLite + all migrations + seed
docs/                    spec, decisions, progress, rules matrix, schema, build guide
tools/                   check_repo.py, build_rules_matrix.py
```

Three projects only (owner's D-17). Do not add a fourth.

Wiring a new screen: service → property on `AppServices` → stable page entry in `ShellViewModel.NavItems`
(and its permitted module/context collections) guarded by `_services.Permissions.Can(user, Modules.X)` →
`DataTemplate` in `ShellWindow.xaml` → view + view-model. The Phase-1 header has no left-sidebar fold state.

## 4. Verify before you claim anything works

```bash
python3 tools/check_repo.py              # C# syntax, XAML/XML, bindings+resources, migrations, tests, docs links
python3 tools/build_rules_matrix.py --check
```

`check_repo.py` uses `tree-sitter` when available and falls back to brace balance when not. The agent
sandbox has **no .NET SDK**, so a WPF build can only be done by the owner; never say "it builds" unless
you actually ran `dotnet build` on a machine with the SDK.

## 5. Asking the owner

- Only when a decision truly blocks progress, and never twice about the same thing.
- Ask as **multiple choice**: `سوال / Question:` then `ممکنہ حل / Possible Options:` A/B/C/D, all
  questions in one message, each option a workable solution (not "whatever you prefer").
- Explain the concept in plain Urdu **before** asking; warn about money/accounting risk explicitly.
- Record every answer in `docs/OWNER-DECISIONS.md` as the next `D-xx`, then follow it.

## 6. Definition of done (spec §30.4.1, owner's U-14)

1. `python3 tools/check_repo.py` is clean (or its only complaints are pre-existing and explained).
2. A test covers the rule you touched, or `PROGRESS.md` says why it cannot.
3. `docs/PROGRESS.md` is updated (state, files, test).
4. `tools/build_rules_matrix.py` status map is updated and the matrix regenerated.
5. `HANDOFF.md` §4 still names the real next task.
6. Commit message names the feature: `F-13: receipt + instant ESC/POS print`.
7. Push. The owner's rule U-23: **every change reaches GitHub**, code and documents both.

Never commit `data/`, `*.db`, `*.log`, `bin/`, `obj/` (`.gitignore` already covers them) and never
commit a real shop database.

## 7. House style

- C# naming: `PascalCase` public members, `_camelCase` private fields, no abbreviations.
- Comments explain **what and why**, never how the code works line by line.
- One `try/catch` policy: services catch, log through `LogService`, and return
  `ServiceResult`/`ServiceResult<T>` with a message the cashier can act on. No empty catch, no
  exception text shown raw to the user.
- Prefer a method that already exists. Reuse beats elegance (owner's R-01…R-10).
- Keep UI text in English; keep it short enough for a 58 mm receipt.

## 9. Releasing a version (the colour rule)

The owner tests each build himself and keeps several copies of the folder, so every release gets a
new colour and a version number. Nothing may be shipped without it:

1. next colour from the palette in `docs/VERSIONS.md` (never repeat the previous one);
2. set `Version`, `CodeName`, `BrandHex`, `BrandDarkHex`, `BrandSoftHex`, `ReleasedOn` in
   `dotnet/Area11.Core/Utils/BuildInfo.cs`;
3. paint the same three colours on `BrandBrush` / `BrandDarkBrush` / `BrandSoftBrush` in
   `dotnet/Area11.Desktop/Resources/Theme.xaml`;
4. add the row to `docs/VERSIONS.md`;
5. `python3 tools/check_repo.py` - it fails if the three disagree;
6. commit with the version in the message;
7. **if you touched the feature board** (`docs/PROGRESS.md`), run `python3 tools/make_checklist.py` -
   it rebuilds the owner's printable tick-list (`docs/CHECKLIST-URDU.md` / `.html`) from the board,
   and gate #43 refuses a commit where the two disagree. The owner asked for that page by name
   (D-91): he ticks it with a pen, so a stale mark is worse than a missing one.

**Tests may only use public code.** `check_repo.py` fails if a test names an `internal` type: the
sandbox cannot compile, so a CS0122 would otherwise reach the owner's PC (it did, in v0.2.1). Write
tests through the public service methods and a real bill in `TestDatabase`.

## 8. Current state (update this line if you finish a phase)

> **v0.171.0 (Poppy `#8A3324`) — حصہ ۵ (کارٹ مقدار) — PT-131 / D-125 (owner «نیکسٹ», 2026-11-30): counter cart quantity editing.**
>
> * Scope by owner's decision, nothing more: type any decimal; +/- buttons step only by the managed
>   unit's stored step (`units.qty_step`, migration 041; default 0.25; whole-only rows default and require a whole step ≥ 1);
>   zero quantity needs confirmation (typed or button) before a row is removed; an empty/partial/negative box never becomes zero;
>   a line may never exceed on-hand stock (base units); whole-only base demand must stay whole.
> * Manage units gained the step field (core `ProductService.AddUnit/UpdateUnit` accept `qtyStep`, default 0.25; D-125 validation).
>   Box/strip move as whole packs (step 1); the typed box is unrestricted decimals. No financial formula, quote or posting path changed.
> * New Core projection `QuantityStep` (pure logic); 17 new public cases (`QuantityStepTests.cs`) — expected total 4368;
>   lexical contracts (cart selection, unit edit-concurrency) kept green; static checks 156/156.
>   Windows CI run 46683906821 = SUCCESS (Release build + 4368/4368 cases, SKIP: 0). Physical-Windows acceptance is still open, as always.
>
> **v0.174.0 (Hibiscus `#8A3324`, Poppy) — حصہ ۹ پہلا حصہ (صرف فیصلہ-آزاد صفحہ وار پیش نظارہ) — PT-134 (owner «نیکسٹ», 2026-12-01):** new `PagePreviewWindow` hosts the exact same `FlowDocument` the Windows driver gets (`WindowsDocumentPrinter.Build`, ISOA4 reference 740×1040); «Pages / صفحہ وار» button in the print preview window (three doors); every click rebuilds (cancel/revoke ⇒ nothing previewed); thermal stale-copy bug fixed (`freshSingle`); WindowsPrintSmoke 11→16 checks; no financial/receipt/PDF/export changes; **expected total stays 4383**. Windows CI **46768614525 green** (run on `413f551`; Release build + synthetic tests + extended 16-check WPF page smoke). PDF/export Urdu and the remaining privacy closings are NOT in this slice — owner decisions A/B open; Part 9 is NOT complete. Physical acceptance open.
>
> **v0.173.0 (Lantana `#8A3324`, Poppy) — حصہ ۷ (کاؤنٹر/پروفائل/چھانٹی/کاروباری تاریخ) — PT-133 / D-127 (owner «نیکسٹ», 2026-12-01; name Lantana, Poppy stays the release colour per D-126): the counter gain, the uniform person card, the supplier ordering and the business-date ruling.**
>
> * Scope by owner's decision, nothing more: **«Full screen»** is its own Settings tick (`lockdown.fullscreen`) - plain maximize + taskbar hide only,
>   zero away detection/prompts/telemetry, fully decoupled from the screen lock (`lockdown.focusGuard`); both may run, both are owner-only audited switches (receipt-verified, `SetUiOnly` refuses, silent writes refused); off until the owner opts in;
>   applies at window open and at once on Settings Save; a fullscreen-only minimize is pulled back with no episode.
> * **POS:** the approved cart columns (Item/Unit/Qty/Rate Rs/Pricing) were already there - unchanged; the search box gained a clear (×) button, visible only when the box has text, button in shared English style.
> * **Purchases:** the supplier picker is ordered - directory-related suppliers on top (preferred first, freshest genuine purchase first), the rest below in the usual name order. **Nobody is hidden and nothing is refused; only the order changes.**
>   New Core `GetSupplierDirectoryRanks()` + `SupplierDirectoryRank`; on a read failure the old alphabetical list stays. The «Add supplier» path is unchanged.
> * **Uniform person card** (`PersonCardView.xaml`): photo or initials, name, ≤3 muted lines, one big metric on the right - now on the Customers and Suppliers heads, and on the Doctors tab for the selected row (new grid row; card collapses until a row is picked - called out for the owner's review).
>   **Edit/Photos… buttons stay exactly where they were - never inside the card (owner's word).** F-42 extra fields unchanged; receipt/PDF, layout and financial logic untouched.
> * **Every button** (all four shared styles: Primary/Ghost/SidebarBrand/HeaderNav) dipped with an `IsPressed` trigger - 0.96 scale + opacity dip; no glow/tick/shake; success/failure stays with the existing status text.
> * **Business date:** stays **the current local date** (`Clock.Today()` -> `TimeSource.Now`, D-92 rules; online-checked when reachable, PC clock otherwise). No owner-settable business date, no override key - verified none exists; nothing changed.
> * New Part-7 pure-static story only: Linux sandbox has no dotnet; **`tools/check_repo.py` 156/156 PASS**; 60/60 focus-guard + 53/53 main-settings negative probes PASS;
>   **2 new public assertions** (full-screen gate in QuietSettingsTests; FullscreenKey case in FullscreenSaveOutcomeTests) -> expected total **4383** (RUN-TESTS EXPECTED updated). Windows CI 46711014159 green - never claim green before the run; physical-Windows acceptance is open, as always.
>   Owner rulings (2026-12-01, in reply to "next"): the `check_repo.py` PersonCardView DependencyProperty-aware edit is **kept with owner approval**; Part 7 physical acceptance happens BEFORE Part 9; Part 9 starts only after the open-limits list is answered — see `docs/PART-7-ACCEPTANCE-URDU.md` and `docs/PART-9-OPEN-LIMITS-URDU.md`.
>
> **v0.172.0 (Poppy `#8A3324`) — حصہ ۶ (پوری ایپ تھیم) — PT-132 / D-126 (owner «نیکسٹ», 2026-12-01; owner ruled 2026-12-01: Poppy stays the release colour and the default): the owner can now re-tint the whole app.**
>
> * Scope by owner's decision, nothing more: four palettes (Poppy = release colour/default — owner's 2026-12-01 ruling; Marigold, Neem, Neel = new coordinated choices),
>   each in Light AND Dark (eight choices); dark mode covers every page/grid/dialog/button/selected row; receipts stay white paper;
>   the guide's own theme and the fixed dark sidebar rail are untouched.
> * Settings → "App name & icon" tab gained an owner-only Appearance group (8-row ListBox, live apply, no new tab);
>   selection saves with the main Settings atomic transaction as owner-only `appearance.theme` (registry-validated;
>   SetUiOnly refuses it). Opening Settings re-applies the saved theme, so an unsaved preview never survives.
> * Runtime switch = mutating the shared SolidColorBrush instances from Application.Resources (`AppThemePainter.cs`);
>   applied BEFORE the first window (App.OnStartup). Corrupt/missing row → Poppy Light + one log line; the row is NEVER rewritten by reads.
> * All hard-coded page hexes converted to new/existing theme tokens (grid headers, selected row, field, hover, scrim, ghost, ListBoxItem).
> * New Core projection `AppTheme`; 13 new public cases (`AppThemeTests.cs`) — expected total 4381. WCAG AA (≥ 4.5) pinned per pair per variant.
> * Windows CI run 46711014159 is green for this release (Release build + synthetic tests); physical-Windows acceptance is open, as always.
>
> **v0.170.0 (Gardenia `#215967`) - گائیڈ فیچر — فیصلے ۶+۷ (owner «نیکسٹ»): reading-order previous/next buttons and a breadcrumb context menu.**
>
> * Decision 6 (گائیڈ دو بٹن) — implemented only as scoped: a bottom reading bar with «پچھلا»/«اگلا» follows the authored
>   depth-first reading order (new read-only Core projection `GuideReadingOrder`; structural Back untouched; Back Button
>   stays the only Back). Bounds: first topic disables «پچھلا», last topic disables «اگلا»; Home shows both disabled.
>   Reading order tests: 8 new public cases (candidate total 4351). Focus stays on the invoked button (or Back/reader at the boundary).
> * Decision 7 (راستہ کا مینو) — implemented only as scoped: each breadcrumb chip keeps its exact left-click route; a separate
>   ContextMenu (right-click, Shift+F10 or Application key) offers «یہاں جائیں» (same route), «عنوان کاپی کریں» and
>   «راستہ (path) کاپی کریں»; clipboard failure degrades to a status message, never a crash. The FlowDocument/Reader copy/paste code path is unchanged by this change.
> * Colour/theme/content of the app are unchanged apart from the mandated per-release brand colour: Gardenia `#215967`,
>   dark `#163C47`, soft `#E7F1F3` (icon regenerated via tools/make_icon.py). No financial formula, SQL migration or business
>   rule changed. Windows CI green (run 46676105222, conclusion success); physical acceptance (owner's PC, DPI/layout/focus)
>   and the reading bar measurements are open, as always.
>
> **v0.169.0 (Heliotrope `#463D63`) - حصہ ۴ (Portion 4) — cash routes only: durable identity on واپسی/وصولی/سپلائر ادائیگی/خرچ/مال نکلنا; 4343 expected cases; Windows CI green (runs 46631066984 + 46631077159, conclusion success).**
>
> * Scope by owner's decision («نیکسٹ»): the DIRECT money routes only — ReturnService.Create, CustomerLedgerService.Collect,
>   SupplierLedgerService.Pay, ExpenseService.AddExpense, ExpenseService.AddDrawing (cash + goods). Sale, purchase, stock-take
>   and stock-minus review are **not** in this portion (deferred). Document drafts untouched and still authoritative; the
>   durable identity runs alongside, never instead of them; financial formulas, historical bills and committed identities
>   are unchanged.
> * Every wired route: BeginComposed (own Tx A) before the business transaction; the write + `Complete` commit atomically
>   in that same transaction; the stored result replays (original code/receipt, "not saved again" warning) on any retry with
>   the same identity; different details are refused; confirmed rollback marks the identity `failed` (retry allowed) — rollback leaves it pending, it never lies about committed data; the startup sweep (part 3) marks it `unknown` and only
>   the owner/manager resolves it — with per-operation wording in the sign-in prompt now.
> * The checker is unchanged: the counter-integrity gate keeps its literal `return Save(connection, input, reader);` requirement —
>   a local bridge in `ReturnService.Create` forwards the operation identity into `SaveCore` so the Tx → RequirePostingReader → Save order is intact.
> * Sale = Build 0.169.0 Heliotrope (colour/icon/Theme/Directory.Build.props/RUN-TESTS/SEND-REPORT/START-AREA11.bat all bumped together).
>   §8's Tourmaline line below remains the historical Phase-1 record.

> **v0.39.0 (Tourmaline `#7A1F5C`) - D-99 master checklist Phase 1 schema/data contracts; 918 written cases in 71 files and 57 static checks.**
>
> * **Approved scope:** Q1=A local draft-only incomplete records, Q2=C preferred+historical suppliers,
>   Q3=A no-expense-allocation profit definition, Q4=C configurable manual/automatic sync. Only Phase 1
>   is implemented: migration 030, typed native-field/draft/catalog/supplier/drawer contracts, seven
>   later-phase settings and cloud format-3 parent ordering. Phases 2–7, bulk-print/WhatsApp/profit UI
>   and the automatic-sync scheduler are not approved/implemented by this slice.
> * **Isolated rebuild is not D-77's demo shop:** `IsolatedTestCopyService` is absent from `AppServices`.
>   It needs exact confirmation, a dedicated marker and a local non-live folder; it refuses unmarked,
>   network and reparse-point paths, takes an untrimmed SQLite technical snapshot, validates staged
>   migrations and has a recovery path. It invents no bills, purchases, payments or stock. Destructive
>   and fault tests stay in temporary isolated copies; genuine books and D-93/PR rules are untouched.
> * **Verification boundary:** all **57/57 static checks** pass with real C# grammar/member resolution;
>   887 SQL statements prepare and **17/17 raw SQLite rehearsal groups** pass (30 migrations, 42
>   application tables + ledger, two views, REAL quantities). Tourmaline has **918 written cases**, but
>   no local .NET/WPF runtime exists. Require **`ALL GREEN - 918 of 918`** and PT-11 on the owner's PC;
>   do not call this compile, xUnit, real-cloud, printer or physical evidence.
> * **Previous Windows xUnit proof:** Cobalt v0.38.0 reported Failed 0, Passed 900, Skipped 0, Total 900
>   in **1 m 4 s** on 29 October 2026; Zircon previously passed 883/883 in 1 m 10 s. These are historical
>   results, not Tourmaline, Desktop/WPF, PT-01, PT-10 or PT-11 proof. Retained physical checks remain open.
>
> * **The correct Obsidian commit `cb2e321` passed on the owner's Windows PC:** Failed 0, Passed 860,
>   Skipped 0, Total 860, in 1 m 17 s. The banner was v0.35.18 and the runner printed
>   **`ALL GREEN - 860 of 860 cases passed, failed: 0`**. This closed the earlier xUnit gate and verifies
>   both workbook fixture repairs together with the retained PR allocation repair. This is earlier
>   **860-case** evidence; the later Zircon/Cobalt results are above. Recording these results changes no code.
>
> * **Green tests do not close the separate live checks.** The board remains 52/57 done with five
>   owner-action rows, and the matrix remains 92 done / 4 partial. Keep T-10 🟡 until real Excel
>   open/edit/preview/apply/re-import proof; E-12/S-05/Z-05 still need their Windows walk-throughs,
>   and real Supabase proof remains separate. No new WPF-window, real-Excel or real-cloud evidence is
>   inferred from the test run. D-93 stock/money and PR cancellation rules are unchanged.
>
> * **Earlier verification is not backfilled.** Paprika really reported **837 passed / 14 failed / 851
>   total**, and Quasar's 853-case target was not executed. Cypress 789/789 is now an earlier green
>   run, not the latest. Cobalt's **900-case** suite is owner-verified on Windows; the current Tourmaline
>   **918-case** suite still needs its own run, and PT-01/PT-10/PT-11 remain separate. Do not start master
>   Phases 2–7 or another feature stage without the owner's separate approval.
>
> * **Physical testing and authorized repairs are in progress.** PT-01 passed; PT-02 is **PASS — owner
>   confirmed 29 October**, with product saves and Black-box entries confirmed. All findings, owner
>   decisions and PT-03/PT-04 instructions live in **`PHYSICAL-TESTING.md`**. On 27 October the owner
>   said **“fix the things”**, authorizing the recorded fixes in safety order. Backup destination/recovery,
>   shift cash/alert, rate/sale feedback and the CAT-01/NAV-01/UNIT-01/PHOTO-01 source batch changed; at
>   that Spruce checkpoint the written suite was **883 in 68 files**, all **52 static checks** passed,
>   and the owner ran **883/883** on Windows (`94723e5`). Those are historical results, not Aurora proof.
>   `aedb65d` fixes the owner's reported AlertKindTests compile error. Prove the new
>   catalog/unit/navigation/photo workflows with genuine transactions and keep each physical verification
>   separate. The POS blank/dashes report still needs exact reproduction evidence. **next** still means
>   the next test portion. Cobalt's 900-case/55-check, Aurora's 892-case/54-check and Zircon's
>   883-case/53-check inventories are historical release evidence, not the current Tourmaline inventory.
>
> * **v0.35.5 repairs one policy mismatch and two stale test fixtures.** The owner's v0.35.4 run proved
>   the correct tree (**769 passed, 3 failed, 772 total**). A sign-in ahead of the PC clock now keeps
>   the session on the safe hard-cap answer rather than the shorter idle countdown. Two Shift tests
>   now open the drawer before billing instead of asking `TestData.Sales()` to open it and then opening
>   it again; the production second-open refusal is unchanged. No schema or test-count change (772).
>   Static checks pass, and the owner's Windows run then passed **772 of 772 in 56 s**.
>
> * **The old AlertService mapping report did not reproduce against current code.** `qty_base` is
>   SQLite `REAL`, `ProblemRow.Qty` is C# `double`, and all seven alert sources have passing tests in
>   that 772-case run (including low-stock REAL values 1.0 and 2.0). No cast or production file was
>   changed. Do not "fix" it to `long`; a fresh v0.35.5+ crash report is needed if it recurs.
>
> * **v0.35.4 fixes the delivery gate, not a shop rule.** `START-AREA11.bat` accepted only `main` and
>   a retired Arena branch, so it refused the correct current branch before building. The active
>   `WORK_BRANCH` is now declared once and accepted beside `main`; other branches remain refused.
>   No schema or test-count change (772 cases). It has not been compiled or executed here.
>
> * **v0.35.3 repairs cross-instance numbering and rollback.** `NumberingService` reads the counter on
>   the caller's connection; `WriteCounter` no longer mutates memory that SQLite cannot roll back.
>   Three public-service tests cover independent settings instances, rollback and repeated numbers in
>   one transaction (772 cases). The schema did not change. **Not compiled or executed here:** the
>   owner must run `tools\RUN-TESTS.cmd` and see `ALL GREEN - 772 of 772`.
>
> * **v0.35.2 fixed what the owner's run found.** (1) `RunTrail.Append` used `File.AppendAllText`, which
>   writes **no line end**, so every step glued onto the previous one and the trail was one enormous
>   line - four `RunTrailTests` failed on his PC and were right. It now uses `AppendAllLines`.
>   (2) The installer stopped after `Print spooler: running.` with *"Parameter set cannot be resolved
>   using the specified named parameters"*: the icon and **Add or remove programs** blocks are now
>   plain .NET (`Directory.EnumerateFiles`, `Registry.LocalMachine.CreateSubKey`), each in a `try/catch`
>   that says what it could not write and carries on, and the top-level catch prints **`Where : line N`**.
>   Both rules are in `check_repo.py`, each proved by putting the fault back.
> (3) **Tarragon is a fresh codename**: v0.35.1 repeated *Ultramarine*, which v0.5.0 had used in
>   2026 - a codename is a version marker, so re-using one makes two different builds look alike.
>
> * **v0.35.1 fixed the first line that did not compile.** `RunTrail.Begin` built its `Folder :` header
>   with `Safe(AppContext.BaseDirectory)` while `Safe` takes a `Func<string>` - CS1503, and the owner's
>   build stopped there. **Why it escaped:** v0.34.0 was never compiled here, and the static checker
>   resolves member *names*, not argument *types*. The checker now refuses any `Safe(` in `RunTrail`
>   that is not handed a lambda, and the fault was put back once to watch it fail. The lesson for every
>   later round: when a helper takes a delegate, call it with a lambda - and never assume a v-number
>   was compiled just because the checker is green.
>
> * **The time is taken, not assumed.** `TimeSource` asks a time server on a background thread
>   **before the first window** (1,500 ms, three servers), keeps one correction
>   (`online - computer`), and `Clock.Now()` applies it - so every bill, audit line and shift stamp
>   follows one answer, and no service had to learn about the internet. No answer means this PC's
>   clock, the question is repeated **every 20 minutes**, and an answer more than **two days** out is
>   refused as a wrong answer rather than drift.
> * **The 12-hour ceiling is not a setting.** `SessionPolicy` holds the owner's idle choice from
>   Settings *and* the cap; the frame checks both every 30 seconds; a click or key press postpones
>   the **idle** clock only; the last 15 minutes are named in the top bar **with the clock that will
>   fire**. A session that ends this way closes the frame and shows the sign-in window.
> * **No bill without a drawer.** `SaleService.Create` refuses without an open shift, so no page -
>   present or future - can save one. The counter shows a card **over** its page (the cart survives)
>   with **Open a galla now**. A drawer left open by a forgotten session is **never closed by the
>   program**: a note (`SessionHandover`) blocks the counter until a person counts it, because only a
>   counted amount may close a drawer.
> * **A test that bills opens the drawer.** `TestData.EnsureDrawerOpen` (called by `TestData.Sales`
>   and `SaleTests`) opens a zero-float shift, so every bill in the suite goes through the real door.
>
> **v0.34.0 (Smalt `#003399`) - a heartbeat, and a button that cannot take the counter down.**
>
> * **An absence is not evidence.** `%TEMP%\Area11\binding-errors.txt` is written only when WPF
>   raises a real binding complaint, so its absence means *no complaint* - and a run that never
>   reached the window leaves the identical empty folder. On 23 Oct 2026 that ambiguity cost the owner
>   a false alarm. An absence is only evidence when its cause is knowable, so the program now writes
>   **`%TEMP%\Area11\last-run.txt` on every start**, before the first window, and adds one line per
>   named step. *No file = it never started*; the last line says how far it got.
> * **Diagnostics never live in the shop folder.** The trail goes to the temp folder, because the shop
>   folder can be the second counter's SMB share and can be off. The same rule as `BindingWatch` and
>   the crash pointer (D-62, D-78).
> * **The heartbeat must not become the crash.** Every write is wrapped in one unfiltered catch and
>   the file is capped (`MaxLines = 140`, keep the header and the tail, print how many lines were
>   dropped). Nothing here may throw: a heartbeat that stops the till is worse than no heartbeat.
> * **A failed button belongs to the button.** `RelayCommand` used to let the exception reach the
>   dispatcher, which replaced the **whole page** - a failed Save took the cart with it. Both command
>   kinds now run through `CommandGuard.Run`, which catches, writes the crash report through the same
>   `CrashLog`, logs one line, and raises an outcome the frame turns into a banner **above** the page.
>   The page is not rebuilt.
> * **Never guess about the data.** The banner says which button failed, that the page is still open
>   and that the rest of the shop is untouched, and it names the report file. It must **not** say
>   "nothing was saved": the command may have written half its work before it failed, and a sentence
>   that guesses is worse than one that admits what it knows. The reason is written next to the
>   sentence in `CommandGuard`.
> * **A machine name is not a button name.** The compiler calls a lambda in a constructor
>   `<.ctor>b__12_0`; `NameOf` maps that to `"button"` and `HasName` lets the sentence say **"A button
>   on this page"** rather than repeating a name no shopkeeper has ever seen.
> * **The report tool answers the question itself.** `tools\support-report.ps1` prints the trail and
>   states, in words, that a missing binding file is the healthy answer - and that it means nothing
>   until the trail proves the program started.
> * **Gates.** **#42** checks the trail name, the temp folder, the unfiltered catch, the cap, the
>   heartbeat before `app.InitializeComponent()`, a step from the frame, the exit line, both command
>   kinds, the crash report, the subscribe *and* unsubscribe, the banner bindings, the log sink and the
>   report's three sentences; a rule inside the VERSIONS gate checks that the released table is **one**
>   table. Both were proved by **seven injections** (heartbeat deleted, heartbeat moved after the
>   window, one command kind unguarded, unsubscribe removed, the report's healthy-answer sentence
>   changed, a paragraph pushed into the version table, the notes section put back above the rows).
>   A check that only counts injections proves nothing; each one was expected to fail with its own
>   message.
>
> **v0.33.0 (Mauveine `#A050A0`) - an empty page must say why, and a page that dies while drawing must say so.**
>
> * **A blank grid is not an answer.** "Nothing here yet" and "nothing matches what you typed" call
>   for two different actions - add stock, or widen the search - and one generic sentence for both is
>   how a shopkeeper concludes the program lost his data. Every page the menu can open now implements
>   `IEmptyPage`, whose hint is **computed from the page's own list** (`EmptyPage.When(rows == 0,
>   "Products", searched: …)`), so no page carries a second flag that can drift from the list it
>   describes.
> * **The sentence lives with the page, the card lives with the frame.** `EmptyPage` holds one line
>   per page (what would *fill* it); the shell draws one card under the current page and re-asks on
>   every property change of that page. One card in `ShellWindow` instead of a copy in twenty-six views
>   is one chance to forget, not twenty-six. A container (the customers page) **delegates**: it asks
>   the open tab ('empty-page: delegated'), so a tab never inherits the container's words.
> * **A picker is not a search.** On the four pages where the search narrows the visible list (Counter,
>   Products, Bills, Black box) an empty result says "nothing matches"; on the pages where the box
>   picks a record to act on (a bill to return, a medicine to write off) the page deliberately does not
>   pass the flag - saying "nothing matches" there would be false. The gate encodes exactly those four.
> * **A page can refuse in writing.** Two pages have no empty state - the fault card, and the container
>   whose tabs carry their own sentences - and they must say so with `// empty-page: none - <why>`.
>   The reason is mandatory: an exemption without a reason is how a page goes silent.
> * **A page can die after it is built.** `PageGuard.Open` covers the constructor; a template, a
>   converter or a binding that throws arrives later, on the dispatcher, and used to leave a half-drawn
>   screen behind a crash file. `PageGuard.Drawing` turns that into the same card with a **different
>   sentence** - "stopped while its screen was being drawn" - because the data was read and the drawing
>   is what failed. The frame remembers which page is on the screen, which is the only place that knows.
> * **Gates #40 and #41** were proved by **nine injections**: a page's interface removed, a hint's
>   title changed, a `searched:` flag dropped, the card unbound in `ShellWindow`, a generic "No data"
>   sentence, the dispatcher's call removed, the drawing fault stripped of its log and report, an
>   exemption written without a real reason, and a sentence no page uses.
>
> **v0.32.0 (Amethyst `#69359C`) - a broken page must not take the till down.**
>
> * **A WPF property setter is the UI thread.** `SelectedNav = row` built the page's view-model
>   inside the setter; every one of those constructors reads the database. One failed read - a bad
>   row, a table missing from an old copy of the file - threw out of the setter into the dispatcher
>   while the shell was still being built, and the window died. That is the same shape as the 22 Oct
>   crash, but at sign-in: the shop would have lost the counter, not a screen. Every page is now
>   built through **`PageGuard.Open`**, which returns either the page or a `PageFault`.
> * **The guard must never be the second fault.** `Open` catches `Exception` (deliberately broad -
>   after an `OutOfMemoryException` the only useful thing left is a window that is still open), logs
>   it, offers it to the caller's recorder, and returns. The log call and the recorder are wrapped in
>   their **own** unfiltered catches - a recorder that fails in an unpredicted way used to escape and
>   become a second crash - and `Open` itself is a thin net around the whole body.
> * **Say that the rest of the shop still works.** The card's first line is *"Nothing else is
>   affected"*, because an operator who believes the till is broken closes the program and loses the
>   day's billing - the sentence is the feature, not the decoration. It also names the page, keeps
>   the exception's own words, and says to press another page and try again (a read that failed once
>   often works on the second try) and to run `tools\SEND-REPORT.cmd` if it fails twice.
> * **A path must be read, not typed.** The first draft of the card's last line escaped a Windows
>   path twice in the source, so the screen showed doubled separators. The wording now lives in Core
>   (`PageFault.ReportLabel`) where a test asserts no doubled backslash and that the tool's name is
>   printed - a path a shopkeeper cannot copy is a path he cannot use.
> * **Gate #40** fails if the unguarded `= value?.Resolve()` returns, if fewer than three pages are
>   guarded, if the log/recorder catches are narrowed to file errors, if the card or its
>   `DataTemplate` disappears, or if the reassuring sentence and the report path leave the card. It
>   was proved twice by breaking the program on purpose.
>
> **v0.31.2 (Bistre `#584204`) - the evidence tool broke, and the quiet bindings now leave a file.**
>
> * **A tool that fails while collecting evidence must say so IN the evidence.** `SEND-REPORT.cmd`
>   printed a red `Cannot bind argument to parameter 'LiteralPath' because it is null` and then wrote
>   a clean-looking report: the owner would have sent a document with a silent gap. Every error the
>   script raises is now a section of the report - a fault in the tool is not in the shop, but it is
>   in the file.
> * **A holder computed in two places ends up computed in neither.** v0.31.1 moved the crash
>   section and took its local `$logsFolder` with it; the log section 40 lines below still used it.
>   Path holders are now computed once, before anything uses them, and gate #39 fails if any
>   `$variable` reaches a path parameter without being assigned earlier.
> * **The quiet half of the same fault.** A binding to a property that does not exist never throws -
>   WPF writes one line to the debug output, which no shop PC shows, and leaves an empty box. The
>   loud half (TwoWay to a read-only label) killed the window on 22 Oct; the quiet half is what the
>   owner reports as "the page has no data". `BindingWatch` now keeps those lines, timestamped, in
>   `%TEMP%\Area11\binding-errors.txt` - never the shop folder, which can be the second counter's
>   share - clipped to 600 characters, rotated past 200 KB so the **first** complaint is never the
>   one lost, and it can never throw. The crash report names the file, because the two are read
>   together.
> * **Install a diagnostic before the thing it watches.** The listener is attached before
>   `InitializeComponent`, so Theme.xaml's own bindings are covered - gate #39 fails if the call
>   moves below it.
>
> **v0.31.1 (Boysenberry `#8A0A6C`) - the first time the window ran, and why 171 bindings could only crash.**
>
> * **`Run.Text` and every `DataGrid...Column.Binding` are TwoWay by default.** The framework
>   registers `Run.Text` with `BindsTwoWayByDefault`; a grid column generates its editing element
>   with the same binding. Point one at a **computed label** (`QtyLabel`, `StockLabel`,
>   `StatusLabel`) and WPF throws *"A TwoWay or OneWayToSource binding cannot work on the read-only
>   property"* inside the layout pass - which arrives as a `XamlParseException` and closes the
>   window. Nothing in a C# build can see it: the fault exists only when a template is created.
>   **171 bindings** here were in that state. Read-only display targets get `Mode=OneWay`, always.
> * **A gate that cannot know the row type guesses, and a guess cries wolf.** The first version of
>   #37 accused the writable `Code` of a bill row because an unrelated class computed a `Code`.
>   It now walks the XAML with a **scope stack** (DataGrid / ItemsControl / ListBox / ComboBox) and
>   resolves the property against the class the row really is; only when that cannot be worked out
>   does it fall back to "read-only everywhere".
> * **A failure screen that shows an old crash file is worse than one that shows nothing.** On
>   23 Oct the launcher printed a report from the day before, written by another version, for a
>   fault already repaired - and the real report (written to `%TEMP%\Area11` because the shop
>   folder was not writable) was never seen. The launcher now writes a **marker before starting**,
>   the program records the **path of its own newest report**, and only a report newer than the
>   marker is printed; otherwise the screen says so and names the old file *with its date*, without
>   printing it. **The tool must never tell a story the evidence does not support.**
>
> **v0.31.0 (Loden `#244506`) - who was short, and the total that must never be netted.**
>
> * **A spec line that says "not built" is a debt.** Spec 7.2.7 said *"a per-user shift report is
>   also not built"* and it stayed true for forty versions, because the feature board never had a row
>   for it. A gap that lives only in the specification has no owner - so when the board is green,
>   read the spec's own list of what is missing, not only the board.
> * **Netting two differences destroys both.** A shop short Rs 500 in one count and over Rs 200 in
>   another is **"500 short, 200 over"**, never "300 short". The first version of `ByPerson` summed
>   the per-person nets and produced exactly the wrong number; a SQLite file built from the 23
>   migrations showed it in one run (`1500 / 200` versus `1300 / 0`). Totals of **missing** and
>   **too much** come from the raw rows, and a person's own row keeps their net - *where this person
>   stands* and *how much the shop lost* are two questions with two answers.
> * **A window is a claim; say what it excludes.** An open drawer has no counted number, so it is
>   not in the report: calling it "exact" would be a lie in the shop's favour, which is the most
>   expensive kind.
> * **One sentence, three copies.** "exact / over by Rs 50 / short by Rs 120" is read on the shift
>   page, the handover slip and now this table. It lives in `ShiftWords` - three copies would drift,
>   and the copy that drifted would be the one the owner trusted.
> * **A hidden card and a refused call must agree.** The view-model hides the table for a cashier
>   and the service refuses the same person; both ask `CanManage`, so the screen can never show a
>   page that then errors, and the service can never be reached around the page.
>
> **v0.30.9 (Oxblood `#4A0E0E`) - 686 of 686 green, and the runner that could not say so.**
>
> * **The whole suite passes on the shop PC.** 686 of 686, failed: 0, 51 s - including the 26 tests
>   for the books check and the handover that had never been compiled before v0.30.6. That number is
>   now the floor: `EXPECTED` in `tools\RUN-TESTS.cmd` must equal it, and the checker compares them.
> * **The tool told the owner the run failed.** `RUN-TESTS.cmd` printed *"Not OK is not a disaster:
>   send the lines above"* after that perfect run, because the sentence was in the main flow and not
>   behind a branch. **A message that appears on both outcomes carries no information**, and the next
>   red run would have been read as noise. The verdict now comes from three things, in order: the
>   exit code, the word `Failed: 0`, and the total.
> * **Three outcomes, because there are three:** every case passed; every case passed but the folder
>   is old (`GREEN, BUT THIS IS AN OLD FOLDER`, exit 1 - a green run of yesterday's code proves
>   nothing); something failed. The middle one is the one a reader would otherwise trust by mistake.
> * **`set /p` on a CRLF file can leave a carriage return in the value**, and `686<CR>` makes
>   `if %N% LSS %EXPECTED%` a syntax error, not a comparison. The number is written with no trailing
>   line break and a numeric guard drops anything that is not a plain number.
> * **Name the project that broke.** MSBuild ends each error line with its project in brackets, so a
>   failed build prints *"The fault is in this project: Area11.Desktop"*. When the shop's rules compile
>   and only the window fails, that single line is the whole diagnosis.
> * **Both gates were proved by breaking them** (#34 the launcher's process name, #35 the runner's
>   verdict): the sentence was moved back above its label, the checker failed with the exact message,
>   and restoring the file turned the tree green.
>
> **v0.30.8 (Zaffre `#0818A8`) - the build that failed because the program was open.**
>
> * **MSB3027 is not a compiler error.** *"Failed. The file is locked by: Area11 (8460)"* means
>   Windows refused to overwrite a DLL that a running program had loaded - the shop screen from the
>   previous run, still open behind the launcher. No change to the code can fix it, and the same four
>   lines would greet the owner after **every** update he installs with the program still running.
> * **A launcher that cannot replace the program must first close it - and ask.** Step 5 of 6 reads
>   the process list, names the process, offers *Y/N*, ends it, and waits about two seconds before
>   building, because Windows releases handles a moment after the process dies. **N** stops cleanly:
>   killing a window with work in it is the owner's decision, never the script's.
> * **Say the true thing on the failure screen too.** A copy can be left open by another Windows user,
>   or a file held by something else, so the guard can lose. When it does, MSB3027/MSB3021 now print
>   *"the program is still open - this is not a code error"* and three steps, not forty lines of MSBuild.
> * **A guard looking for the wrong process is no guard.** Check #34 reads `<AssemblyName>` out of
>   `Area11.Desktop.csproj` and fails if the batch file looks for a different exe - the exact failure a
>   rename would cause, silently. It also fails if the script stops asking (`tasklist`), stops closing
>   (`taskkill`) or stops recognising either error code. Proved by pointing the script at
>   `Area11.Desktop.exe`: the checker failed by name, and the tree went green when it was restored.
> * **The failure lives between the compiler and the shop.** A gate that reads only C# can never see
>   it; this one reads the project file and the batch file together, which is why it can.
>
> **v0.30.7 (Bottle `#0A4626`) - the first real run, and what it says about a test written without a compiler.**
>
> * **A test you never ran is a guess, not a proof.** 26 tests for the books check and the handover were
>   written in this sandbox and marked done; on their first real run **six failed**. Three were the
>   *tests* (a purchase test built three units and expected two units' numbers; a CSV test wanted
>   `5 missing` where the screen says `Rs 5 missing`; a handover test asked for one `shift_open` row
>   when there are two). A red line does not mean the program is wrong - it means *something* is wrong,
>   and the first job is to find out which side.
> * **Three were the program, and they were one fault: the boundary second.** v0.30.6 gave the second
>   of a handover to the NEW shift. A bill rung in that second was then counted by the new shift even
>   though its cash was already inside the counted float - **Rs 300 invented** - and the same rows
>   reported 800 or 500 depending on whether a sale and a handover landed in the same second. A money
>   rule that depends on the clock is not a rule.
> * **The fix is decided by the row, not by the caller.** Only a shift that carries
>   `opened_from_shift_id` excludes its own opening second; every other window is untouched, so a
>   handover reports exactly what a plain close would for the same rows. A flag passed by the caller
>   would have left the page, the close button and the slip free to disagree about the same shift.
> * **A test must not be decided by the clock.** A suite runs in milliseconds, so every row lands in
>   the same second and a boundary rule proves nothing. One test now pins the stamps to -20/-15/-10/-5
>   seconds; another needs no pinning because the ordering it asserts is true whatever the seconds.
> * **Correct the record, do not bury it.** The v0.30.6 rows in `VERSIONS.md`, `PROGRESS.md` and D-81
>   described the wrong window. They now describe what the code actually does, with the correction
>   named, because the owner reads these files as the shop's memory.
>
> **v0.30.6 (Damson `#70266E`) - the drawer changes hands, and the board stops lying to itself.**
>
> * **A gap can live inside a ✅ row.** F-31 has been marked done since v0.4.0 and said, in the same
>   cell, *"handover still to come with a second counter"*. Twenty-six versions went by and nobody
>   read that clause again, because the tick answered the question before anyone asked it. **When a
>   row is marked done, its own text must not contain a promise.** The search for this release was
>   `still to come` / `not built` / `not yet` across the docs - and the only real hit was the one
>   feature the schema had reserved three columns for since migration 009.
> * **A handover is one transaction, not two.** Closing the drawer and opening the next one in
>   separate steps can leave the money closed and unwritten, or reopened with a typed float that
>   quietly erases the difference. Here the **counted figure is the next float**, written by the same
>   transaction that closes the first shift.
> * **The difference belongs to the shift that produced it.** If the first cashier was Rs 50 short,
>   that shortfall is booked against him, and the person taking over starts clean at the counted
>   figure. Opening the next shift at the *expected* figure would move the loss into the next
>   person's day - and it would never be seen again.
> * **One second can hold both a bill and a handover.** A SQLite stamp here has no fraction. v0.30.6
>   first gave that second to the new shift (`[opened, at)` / `[at, now]`) and v0.30.7 corrected it:
>   the closing shift keeps `[opened, at]` - the window a plain close uses - and a shift opened by a
>   handover counts `(at, now]`. A bill in that second belongs to the closing shift, and to nobody
>   twice. **See the v0.30.7 block: the first version of this bullet was wrong, and only a real run
>   could show it.**
> * **`_` is part of a name.** The checker split the select list at the word `FROM` and therefore
>   read the column `opened_from_shift_id` as the keyword `FROM`, then reported four healthy queries
>   as broken. A gate that fails on good code is worse than no gate: it teaches the owner that red
>   can be ignored.
>
> **v0.30.5 (Sable `#2E2118`) - read the C# with a real grammar, and resolve every static name.**
>
> * **Brace counting is not a syntax check.** It says the `{` and `}` match; it says nothing about a
>   misplaced `else`, a broken lambda or a `switch` arm without its arrow - which is exactly what a
>   first compile reports. `check_csharp_grammar` parses all 239 files with **tree-sitter-c-sharp**
>   and fails with a line number. It is still not a compiler: it knows nothing about types.
> * **`Type.Member` is checkable; `variable.Member` is not.** 2,021 calls and 3,325 references are
>   resolved against the declaring type for names that belong to exactly one top-level type here.
>   Guessing the type of a local (`db.Query<T>`) is the regex-inference dead end - refused again.
> * **Two bugs in the rule itself, and both would have cried wolf.** Picking the first identifier of
>   a method declaration records the RETURN type as the method name (`StoragePlan For(...)` became a
>   method called `StoragePlan`); a `params` or defaulted parameter was counted as required, which
>   invented 580 faults. Both were found by running the rule on the healthy tree before trusting it.
>   **A gate is finished only when it reports zero on code that is known good AND fails on code that
>   is known bad** - this one was checked in both directions.
> * **A name in the file beats a name in the project.** `Modules.Clear()` in a view model is a
>   collection property, not the static `Modules` class; the rule skips any type name that this file
>   also declares as a property, field, parameter or local.
> * **A rupee counted twice is a lie about money.** The books check counts **per document, not per
>   rule**: one broken bill is three findings. Totals are per document and "missing" and "too much"
>   stay apart, because they cancel each other out otherwise.
>
> **v0.30.4 (Mazarine `#1B2A66`) - the books can be checked without being touched (F-54).**
>
> * **A total that disagrees with its own rows is invisible from every other page.** The counter, the
>   report and the receipt all read the same number, so they agree with each other. `BookCheckService`
>   compares each document with the rows underneath it, and the page prints the document, what it
>   says, what its rows say, and the gap in words. **This is the class of fault the owner's "no error
>   may remain" order is really about**, and it is why the check exists at all.
> * **A rule must be an identity, not a second opinion.** Every rule is something this program
>   guarantees by construction (lines → total, header → total, paid + due → total, money rows → paid,
>   khata ≥ 0). Two rules were deliberately **not** written - stock vs batches, and supplier balances -
>   because the program legally leaves those open (negative shelves, cash-refunded supplier returns).
>   **A check that cries wolf teaches the shop to ignore the next alarm**, which is worse than silence.
> * **A read-only page needs no confirmation and no permission of its own** - it borrows the Reports /
>   Black-box permission, and `BookCheckService.CanRun` is the one place that decides, so a menu row
>   can never point at a page that refuses to open.
> * **A check that repairs is not a check.** The service has no UPDATE and no recalculation, one test
>   runs it twice to prove the fault is still there, and the page's last line says so. The owner
>   decides what a difference means; the black box keeps every attempt.
> * **Prove the gate on the page you just added.** The binding rule was shown failing on
>   `BookCheckView.xaml` (`HeadLine`) before it went green - a new page is exactly where a new gate is
>   worth nothing until it has been seen to fail.
>
> **v0.30.3 (Cocoa `#4B2E20`) - the first build must be readable in one paste.**
>
> * **A console that prints 300 lines is a measurement the owner cannot take.** The one line that
>   names a fault (`Something.cs(12,34): error CS1234`) scrolled past, and he was asked to find it by
>   eye. `START-AREA11.bat` now writes `build.log` and prints **only the error lines**;
>   `tools\RUN-TESTS.cmd` writes `test.log` and prints the result line, the failed test names and the
>   compile errors. **The thing being measured must be the thing on the screen.**
> * **`tools\SEND-REPORT.cmd` is the new first question.** One file: build, `dotnet --info`, git
>   state, project files, shop folder (names, sizes, dates - **no rows, never the database**), the
>   whole newest crash report, the log tail, the last build and test output. It only reads. When he
>   reports anything, ask for that file before asking for a screenshot; it is also why the launcher
>   and the runner keep their logs.
> * **A third script means a third banner to keep.** The version literal is now in three files and
>   `SCRIPTS_THAT_NAME_THE_BUILD` in `check_repo.py` is the list - the rule caught this version's own
>   half-finished bump, which is the only proof worth having that a checker works.
> * **The batch files got a compiler too (`check_scripts`, the 31st check).** They have none: cmd.exe
>   reads line by line, so a missing `)` swallows the rest of the file and an unescaped `)` inside an
>   `echo` inside a block ends the block early - the launcher prints half a menu and stops with a
>   message nobody wrote. A gate is only real once it has been seen failing: two faults were injected
>   into the new script and both were named before it went green again.
> * **`tools\diagnose.bat` stays** as the no-PowerShell fallback for a PC where script execution is
>   blocked; two tools for one question is a cost, and this is the reason it is paid.
>
> **v0.30.2 (Auburn `#8B3A3A`) - the demo is deleted, and deletion has companions.**
>
> * **The owner's word was the trigger D-76 was waiting for.** *"Delete whatever demo data there is -
>   now we are trying to make an app that will be completely real."* Nine files went, and the value of
>   a demo is exactly what it costs to remove: every switch that made it possible (a second data root,
>   a `shop.ini` exception, a title branch, a receipt watermark) had to be unpicked, not just the page.
> * **Deleting a view is four edits, not one.** The file, its `_VIEW_OF` entry, its `{x:Type}` template
>   and its `DataTemplate` - `check_repo.py` names whichever one was left behind. Same for a test file
>   and `RUN-TESTS.cmd`'s `EXPECTED`. **A deletion is not done until the checker is green.**
> * **A feature that the owner confirms by doing it is ✅.** F-13 (receipt + instant print) stood 🟡 for
>   forty versions; the owner printed on the shop printer and said *"it is working perfectly"*. Written
>   proof is his sentence, not a test. F-46 became half-done in the same message: the printer is real,
>   the **scanner** is still only a promise.
> * **A retired feature stays in the table.** F-53 keeps its row, its ❌-free history and its 🧪 column,
>   marked *(removed)*, so a later reader cannot mistake a deleted feature for one that was never built.
>
> **v0.30.1 (Citrine `#A98B18`) - 696/696 on the shop PC, and two faults the green run exposed.**
>
> * **A banner must not parse anything.** v0.30.0 read the version out of `BuildInfo.cs` with
>   `findstr` and a token split; on the owner's console it printed `vunknown (unknown)`. The three
>   double-click scripts now hold one literal `set "BUILD=..."`, and `check_repo.py` fails if it and
>   `BuildInfo.cs` disagree. If the version bumps, the checker is the thing that remembers.
> * **A rule the counter shows must be the rule the save applies.** `Quote` accepted a tender smaller
>   than the cash part and showed change 0; only `Create` refused it, after the button. The quote now
>   carries the same sentence as a **warning** while typing, and the total stays on screen.
> * **Run 22 (v0.30.0) was the first complete green run**: 696 total, 0 failed, 74.3 s. Core + Tests
>   build and pass on Windows; the Desktop project itself first compiled on 23 Oct 2026 (v0.30.9,
>   `BUILD OK`) and v0.31.1 repairs the binding fault that run exposed.
>
> **v0.30.0 (Mauve `#7A5C7B`) - the page map is a gate too: `{x:Type}`, the template, and the view in it.**
>
> * **A shell page is three names that must agree:** `new XViewModel(...)` in `ShellViewModel`, a
>   `<DataTemplate DataType="{x:Type vm:XViewModel}">` in `ShellWindow.xaml`, and `<views:XView />`
>   inside it. A typo in any of the three either closes the program before the sign-in window
>   (`{x:Type}`) or opens an empty frame, or - worst - opens the **wrong screen under the right menu
>   name** with no error at all. `check_templates` now holds all three.
> * **Suppress the cascade.** A misspelt type also makes its page "have no template"; printing both
>   sends the reader hunting for a template that is right there. One root cause, one line.
>
> **v0.29.9 (Quartz `#6E7B8B`) - a binding is checked against ITS page, not against the whole program.**
>
> * **A pool of "every property anywhere" is not a check.** `{Binding BalancePaisa}` in a grid of
>   medicines passed for two years of versions because a customer model owned that name. The legal
>   names are now the page's view-model plus the element types its `ItemsSource` collections carry
>   (81 row types resolved), and all 1,278 bindings still resolve - so the rule got stricter and
>   stayed silent, which is the only shape worth shipping.
> * **Match braces, not `[^}]+`.** A binding that contains another markup extension
>   (`RelativeSource={RelativeSource ...}`) was cut at the first `}`, and the tail swallowed the
>   next binding - `CanFoldMenu` was being read as `xt.CanFoldMenu` and skipped.
> * **A 🟡 row is not a missing feature.** All 51 are written; the nine that stay yellow are the ones
>   only the shop PC can prove. See "Where we stand" in `docs/PROGRESS.md` before starting new work.
>
> **v0.29.8 (Steel `#4A6FA5`) - the wiring gate, and a gate that cried wolf before it was allowed to stay.**
>
> * **`check_constructor_arity` now reads every project.** It collected declarations from
>   `Area11.Core` alone, so a Desktop row class (`new QuarantineRow(item, Decide)`) was scanned, found
>   no declaration, and passed in silence. 1,144 calls today.
> * **`_services.X` is checked too** (`check_service_members`): properties and methods of `AppServices`,
>   238 references. `SignIn`/`SignOut` are methods - a property-only rule would have refused them.
> * **A gate that cries wolf must be fixed the same hour.** The first run of the widened rule reported a
>   correct `new NavItem(title, subtitle, () => new View(a, b))` as four arguments, because the argument
>   splitter counted the `>` of `=>` as a closing angle bracket. It now treats `<` as a generic only
>   after a name and before a type.
> * **The double-click files print the build they are about to run**, read from `BuildInfo.cs`:
>   `RUN-TESTS.cmd` says *v0.29.8 (Steel) … expect total: 696*, and both launch scripts print
>   *Code on this PC*. A pull that failed is visible instead of silent - the owner has twice tested a
>   tree that was not pulled and read the result as a fault in the shop. `set "EXPECTED=…"` is kept
>   equal to the real case count by `check_repo.py`.
>
> **v0.29.7 (Coral `#C2554A`) - the column rule reads the tests, so a test's row class is guarded too.**
>
> * **851 columns became 871 over 101 files.** A test fills its own small row class from a query; a
>   column that reaches no property is dropped by Dapper and stays 0, and the assertion then blames the
>   program. That was the known blind spot of v0.29.6, now closed rather than described.
> * **A gate's reach should be printed, not implied.** The line now says how many files it read, because
>   "851 columns checked" was equally true when it read one folder.
>
> **v0.29.6 (Grape `#6D28D9`) - the SQL gate was reading half the SQL, and two of my tests were wrong.**
>
> * **A literal's closing quote is not the next literal's opening.** The plain-string scan treated the
>   closing `"` of a verbatim or interpolated string as the start of the next one, so from the first
>   `$@"..."` in a file onwards every following pair was read off by one and its SQL was silently
>   treated as prose. Nothing reported it; the count was simply low. Interpolated literals are now
>   blanked before the plain pass and verbatim ones before both - **327 statements became 711**.
> * **The tests are inside the SQL gate.** A test that throws in its first line reports a *program*
>   fault to the owner, and `INSERT INTO companies(name, created_at)` (no such column) sat in
>   `SampleShopTests` from v0.29.1 to v0.29.5 without ever running.
> * **A statement built by pasting a variable is a fragment, not a statement.** Ones ending on `FROM`,
>   `=`, `(` or a comma are counted and skipped instead of being prepared and reported as faults.
> * **The column-mapping rule reads the tests too as of v0.29.7** (871 columns, 101 files). What it still
>   cannot see: a row class created outside the folder it scans, and a query built at run time.
> * **When a page gains a line, look for the test that counts the lines.** `Assert.Equal(13,
>   report.Steps.Count)` was the only thing v0.29.5 broke by adding a step.
>
> **v0.29.5 (Sapphire `#1B4B8F`) - the demo shop keeps a black box too, and a count found it, not a page.**
>
> * **When a page looks empty in the demo, count the tables the sample writes.** 28 of 34 were written;
>   `audit_logs` was one of the six that were not, so the Black-box page held a single line in a demo that
>   exists to prove the pages work. The trail is now ~900 lines over ten modules.
> * **Copy the module and action names from the services that really write them.** The page's two
>   drop-downs are built from the values already in the table, so an invented vocabulary gives filters
>   that filter nothing - worse than an empty page, because it looks like it works.
> * **The SQL rule reads every string literal.** A details string beginning with the word *with* was
>   prepared as a `WITH` query and reported as *incomplete input*; the sentence was rewritten.
>
> **v0.29.4 (Saffron `#8A6508`) - a gate for method names on services, so CS1061 stops reaching the shop PC.**
>
> * **`_services.Prop.Method(` and `_field.Method(` are now resolved** against the real classes (rule 1i).
>   The holder `_services` is read **only** through `AppServices`'s own property declarations; every other
>   service field is read from its declaration. Wrong name, wrong line, wrong class: `check_repo.py`
>   says `file:line ... is not a method of `X` (CS1061 - the build stops here)`.
> * **Prove every new gate by breaking it on purpose.** The first two drafts of this rule were wrong -
>   one resolved 0 calls, the other flagged all 235 real ones. A gate nobody has seen fail is not a gate.
> * **Write the two shapes, not everything.** A pattern broad enough to catch `_db.Query(...)` catches the
>   whole tree and teaches people to ignore the output.
>
> **v0.29.3 (Cerulean `#14607A`) - a gate for XAML, and one limit of the checker written down.**
>
> * **`{x:Static}` is parsed at window creation, so it needs a gate like `{StaticResource}`.** A misspelt
>   member builds cleanly and throws before the sign-in window. `check_repo.py` now resolves prefix →
>   namespace → class → member against the source; prove any new gate by breaking it on purpose first.
> * **Method names on services are checked (v0.29.4).** `Backup.AutomaticIfDue()` (the real name is
>   `RunAutomaticIfDue`) is now a rule failure with its file and line, not something a reader has to spot.
>   What the checker still cannot see: a method name on a **non-service** type (`_db.Query`, a model), an
>   overload mismatch, and a `Type?` in a generic argument. For those, read the declaration.
> * **Failures before the first window must land in `crash-*.txt`.** Anything done in `Program.Main`
>   goes inside the try, including the demo switch, or the owner gets a window-less silent exit.
>
> **v0.29.2 (Petrol `#1F4E5A`) - the demo is a separate shop, and the tests learned three rules.**
> `DEMO-AREA11.cmd` starts the program with `--demo`: everything (database, photos, logs, backups)
> moves to `%ProgramData%\Area11\demo`, `shop.ini` is ignored, LAN and cloud sync are hidden, and the
> title says DEMO. Deleting the demo is deleting one folder - that is the only way a demo can be
> removed without touching a single real bill (D-76). Three more lessons from the owner's PC, all of
> them my own tests being wrong about the shop:
>
> * **Historical, superseded 27 Oct:** v0.29.2 shipped `discount.mode = margin`. The owner's later
>   physical-testing decision now requires explicit discount on full retail, so 10 % off a Rs 600 bill
>   is Rs 60. The old release lesson remains here for provenance; it is not the current pricing rule.
> * **Sales stay gross; profit nets the returns** (21.2 vs 21.6). The Reports page keeps *sales* and
>   *refunds* as two cards. If the home screen netted them, one day would show two different numbers.
> * **`SetMany` must receive typed values.** For `expiry.levels` the caller passes `List<ExpiryBand>`;
>   a string is serialised into a *quoted string*, the parse fails, and the shop falls back to
>   365/180/90 in silence. The service now normalises that key, and a test proves both doorways.
>
> **v0.29.1 (Indigo `#3F3D8C`) - the sample shop never worked, and a "green" mirror hid it.**
> The owner ran the suite for the first time on a machine with a real SQLite engine: **666 cases, 28
> failed**, every one of the 28 downstream of a single sentence - `UNIQUE constraint failed:
> categories.name`. The lesson is not about categories; it is about **what a mirror can prove**:
>
> * **A brand-new database is not an empty one.** The first start writes five categories, and
>   `categories.name` is UNIQUE. Any generator that inserts "the usual" rows must read the table
>   first (`SeedService` already did; `SampleShopService.WriteCategories` did not). When you add a
>   write to a table with a UNIQUE index, ask: *does the app already put something there?*
> * **The mirror could not see it.** `sim10.py` rebuilt every sum over 74 days and reported 0
>   mismatches - because it started from an empty categories table. A mirror is only as good as the
>   state it starts in; **start it the way `TestDatabase` starts** (migrations + `Seed.Seed()`), and
>   list the UNIQUE constraints of every table you write to before believing it.
> * **A failure message must name the step.** "Could not be written" told the owner the table but not
>   which of forty writes had failed. `SampleShopService` now reports *while writing the shelves /
>   the medicines / two and a half months of days*.
> * **A test that asserts one machine is not a test.** *Printer: Windows default printer* is only
>   true with no printer installed; *omeprazol* is a prefix, so the exact search (correctly) found it
>   and the fuzzy test's premise was wrong. Both were repaired on the test side, and a new case pins
>   the behaviour that was actually wanted.
>
> **v0.29.0 (Burgundy `#6B1F3A`)** - all four phases are written: Phase 1-3 in full (billing, returns,
> purchase, khata, supplier ledger, shift/galla, expenses, reports, black box, backup & restore,
> Excel / CSV, reorder + WhatsApp, stock-minus registry), and Phase 4 has **all 12 of its features**:
> loyalty from the screen, photos for medicines / customers / suppliers (copied into the shop's
> folder, **put away instead of deleted**), the owner's **own fields**, **several barcodes per
> medicine** (migration 022), **medical reps + doctors + lifetime profit** (migration 023), the
> **second counter** over the shop's own share (D-62), the **tax report + `PAY-` slip + monthly
> statement** (D-63), the **installer** (F-47, D-64), the **printer & scanner test** (F-46, D-65),
> **cloud sync** (F-48, D-66) and the **bills page** (F-52, D-67) - 12 of 12, with the printer
> repair of v0.22.1 keeping the hardware test honest.
>
> **Superseded on 23 Oct 2026, and kept because the history matters:** the owner's own PC has since
> built the whole solution and run the suite green several times - `0 Warning(s), 0 Error(s)`, then
> **730 of 730 in 53 s** on v0.33.0, with the window open and `Signed in: Owner` in
> `app-2026-10-23.log`. What is still proved only by `tools/check_repo.py` is the **769 cases of
> v0.35.0**, which wait for his next `tools\\RUN-TESTS.cmd`.
>
> **The checker learned two things from this version.** `DashboardService` used `User` with no
> `using Area11.Core.Models;` and the gate stayed quiet: its mention patterns wanted `.`, `(` or
> `<` after the name, and a nullable parameter writes `User?`. Widening the pattern then produced
> six false failures, because `record` is contextual (`foreach (var record in rows)` looked like a
> declaration of a type called `in`) and because a private nested class was being registered as a
> namespace type. Both were fixed at the root and **the rule was proved by re-introducing the
> real bug** (checker fails) and taking it out again (checker passes).
>
> **v0.29.0 repairs the home screen and finishes F-11 at the counter (F-12, F-11, D-75).**
> Today's profit now follows the report's own four rows (bills - refunds - cost + restocked cost),
> the expiry cards count by **day** instead of by stored year-month, the profit card hides from
> anyone without the `profit` module (the service does not even read the number), and held/void
> bills no longer count as today's sales. The counter gains "New customer..." beside the
> customer box - the cart survives, and `PartnerService` keeps refusing a duplicate phone.
> 20 new cases in `DashboardTests`; none compiled here, `tools\RUN-TESTS.cmd` must end
> `Failed: 0` with **686** cases.
>
> **v0.28.0 turns the sample shop into a running shop (F-53, D-74).** SYSTEM -> *Sample shop* now
> writes **72 days** - 44 medicines over 17 categories, 20 customers, ~700 bills, deliveries six
> mornings a week, 16 returns, khata collections, rent/salary/chai/repairs, and 73 counted drawers
> with today's still open. The generator is deterministic (`Random(20261026)`), every closed drawer
> is rebuilt from its own payments exactly as `ShiftService` does it, and FEFO never sells a batch
> inside its last month. 12 new cases, none compiled or run here; `tools\RUN-TESTS.cmd` must end
> `Failed: 0` with **666** cases.
>
> **v0.27.0 adds the bill lookup for a return (F-20).** The Returns page takes the bill number, a phone with or
> without dashes, a customer name or a medicine, plus an optional date range, and answers with a **list** of
> bills - never a guess. *Open this bill* runs the same lookup a typed number runs, so there is one doorway.
> Searching writes nothing. 13 new cases, none of them compiled or run here; `tools\RUN-TESTS.cmd` must end
> `Failed: 0` with **654** cases.
>
> **v0.26.1 is a build fix (F-53).** The owner's first real build of the cloud round stopped in Core with **CS0200**:
> `new SaleSample { Lines = lines }` set a getter-only property; it is `init;` now. The lesson is a **24th checker
> rule**, `check_readonly_members`, which fails any object initializer that assigns a getter-only property - proved by
> reintroducing the line and watching the check fail. No behaviour changed, no test changed (**641 cases**).
>
> **v0.26.0 repairs the cloud push (F-48).** The cloud table's row is built from its own snake_case columns
> (`shop_id`, `shop_name`, `sent_at`, `version` as an int, `payload`), `sent_at` carries the shop's offset,
> `version` holds the document format while the program version stays in `payload`, and Settings has its
> fifth tab - **Cloud sync** - with the `sync.enabled` switch that was declared in Spec 6.12 and never read.
> The key is never shown again, never audited, and the tab is closed to anyone without cloud-sync permission.
> These 12 new tests have **not** been compiled or run here; `tools\RUN-TESTS.cmd` must end `Failed: 0`
> with **641** cases, and the first real Supabase push is still the owner's to make.
>
> **v0.25.0 adds the purchase, partner and numbering tests (F-18)** - the last untested corner of
> the code, proved through the public services only: a 2 x 10 box is 20 tablets, a bonus line never
> reaches the bill, a supplier payment may not overshoot, and every paper keeps its own counter.
> The 36 new cases have **not been compiled or run here** (this sandbox has no .NET SDK);
> `tools\RUN-TESTS.cmd` must end `Failed: 0` with **629** cases.
>
> **v0.24.0 adds the misspelt search (F-50).** A typo at the counter or on the Products page still
> finds the medicine - and the page says the list is a guess, never an answer.
>
> **v0.23.0 adds the sample shop (F-53).** SYSTEM -> *Sample shop* fills a new database with 20 medicines,
> 12 companies, 4 suppliers, 8 customers, 4 purchases, 12 bills, 2 returns, khata, expenses, a shift, a
> stock-take and a held cart in ONE transaction - refusing any shop that already has a bill.
>
> **v0.22.1 fixes the printer (code 6) and the two red tests.** SYSTEM -> *Printer & scanner* lists
> every printer Windows knows and saves the choice at once; an empty name now resolves the default
> printer by name instead of opening the print server, and each Windows code is explained.
>
> **v0.21.0 added cloud sync (F-48).** SYSTEM -> *Cloud sync* pushes the shop's own data to a Supabase
> mirror (lists whole, money for the last 90 days, no photos). *See what the cloud has* reads the
> copy and writes **nothing**; *Bring the cloud data here* needs a tick, takes a **backup**, writes
> every row in **one transaction**, never deletes, and ignores tables or columns this database does
> not have.
>
> **All three landed and are closed.** F-50 in v0.22.0, F-53 in v0.28.0 and *deleted* in v0.30.2
> (D-77), F-46's printer half confirmed by the owner on 23 Oct 2026. §8 at the top of this file is
> the only place that says what is current; the bullets below it are history.
> Details: `HANDOFF.md` §4.

- **Windows CI 46711014159 (commit `cba0bb1`) — سبز؛ Release build + synthetic tests ✓؛ `Test synthetic databases only` قدم سبز؛ Artifact `windows-validation-results` (id 15522931867) محفوظ۔ لوگس کا بلاک EOF پر ناکام رہا اس لیے کل تعداد **ظاہر نہیں** — صرف **4383 متوقع** (2 نئے assertions: `QuietSettingsTests` fullscreen gate + `FullscreenSaveOutcomeTests` FullscreenKey) ہی لکھی جا سکتی ہے، نقل نہیں۔ چھیڑی گئی غلطیاں جو سبز ہونے سے پہلے درست ہوئیں: `PersonCardView` میں نیا `x:Name=` / duplicate `Style=` (MC3079/StaticResource) اور `DisplayName` rename۔ حصہ ۷ کی مالی حدود برقرار۔
