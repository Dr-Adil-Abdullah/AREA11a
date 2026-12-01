# PT-115 — منظور شدہ گائیڈ، حصہ 1

**v0.159.0 Myosotis · 2026-11-10 · source implementation؛ Windows/WPF جانچ باقی۔**

مالک نے چھ خاکوں کی ترتیب منظور کرکے آخری ہدایت میں کام دو حصوں میں محدود کیا: پہلے header، Back، Home، Close اور home کے چھ کارڈ؛ دوسرے میں clickable path، sidebar، مضمون اور مقامی پسند۔ **یہ صرف پہلا حصہ ہے؛ اس کے جائزے سے پہلے دوسرا حصہ شروع نہیں کیا۔** پہلے مرحلے کا پرانا «Home بٹن نہیں» فیصلہ تازہ منظوری سے بدل چکا ہے۔

## 1020×740 Docs میں کیا بدلا

- اصل `GuideWindow` اب بھی **1020×740، minimum760×500** ہے، اصل native title bar بھی برقرار۔ اس فائل یا اس کے close host کو نہیں بدلا۔ یہ outer window dimensions ہیں، actual reading/client dimensions نہیں۔
- بڑا تعارفی header ہٹا کر چھوٹا toolbar کیا۔ راستے سے آزاد، ہمیشہ موجود header کے الگ LTR grid columns ہیں: **بائیں `>>`، لچک دار جگہ، Back، گھر والا Home، حفاظتی وقفہ، واپس کام پر اور دائیں X**۔ سرچ کو toolbar میں منتقل نہیں کیا؛ موجودہ sidebar سرچ اسی حالت میں ہے۔
- **X اور Back دو الگ Button، الگ vector نشان اور الگ handlers ہیں۔** X سیدھا guide بند کرتا ہے؛ Back اصل parent کھولتا ہے اور home پر بند کرتا ہے۔ Home اسی guide کا home کھولتا ہے، window بند نہیں کرتا۔ ہوم پر Back enabled ہے۔
- Home44،Back44،X48 DIPs ابتدائی control sizes ہیں؛ padding کے ساتھ header خود `Auto` height ناپتا ہے، اسے خاکے کی52–60 height پر lock نہیں کیا۔ Close/Home کا الگ ابتدائی gap28 DIPs ہے؛ وہ بھی actual Windows قبولیت میں جانچنا ہوگا، ناپا ہوا حتمی فاصلہ نہیں۔
- Header focus کا موٹا حلقہ overlay ہے؛ keyboard focus آنے سے control کا سائز نہیں بدلتا۔ Card focus بھی overlay stroke ہے تاکہ ناپی ہوئی چوڑائی focus سے نہ بدلے۔
- Metadata اور load-failure کی خبر خاموش مگر ہمیشہ دستیاب footer میں ہے؛ sidebar بند ہونے سے failure message نہیں چھپتا۔
- Home کے اصل چھ roots برقرار۔ ہر کارڈ: ایک local monoline vector، الگ LTR English title، الگ RTL اردو نام، ایک مختصر مقصد۔ Full article کو کارڈ میں بھرنا ختم؛ اصل guide source میں تبدیلی نہیں۔ Cards اپنے اصل topic IDs کھولتے ہیں۔
- ابتدائی XAML grid دو کالم ہے۔ Native `Measure` سے ہر کارڈ کے متن، نشان اور padding کی natural desired width لے کر **actual RootGrid width** کے مطابق1/2/3 کالم لگتے ہیں؛ پن شدہ حالت میں max2۔ چھوٹی window میں compact font کے باوجود3 کالم نہیں بنیں گے:3 کے لیے actual client/grid width کا ابتدائی1100DIP budget بھی لازم ہے؛یہ measured minimum کا بدل نہیں،اورWindows پر حتمی ثابت شدہ breakpoint نہیں۔ بڑی لکھائی/کم جگہ میں1 کی محفوظ صورت؛ فونٹ کو چھوٹا نہیں کرتے۔ Scroll برقرار، چھ میں سے کوئی card حذف نہیں۔ یہ measurement کا سورس ہے، یہاں Windows پر حاصل شدہ measurements نہیں۔

## رویہ اور پرانی چیزوں کی حفاظت

- Back/Esc کا structural-parent طریقہ، root سے home اور home سے close پہلے جیسا؛ direct deep link بھی اپنے parents سے واپس آتا ہے، visit history سے نہیں۔ نئی Home click reset کے بعد visible Home button پر focus رکھتی ہے؛ home scroll اوپر آتا ہے۔
- Backspace،TextBox/PasswordBox editing،modifier keys اور held-key repeat guards برقرار۔ Close اب بھی صرف `CloseRequested` دیتا ہے۔ اصل Shell کا focus restoration اور Docs window کا Close handler byte-for-byte اصل ہیں؛ business Save/Cancel/Refresh نہیں جوڑے۔
- Topic tree،سرچ نتائج،compact directories،directory کی مکمل رہنمائی،article body اور heading jumps برقرار۔ Heading jump navigation level نہیں بنتا۔
- Sidebar کی پچھلی closed/overlay/pin logic،260+16 budget اور body thresholds نہیں بدلے۔ **منظور شدہ بائیں sidebar کی عملی منتقلی، نئی sizing اور clickable path دوسرے حصے میں ہیں۔** اس پہلے حصے میں `>>` بائیں منتقل ہو چکا ہے، مگر پرانا RTL sidebar host ابھی اپنی پرانی سمت میں کھلتا ہے؛ یہ معلوم عبوری فرق ہے، مکمل منظور شدہ layout نہیں۔
- پچھلے read-only breadcrumbs ابھی برقرار ہیں؛ نئی clickable دو قطاروں والی صورت دوسرے حصے کی ہے۔ Preferences،سرچ کی toolbar integration اور article redesign ابھی نہیں کیے۔

## محدود ثبوت

- ✅ **149 repository static checks**،497 C# files کی grammar،5105 calls/11394 member references کی source resolution،0 مسئلے۔ یہ compiler نہیں۔
- ✅ Native guide3165،navigation312،sidebar42 source/data assertions؛اصل source/native/offline guide parity برقرار۔
- ✅ Toolbar/home کی24 نئی in-memory negative mutations؛Back کی23،hybrid کی31 اورsidebar کی40 mutations رد۔ پرانے Back check میں «Home نہ ہو» کو نئی منظوری کے مطابق «Home درست wired ہو» سے بدلا؛structural Back/keyboard/close guards نہیں ہٹائے۔
- ✅ تمام **182 پرانے C# test files اور39 production SQL migrations byte-for-byte محفوظ**؛GuideWindow،Shell،GuideNavigation،GuideSidebar،SettingsService اور اصل guide artifacts بھی محفوظ۔
- ⏳ **20 اضافی public C# cases** لکھے؛مجموعی متوقع **4099**،یہاں UNRUN۔ چھ labels،unknown fallback،packaged root parity،measured columns/pin cap/invalid values اور Home-reset کے بعد Back-close کے contracts شامل ہیں۔ پرانے assertions یا مالی tests نہیں بدلے۔
- ⏳ یہاں .NET SDK/Windows/WPF موجود نہیں؛نہ Desktop build،نہ اصل screenshot،نہ Urdu font/DPI layout،نہ حقیقی focus/input کو PASS کہا۔ پچھلا actual Windows نتیجہ v0.158.1 کا4038PASS/21FAIL ہی ہے؛درمیانی fixes کا rerun بھی ابھی الگ باقی ہے۔

## Windows پر اسی حصے کی مختصر قبولیت

1. Update کے بعد label **v0.159.0 Myosotis** اور درست commit دیکھیں۔ `tools\RUN-TESTS.cmd` سے مکمل4099 suite چلائیں؛نتیجہ الگ محفوظ کریں،expected count کو PASS نہ سمجھیں۔
2. Desktop بھی build کریں: `dotnet build dotnet\Area11.Desktop\Area11.Desktop.csproj`۔ Docs کی اصل1020×740 window میں screenshot لیں؛X/label،اضافی gap،house Home،Back اوربائیں`>>` الگ اور بے کٹاؤ دکھنے چاہییں۔ Native title bar الگ رہنا منظور شدہ ہے۔
3. Deep Fields topic سے Back ایک parent؛Home سے چھ کارڈ؛Home پرBack/Esc guide بند۔ دوسرے topic سےX فوراًguide بند۔ پہلے سے لکھا ہوا اصل فارم نہ مٹے اور focus واپس ملے۔ Search text میںBackspace حرف مٹائے؛key hold خود کئی درجے نہ پار کرے۔
4. 760×500 پر دو کالم اورضروریscroll دیکھیں؛چھ کارڈ سب قابلِ رسائی ہوں۔ actual card font/width کے سبب emergency1 صرف واقعی کم جگہ پر۔ بڑی window میں3 اورeffective Pin میںmax2۔ 100/125/150%DPI اوراردو فونٹfallback پر کوئیعنوان یا control نہ کٹے۔
5. Actual client width،header `ActualHeight`،card widths اورپن کے بعد باقی جگہ WPF میں ناپیں۔52–60/260 کو حتمی نہ سمجھیں؛sidebar کا260 ابھی پچھلا budget ہے،دوسرے حصے کی اصل پیمائش باقی ہے۔

**یہیں رکنا ہے:** حصہ1 کے جائزے/منظوری سے پہلے clickable path،sidebar relocation،article redesign یا فی-login preferences نافذ نہ کریں۔ کاروباری/مالی پالیسی،startup recovery اور installer اس کام سے تبدیل یا مکمل نہیں ہوئے۔
