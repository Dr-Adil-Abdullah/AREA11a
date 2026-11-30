# Windows build / test / optional test-installer template

> **✅ PT-120 — نئی اصل Windows Release build/tests کامیاب:** 0 errors/34 warnings؛4131 PASS/0 FAIL/0 SKIP،2m17s؛run46370028069۔ مالک کی گائیڈ قبولیت برقرار؛134 Python scripts بھی کامیاب۔ [نتیجہ،باقی جامع کام اور403 کی وضاحت](../../docs/COMPLETION-AND-403-CLARIFICATION-URDU.md)۔ Settings endpoint کا403 workflow چلانے کی رکاوٹ نہیں؛⏳ پوری ایپ کی آخری تکمیل/عملی قبولیت اورinstaller ابھی باقی۔


> **⏳ تازہ5.1 — v0.136.0 Comfrey:** CustomFieldOn/OffکاcheckedobservedTx،Owner/entityCASقبلno-op،exactdefensiveentityreceipt؛Update/OnOffکاوہیsharedpersistentguard،pinneddisplayedintent،ackقبلinputconsumption/callbacks،normalblankeditorشامل۔ [PT-78/حدود](../../docs/CUSTOM-DEFINITION-ACTIVE-OUTCOME-URDU.md)؛[پچھلاUpdate/PT-77](../../docs/CUSTOM-DEFINITION-UPDATE-OUTCOME-URDU.md)۔24نئےC#cases/3397suiteUNRUN؛128static/37نئیlexical/32PythonSQLplansمحدود،اصلWindows/provider/WPFنہیں۔ CustomAdd/Move،imperativeSettings/registry/StockTakeباقی؛v0.134.0اصلbuildFAIL/CS0411fixکاrerunاور3warningsابھیباقی؛1تا5بندہونےسےپہلے6/installerنہیں۔ نیچےپرانےcheckpointاعداد/pauseاپنےوقتکےتاریخیہیں۔

> **⏳ تازہ اصل build blocker — v0.134.1 Borage source fix:** مالک کےv0.134.0WindowsrunمیںCorecompileFAIL،1CS0411/3warnings،36.79s؛tests/appنہیںچلے۔ Product.UpdateکےobservedTxمیںexplicitobject?اورno-op/finalreturnnullکی3محدوداصلاحات؛[اصلثبوت/وجہ/حدود](../../docs/WINDOWS-V1340-BUILD-FAILURE-URDU.md)۔126static/3نئیlexicalregressionsمحدود؛3347C#suiteاوراصلWindowsrerunابھیباقی۔ CustomFieldimplementationpaused؛پہلےیہblocker،پھر1تا5باقی؛6/installerنہیں۔ نیچےv0.134.0/docs-onlyاورپرانےنتائجتاریخیہیں۔

> **⏳ D-117 — موجودہ مکمل حالت پہلے یہاں پڑھیں:** [ہوا/باقی کام،دیر اور عارضی اندازہ](../../docs/COMPLETE-STATUS-AND-DECISIONS-URDU.md)؛[تمام117 فیصلے + پانچ بنیادی اصول](../../docs/DECISION-REGISTER-INDEX-URDU.md)؛[اگلا CustomField Update جائزہ شروع](../../docs/CUSTOM-FIELD-NEXT-SCOPE-URDU.md)۔ Code v0.134.0/3347suiteUNRUN؛اس documentation turn میں production code نہیں بدلا۔ نیچے پرانے checkpoint کے نتائج اور “شروع نہیں” والے جملے اپنے وقت کے تاریخی ہیں،موجودہ منظوری/نتیجہ نہیں؛پہلے1تا5 بند،پھر6۔

## Active validation (PT-120)

`.github/workflows/windows-validation.yml` is now an **active tests-only workflow**.
Its push scope is the current Arena branch. It uses Windows 2022 and .NET 10,
builds Core, Tests and WPF Desktop in Release, then runs synthetic C# tests.
It does not install/launch the app, pack an installer, deploy, or use shop secrets.

Verified run [46370028069](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/46370028069)
at commit `7ab421657d249987d2d1fe54d2f7c180eb0ccbf1` completed successfully:
**Release build 0 errors / 34 warnings; 4131 PASS / 0 FAIL / 0 SKIP, 2m17s**.
The TRX artifact is `windows-validation-results` (14-day retention).

The Actions permissions-settings API still returned HTTP 403 to the integration,
but workflow push and execution succeeded. This endpoint failure is NOT evidence
that Actions cannot run. No owner permission change or token sharing is required
for this successful validation path. UTF-8 output and Checks annotations expose
bounded diagnostic summaries when raw log redirects cannot be fetched here.

## Inactive optional packaging template

`tools/ci/build.yml` remains a **template**, not the active validation workflow.
Its optional `make_installer=true` path has NOT been executed. Do not confuse the
successful tests-only workflow above with a produced installer or install test.
Activating packaging must follow remaining readiness/owner gates, not bypass them.
It requires Inno Setup 6 on the runner, publishes self-contained win-x64, and would
retain an unsigned test installer with SHA256. It never installs/launches the app.

The earlier notes about no workflows/runs describe the pre-PT-120 state only.
A successful test job is not a real WPF interaction/printer/restore/install smoke test.

## Windows local packaging fallback

After readiness gates, use .NET 10 SDK and Inno Setup 6 on a Windows build PC:

```bat
dotnet build Area11.sln -c Release
dotnet test dotnet\Area11.Tests\Area11.Tests.csproj -c Release --no-build
tools\MAKE-SETUP.cmd
```

Stop after any failure. The local MAKE-SETUP script publishes/packs; it does not
itself run the test suite. Expected output is `dist\Area11-Setup-v0.160.1.exe`;
**no installer has been built here**. Keep generated binaries/data out of Git.
Test installation on a separate VM/spare PC without shop data/config/network shares:
changing executable folders does not isolate `C:\ProgramData\Area11`.

See [current completion and 403 clarification](../../docs/COMPLETION-AND-403-CLARIFICATION-URDU.md).
