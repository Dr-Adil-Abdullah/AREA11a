# Windows build / test / optional test-installer template

> **⏳ PT-120 — پوری ایپ کی تکمیل صرف installer کی کمی نہیں؛ آخری جامع جائزہ باقی ہے۔** ✅ مالک کے4131 PASS اور گائیڈ کی قبولیت برقرار؛اضافی134 Python scripts کی کامیاب execution،نہ نئے C#/WPF نتائج۔ [صاف موجودہ حیثیت،باقی کام اور403](../../docs/COMPLETION-AND-403-CLARIFICATION-URDU.md)۔ صرف tests کا Windows workflow شامل؛push/run کی اصل تصدیق رپورٹ میں،نہ فرضی کامیابی یا installer۔


> **⏳ تازہ5.1 — v0.136.0 Comfrey:** CustomFieldOn/OffکاcheckedobservedTx،Owner/entityCASقبلno-op،exactdefensiveentityreceipt؛Update/OnOffکاوہیsharedpersistentguard،pinneddisplayedintent،ackقبلinputconsumption/callbacks،normalblankeditorشامل۔ [PT-78/حدود](../../docs/CUSTOM-DEFINITION-ACTIVE-OUTCOME-URDU.md)؛[پچھلاUpdate/PT-77](../../docs/CUSTOM-DEFINITION-UPDATE-OUTCOME-URDU.md)۔24نئےC#cases/3397suiteUNRUN؛128static/37نئیlexical/32PythonSQLplansمحدود،اصلWindows/provider/WPFنہیں۔ CustomAdd/Move،imperativeSettings/registry/StockTakeباقی؛v0.134.0اصلbuildFAIL/CS0411fixکاrerunاور3warningsابھیباقی؛1تا5بندہونےسےپہلے6/installerنہیں۔ نیچےپرانےcheckpointاعداد/pauseاپنےوقتکےتاریخیہیں۔

> **⏳ تازہ اصل build blocker — v0.134.1 Borage source fix:** مالک کےv0.134.0WindowsrunمیںCorecompileFAIL،1CS0411/3warnings،36.79s؛tests/appنہیںچلے۔ Product.UpdateکےobservedTxمیںexplicitobject?اورno-op/finalreturnnullکی3محدوداصلاحات؛[اصلثبوت/وجہ/حدود](../../docs/WINDOWS-V1340-BUILD-FAILURE-URDU.md)۔126static/3نئیlexicalregressionsمحدود؛3347C#suiteاوراصلWindowsrerunابھیباقی۔ CustomFieldimplementationpaused؛پہلےیہblocker،پھر1تا5باقی؛6/installerنہیں۔ نیچےv0.134.0/docs-onlyاورپرانےنتائجتاریخیہیں۔

> **⏳ D-117 — موجودہ مکمل حالت پہلے یہاں پڑھیں:** [ہوا/باقی کام،دیر اور عارضی اندازہ](../../docs/COMPLETE-STATUS-AND-DECISIONS-URDU.md)؛[تمام117 فیصلے + پانچ بنیادی اصول](../../docs/DECISION-REGISTER-INDEX-URDU.md)؛[اگلا CustomField Update جائزہ شروع](../../docs/CUSTOM-FIELD-NEXT-SCOPE-URDU.md)۔ Code v0.134.0/3347suiteUNRUN؛اس documentation turn میں production code نہیں بدلا۔ نیچے پرانے checkpoint کے نتائج اور “شروع نہیں” والے جملے اپنے وقت کے تاریخی ہیں،موجودہ منظوری/نتیجہ نہیں؛پہلے1تا5 بند،پھر6۔

`build.yml` is a **template**, not an active GitHub Actions workflow. As of the
2026-11-10 check this checkout has no `.github/workflows` and the repository lists
zero Actions runs. The Actions permissions-settings API returned HTTP 403 for the
current integration; ordinary source Git access is separate. No installer was
built by writing this template.

To enable, an owner/integration with workflow-write permission must place the file
at `.github/workflows/build.yml`. Do not share credentials in chat. The workflow
builds the entire solution with .NET 10 on Windows and runs the current synthetic
C# suite (3397 written cases at v0.136.0;execution still required), retaining TRX evidence on failure.
A successful test job is not a real WPF/printer/install smoke test.

After enabling, a manual **Run workflow** with `make_installer=true` publishes
self-contained win-x64 only after earlier build/tests pass, packs with Inno Setup6
if available on the runner, and uploads `Area11-test-installer` (14-day retention)
with SHA256. It never installs or launches the shop app on a runner. An unsigned
installer may receive SmartScreen warnings; it is not production certification.
The workflow template and its PowerShell have not been executed here.

Local Windows fallback: run `tools\RUN-TESTS.cmd`, build `Area11.sln -c Release`,
then `tools\MAKE-SETUP.cmd` with .NET10 SDK and Inno Setup6 installed. The local
MAKE-SETUP script publishes/packs; it does **not** itself run the test suite.
Expected output: `dist\Area11-Setup-v0.92.0.exe`. Generated binaries/data must
stay out of Git. Use a separate VM/spare PC with no shop data for test installation:
changing the executable folder does not isolate `C:\ProgramData\Area11`.

See `docs/REMAINING-WORK-AND-TEST-INSTALLER-URDU.md` for remaining work, the
4–8-cycle estimate with caveats, and safe testing conditions.
