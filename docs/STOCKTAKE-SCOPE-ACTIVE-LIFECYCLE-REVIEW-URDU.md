# PT-101 — StockTake scope/active lifecycle کا محدود جائزہ

> **PT-102 follow-up:** مالک نے **D-122/A** منتخب کیا؛اب ہر counted ordinary/Found row کی current active/stored-scope Apply assertion source میں نافذ،zero شامل،uncounted skip۔ [نفاذ/36 C# cases UNRUN/باقی](STOCKTAKE-SCOPE-APPLY-OUTCOME-URDU.md)۔ نیچے scope guard کا نہ ہونا یا جواب باقی ہونا اپنے سابقہ checkpoint کی حالت ہے،موجودہ نہیں؛تاریخی evidence اپنی source SHA کے ساتھ برقرار ہے۔

**2026-11-10؛review-only،v0.155.0 Aster/3971 suite برقرار۔** `next` سےصرفPT-100کےبعدوالاboundedreviewمنظور؛اسحصےمیںproductioncode،tests،migrations،version،runnersیاUIنہیںبدلے۔ نیچےموجودہسورس/SQLکےنتائجہیں،نئیbusinesspolicyیاWindowsPASSنہیں۔

## 1. اصل فرق: ابتدا کی اہلیت بمقابلہ بعد کی تبدیلی

- OpenInside صرفactiveproductکےactivebatchesکوsessionکےمحفوظroomاورعینcategory_idمیںfreezeکرتاہے۔ دوbatchesدوordinaryrowsہیں۔
- AddFound اورLoadFoundکیsharedpredicate: activeproduct،محفوظroom/category،کوئیbatchrecordنہیں،اوراسیsheetپرproductکیکوئیrowنہیں۔ D-121/A بدستورنافذ؛نئیcandidateباہرسcopeیاinactiveہوتوAddنہیں۔
- سوال **valid Open/Addکےبعد** productکاroom/categoryبدلنےیاproductinactiveکرنےکاہے۔ Classificationکییہتبدیلیخودquantity/batchstockchangeنہیں۔ D-120/Aنےstockتبدیلیطےکی،D-121/AنےنئیFoundeligibility؛انمیںسےکسیجوابکوبعدکیتمامproductlifecyclepolicyکاانتخابنہیںکہہسکتے۔
- categoryکاscopeیہاںعین`products.category_id`ہے،Productsکیbroaderchild/tagsearchنہیں۔ categoryیاroomکیفہرستکےactiveflags،tagchanges،نامکیformattingاورcategorytreeکیپوریpolicyاسboundedreviewمیںطےنہیںکی۔

## 2. موجودہ public source کا نقشہ

| مقام | room/category بدلیں | product inactive | batch inactive/quantity بدلے |
|---|---|---|---|
| نئی Open/Add/search | موجودہscopeسےانتخاب | خارج | Foundکیلئےکوئیbatchبھیمنع؛Openصرفactivebatch |
| پہلے سےمحفوظ ReadSheet/LoadReview | row productIdسےsheetپررہتیہے؛دوبارہscopefilterنہیں | rowرہتیہے،CountEditنہیںملتا | rowرہتیہے،پرانیstock_guardاصل |
| Count/Clear context | productactiveہوتوscopeکیشرطدوبارہنہیں | `p.active=1`کیوجہسےCount/Clearبند | تبدیلیخودCountcontextکواہلنااہلنہیںبناتی؛ApplyپرD-120 |
| پہلےسےدیکھیہوئی ApplyVersion | productroom/categoryfingerprintمیںنہیں؛صرفیہتبدیلیoldtokenکونہیںبدلتی | `p.active`اورpackrevisionبدلتےہیں،پراناcheckedtokenrefuse | stockالگguardمیںہے،tokenنہیں |
| تازہ review کےبعد Apply | currentscopeکیbusinessassertionنہیں | نیاtokenملسکتاہے؛currentactiveکیbusinessassertionنہیں | نئیreviewبھیD-120کومعافنہیںکرتی |
| disabled-hostlegacyunversionedApply | optionalnullCASکےساتھیہscopeassertionنہیں | یہیactiveassertionنہیں | D-120اورPT-100کیno-batchassertionلازمی |

**نتیجہ:** scopeسےباہرجانےوالیcountedrowپرانےtokenکےساتھبھیApplyہوسکتیہے۔ Productinactiveہوتوپراناcheckedtokenرکتاہے،مگر**صرفRefreshکربنانیاtoken** اسکیbusinesseligibilityثابتنہیںکرتا؛موجودہsharedApplycountedrowکوپھربھیpostکرسکتاہے۔ یہordinaryاورvalidno-batchFoundدونوںمیںہے۔ Count/Clearکاinactiveپررکناجبکہalready-countedApplyکاFreshreviewکےبعدچلناآپسکیواضححدہے۔

## 3. محدود synthetic ثبوت

[عینfixtureاورoutput](STOCKTAKE-SCOPE-ACTIVE-LIFECYCLE-EVIDENCE.md): تمام39اصلmigrations،WALاورDELETEپر **96 current-behavior SQL plans** = 2rowtypes ×8changes ×3routes ×2journals۔ PythonاصلC#سےSQLextractکرتاہے،مگرخودauthorizationassumptions،JSONencoding،guardcomparisons،integer-onlymathاورtransactionsچلاتاہے۔ یہpublicC#execution،Microsoft.Data.Sqliteclassification،UnitPolicyیاWPFنہیں۔ FixturesvalidfrozenstatesکیsyntheticSQLconstructionہیں،نہproductionAddکانقلیPASSاورنہlive-shopDB۔

| countedordinary/Found؛دونوںmodes | stalechecked | freshchecked | legacyunversioned |
|---|---|---|---|
| کوئی تبدیلی نہیں | Apply | Apply | Apply |
| room R1→R2 | Apply | Apply | Apply |
| category 1→2 | Apply | Apply | Apply |
| productactive1→0 | CASrefuse،dumpاصل | Apply | Apply |
| productactive1→0→1 | CASrefuseبوجہpackrevision،dumpاصل | Apply | Apply |
| quantitychange؛Foundکیلئےlatebatch | D-120refuse،dumpاصل | D-120refuse،dumpاصل | D-120refuse،dumpاصل |
| batchinactive؛Foundکیلئےlateinactivebatch | D-120refuse،dumpاصل | D-120refuse،dumpاصل | D-120refuse،dumpاصل |
| productpriceonly | Apply | Apply | Apply |

- ordinarybook100/count90اورFoundbook0/count12؛مجازApplyمیںtarget90یا12عین۔ inactiveproductکےFoundکوGINTIملسکتاہے؛یہinactivebatchکیچھوٹنہیں،productactiveاورbatchactiveالگحقائقہیں۔ Price-onlycontrolکوstockconflictنہیںبنایا۔
- room/categorychangeکوD-120productrevisionنہیںپکڑتی؛migration038کیevidencebatchinsert/delete/qty/product/activeکیلئےہے۔ migration039کیpackrevisionbaseunit/pack/productactiveکیلئےہے،room/categoryکیلئےنہیں۔
- productactiveABAپرپراناtokenrefuseکرناثابتSQLcontrolہے؛room/categoryABAکیdurablehistoryیہاںنہیں۔ کوئیlifecycleevidencemigrationاسreviewمیںنہیںبنائی۔
- D-120والےbatchcontrolsاورPT-100کے56preflightplansاپنیجگہ؛نئےreviewمیںانہیںreplaceیاoldmatched-batchloopholeدوبارہکھولانہیں۔

## 4. خطرہ اورمحفوظعارضیراستہ

بنیادیفیصلہیہہےکہsheetکادائرہ**ابتداکیsnapshotmembership**ہےیالازمی**Apply-timecurrentmembership**بھی۔ دونوںکاروباریطورپرمختلفہیں: snapshotmembershipمیںroomrename/reclassificationکےبعدبھیاصلphysicalcountمطلب رکھسکتاہے؛currentmembershipمیںباہرچلییاinactiveدواپرپرانےcountسےstockpostکرنانہیںچاہتے۔ اسفرقکو“Refreshکرلیں”سےخاموشطےکرنادرستنہیں۔

فیصلہہونےتکshopdataمیںexperiment،productکومصنوعیطورپرواپسactive/roomبدلنا،guardتازہکرنا،sheetrowہٹانا،پرانےcountپرزبردستیApplyنہیں۔ مشتبہopen sheetمحفوظ؛موجودہوجہکےساتھCancel،صحیحclassificationدیکھکرنیاsessionاورphysicalrecountمحفوظراستہہے۔ اگرصرفclassificationبدلیہےتواسےخودبخودstockmovementیاجعلیfinancialvarianceنہبنائیں۔

## 5. ایک نیا blocking سوال — D-122 ابھی منتخب نہیں

**تجویز A:** ہر **counted** row کوApplyکےوقتproductactiveاورsessionکےمحفوظroom/categoryمیںہونالازمی؛باہر/inactiveہوتو**پوراApplyپہلیstockwriteسےپہلےrefuse**،countedzeroبھیشامل،uncountedابھیskip۔ پرانیsheetمحفوظ،Cancel/new/physicalrecount۔ ordinaryاورFound،checkedاورlegacy،سبکیلئےایکsharedassertion؛Refreshکوeligibilityapprovalنہیںبنائیں۔ یہصرف**موجودہstate**کیشرطہے،درمیانکیہرclassificationتبدیلیکیpermanenthistoryیاعامbusinesseditinglockنہیں۔ Active/scopeواپسدرستہوںتوD-120اورcurrentreviewکیباقیشرائطالگضرورپاسہوں۔

**B:** Open/Addکیvalidfrozenmembershipکوکافیسمجھیں؛بعدکیroom/category/productinactiveتبدیلیاپنےآپApplyکوbusinessrefusalنہبنائے۔ StockD-120اورD-121no-batchپھربھیلازمی۔ Activeتبدیلیپرانےtokenکوروکےگی،فریشreviewکےبعدApplyممکن۔ اسانتخابمیںinactiveCount/Clearاورwarning/guideکیہمسازیالگboundedimplementationمنصوبےمیںواضحکرناہوگا،انہیںخاموشکسیطرحچلانہیںدیںگے۔

**جوابباقی؛D-122/AیاBمنظورفرضنہیں۔** D-120/AاورD-121/Aدوبارہنہیںپوچھےجارہے۔ اگلاحصہصرفاسجواباورنئیاجازتکےمطابقboundedimplementation/ضروریadditivetests؛باقیSettings/BackupSync/guideUI/1تا5کھلے؛❌حصہ6/durableidentity/installerشروعنہیں۔

## 6. جانچ،تحفظاورحدود

- موجودہbuild v0.155.0 Aster/3971 C#cases **UNRUN**؛نیاC#testنہیںجوڑا۔ مالککاv0.138.0/3418PASSتاریخیثابتنتیجہ،نئےscopecontractکاPASSنہیں۔
- ✅ **145 static checks PASS**؛487 C# grammar files،5064 calls/11260 member references،0 static issues۔ ✅ **3160 native-guide static/data +309 navigation assertions PASS**؛6 roots/96 topicsاصل،rulesmatrixup-to-dateاور`git diff --check`صاف۔ یہ.NETbuild/Windows/WPFexecutionنہیں۔
- ✅ PT-100کے993trackedpathsمیں **983بےتبدیلی،10existingMarkdownمیںصرفadditions،2نئےMarkdown**۔ تمام177C#testfilesاور39migrationsعیناصل؛productioncode/version/icon/runners/guideoutputsبےتبدیلی۔
- ✅ evidenceMarkdownسےfixtureواپسextractکرکےدوبارہچلایا؛outputbyte-identical۔ FixtureSHA256 `905e5cdf3d674d22f5d1a037ecbae290e302f1442f4c35adc6beeab460b13c12`۔ یہreproducibleSQLreviewہے،businesspolicyمنتخبہونایارuntimecertificationنہیں۔
- اسیbranchپرdocscommit/pushاورactualremoteref/tree/blobآزادجانچکےبعدpublicationکیchatتصدیق؛یہپیرابذاتخودremoteproofنہیں۔
