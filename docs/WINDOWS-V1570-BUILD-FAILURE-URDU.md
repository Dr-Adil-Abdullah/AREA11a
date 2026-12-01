# PT-106 — v0.157.0 Windows build کی CS7036 رکاوٹ،محدود source اصلاح

**2026-11-10؛نیا rerun target v0.157.1 Lobelia /4033 cases۔** مالک کے فراہم کردہ اصل Windows logs کی بنیاد پر پہلی compile رکاوٹ کا محدود patch؛StockTake policy،financial math،UI یا tests کی نئی تبدیلی نہیں۔

## 1. اصل run کیا ثابت کرتا ہے؟

- Launcher صحیح `arena/b4b7bf7b-area11a` branch پر **Already up to date** اورlabel **v0.157.0 Cosmos** دکھاتا ہے۔ Running Area11 بند کی گئی،پھر build شروع ہوا۔ یہ compile error ہے،اس دفعہ locked executable کا error نہیں۔
- Core،Tests اورDesktop کے packages restore ہوئے؛**restore ہونا compile یا test PASS نہیں**۔ Core compile اس error پر رکی:

```text
Area11.Core/Services/StockTakeService.cs(1194,30): error CS7036:
There is no argument given that corresponds to the required parameter 'differencesOnly'
of 'StockTakeService.ReadSheet(SqliteConnection, int, bool)'
```

- اصل summary: **Build FAILED،1 error،3 warnings،30.07 seconds**۔ Error کا summary/launcher میں دوبارہ چھپنا دو الگ errors نہیں۔ Tests execute نہیں ہوئے؛نئے Desktop build/app launch کی کامیابی بھی اس log سے ثابت نہیں۔
- Exact Git HEAD/.NET SDK version اس اقتباس میں نہیں؛branch/label/restore paths اوراصل error موجود ہیں۔ ذاتی Windows username/path دوبارہ نہیں چھاپا؛raw evidence مالک کے پیغام میں محفوظ ہے۔

## 2. اصل وجہ اور ایک call کی اصلاح

Private helper کی declaration لازمی تیسرا argument لیتی ہے:

```csharp
private List<StockTakeLine> ReadSheet(SqliteConnection connection, int sessionId, bool differencesOnly)
```

`CaptureCountEdit` کےfallback میں صرف `(connection, context.SessionId)` دیا گیا تھا۔ C# compiler درست طور پرCS7036 دیتا ہے۔ اب صرف یہ call بدلی ہے:

```csharp
var line = loaded ?? ReadSheet(connection, context.SessionId, false).Single(row => row.Id == lineId);
```

**`false` جان بوجھ کر:** count editor کو پوری unfiltered sheet میں مطلوبہ row چاہیے۔ Equal count یا دوسری pass میں نہ دکھنے والی row بھی editor کی حقیقی row ہے؛`true` لگانا اسے filter کر کے `Single` کو fail کروا سکتا تھا۔ Signature میں optional default نہیں بنایا،نہglobalfilterبدلا۔ باقی تینReadSheetcallsپہلےہیexplicitthirdargumentدیتی تھیں۔

## 3. پچھلی source جانچ کی واضح حد

پچھلے147 static checks،37 source-audit assertions اور“نیا bounded source blocker نہیں ملا” حقیقی compiler run نہیں تھے۔ انہوں نے اسی receiver-less private method call کی **required argument arity** نہیں پکڑی۔ مالک کا اصل Windows compile نتیجہ اس حد کا واضح ثبوت ہے؛پرانے static PASS کو build PASS کہہ کر اسے رد نہیں کیا۔

نیا targeted source gate `check_stocktake_readsheet_arity` چاروں موجودہcall-sitesپر3arguments،requiredsignatureاورCountEditکےexplicitunfiltered`false`کوچیککرتاہے۔ یہ پوریC#زبانکیtype/overload/argumentresolutionنہیں؛مستقبلکیہرcompileغلطیپکڑنےکیguaranteeنہیں۔

`check_stocktake_readsheet_arity_source_negative.py` میں **7 in-memory mutations reject**: چاروں calls کا تیسراargumentہٹانا،CountEditمیں`true`،signatureمیںdefaultسےcontractچھپانا،اورfallbackcallہٹانا۔ خاصاصلownererrorکیواپسیبھیrejectہوتی ہے۔ Production source mutation کےدورانلکھیہی نہیںجاتی۔

## 4. warnings کا اصل حساب

اس ناکام Core run میں **3 دکھائی گئی warnings**:

| جگہ | warning | حالت |
|---|---|---|
| `SingleInstanceGuard.cs(68,13)` | CS8602،possibly null dereference | اسpatchمیںباقی |
| `ImportService.cs(585,38)` | CS8602،possibly null dereference | اسpatchمیںباقی |
| `TimeCorrectionService.cs(169,33)` | CS8601،possible null assignment | اسpatchمیںباقی |

یہ warnings خاموش/disable یا“safe”قرارنہیںدی گئیں۔ پہلےfullerWindowsrunsکی30warningsتاریخیباقی تھیں؛اسبارCoreپرجلدرکنےسےانہیںحلشدہنہیںکہہسکتے،نہ3کوپوریsolutionکاfinalwarningcountمانا۔

## 5. تحفظ اورجانچ کی حد

- Production business code میں صرف ایکcallکاexplicit`false`اضافہ؛تمامStockTakeguards/auth/snapshots/receipts/SQL/math/Count-Clear-Applybehaviorمتن،DesktopUI،دوسرےservicesاصل۔
- تمام **179 C# test files،4033 written cases،39 migrations** اصل؛test assertion کم یاskipنہیںکی،نیاC#caseنہیںجوڑا۔ ExistingpublicCountEditfixturesfullrowloadingکواستعمالکرتےہیں،مگروہاصلrerunسےہیثابتہوںگے۔
- AGENTS§9کےمطابقversion/color/icon/launchers/release/checklistساتھ: **v0.157.1 Lobelia**،brand `#56667B`،dark `#3D4959`،soft `#F0F4F8`۔ Expected4033بدستوراصل۔ GuideR7/6sections/96topicsمیںنیاbusinesslessonنہیںبدلا۔
- یہاں.NETSDK/Windowsموجودنہیں؛**نیاbuild/4033suiteUNRUN**۔ SourcefixکوCS7036کاWindowsپرثابتشدہحلکہناابھیباقی؛دوسریcompile/testerrorآئےتواسےالگاصلنتیجےکےطورپردرجکریںگے۔

### ✅ دستیاب آخری محدود جانچ

- **148 static checks PASS**؛489 C# grammar files،5076 calls/11341 member references،0 static issues۔ یہ compiler نہیں؛پہلےstaticPASSکےباوجوداصلWindowscompileerrorآنےکیحدواضحطورپردرجہے۔
- **7 نئی in-memory source mutations reject**؛newgateپرPT-105کیاصلدوargumentوالیserviceواپسدیکربھیوہیregressionrejectہوا۔ تمام **55 source-negative scripts اور61 SQLite scripts PASS**؛ہر script کےبعدC#source/checkerSHA256عینبحال۔ یہ4033C#casesکیexecutionنہیں۔
- **3164 native-guide static/data +309 navigation assertions PASS**؛R7/6sections/96topicsاورguideoutputsبےتبدیلی۔ Rulesmatrixup-to-date،featureboardکے57statusesسبpartialاصل،checklistv0.157.1کیلئےregenerated،`git diff --check`صاف۔ WPF/printerexecutionنہیں۔
- **تحفظ:** PT-105کے1008trackedpathsمیں **985بےتبدیلی،23متعلقہexistingpaths،2نئےpaths**۔ تمام179C#testfiles/39migrationsعیناصل،4033expectationاصل۔ Service میں صرف نیا `, false` argument؛اسکونکالنےپرپوریپرانیserviceعینبحال۔ DesktopViews/ViewModels،guideoutputsاورباقیservicesبےتبدیلی۔ Existingcheckerتمامgatesعیناصل،صرفtargetedgateاضافی۔ کوئیdelete/renameنہیں۔
- اسیbranchپرcommit/pushاورactualremoteref/commit/tree/blobsکیآزادجانچکےبعدpublicationکیchatتصدیق؛یہپیراخودremoteproofنہیں۔

## 6. مالک کا اگلا قدم

1. پراناlogمحفوظکریں،پھرمعمولکا`START-AREA11.bat`؛banner **v0.157.1 (Lobelia)** ملائیں۔ Sourcebranchوہیہے؛دوسریbranchپرswitchکیضرورتنہیں۔ Appکھلیہوتومعمولکےمحفوظclosepromptکےمطابقبندکریں۔
2. BuildFAILہوتونئیپہلیerrorاورlastsummaryبھیجیں؛یہیerrorدہرائےتوبینر/actualHEADبھی۔ نئیerrorکوپہلےسےحلشددہفرضنہیںکریںگے۔
3. BuildPASSہوتوالگ `tools\RUN-TESTS.cmd` چلائیں؛**4033total/4033passed/0failed/0skipped**کیactualsummaryیافیل ہونےوالےاصلblocksبھیجیں۔ RunnerاکیلاDesktop/WPF/printerکیcertificationنہیں۔
4. [Current Windows checklist](STOCKTAKE-WINDOWS-ACCEPTANCE-URDU.md) کیباقیsyntheticacceptanceالگ؛live-shopfault/SQLexperimentsنہیں۔

⏳D-120/A،D-121/A،D-122/Aاور1تا5کیباقیWindows/Settings/BackupSync/guideUIجانچکھلی۔ ❌حصہ6/durableidentity/installerشروعنہیں۔
