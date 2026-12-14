# حصہ ۶ — پوری ایپ تھیم (ابتدائی نفاذ v0.172.0 Poppy) — PT-132 / D-126

**تاریخی نفاذ:** برانچ `arena/5ed934d6-area11a` · D-126 میں Poppy (`#8A3324`) ابتدائی default تھا۔
**موجودہ release alignment (Version 10 POS، ۳۰ نومبر ۲۰۲۶):** White Rose Light (`#7A3050`) default، rich rose-plum shade ہے؛ white-text contrast **8.88:1** (کم از کم 4.5:1) ہے۔ Visible wordmark `White Rose POS` اور sign-in/shell label `POS Version 10 — White Rose` ہیں۔ محفوظ سابق Black Rose/Jasmine/Flora/Lagoon/Sodalite/Dogwood/Poppy Light/Dark keys mode برقرار رکھتے ہوئے in-memory White Rose پر پڑھی جاتی ہیں، database row نہیں لکھی جاتی۔ نئی دکان کا `brand.appName` White Rose POS ہے؛ موجودہ owner-customized alias کبھی overwrite نہیں ہوتا۔ چار palettes × Light/Dark (۸ انتخاب) برقرار ہیں: White Rose, Marigold, Neem, Neel. Brand/dark/soft shades `#7A3050` / `#5B1E3A` / `#F7E9EE`; generated icon and assembly product/version source values align. The downloaded-ZIP launcher route now flows through the process-close check instead of skipping to build. Local static checks and the rules matrix are documented in the Version 10 package handoff; Windows/.NET/xUnit/WPF smoke and installer compilation remain pending in this Linux workspace. Every v0.175.x/v0.8 result below is historical, not Version 10 evidence.

**اصل مالک اجازت:** «نیکسٹ» — حصہ ۶؛ چار palette/mode فیصلے D-126 میں درج:

1. **رنگ:** آٹھ انتخاب کے لیے چار palette × Light/Dark؛ موجودہ Version 10 default **White Rose** (`#7A3050`، white contrast `8.88:1`)، ساتھ **Marigold** (`#B45309`)، **Neem** (`#047857`) اور **Neel** (`#1D4ED8`)۔ سابق Black Rose/Jasmine/Flora/Lagoon/Sodalite/Dogwood/Poppy کی محفوظ keys نئے White Rose کے اسی Light/Dark mode میں normalize ہوتی ہیں؛ dark rail مستقل dark۔
2. **شکل:** مکمل **Dark mode** شامل (تمام صفحے، گرڈ، ڈائیلاگ، بٹن، منتخب قطار theme-aware) — رسید/پی ڈی ایف اب بھی white paper۔
3. **محفوظ بحالی:** ترجیح کاروباری DB میں (`appearance.theme`)؛ **صرف مالک**؛ ری اسٹارٹ پر محفوظ انتخاب بحال؛ corrupt/گم row ⇒ ڈیفالٹ (White Rose Light)، **row کبھی read پر rewrite نہیں ہوتی**۔
4. **Scope:** spec جیسا + مکمل گرڈ/ہیڈر/منتخب قطار/field/hover/scrim/ghost کی ہارڈ کوڈڈ hexes نئے theme tokens میں بدلیاں — WCAG AA (≥4.5) har pair پر test-pinned۔

---

## کیا بنایا گیا؟

### ۱) نیا Core projection — `AppTheme.cs`
- ۸ variants کا registry (`AppThemes.All`)، canonical keys (`white-rose-light` … `neel-dark`)، `IsKnownKey`، `Normalize` (trim + JSON quotes ہٹا کر lowercase؛ سابقہ Black Rose/Jasmine/Flora/Lagoon/Sodalite/Poppy/Dogwood keys mode کے ساتھ White Rose بنتی ہیں؛ junk ⇒ DefaultKey + warning; row کبھی rewrite نہیں)، `ContrastRatio` (public، tests کی پین)۔
- Light اور Dark دونوں شکلوں کے مکمل token tables (canvas/surface/sidebar/text/muted/line/brand ×3/field/grid/semantic ×3 جوڑوں ×2 + GhostHover/Scrim/SelectedRow)۔
- نیا Constant `AppThemes.ThemeKey = "appearance.theme"`۔

### ۲) Theme.xaml — tokens + implicit styles
- نئے brushes: `GridHeaderBrush`, `GridHeaderTextBrush`, `GridHoverBrush`, `FieldBrush`, `GhostHoverBrush`, `ScrimBrush`, `SelectedRowBrush`, `SelectedRowTextBrush`۔
- موجودہ release palette White Rose Light (`#7A3050`) ہے؛ `Theme.xaml`, `BuildInfo` اور `VERSIONS.md` checker کے ذریعے aligned رہتے ہیں۔
- `MutedBrush` #6B7280 → **#5F6873** (contrast 4.42 → 5.17 on canvas)؛ `DangerBrush` #DC2626 → **#B91C1C** (4.41 → 5.91 on soft)۔
- نئی implicit styles: `DataGridColumnHeader` (header رنگ/حد)، `DataGridRow` (hover + selected)، `DataGridCell` (selected foreground)، `ListBoxItem` (hover + selected) — تمام ہارڈ کوڈڈ hexes ختم۔
- **BrandDark بمقابلہ BrandEmphasis الگ:** hover کے پر white AA (deep shade, دونوں modes)، soft پر emphasis کے لیے Light میں گہرا / Dark میں ہلکا shade — دونوں chips کی AA برقرار؛ light mode میں دونوں ایک ہی رنگ (pixel-identical)۔
- Input styles (TextBox/PasswordBox/ComboBox) اب `FieldBrush`/`TextBrush`؛ DataGrid `SurfaceBrush`۔

### ۳) Runtime applicator — `AppThemePainter.cs`
- `Application.Resources` میں **shared SolidColorBrush instances کی جگہ `Color` بدلنا** → تمام StaticResource consumers، کھلی ونڈوز، dialogs، grids فوراً update؛ Missing/frozen brush ⇒ log + باقی tokens پھر بھی لگتے ہیں (دکان کبھی صرف رنگ کی وجہ سے بند نہیں ہوتی)۔
- Startup (`App.OnStartup`): `AppThemePainter.ApplySaved(...)` LabelResources کے فوراً بعد، پہلی ونڈو سے پہلے۔
- `ApplySaved`: row corrupt/گم ⇒ `Normalize` warning + Default؛ read exception ⇒ log + Default؛ **read کبھی row نہیں لکھتا**۔

### ۴) Settings (مالک-صرف، audited)
- نئی key `appearance.theme` (Version 10 default `white-rose-light`; سابقہ `black-rose-*` اور Jasmine/Flora/Lagoon/Sodalite/Dogwood/Poppy Light/Dark keys صرف پڑھتے وقت White Rose کے matching mode پر map ہوتے ہیں؛ ابتدائی D-126 نفاذ میں `marigold-light`) — `Defaults` میں، **RequiresOwner** میں، **SetMany** کا owner-only gate، **Guard** میں canonical-8-keys validation، **SetUiOnly سے منع** (audited path only) — بالکل iconFileName/billBasis والے pattern پر۔
- Settings screen: **App name & icon** tab میں نیا **Appearance** گروپ — ListBox (8 rows، swatches + نام)، live preview، owner-not-owner ⇒ disabled + guard in setter، «Save» پر atomic main settings کے ساتھ persist (manager کی save values کو چھیڑے بغیر)، AppearanceSummary line («Saved: …»)؛ **Settings کے کھلنے پر محفوظ theme دوبارہ لاگو** (unsaved preview کبھی survive نہیں کرتا)۔
- XAML constraint برقرار: ۸ top-level tabs (anchor/clamp/inventory contracts) — کوئی نیا TabItem نہیں؛ bindings `check_repo` سبز (row type = class)۔

### ۵) Views کی ہارڈ کوڈڈ hexes → tokens
`AuditView` (×2), `PosView` (unit-price box, rowspan scrim), `ShellWindow` (کاؤنٹر ComboBox), `ExternalPeriodWindow` (warning border, danger text) — سب `GhostHoverBrush`/`ScrimBrush`/`FieldBrush`/`WarningBrush`/`DangerBrush`۔ باقی بچ جانے والے hexes **fixed dark rail** (sidebar/notices/bell badge) ہیں — دونوں modes میں مستقل؛ رسید views میں کوئی hex نہیں ملا تھا۔

### ۶) نیا Core projection کے ۱۳ public cases (`AppThemeTests.cs`)
(`BrandEmphasis` chips اور status lines کا foreground ہے — owner-visible text کبھی button-hover shade پر نہیں لیٹا۔)

ابتدائی D-126 tests میں registry کے ۸ unique canonical choices، default marigold-light، Normalize (missing/junk/quotes/case)، **WCAG AA (≥4.5)** ہر annotated pair×8 variants، owner save/reload اور non-owner refusal شامل تھے (**اس نفاذ کا تاریخی کل 4381**؛ موجودہ repository suite کی گنتی الگ ہے)۔ v0.175.2 tests Lagoon default/color/wordmark اور legacy Sodalite + Dogwood + Poppy mapping کو pin کرتے ہیں۔

---

## کیا چیزیں ثابت ہیں (یہاں سے ہرگز نہیں)

- **v0.175.2 Lagoon CI [48372335582](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/48372335582) — کامیاب** (`3cda4fc`; Release build **0 errors/46 warnings**, **4729/4729 tests، SKIP 0**, WPF page-renderer smoke). v0.175.1 historical CI [48365203825](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/48365203825) اسی suite میں Sodalite palette کے WCAG AA اور legacy-key mapping tests کے لیے تھا۔ D-126 کا پرانا release-change evidence: Windows CI 46694795608 — 4381/4381، 0 errors/32 warnings۔
- **Version 10 source check (current handoff):** `tools/check_repo.py` **176/176**; real tree-sitter C# grammar parsed **611 files, 0 error nodes**. The rules matrix and `git diff --check` pass; the runner counts **4,769** cases. No Version 10 Windows/.NET build, xUnit, WPF smoke, or installer run is claimed.
- `tools/check_repo.py` — **156/156 PASS** (tree-sitter grammar pass سمیت: ۵۳۵ C# فائلیں ۰ error nodes؛ ۵۵۷۰ calls + ۱۲۰۹۸ member references resolved؛ 156 contracts green)۔
- XAML XML parse + ۸ top-level tabs + `DisplayMemberPath`/`ItemTemplate` تضاد پکڑا گیا اور درست کیا گیا۔
- مقامی **Linux sandbox** میں `dotnet` CLI نہیں؛ نئی شناخت کا compile/build/test اور WPF smoke Windows CI 48365203825 میں پاس ہوا۔ حقیقی PC کی مکمل appearance/physical acceptance الگ باقی ہے۔
- **Version 10 physical acceptance آپ کے PC پر ابھی باقی:** White Rose Light default سمیت تمام ۸ swatches، live flip، restart restore، dark mode کے صفحے/گرڈ/ڈائیلاگ، receipt white paper، Settings refresh اور corrupt-row fallback پر اصل Windows app چلا کر دیکھیں؛ static checks اسے ثابت نہیں کرتے۔

**مالی فارمولے/quote/posting/D-93/تاریخی بل/ڈرافٹس — سب اصل۔** Installer Phase 6 غیر مجاز۔ حصہ ۷ (کاؤنٹر/پروفائل/سپلائر چھانٹی/تاریخ) کا نیا «کاروباری تاریخ کا محفوظ منظور شدہ مستقل رویہ» اپنا الگ مالک فیصلہ مانگتا ہے — **پوچھے بغیر شروع نہیں ہوگا۔**

## معلوم حدود اور آپ کے فیصلے کے منتظر

- Dark rail (sidebar) ہمیشہ dark رہتا ہے — دونوں modes میں مستقل (design فیصلہ، "پہلے کا theme" انجن مستقل)۔
- ComboBox کے dropdown popup کا background OS پیش کرتا ہے (WPF limitation، pure dark نہیں ہوگا) — اگلا revision میں ضرور دیکھیں؛ contrast مشف ہے کیونکہ item text FieldBrush پر ہے۔
- ہر نئی feature/test release → version، code name، visible wordmark، brand colour اور icon ساتھ بدلیں؛ موجودہ Version 10 appearance default White Rose Light ہے۔ Black Rose، Jasmine، Flora، Lagoon، Poppy، Dogwood اور Sodalite سابق defaults ہیں، موجودہ release کی ترتیب نہیں۔
- ۰٫۱۶۳٫۰ کا پرانے release note میں DB fallback (v0.163.0 کا قدیمی claim) دیکھ کر دھیان رکھیں — AppThemes.Normalize warnings صرف logs میں، UI میں نہیں۔
