# PT-117 — گائیڈ پسند: چھ test failures اور اصل WPF رنگ کا crash

> **✅ PT-119 — مالک نے گائیڈ مکمل آزما کر منظور کر دی؛ مزید گائیڈ تبدیلی نہیں چاہیے۔** v0.160.1 کے 4131/4131 Windows tests بھی PASS ہیں۔ [قبولیت اور ٹیسٹ انسٹالر کی حیثیت](GUIDE-ACCEPTED-INSTALLER-READINESS-URDU.md)۔ ⏳ یہاں Windows/.NET/Inno دستیاب نہیں اور کوئی فعال build workflow نہیں؛ Setup.exe نہیں بنی۔ باقی ایپ کی جانچ اور production launch الگ ہیں۔ صرف documentation بدلی ہے۔


> **✅ PT-118 — مالک کا اصل Windows v0.160.1 Calathea:4131 PASS/0 FAIL/0 SKIP/4131،7m35s؛ALL GREEN۔** [اصل نتیجہ اور باقی حدود](GUIDE-CALATHEA-WINDOWS-VERIFIED-URDU.md)؛چھ پرانی GuidePreference failures اب اس suite میں باقی نہیں،4131 کو UNRUN نہ کہیں۔ ⏳ نئی Desktop/UI theme-switch crash/DPI قبولیت،34 سابق warnings اور binding review الگ باقی؛یہ پورے app/installer کی منظوری نہیں۔ صرف docs؛code/tests/version اصل،نیا feature یاportion6/installer نہیں۔


## اصل مالک کا نتیجہ — v0.160.0 Maranta

- Tests: **4125 PASS /6 FAIL /0 SKIP /4131 total،7m30s**۔ یہ تازہ actual نتیجہ ہے،نہ UNRUN نہ full green۔ اس سے پہلے کا v0.158.1 نتیجہ اب تازہ نہیں۔
- فراہم کردہ build log میں **Core،Tests اورDesktop تینوں build ہوئے؛34 warnings،0 errors،1m13.91s**۔ Warnings حل نہیں کیں۔ بعد کے crash log سے گائیڈ میں theme menu چلنا اور crash ہونا بھی ثابت ہوا؛اردو/فونٹ/DPI یا1020×740 fit کا screenshot نہیں ملا۔
- Build-under-test label v0.160.0 ہے۔ اصل run کا exact HEAD/SDK version نہیں بتایا گیا؛صرف target net10.0/net10.0-windows نظر آتا ہے۔
- چھوں failures `GuidePreferenceTests` کی ہیں۔ فراہم کردہ مکمل failed list میں پرانے migration/startup failures نہیں ہیں؛انہیں اس run میں ناکام نہیں کہا جا رہا۔ باقی4125 کو دوبارہ UNRUN نہیں لکھیں گے۔ نئی اصلاح کا نتیجہ ابھی الگ درکار ہے۔

## چھ failures کی دو وجوہات

| اصل failing case | دکھائی گئی وجہ | محدود source اصلاح |
|---|---|---|
| `RoundTripStoresOnlyCosmeticSettings` | چار محفوظ fields کے علاوہ computed `IsValid` بھی JSON میں آیا | صرف computed getter پر `[System.Text.Json.Serialization.JsonIgnore]`؛اصل چار fields/schema1 برقرار |
| `MalformedOrUnsupportedReadDoesNotRepairStoredBytes` — `{}` | Missing guide preference field کا `InvalidDataException` باہر نکلا | Read filter میں explicit `InvalidDataException` |
| وہی theory — `Format:2` | Unsupported schema پر وہی uncaught exception | وہی explicit read catch |
| وہی theory — `Columns:7` | Invalid value پر وہی uncaught exception | وہی explicit read catch |
| وہی theory — نامعلوم `Theme` | Invalid value پر وہی uncaught exception | وہی explicit read catch |
| `OversizedReadIsRefusedWithoutChangingFile` | Size guard کا `InvalidDataException` باہر نکلا | وہی explicit read catch |

میری پچھلی غلطی: exception filter میں `IOException` کو کافی سمجھ لیا تھا۔ .NET10 کی اصل definition میں **`InvalidDataException : SystemException`** ہے،`IOException` نہیں۔ اصل reference: [dotnet/runtime v10.0.0](https://github.com/dotnet/runtime/blob/v10.0.0/src/libraries/System.Private.CoreLib/src/System/IO/InvalidDataException.cs)۔ پرانی source checks نے اس hierarchy اور serializer کے computed getter کو execute نہیں کیا؛اسی لیے وہ runtime ثبوت نہیں تھیں۔

## تیسری اصل خرابی — WPF brush freeze

دوسرے فراہم کردہ log میں v0.160.0،Windows10،runtime.NET10.0.13 پر `ApplyGuidePreferences` کی `.Color = colour` assignment نے `InvalidOperationException` دی: سفید brush `#FFFFFFFF` read-only تھا۔ یہ واقعی UI crash ہے،اوپر کی چھ xUnit failures کا حصہ نہیں۔ Exact runtime version معلوم ہے؛exact SDK/HEAD پھر بھی نہیں۔ Report میں536 binding entries کا ذکر ہے،ان کا مکمل متن نہیں ملا؛انہیں حل شدہ یاسب کو اسی crash کی وجہ نہیں کہا۔

پچھلی غلطی: local copy کو ہمیشہ mutable سمجھ لیا تھا۔ WPF اسے بعد میں freeze کر سکتا ہے۔ صرف `Clone` کرکے resource بدلنے سے crash تو رک سکتا ہے مگرپرانے direct brush references والا متن/table پرانا رنگ رکھ سکتا ہے۔ اس لیے دونوں حصے درست کیے:

1. Resource brush کی `Color` mutate نہیں کرتے؛**اسی guide کی ResourceDictionary میں نیا SolidColorBrush** لگاتے ہیں۔ Frozen پر بھی یہی راستہ ہے؛global app resources کو نہیں چھیڑتے۔
2. C# سے بنے document،paragraphs،table rows/cell borders،directory body،card icon/purpose،current chip اورrelated labels بھی اب `SetResourceReference`/DynamicResource استعمال کرتے ہیں۔ عام FrameworkElement اورFlowDocument کے FrameworkContentElement دونوں سنبھلتے ہیں۔ اس طرح موجودہ content بھی replacement palette لیتا ہے؛document/tree/cards دوبارہ بنا کرfocus/scroll نہیں کھوتے۔
3. Theme apply میں blanket catch،چھپی ناکامی،ShowHome،ShowTopic یاReader.Document replacement شامل نہیں۔ اصل preferences write/failure outcome اپنی جگہ ہے۔

استعمال کردہ FlowDocument.Background/Foreground،TableCell.BorderBrush اورFrameworkContentElement.SetResourceReference APIs کو dotnet/wpf کےv10.0.0 reference source سے بھی ملایا؛یہ API/source جائزہ ہے،WPF execution نہیں۔

## v0.160.1 Calathea میں کیا بدلا

پہلی دو production اصلاحات `GuidePreferences.cs` میں ہیں: getter کاJsonIgnore،اورRead کاexplicit exception filter۔ تیسری اصلاح `GuideView.Preferences.cs` اورC# سے بنے رنگ لینے والے عناصر کےresource bindings میں ہے۔ Layout،مواد یاnavigation نیا نہیں بنایا۔ Default/warning کا موجودہ راستہ اب validation failures کو بھی سنبھالتا ہے۔

- خرابی پر فائل **نہ overwrite،نہ delete،نہ repair**؛عارضی defaults اورخبر برقرار۔ Missing-file کا نارمل default راستہ الگ ہی ہے۔
- Validation سخت ہی ہے؛schema،columns،text-size،theme،size limit یاfailed-write guard نرم نہیں کیے۔ `catch(Exception)` کا blanket success نہیں بنایا۔
- صحیح فائل کے چار fields وہی ہیں۔ پرانی v0.160.0 فائل میں اضافی `IsValid` ہو تو reader اسے نظرانداز کر سکتا ہے؛صارف کی تمام پسند صاف کرنا یا migration ضروری نہیں۔
- Tests کے expected چار fields میں `IsValid` شامل کرکے failure نہیں چھپائی۔ تمام **185 موجودہ C# test files اور4131 cases بغیر تبدیلی**۔ کوئی assertion حذف یاskip نہیں۔
- Layout،header،Back/Home/X،sidebar،article کا اصل مواد/targets،فی-login scope،SettingsService/دیگر81 کاروباری services اور39 SQL migrations اصل ہیں؛صرف guide کے programmatic colour consumers کی binding بدلی ہے۔ کوئی نئی feature یاwarning cleanup شامل نہیں۔
- Release شناخت کے لازمی اصول کے تحت version/brand/theme/icon/runner labels نئی ہیں؛یہ guide layout کی نئی منظوری یا business setting نہیں۔

## محدود مقامی جانچ

- ✅ **150 repository static checks**،503 C# grammar files؛member-source resolution میں0 مسائل۔ Compiler یاWindows run نہیں۔
- ✅ Part2 کا contract اب `IsValid` کے ساتھ قریب لگاJsonIgnore اورRead filter میں explicitInvalidDataException بھی لازم کرتا ہے؛پرانی دونوں خرابیاں واپس ڈالنے کی2 نئی mutations رد،ان دونوں سمیت کل40 mutations؛frozen-brush assignment،live resource consumers اوربلاوجہ content rebuild کے خلاف8 مزید guards/probes بھی شامل ہیں۔ یہ source-negative probes ہیں،serializer/WPF execution نہیں۔
- ✅ Guide native3165/navigation312/sidebar43 source/data assertions؛Back23/hybrid31/sidebar42/toolbar24 negative mutations بھی برقرار۔
- ✅185 پرانے test files،39 SQL،81 business services،اصل guide XAML،hosts،App/AppServices،guide content اورغیرمتعلق Desktop files byte-for-byte محفوظ؛دو guide C# view files میں صرف مذکورہ colour-resource اصلاح،ساتھ لازمیrelease theme/icon ہیں۔
- ⏳ نئی v0.160.1 کے **4131 C# cases،Desktop build اورWindows rerun یہاں UNRUN**؛اس ماحول میں.NET SDK/Windows نہیں۔ دو test root causes اورالگ WPF crash کا source path درست کیا؛چھ PASS یاtheme switch crash-free ہونے کا نیا Windows نتیجہ نہیں ملا۔

## اب مختصر rerun

پہلے نئی build **v0.160.1 Calathea** update ہونے کی تصدیق کریں۔ سات منٹ کی پوری suite سے پہلےصرف20 guide-preference cases:

```bat
dotnet test dotnet\Area11.Tests\Area11.Tests.csproj --filter "FullyQualifiedName~GuidePreferenceTests"
```

اس کے بعد مکمل `tools\RUN-TESTS.cmd` — **4131 expected**؛صرف واقعی `failed:0` اورمکمل count آنے پرgreen۔ سابقہ34 warnings اس patch سے resolved نہیں کہیں گے۔

WPF میں بھی اسی نئی build پر:
- System → Dark → Light → System،پھر Reset اوردوبارہ یہی cycle چلائیں؛اصل crash کی جگہ crash نہ ہو۔
- پہلے کھلے home cards،Fields کا current chip،article کی headings/table/related labels اورکھلی directory body بھی رنگ لیں؛صرف نئے کھلے موضوعات نہیں۔
- Theme بدلنے سے موجودہ topic،reading scroll،sidebar state اوراصل کاروباری screen نہ بدلیں۔ guide بند/کھول کرsavedtheme بھی دیکھیں۔

اصل Docs screenshot،overlay/Pin/Back/Home/X اورDPI/اندازاً260-width کی Windows قبولیت بدستور الگ باقی ہے۔
