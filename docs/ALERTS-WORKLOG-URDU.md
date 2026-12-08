# Alerts: کام اور جانچ کا ریکارڈ

**مقصد:** مالک کی ہدایت کے مطابق دونوں notification bells میں live notification/count کی منطق درست کرنا۔ Alerts کے دوسرے مسائل خود سے حل نہیں کرنے؛ پہلے مالک کو رپورٹ کرنا ہے۔

## موجودہ حصہ — bell counts کی تازہ کاری

- **تشخیص:** `ShellWindow.xaml` میں دونوں بٹن پہلے ہی موجود تھے: `InformationBell` → `InformationCount` اور سرخ `Bell` → `UrgentCount`۔ `AlertReport` live rows سے دونوں گنتیاں نکالتا ہے، اور `ShellViewModel.RefreshAlerts()` ان کی property notifications بھیجتا ہے۔
- **اصل خرابی:** shell کا 30-second session timer پہلے صرف تب `RefreshAlerts()` چلاتا تھا جب کوئی snooze ختم ہو رہا ہو۔ اس لیے Counter/stock/shift کی تبدیلی کے بعد، اگر صارف اسی صفحے پر رہتا، تو bell badge پچھلا عدد دکھاتا رہتا—کسی navigation یا اگلے متعلقہ event تک۔
- **تبدیلی:** `dotnet/Area11.Desktop/ViewModels/ShellViewModel.cs` میں اب ہر session tick پر `RefreshAlerts()` چلتا ہے۔ snooze ختم ہونے پر Alerts board دوبارہ load کرنے کی پرانی شرط برقرار ہے۔ اس طرح badge اگلی 30-second refresh میں نئے live counts لے سکتا ہے؛ یہ فوری/real-time notification ہونے کا دعویٰ نہیں۔
- **موجودہ alert data/count logic میں تبدیلی نہیں کی:** `AlertReport`، classification، database schema، bell bindings اور Alerts board کے دوسرے اعمال نہیں بدلے۔

## اضافی مشاہدات — فیصلہ مالک کا

1. منصوبہ فائل `ROMAN-2-PLAN-ANALYSIS-URDU.md` میں دو bells کو “پیسہ/پرمیشن” اور “اسٹاک/ایکسپائری” کے لحاظ سے تقسیم کرنے کا ذکر ہے؛ موجودہ UI/model انہیں “Urgent” اور “Information” کے مطابق تقسیم کرتے ہیں۔ مثال کے طور پر `expired` alert سرخ severity رکھنے کے باوجود Information count میں جاتا ہے۔ یہ موجودہ scope میں تبدیل نہیں کیا گیا؛ اگر منصوبے والا مطلب حتمی ہے تو اگلے portion میں مالک سے تصدیق درکار ہے۔
2. `AlertService.Report()` exception پر log لکھ کر خالی report لوٹاتا ہے۔ اگر refresh کے بعد بھی PC پر دونوں counts صفر رہیں تو application log میں `The alert board could not be built.` دیکھنا مفید ہوگا؛ اس fallback/DB مسئلے کو اس حصہ میں تبدیل نہیں کیا گیا۔

## ہلکی جانچ

- `python3 tools/check_repo.py` — **PASS**: 175 static checks؛ XML/XAML bindings اور C# brace-balance checks درست۔ اس نے 4,695 xUnit cases کی متوقع تعداد کی تصدیق کی، انہیں چلایا نہیں۔
- Focused Python source assertions — **PASS**: دو الگ bell buttons، ان کے command/count bindings، model count formulas، ہر session tick پر refresh، اور موجودہ count regression fact کی موجودگی verify کی۔ یہ source-level جانچ ہے، runtime نہیں۔
- `.NET` CLI / `msbuild` / `csc` دستیاب نہیں ملے؛ اس لیے build اور xUnit runtime tests **نہیں چلائے گئے**۔ Windows/WPF پر عملی bell refresh کی تصدیق باقی ہے۔
- `RomanVAlertTests.BadgeCountsAreLiveLinesNotFoldedQuantitiesOrDismissalRights` موجودہ urgent/information count classification کو کور کرتا ہے؛ یہ timer/UI refresh کا runtime test نہیں ہے۔

## محفوظ رکھے گئے غیر متعلقہ کام اور push کی حالت

- شروع میں مقامی branch `arena/5ed934d6-area11a`، `HEAD=a9145490af02631d1d296124ea6aad1f377f4dea` تھی؛ fetched `origin/arena/5ed934d6-area11a` (`81fa240b12bd754f94c325463aeb40474fe18ab1`) اس سے 216 commits آگے تھی۔ تقابل سے تصدیق ہوئی کہ باقی remote فائلیں worktree میں موجودہ remote مواد سے ملتی تھیں، سوائے ذیل کے محفوظ مقامی فرقوں کے۔
- اسی موجودہ branch کو remote tip تک **fast-forward** کیا؛ worktree files تبدیل نہیں کی گئیں۔ fast-forward کے بعد baseline `81fa240b12bd754f94c325463aeb40474fe18ab1` تھا۔
- تین غیر متعلقہ docs میں مقامی فرق اور ایک غائب wheel file کو محفوظ رکھا؛ انہیں stage/restore نہیں کیا۔ fix commit میں صرف `ShellViewModel.cs` اور یہ worklog شامل تھے۔
- fix اور worklog کی پہلی نقل commit `8126af2` (`fix alerts bell counts refresh on session tick`) میں اسی branch پر commit اور push ہوئے؛ `git push origin arena/5ed934d6-area11a` کامیاب ہوا۔
- اس push نتیجے کو worklog میں محفوظ کرنے والی docs-only follow-up تبدیلی بھی branch history میں درج ہے؛ کوئی غیر متعلقہ فائل اس کے لیے شامل نہیں کی گئی۔
