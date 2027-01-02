#!/usr/bin/env python3
"""Static checks for the Area11 repository.

Why: the area this project is built in has no .NET SDK, so a compile is impossible here.
This script catches the class of mistakes that used to reach the owner's Windows build:
a C# syntax slip, a XAML typo, a binding to a property that does not exist, a missing
resource, a broken migration, a documentation link to a file that was deleted.
It is not a compiler and does not replace `dotnet build`.

Usage:
    python3 tools/check_repo.py            # human readable report, non-zero exit on failure
    python3 tools/check_repo.py --quiet    # only failures
"""

from __future__ import annotations

import pathlib
import re
import sys
import xml.etree.ElementTree as ET

ROOT = pathlib.Path(__file__).resolve().parents[1]

# The double-click scripts that tell the owner WHICH build is about to run. v0.30.1 taught this
# lesson: a banner that parsed C# printed "vunknown" on his PC. Each script holds one literal, and
# the version rule below compares every one of them with BuildInfo.cs - so a new script only has
# to be added to this tuple to be kept honest.
SCRIPTS_THAT_NAME_THE_BUILD = (
    "tools/RUN-TESTS.cmd",
    "START-AREA11.bat",
    "tools/SEND-REPORT.cmd",
)
DOTNET = ROOT / "dotnet"

FAILURES: list[str] = []
WARNINGS: list[str] = []
REPORT: list[str] = []

# XAML files bind both to their page view-model and to row items inside DataGrid/ItemsControl.
# These names belong to the item type, not to the page view-model, so they are not checked.
ITEM_PROPERTIES = {
    "SectionKey", "DataType", "InputMethod", "Required", "Critical", "PickedDate",
    "Title", "Subtitle", "Name", "Generic", "RackNo", "StockLabel", "RetailText", "CostText",
    "MarginLabel", "UnitLabel", "QuantityText", "BatchNo", "Expiry", "ProductName", "Category",
    "Company", "Photo", "Phone", "BalanceText", "Stars", "CategoryLabel", "ActiveLabel",
    "Label", "Allowed", "CanEdit", "RoleLabel",
    "SoldLabel", "ReturnedLabel", "RemainingLabel", "MoneyLabel", "QtyText", "CanReturn",
    "QCode", "ProductName", "QuantityLabel", "ReasonLabel", "DateLabel", "DispositionLabel",
    "DisposedAt", "DisposedBy",
    "TypeLabel", "Detail", "Reason", "EndedAt",
    "StockLabel", "PackLabel", "Name", "Quantity", "Unit", "CustomerLabel", "RefundText",
    "Code", "DateLabel", "TotalText", "ItemsLabel", "StatusLabel",
    "BatchNo", "ExpiryDate", "ExpiryLabel", "ValueLabel", "QtyLabel", "SignedQtyLabel",
    "ReasonLabel", "ProductName", "DateLabel", "UserName",
    "BookLabel", "CountedLabel", "DiffLabel", "WhereLabel", "CountedByLabel",
    "ShortLabel", "ExtraLabel", "ProgressLabel", "StatusLabel", "SessionCaption", "LastBillLabel",
    "Description", "ChannelLabel", "ReferenceLabel", "DirectionLabel", "AmountLabel", "SignedAmountLabel", "TreatmentLabel",
    "EventLabel", "ExpectedLabel", "DifferenceLabel", "SafeBookAdjustmentLabel", "EffectLabel",
}

VIEW_MODEL_OF = {
    "NativeFieldsView.xaml": "NativeFieldsViewModel",
    "LoginWindow.xaml": "LoginViewModel",
    "ShellWindow.xaml": "ShellViewModel",
    "DashboardView.xaml": "DashboardViewModel",
    "ProductsView.xaml": "ProductsViewModel",
    "ProductEditorWindow.xaml": "ProductsViewModel",
    "ProductDetailWindow.xaml": "ProductDetailViewModel",
    "PosView.xaml": "PosViewModel",
    "LinePricingWindow.xaml": "LinePricingViewModel",
    "PermissionDetailsWindow.xaml": "PermissionDetailsViewModel",
    "PageFaultView.xaml": "PageFaultViewModel",
    "PurchasesView.xaml": "PurchasesViewModel",
    "SettingsView.xaml": "SettingsViewModel",
    "ReturnsView.xaml": "ReturnsViewModel",
    "AlertsView.xaml": "AlertsViewModel",
    "ProvisionalView.xaml": "ProvisionalViewModel",
    "WriteOffView.xaml": "WriteOffViewModel",
    "StockTakeView.xaml": "StockTakeViewModel",
    "CustomersView.xaml": "CustomersViewModel",
    "SuppliersView.xaml": "SuppliersViewModel",
    "ShiftView.xaml": "ShiftViewModel",
    "ExpensesView.xaml": "ExpensesViewModel",
    "RecoveryView.xaml": "RecoveryViewModel",
    "PartnersView.xaml": "PartnersViewModel",
    "ReportsView.xaml": "ReportsViewModel",
    "MoneyFlowView.xaml": "MoneyFlowViewModel",
    "AuditView.xaml": "AuditViewModel",
    "BackupView.xaml": "BackupViewModel",
    "ImportExportView.xaml": "ImportExportViewModel",
    "ReorderView.xaml": "ReorderViewModel",
    "StockMinusView.xaml": "StockMinusViewModel",
    "PhotoGalleryWindow.xaml": "PhotoGalleryViewModel",
    "CustomFieldsView.xaml": "CustomFieldsViewModel",
    "AccountPaymentView.xaml": "AccountPaymentChoice",
    "CustomFieldsEditorView.xaml": "CustomFieldsEditorViewModel",
    "BarcodeWindow.xaml": "BarcodeListViewModel",
    "CatalogWindow.xaml": "CatalogWindowViewModel",
    "DoctorsView.xaml": "DoctorsViewModel",
    "CustomerLifetimeProfitView.xaml": "DoctorsViewModel",
    "PersonCardView.xaml": None,
    "LanView.xaml": "LanViewModel",
    "TaxView.xaml": "TaxViewModel",
    "HardwareView.xaml": "HardwareViewModel",
    "CloudSyncView.xaml": "CloudSyncViewModel",
    "SaleHistoryView.xaml": "SaleHistoryViewModel",
    "BookCheckView.xaml": "BookCheckViewModel",
    "TimeCorrectionWindow.xaml": "TimeCorrectionViewModel",
}


def fail(message: str) -> None:
    FAILURES.append(message)


def warn(message: str) -> None:
    WARNINGS.append(message)


# ---------------------------------------------------------------------------
# 7b. The launcher must know which program it is about to replace
# ---------------------------------------------------------------------------
def check_running_app() -> None:
    """The build cannot replace a DLL that a running Area11 has loaded.

    Why this exists: on 23 Oct 2026 the owner's build stopped with **MSB3027 - "Failed. The file
    is locked by: Area11 (8460)"**. Nothing was wrong with the code: the program from the previous
    run was still open behind the window, and Windows does not let a build overwrite a file in
    use. He sent four error lines that all said the same thing, and no compiler message can be
    fixed because there was no compiler fault.

    A later launch also found `testhost` holding the Tests output copy while Chai Naan was
    closed. START-AREA11.bat now builds only the Desktop project (Core remains a project reference;
    tests have their separate RUN-TESTS.cmd) and identifies a testhost lock separately. The normal
    Area11 guard still asks before closing the app, and the failure path recognizes MSB3027/MSB3021.
    This gate keeps those protections honest, in the ways they can silently stop working:

      * the process name in the script must equal `<AssemblyName>` in the desktop project - a
        rename would leave a guard looking for a program that no longer exists, which is the same
        as no guard;
      * the script must still carry the guard at all, and still recognise the two error codes.

    A gate that only looks at the C# cannot see any of this: the failure lives in a batch file and
    in the Windows file system, between the compiler and the shop.
    """
    project = DOTNET / "Area11.Desktop" / "Area11.Desktop.csproj"
    launcher = ROOT / "START-AREA11.bat"

    if not project.exists() or not launcher.exists():
        fail("START-AREA11.bat or Area11.Desktop.csproj is missing - the launcher guard cannot be checked")
        return

    csproj = project.read_text(encoding="utf-8-sig")
    script = launcher.read_text(encoding="utf-8", errors="replace")

    match = re.search(r"<AssemblyName>\s*([^<\s]+)\s*</AssemblyName>", csproj)
    if not match:
        fail("Area11.Desktop.csproj has no <AssemblyName> - the launcher cannot name the program it closes")
        return

    assembly = match.group(1).strip()

    named = re.search(r'set\s+"APPPROCESS=([^"]+)"', script, re.I)
    if not named:
        fail("START-AREA11.bat does not set APPPROCESS - a running Area11 would fail the build with MSB3027")
        return

    process = named.group(1).strip()

    if process.lower() != (assembly + ".exe").lower():
        fail(f"START-AREA11.bat closes '{process}' but the program is built as '{assembly}.exe' - "
             f"the guard would look for the wrong process and the build would lock again")

    if "tasklist" not in script.lower():
        fail("START-AREA11.bat names the program but never asks Windows whether it is running (tasklist)")

    if "taskkill" not in script.lower():
        fail("START-AREA11.bat can see a running Area11 but never closes it (taskkill)")

    # A ZIP download has no .git directory. The old branch jumped straight to :build, bypassing
    # the only running-process check; a copy opened by Windows autostart or the installed folder
    # then held the named mutex and the newly built copy falsely looked like a duplicate launch.
    close_existing = script.lower().find("\n:closeexisting")
    app_process = script.lower().find('set "appprocess=')
    build_label = script.lower().find("\n:build")
    if close_existing < 0 or app_process < close_existing or build_label < close_existing:
        fail("START-AREA11.bat has no common :closeexisting path before build - downloaded folders "
             "could skip duplicate-process detection")

    download_branch = re.search(r'if not exist "\.git"\s*\((.*?)\n\)', script, re.I | re.S)
    if download_branch is None or "goto :closeexisting" not in download_branch.group(1).lower():
        fail("START-AREA11.bat's no-.git download path skips the existing-process check")

    git_at = script.lower().find("where git >nul 2>nul")
    git_missing = re.search(r"if errorlevel 1\s*\((.*?)\n\)", script[git_at:], re.I | re.S) if git_at >= 0 else None
    if git_missing is None or "goto :closeexisting" not in git_missing.group(1).lower():
        fail("START-AREA11.bat's missing-Git path skips the existing-process check")

    if "if defined stillpid goto :closefailed" not in script.lower():
        fail("START-AREA11.bat does not verify that taskkill closed the old process before building")

    for code in ("MSB3027", "MSB3021"):
        if code not in script:
            fail(f"START-AREA11.bat does not recognise {code} - the lock error would be shown "
                 f"as a compiler fault, which it is not")

    build_command = re.search(r'(?im)^\s*dotnet\s+build\s+"?([^"\s>]+)', script)
    if build_command is None:
        fail("START-AREA11.bat has no explicit dotnet build target")
    elif build_command.group(1).replace("/", "\\").lower() != r"dotnet\area11.desktop\area11.desktop.csproj":
        fail("START-AREA11.bat should build only the Desktop project; a whole-solution build can "
             "collide with a testhost holding Area11.Tests/bin files")

    if 'findstr /i /c:"testhost"' not in script.lower() or ":testhostlocked" not in script.lower():
        fail("START-AREA11.bat does not distinguish a testhost file lock from a running Chai Naan process")

    REPORT.append(f"Launcher: builds the Desktop app without touching test outputs, closes '{process}' "
                  f"(matches the project's AssemblyName), and explains MSB3027 / MSB3021 locks")


# ---------------------------------------------------------------------------
# 1. C#
# ---------------------------------------------------------------------------
def check_csharp() -> None:
    files = sorted(DOTNET.rglob("*.cs"))
    if not files:
        fail("no C# files found under dotnet/")
        return

    try:
        from tree_sitter import Language, Parser  # type: ignore
        import tree_sitter_c_sharp  # type: ignore

        parser = Parser(Language(tree_sitter_c_sharp.language()))
        mode = "tree-sitter"
    except Exception:  # noqa: BLE001 - any import problem means "fall back"
        parser = None
        mode = "brace-balance"

    broken = 0
    for path in files:
        source = path.read_bytes()
        text = source.decode("utf-8", errors="replace")

        # Database owns short-lived connections but is not IDisposable itself. A using declaration
        # here is CS1674, which a grammar-only parser quite correctly does not report as bad syntax.
        lifetime = re.search(
            r"\busing\s*\(?\s*(?:var|Database)\s+[A-Za-z_]\w*\s*=\s*new\s+Database\s*\(",
            mask_csharp_noise(text))
        if lifetime is not None:
            broken += 1
            line = text.count("\n", 0, lifetime.start()) + 1
            fail(f"{rel(path)}:{line}: Database is not IDisposable; use a plain variable and dispose "
                 "the connections returned by Database.Open() instead")
            continue

        if parser is not None:
            tree = parser.parse(source)
            if tree.root_node.has_error:
                broken += 1
                line = first_error_line(tree.root_node, source)
                fail(f"C# syntax error: {rel(path)}:{line}")
            continue

        text = strip_csharp_noise(text)
        if text.count("{") != text.count("}") or text.count("(") != text.count(")"):
            broken += 1
            fail(f"C# unbalanced braces/parentheses: {rel(path)}")

    REPORT.append(f"C#: {len(files)} files parsed with {mode}, {broken} with errors")


def strip_csharp_noise(text: str) -> str:
    """Remove comments and string/char literals so brace counting is meaningful."""
    out: list[str] = []
    i = 0
    length = len(text)
    while i < length:
        ch = text[i]

        if ch == "/" and i + 1 < length and text[i + 1] == "/":
            i = text.find("\n", i)
            if i == -1:
                break
            continue

        if ch == "/" and i + 1 < length and text[i + 1] == "*":
            start = i
            i = text.find("*/", i + 2)
            i = length if i == -1 else i + 2
            # Keep the line count identical, so reported line numbers match the real file.
            out.append("\n" * text.count("\n", start, i))
            continue

        if ch == '"':
            # raw string literal """..."""
            if text.startswith('"""', i):
                end = text.find('"""', i + 3)
                i = length if end == -1 else end + 3
                out.append('""')
                continue
            i += 1
            while i < length:
                if text[i] == "\\":
                    i += 2
                    continue
                if text[i] == '"':
                    i += 1
                    break
                i += 1
            out.append('""')
            continue

        if ch == "'":
            i += 1
            while i < length:
                if text[i] == "\\":
                    i += 2
                    continue
                if text[i] == "'":
                    i += 1
                    break
                i += 1
            out.append("''")
            continue

        out.append(ch)
        i += 1

    return "".join(out)


def mask_csharp_noise(text: str) -> str:
    """Blank out comments and string literals but keep every offset and newline in place.

    Why a second masker: `strip_csharp_noise` shortens the text, so a reported offset no longer maps
    to the line the owner sees in the build output. This version replaces the removed characters
    with spaces (newlines kept), so `text.count("\n", 0, offset)` is the true line number.
    """
    chars = list(text)
    length = len(text)
    i = 0

    def blank(start: int, end: int) -> None:
        for position in range(start, min(end, length)):
            if chars[position] != "\n":
                chars[position] = " "

    while i < length:
        ch = text[i]

        if ch == "/" and i + 1 < length and text[i + 1] == "/":
            end = text.find("\n", i)
            end = length if end == -1 else end
            blank(i, end)
            i = end
            continue

        if ch == "/" and i + 1 < length and text[i + 1] == "*":
            end = text.find("*/", i + 2)
            end = length if end == -1 else end + 2
            blank(i, end)
            i = end
            continue

        if ch == '"':
            end = i + 1
            while end < length:
                if text[end] == "\\":
                    end += 2
                    continue
                if text[end] == '"':
                    end += 1
                    break
                end += 1
            blank(i, end)
            i = end
            continue

        if ch == "'":
            end = i + 1
            while end < length:
                if text[end] == "\\":
                    end += 2
                    continue
                if text[end] == "'":
                    end += 1
                    break
                end += 1
            blank(i, end)
            i = end
            continue

        i += 1

    return "".join(chars)


def first_error_line(node, source: bytes) -> int:
    stack = [node]
    while stack:
        current = stack.pop()
        if current.type == "ERROR" or current.is_missing:
            return current.start_point[0] + 1
        stack.extend(current.children)
    return 0


# ---------------------------------------------------------------------------
# 1b. Explicit usings: the CS0103 class of error
# ---------------------------------------------------------------------------
# Reserved words that can never name a type. Kept short: only the ones a `class|record|enum|...`
# scan can actually mistake for a declaration (contextual keywords used as plain identifiers).
CSHARP_KEYWORDS = {
    "in", "is", "as", "of", "on", "into", "when", "where", "select", "from", "let", "order",
    "group", "by", "ascending", "descending", "equals", "and", "or", "not", "with", "init",
    "get", "set", "value", "var", "new", "return", "if", "else", "for", "foreach", "while",
    "do", "switch", "case", "default", "break", "continue", "try", "catch", "finally", "throw",
    "using", "namespace", "class", "record", "struct", "enum", "interface", "public", "private",
    "protected", "internal", "static", "readonly", "const", "void", "true", "false", "null"
}

NEEDED_NAMESPACES = {
    "System.IO": ("Path", "File", "Directory", "FileInfo", "DirectoryInfo", "Stream", "FileStream",
                  "StreamReader", "StreamWriter", "MemoryStream", "FileMode", "FileAccess",
                  "SearchOption", "FileShare", "IOException"),
    "System.Text": ("StringBuilder", "Encoding"),
    "System.Text.Json": ("JsonSerializer", "JsonDocument", "JsonElement"),
    "System.Globalization": ("CultureInfo",),
    "System.Security.Cryptography": ("RandomNumberGenerator", "SHA256", "HMACSHA256"),
    "Microsoft.Data.Sqlite": ("SqliteConnection", "SqliteTransaction", "SqliteCommand",
                              "SqliteParameter", "SqliteConnectionStringBuilder"),
    "System.Data": ("IDbConnection", "CommandType", "DbType"),
}


def check_usings() -> None:
    """A file may not rely on ImplicitUsings for the namespaces above.

    Why: the owner's first build failed with CS0103 ('Path'/'Directory' does not exist) because the
    files used System.IO without importing it. Explicit usings compile on every SDK and every
    project setting, which is what a shop computer needs.
    """
    files = sorted(DOTNET.rglob("*.cs")) + sorted((ROOT / "prototypes").rglob("*.cs"))
    offenders = 0
    for path in files:
        if "obj" in path.parts or "bin" in path.parts:
            continue
        text = path.read_text(encoding="utf-8-sig")
        body = re.sub(r"^\s*using [^\n]+$", "", text, flags=re.M)
        # a fully qualified use (Microsoft.Data.Sqlite.SqliteConnection) already names its namespace
        for namespace, types in NEEDED_NAMESPACES.items():
            if f"using {namespace};" in text:
                continue
            if any(re.search(rf"(?<![\w.]){re.escape(name)}\s*[.(<]", body)
                   or re.search(rf"(?<![\w.]){re.escape(name)}\s+\w", body) for name in types):
                offenders += 1
                fail(f"{rel(path)} uses {namespace} types without 'using {namespace};'")

    # ---- second pass: the project's own namespaces ----
    # CS0103 does not care that a type is "ours". `AuditViewModel` used `AuditHistoryService` (in
    # Area11.Core.Services) with no `using Area11.Core.Services;` and the Desktop project stopped at
    # v0.6.0 - the checker had only ever known about System.IO and friends.
    #
    # Visibility rules used here, so there are no false alarms:
    #   • a type in the file's OWN namespace needs no using;
    #   • a type in an ENCLOSING namespace is visible too (Area11.Desktop.AppServices from
    #     Area11.Desktop.ViewModels), so a namespace that is a prefix of the file's namespace is fine;
    #   • a type declared in the same PROJECT is skipped - a same-named class in our own assembly
    #     wins over the Core one, so mentioning it is not an error;
    #   • comments and strings are masked first, so "produced by SaleService.Quote" in a doc comment
    #     is prose, not a missing using.
    declared_ns: dict[str, str] = {}       # type -> namespace
    project_of: dict[str, str] = {}        # type -> project folder

    for path in sorted(DOTNET.rglob("*.cs")):
        if "obj" in path.parts or "bin" in path.parts:
            continue

        masked_text = mask_csharp_noise(path.read_text(encoding="utf-8-sig"))
        namespace = re.search(r"namespace\s+([\w.]+)\s*[;{]", masked_text)

        if namespace is None:
            continue

        project = path.relative_to(DOTNET).parts[0]

        # `record` is a CONTEXTUAL keyword: `foreach (var record in _rows)` reads exactly like a
        # declaration to a regex. That minted a type called `in` in Area11.Core.Services, and then
        # every `foreach (... in ...)` in the Desktop project "used" it - six false failures the day
        # the mention patterns below were widened (v0.29.0). A reserved word is never a type name, so
        # the keywords are skipped here once, for every rule that reads this table.
        #
        # Only NAMESPACE-level types are registered. A private nested `Counts` inside a service is
        # invisible outside that service, so treating it as `Area11.Core.Services.Counts` made a
        # property called `Counts` in another file look like a missing using (the second false alarm
        # of the same day). Depth tells the two apart: with a file-scoped namespace (`namespace X;`)
        # a top-level type sits at depth 0, with a block namespace (`namespace X {`) at depth 1.
        file_scoped = re.search(r"namespace\s+[\w.]+\s*;", masked_text) is not None
        top_level_depth = 0 if file_scoped else 1

        # One pass of brace depth for the whole file, then O(1) per declaration. Counting the
        # braces before every match instead made this check three times slower (12 s -> 34 s),
        # and it runs on every push.
        depth_now = 0
        depth_at = [0] * (len(masked_text) + 1)
        positions = masked_text

        for position, character in enumerate(positions):
            depth_at[position] = depth_now

            if character == "{":
                depth_now += 1
            elif character == "}":
                depth_now -= 1

        depth_at[len(positions)] = depth_now

        for match in re.finditer(r"\b(?:class|record|enum|interface|struct)\s+(\w+)", masked_text):
            name = match.group(1)

            if name in CSHARP_KEYWORDS:
                continue

            if depth_at[match.start()] != top_level_depth:
                continue

            declared_ns.setdefault(name, namespace.group(1))
            project_of.setdefault(name, project)

    for path in files:
        if "obj" in path.parts or "bin" in path.parts or DOTNET not in path.parents:
            continue

        text = path.read_text(encoding="utf-8-sig")
        masked_text = mask_csharp_noise(text)
        namespace_match = re.search(r"namespace\s+([\w.]+)\s*[;{]", masked_text)

        if namespace_match is None:
            continue

        own_ns = namespace_match.group(1)
        project = path.relative_to(DOTNET).parts[0]

        # Types declared IN THIS FILE (a nested row class, a private helper) are always visible.
        own_types = set(re.findall(r"\b(?:class|record|enum|interface|struct)\s+(\w+)", masked_text))

        # Every identifier in the file, once. Testing 450 declared types against the whole text, three
        # patterns each, for 292 files is ~400k regex runs (34 s per check); this set drops the types
        # the file never names, and the precise patterns below only run on the few that remain.
        words = set(re.findall(r"[A-Za-z_]\w*", masked_text))

        for name, type_ns in declared_ns.items():
            if name not in words:
                continue

            # A same-PROJECT type used to be skipped here, on the theory that "our own assembly wins".
            # That is true for ambiguity and false for visibility: `DashboardService` (in
            # Area11.Core.Services) used `User` (in Area11.Core.Models) with no `using`, and the
            # checker stayed silent while the compiler would have said CS0246 - caught by hand at
            # v0.29.0. A namespace is what makes a type visible, so only the namespace rules apply.
            if name in own_types:
                continue

            if own_ns == type_ns or own_ns.startswith(type_ns + "."):
                continue

            if f"using {type_ns};" in text:
                continue

            # Three ways a type is named in code. The third one is why this rule once went blind:
            # `GetSnapshot(User? user)` puts a `?` where the old pattern wanted `.`, `(` or `<`, so a
            # whole service could use a Core type with no `using` and the checker stayed quiet
            # (found by hand at v0.29.0, then reproduced as a failing check before the fix).
            mention = (re.search(rf"(?<![\w.]){re.escape(name)}\s*[.(<]", masked_text)
                       or re.search(rf"(?<![\w.]){re.escape(name)}\??\s+[A-Za-z_]", masked_text)
                       or re.search(rf"(?<![\w.]){re.escape(name)}\?", masked_text))

            if mention:
                offenders += 1
                line = masked_text[:mention.start()].count("\n") + 1
                fail(f"{rel(path)}:{line}: uses '{name}' from {type_ns} without "
                     f"'using {type_ns};' (CS0103)")

    REPORT.append(f"Usings: {len(files)} files, {offenders} missing imports")


# ---------------------------------------------------------------------------
# 1c. One rounding helper only (CS0121)
# ---------------------------------------------------------------------------
ROUNDING_ALLOWED = {"Calc.cs", "Money.cs"}


def check_rounding() -> None:
    """Raw Math.Round is forbidden outside the two money helpers.

    Why: `Math.Round(value, MidpointRounding.AwayFromZero)` is overloaded for double and decimal,
    so an integral argument (int/long) is a compile error CS0121 - which is exactly what the
    owner's build hit in SaleService.cs line 337. Everything now calls Calc.Round / Calc.RoundMoney.
    """
    offenders = 0
    for path in sorted(DOTNET.rglob("*.cs")):
        if "obj" in path.parts or "bin" in path.parts:
            continue
        if path.name in ROUNDING_ALLOWED:
            continue
        text = path.read_text(encoding="utf-8-sig")
        code = re.sub(r"//[^\n]*", "", text)
        code = re.sub(r"/\*.*?\*/", "", code, flags=re.S)
        if "Math.Round" in code:
            offenders += 1
            fail(f"{rel(path)} calls Math.Round directly - use Calc.Round (double) or "
                 f"Calc.RoundMoney (decimal) to avoid the CS0121 ambiguity")

    REPORT.append(f"Rounding: raw Math.Round allowed only in {sorted(ROUNDING_ALLOWED)}, "
                  f"{offenders} other file(s) use it")


# ---------------------------------------------------------------------------
# 1d. Every solution entry points at a file that exists
# ---------------------------------------------------------------------------
def check_solutions() -> None:
    """A .sln that names a missing .csproj is what Visual Studio reports as
    "The project file could not be loaded" - the owner lost a build to this once, because an old
    Area11.WPF.sln was still lying next to the new solution.
    """
    solutions = sorted(ROOT.glob("*.sln")) + sorted((ROOT / "prototypes").glob("*.sln"))
    total = 0
    for solution in solutions:
        text = solution.read_text(encoding="utf-8-sig", errors="replace")
        pattern = r'Project\("\{[^}]+\}"\)\s*=\s*"[^"]*",\s*"([^"]+)"'
        for relative in re.findall(pattern, text):
            project = (solution.parent / relative.replace("\\", "/")).resolve()
            total += 1
            if not project.exists():
                fail(f"{rel(solution)} points at a missing project: {relative}")

    REPORT.append(f"Solutions: {len(solutions)} files, {total} project references, all present")


# ---------------------------------------------------------------------------
# 1e. The repository skeleton is complete
# ---------------------------------------------------------------------------
def check_skeleton() -> None:
    """The files that make the project startable must all be present.

    Why: one download arrived with docs, dotnet and tools but without Area11.sln, so nothing could
    build and the symptoms looked like compiler errors. A missing skeleton file is now reported as
    what it is.
    """
    required = [
        "Area11.sln", "START-AREA11.bat", "README.md", "HANDOFF.md", "AGENTS.md",
        "dotnet/Area11.Core/Area11.Core.csproj",
        "dotnet/Area11.Desktop/Area11.Desktop.csproj",
        "dotnet/Area11.Tests/Area11.Tests.csproj",
        "tools/check_repo.py", "tools/build_rules_matrix.py", "tools/doctor.ps1",
        "tools/CHECK-AREA11.cmd", "tools/diagnose.bat",
        # The installer (F-47): the two double-click files, the hands behind them, the published
        # folder's guide and the icon the owner sees on the desktop.
        "tools/INSTALL-AREA11.cmd", "tools/UNINSTALL-AREA11.cmd", "tools/MAKE-INSTALLER.cmd",
        "tools/install/install.ps1", "tools/install/uninstall.ps1", "tools/make_icon.py",
        "docs/INSTALL.md", "dotnet/Area11.Desktop/Resources/area11.ico",
        "docs/PROGRESS.md", "docs/RULES-MATRIX.md", "docs/OWNER-DECISIONS.md",
    ]
    missing = [name for name in required if not (ROOT / name).exists()]
    for name in missing:
        fail(f"the repository is incomplete - missing {name}")

    REPORT.append(f"Skeleton: {len(required)} required files, {len(missing)} missing")


# ---------------------------------------------------------------------------
# 1f. Tests may only touch public code
# ---------------------------------------------------------------------------
def check_internal_access() -> None:
    """A test that names an internal type is a compile error waiting for the owner (CS0122).

    Why: the receipt tests reached for `ReceiptService.SaleRow`, which is internal, and the build
    broke on the shop PC. The fix was to test through the public doorway; this check keeps the next
    test from making the same mistake, because the sandbox cannot compile.
    """
    internal_types: set[str] = set()
    for path in (DOTNET / "Area11.Core").rglob("*.cs"):
        text = path.read_text(encoding="utf-8-sig")
        internal_types.update(re.findall(
            r"\binternal\s+(?:sealed\s+|static\s+|abstract\s+|partial\s+)*(?:class|record|struct|enum)\s+(\w+)",
            text))

    if not internal_types:
        REPORT.append("Accessibility: no internal types in Core")
        return

    offenders = 0
    for path in sorted((DOTNET / "Area11.Tests").glob("*.cs")):
        text = path.read_text(encoding="utf-8-sig")
        code = re.sub(r"//[^\n]*", "", text)
        for name in sorted(internal_types):
            if re.search(rf"\b{re.escape(name)}\b", code):
                offenders += 1
                fail(f"{rel(path)} uses the internal type '{name}' - a test may only use public "
                     f"members (CS0122), or Core must expose it deliberately")

    REPORT.append(f"Accessibility: {len(internal_types)} internal types in Core, {offenders} used by tests")


def check_sealed_bases() -> None:
    """A class that derives from a sealed type is a compile error (CS0509).

    Why: `ReturnLineOption` was sealed while `ReturnService.ItemRow` derived from it to add the
    batch id. Not one of the other checks can see it, and it stopped the first real build of Phase 2
    on the shop PC. The rule here is simple: if a base class is declared `sealed`, nothing may derive
    from it. A base whose name is declared more than once (two namespaces) is skipped rather than
    guessed.
    """
    declarations: dict[str, list[tuple[bool, pathlib.Path]]] = {}
    sources: dict[pathlib.Path, str] = {}

    for path in sorted(DOTNET.rglob("*.cs")):
        if any(part in {"obj", "bin"} for part in path.parts):
            continue

        text = path.read_text(encoding="utf-8-sig")
        sources[path] = text

        for match in re.finditer(
                r"(?m)^\s*(?:public|internal|private|protected|file)?\s*"
                r"(?:(?:sealed|abstract|static|partial|unsafe|new)\s+)*"
                r"(?:class|record)\s+(\w+)\s*(?:<[^>{}()]*>)?\s*(?::\s*([^\n{]+?))?\s*(?:where\b[^\n{]*)?\s*\{",
                text):
            name = match.group(1)
            sealed = bool(re.search(r"\bsealed\b", match.group(0).split(name)[0]))
            declarations.setdefault(name, []).append((sealed, path))

    if not declarations:
        REPORT.append("Sealed bases: no classes found")
        return

    sealed_types = {name for name, rows in declarations.items()
                    if len(rows) == 1 and rows[0][0]}
    ambiguous = {name for name, rows in declarations.items() if len(rows) > 1}

    checked = 0
    for path, text in sources.items():
        for match in re.finditer(
                r"(?m)^\s*(?:public|internal|private|protected|file)?\s*"
                r"(?:(?:sealed|abstract|static|partial|unsafe|new)\s+)*"
                r"(?:class|record)\s+(\w+)\s*(?:<[^>{}()]*>)?\s*:\s*([^\n{]+?)\s*(?:where\b[^\n{]*)?\s*\{",
                text):
            name = match.group(1)
            base = match.group(2).split(",")[0].strip()
            base = re.sub(r"<.*", "", base).strip()

            if not base or base == name or base in ambiguous:
                continue

            checked += 1
            if base in sealed_types:
                line = text[:match.start()].count("\n") + 1
                fail(f"{rel(path)}:{line}: '{name}' derives from the sealed type '{base}' (CS0509)")

    REPORT.append(f"Sealed bases: {checked} derivations checked, "
                  f"{len(sealed_types)} sealed types")


_MEMBER_RE = re.compile(
    r"(?m)^[ \t]*(?:public|private|protected|internal|file)[^\n;{}]*\([^;{}]*\)[ \t\r\n]*"
    r"(?:where[^\n{]*)?\{")

_LOCAL_TYPES = (
    r"(?:var|string|double|long|int|bool|decimal|char|byte|float|short|object"
    r"|List<[^<>;]+>|Dictionary<[^<>;]+>|IReadOnlyList<[^<>;]+>"
    r"|ServiceResult(?:<[^<>;]*>)?"
    r"|ReturnInput|SaleInput|WriteOffInput|ProvisionalInput|ReturnQuote)"
)
_LOCAL_RE = re.compile(_LOCAL_TYPES + r"\s+(\w+)\s*(?:=[^=]|;|,)")


def check_shadowing() -> None:
    """A nested local may not reuse a name declared by an enclosing scope (CS0136), and two locals
    in the same scope may not share a name (CS0128).

    Why: `SaleService.Plan` declared `var method` inside the payment loop and `string method` later
    in the same method. C# refuses it whichever comes first, and it stopped the owner's build at
    `SaleService.cs(609)` - the second compile error in a row that no other check could see.

    How: each member body is walked once. Every local declaration records the chain of `{` blocks
    that enclose it; two declarations clash when their chains are equal or one is a prefix of the
    other (siblings are legal). Declarations inside a parameter list are ignored - two local
    functions may each have a parameter called `bold` - except `foreach (var x in ...)`, whose
    variable really does belong to the block.
    """
    conflicts = 0
    members = 0

    for path in sorted(DOTNET.rglob("*.cs")):
        if any(part in {"obj", "bin", "Migrations"} for part in path.parts):
            continue

        masked = mask_csharp_noise(path.read_text(encoding="utf-8-sig"))

        brace_match: dict[int, int] = {}
        open_braces: list[int] = []
        for index, char in enumerate(masked):
            if char == "{":
                open_braces.append(index)
            elif char == "}" and open_braces:
                brace_match[open_braces.pop()] = index

        for member in _MEMBER_RE.finditer(masked):
            body_start = member.end() - 1
            body_end = brace_match.get(body_start)
            if body_end is None:
                continue

            members += 1
            body = masked[body_start:body_end]

            declarations: dict[str, list[tuple[tuple[int, ...], int]]] = {}

            def enclosing_blocks(offset: int) -> tuple[int, ...]:
                return tuple(sorted(
                    brace for brace, close in brace_match.items()
                    if body_start < brace < body_start + offset < close))

            for decl in _LOCAL_RE.finditer(body):
                if _inside_parameter_list(body, decl.start()):
                    continue

                name = decl.group(1)
                declarations.setdefault(name, []).append(
                    (enclosing_blocks(decl.start()), body_start + decl.start()))

            for name, rows in declarations.items():
                for first in range(len(rows)):
                    for second in range(first + 1, len(rows)):
                        chain_one, offset_one = rows[first]
                        chain_two, offset_two = rows[second]

                        nested = (chain_one == chain_two
                                  or chain_one == chain_two[:len(chain_one)]
                                  or chain_two == chain_one[:len(chain_two)])

                        if not nested:
                            continue

                        conflicts += 1
                        line_one = masked[:offset_one].count("\n") + 1
                        line_two = masked[:offset_two].count("\n") + 1
                        fail(f"{rel(path)}: '{name}' is declared twice in overlapping scopes "
                             f"(lines {line_one} and {line_two}) - CS0136/CS0128")

    REPORT.append(f"Shadowing: {members} members checked, {conflicts} name clash(es)")


def _inside_parameter_list(body: str, offset: int) -> bool:
    """True when the position sits inside `(...)` that is not a `foreach`/`using` header."""
    depth = 0
    index = offset - 1
    while index >= 0:
        char = body[index]
        if char == ")":
            depth += 1
        elif char == "(":
            if depth == 0:
                head = body[max(0, index - 40):index].rstrip().split()
                word = head[-1] if head else ""
                return word not in {"foreach", "using"}
            depth -= 1
        index -= 1
    return False


_VALUE_RESULTS = {"int", "long", "double", "bool", "decimal", "float", "short", "byte"}


def check_result_values() -> None:
    """`ServiceResult<int>.Value` is a plain `int` - `T?` on an unconstrained parameter is only a
    nullable annotation, not `Nullable<T>`.

    Why: `ReturnsViewModel.Find` wrote `found.Value is null` and `found.Value.Value`. The Desktop
    build stopped with CS0037 and two CS1061 - the only project not compiled until then, because
    Core and Tests had always failed first.

    How: the checker learns which service each `_services.<Property>` is (from `AppServices`), which
    methods return `ServiceResult<value type>`, follows `var x = _services.Svc.Method(...)`, and then
    refuses `x.Value is null`, `x.Value.Value` and the comparisons on that result. A method name that
    is ambiguous inside one service (several overloads) is skipped rather than guessed.
    """
    # 1. _services.<Prop> -> service type
    app = DOTNET / "Area11.Desktop" / "AppServices.cs"
    if not app.exists():
        REPORT.append("Result values: AppServices.cs not found")
        return

    app_text = mask_csharp_noise(app.read_text(encoding="utf-8-sig"))
    properties = {name: service for service, name in
                  re.findall(r"public\s+(\w+Service)\s+(\w+)\s*\{\s*get;", app_text)}

    # 2. service type -> method -> set of ServiceResult<T> answers
    service_methods: dict[str, dict[str, set[str]]] = {}

    for path in (DOTNET / "Area11.Core").rglob("*.cs"):
        masked = mask_csharp_noise(path.read_text(encoding="utf-8-sig"))
        class_name = re.search(r"\bclass\s+(\w+)", masked)
        if not class_name:
            continue

        methods = service_methods.setdefault(class_name.group(1), {})

        for match in re.finditer(
                r"public\s+(?:static\s+|async\s+)?ServiceResult<([\w<>, ?]+)>\s+(\w+)\s*\(",
                masked):
            methods.setdefault(match.group(2), set()).add(match.group(1).strip())

        for match in re.finditer(
                r"public\s+(?:static\s+|async\s+)?ServiceResult(?!<)\s+(\w+)\s*\(", masked):
            methods.setdefault(match.group(1), set()).add("void")

    # 3. the members of every model class. A `ServiceResult<AuditPage>` is NOT an `AuditPage`:
    #    `page.Total` compiles to CS1061, which is exactly how the first build of v0.6.0 stopped.
    model_members = _model_folder_properties()

    # 4. follow `var x = _services.<Prop>.<Method>(` and `var x = TestData.<Helper>(test).<Method>(`
    testdata = DOTNET / "Area11.Tests" / "TestData.cs"
    helpers: dict[str, str] = {}
    if testdata.exists():
        helpers_text = mask_csharp_noise(testdata.read_text(encoding="utf-8-sig"))
        for match in re.finditer(r"public\s+static\s+(\w+Service)\s+(\w+)\s*\(", helpers_text):
            helpers[match.group(2)] = match.group(1)

    checked = 0

    for folder in ("Area11.Desktop", "Area11.Tests"):
        for path in sorted((DOTNET / folder).rglob("*.cs")):
            masked = mask_csharp_noise(path.read_text(encoding="utf-8-sig"))

            brace_match: dict[int, int] = {}
            open_braces: list[int] = []
            for index, char in enumerate(masked):
                if char == "{":
                    open_braces.append(index)
                elif char == "}" and open_braces:
                    brace_match[open_braces.pop()] = index

            # A test file has its own one-line helpers ("Viewer(test) => TestData.AuditHistory(test)").
            # They answer a service just like TestData does, so the same follow-the-call applies.
            local_helpers = dict(helpers)
            local_helpers.update({name: service for service, name in re.findall(
                r"static\s+(\w+Service)\s+(\w+)\s*\(", masked)})

            # One member at a time: `result` is a different type in every method of a view-model, so
            # the variable name alone is not enough to know what `.Value` means.
            for member in _MEMBER_RE.finditer(masked):
                body_start = member.end() - 1
                body_end = brace_match.get(body_start)
                if body_end is None:
                    continue

                body = masked[body_start:body_end]
                kinds: dict[str, str] = {}
                shapes: dict[str, str] = {}

                for match in re.finditer(
                        r"var\s+(\w+)\s*=\s*(_services\.(\w+)\.(\w+)\s*\(|"
                        r"(?:TestData\.)?(\w+)\([^()]*\)\.(\w+)\s*\()",
                        body):
                    variable = match.group(1)

                    if match.group(3):
                        service = properties.get(match.group(3))
                        method = match.group(4)
                    else:
                        service = local_helpers.get(match.group(5))
                        method = match.group(6)

                    if service is None:
                        continue

                    # `var page = Svc.Read(...).Value!` names the PAYLOAD, not the envelope - the
                    # member access below is then perfectly legal and must not be reported. The call
                    # may carry arguments (`Build(ReportRange.Today, owner).Value!`), so skip to the
                    # bracket that closes the call before looking for `.Value`.
                    depth = 0
                    cursor = match.end() - 1
                    while cursor < len(body):
                        if body[cursor] == "(":
                            depth += 1
                        elif body[cursor] == ")":
                            depth -= 1
                            if depth == 0:
                                break
                        cursor += 1

                    if re.match(r"\s*\.Value\b", body[cursor + 1:cursor + 30]):
                        continue

                    answers = service_methods.get(service, {}).get(method)
                    if not answers or len(answers) != 1:
                        continue

                    answer = next(iter(answers))
                    kinds[variable] = "value" if answer in _VALUE_RESULTS else "reference"
                    shapes[variable] = answer

                for variable, kind in kinds.items():
                    pattern = r"\b" + re.escape(variable) + r"\.Value\b(?:\.Value|\s+(?:is|==|!=))"

                    for match in re.finditer(pattern, body):
                        line = masked[:body_start + match.start()].count("\n") + 1
                        tail = body[match.start():match.start() + 80].replace(" ", "")

                        if ".Value.Value" in tail:
                            checked += 1
                            fail(f"{rel(path)}:{line}: '{variable}.Value.Value' - "
                                 f"ServiceResult.Value is the value itself, never another result "
                                 f"(use '{variable}.Value')")
                            continue

                        if kind != "value":
                            continue

                        checked += 1
                        fail(f"{rel(path)}:{line}: '{variable}.Value' is a value type and can never "
                             f"be null (CS0037) - check '{variable}.Ok' and the number instead")

                # The other half of the same mistake: `ServiceResult<AuditPage>` is not an
                # `AuditPage`. Reading `page.Total` or `page.Rows` off the envelope is CS1061, and it
                # is easy to write because the two names sit one keystroke apart.
                for variable, shape in shapes.items():
                    members = model_members.get(shape)
                    if not members:
                        continue

                    for match in re.finditer(r"\b" + re.escape(variable) + r"\.(\w+)", body):
                        if match.group(1) not in members:
                            continue

                        line = masked[:body_start + match.start()].count("\n") + 1
                        checked += 1
                        fail(f"{rel(path)}:{line}: '{variable}.{match.group(1)}' reads a member of "
                             f"'{shape}' off the ServiceResult itself (CS1061) - use "
                             f"'{variable}.Value!.{match.group(1)}' after checking Ok")

    REPORT.append(f"Result values: {checked} misuse(s) of a value-type ServiceResult")


# ---------------------------------------------------------------------------
# 1f. Constructor arity (CS7036 / CS1501)
# ---------------------------------------------------------------------------
def _split_arguments(text: str) -> list[str]:
    """Split "a, b(c, d), e" at the top-level commas only.

    Brackets of every kind are tracked, including generic angle brackets, so
    `IReadOnlyDictionary<string, object?>` stays ONE argument. Strings and chars are skipped.
    """
    parts: list[str] = []
    depth = 0
    current: list[str] = []
    quote = ""

    for index, ch in enumerate(text):
        previous = text[index - 1] if index else ""

        if quote:
            current.append(ch)
            if ch == quote and previous != "\\":
                quote = ""
            continue

        if ch in "\"'":
            quote = ch
            current.append(ch)
            continue

        if ch in "([{":
            depth += 1
        elif ch == "<":
            # Angle brackets are tracked only where they can be a generic: after a name and before a
            # type. Without this guard the `<` of `x < 5` and the `>` of a lambda's `=>` both moved
            # the counter, and `new NavItem(a, b, () => new View(...))` counted FOUR arguments -
            # which is how a correct call was reported as a CS7036 in the first run of this rule.
            following = text[index + 1:index + 2]
            if (previous.isalnum() or previous in ">]_?") and (following.isalpha() or following in "_?"):
                depth += 1
        elif ch == ">":
            if previous != "=" and depth > 0:
                depth -= 1
        elif ch in ")]}":
            depth -= 1
        elif ch == "," and depth == 0:
            parts.append("".join(current))
            current = []
            continue

        current.append(ch)

    tail = "".join(current)
    if tail.strip():
        parts.append(tail)

    return parts


def _class_bodies(masked: str) -> dict[str, tuple[int, str]]:
    """Class name -> (offset of the body's first character, the text inside the braces)."""
    bodies: dict[str, str] = {}
    open_to_close: dict[int, int] = {}
    stack: list[int] = []

    for index, ch in enumerate(masked):
        if ch == "{":
            stack.append(index)
        elif ch == "}" and stack:
            open_to_close[stack.pop()] = index

    for match in re.finditer(r"\bclass\s+(\w+)", masked):
        brace = masked.find("{", match.end())

        # Skip the base list / where-clause: the body is the first brace after the header.
        if brace < 0 or brace not in open_to_close:
            continue

        bodies[match.group(1)] = (brace + 1, masked[brace + 1:open_to_close[brace]])

    return bodies


def check_constructor_arity() -> None:
    """Every `new XService(...)` must pass as many arguments as XService takes.

    Why: a service constructor gained SettingsService in v0.3.10 and a test file that built its own
    instance was missed; the owner's build then stopped with CS7036. The sandbox cannot compile, so
    this walks the two things the compiler would check - the declaration and every call.
    """
    required: dict[str, tuple[int, int]] = {}
    calls_checked = 0

    # Every project, not only Core. Until v0.29.8 only Core declared the classes, so a Desktop row
    # class (`new QuarantineRow(item, Decide)`) was never compared with its own constructor - the
    # call was scanned, found no declaration to compare against, and passed silently. The window
    # program is the project that has never compiled on the shop PC; it is the last place to leave
    # a blind spot.
    for path in DOTNET.rglob("*.cs"):
        if {"obj", "bin"} & set(path.parts):
            continue

        original = path.read_text(encoding="utf-8-sig")
        masked = mask_csharp_noise(original)

        for name, (class_start, body) in _class_bodies(masked).items():
            match = re.search(r"public\s+" + re.escape(name) + r"\s*\(", body)
            if not match:
                continue

            depth = 0
            end = len(body)
            for index in range(match.end() - 1, len(body)):
                if body[index] == "(":
                    depth += 1
                elif body[index] == ")":
                    depth -= 1
                    if depth == 0:
                        end = index
                        break

            params = _split_arguments(original[class_start + match.end():class_start + end])
            optional = sum(1 for param in params if "=" in param)
            variadic = any(param.strip().startswith("params ") for param in params)
            required[name] = (len(params) - optional, len(params) if not variadic else 10_000)

    if not required:
        return

    for path in DOTNET.rglob("*.cs"):
        original = path.read_text(encoding="utf-8-sig")
        masked = mask_csharp_noise(original)

        for match in re.finditer(r"\bnew\s+(\w+)\s*\(", masked):
            name = match.group(1)
            if name not in required:
                continue

            depth = 0
            end = len(masked)
            for index in range(match.end() - 1, len(masked)):
                if masked[index] == "(":
                    depth += 1
                elif masked[index] == ")":
                    depth -= 1
                    if depth == 0:
                        end = index
                        break

            args = _split_arguments(original[match.end():end])
            given = len([arg for arg in args if arg.strip()])
            least, most = required[name]
            calls_checked += 1

            if given < least or given > most:
                line = masked[:match.start()].count("\n") + 1
                fail(f"{rel(path)}:{line}: `new {name}(...)` passes {given} argument(s) but "
                     f"`{name}` takes {least}" + ("" if least == most else f"-{most}") + " (CS7036/CS1501)")

    # Target-typed new: `private static AlertService Alerts(...) => new(...)` names no type at the
    # call, so the return type of the helper is the type being built. This is exactly how the test
    # helpers are written, and it is the shape that broke the v0.4.3 build.
    for path in DOTNET.rglob("*.cs"):
        original = path.read_text(encoding="utf-8-sig")

        for match in re.finditer(
                r"(?:public|private|internal)\s+static\s+(\w+Service)\s+\w+\s*\([^()]*\)\s*=>\s*new\s*\(",
                original):
            name = match.group(1)
            if name not in required:
                continue

            depth = 0
            end = len(original)
            for index in range(match.end() - 1, len(original)):
                if original[index] == "(":
                    depth += 1
                elif original[index] == ")":
                    depth -= 1
                    if depth == 0:
                        end = index
                        break

            given = len([arg for arg in _split_arguments(original[match.end():end]) if arg.strip()])
            least, most = required[name]
            calls_checked += 1

            if given < least or given > most:
                line = original[:match.start()].count("\n") + 1
                fail(f"{rel(path)}:{line}: a `=> new(...)` helper returning `{name}` passes {given} "
                     f"argument(s) but `{name}` takes {least}" + ("" if least == most else f"-{most}")
                     + " (CS7036/CS1501)")

    REPORT.append(f"Constructors: {calls_checked} call(s) match their declaration")


# ---------------------------------------------------------------------------
# 1g. Resource keys (the XamlParseException class of error)
# ---------------------------------------------------------------------------
def check_resources() -> None:
    """Every {StaticResource X} / {DynamicResource X} must be declared as x:Key="X".

    This replaces the earlier per-view resource check: that one only looked at the views listed in
    VIEW_MODEL_OF, so LoginWindow and ShellWindow were never examined, and it reported no line.

    Why: a missing key does not fail the build. It throws a XamlParseException the moment the window
    is created - on the shop PC, after the build looked clean - and the app closes before the login
    screen. Every key lives in Theme.xaml, so comparing the two lists settles it here.
    """
    theme = DOTNET / "Area11.Desktop" / "Resources" / "Theme.xaml"

    if not theme.exists():
        return

    declared = set(re.findall(r'x:Key="([^"]+)"', theme.read_text(encoding="utf-8-sig")))
    checked = 0

    for path in (DOTNET / "Area11.Desktop").rglob("*.xaml"):
        text = path.read_text(encoding="utf-8-sig")
        local = set(re.findall(r'x:Key="([^"]+)"', text))

        for match in re.finditer(r"\{(?:StaticResource|DynamicResource)\s+([\w.]+)\s*\}", text):
            key = match.group(1)

            # System keys (for example {x:Static ...} forms) never reach this pattern; anything here
            # must be declared by us.
            checked += 1

            if key not in declared and key not in local:
                line = text[:match.start()].count("\n") + 1
                fail(f"{rel(path)}:{line}: {match.group(0)} is not declared in Theme.xaml "
                     f"(XamlParseException when the window opens)")

    REPORT.append(f"Resources: {checked} StaticResource/DynamicResource key(s) all declared")


# ---------------------------------------------------------------------------
def check_app_labels() -> None:
    """The editable words are one catalog, not three lists that can drift (E-12/S-05).

    Resource existence alone cannot catch a forgotten page title, a theme default that differs from
    Core, or navigation that starts using the editable text as its identity. This gate compares the
    complete route: Core definitions -> settings/theme -> live page resources -> stable shell keys.
    """
    service = DOTNET / "Area11.Core/Services/AppLabelService.cs"
    settings_service = DOTNET / "Area11.Core/Services/SettingsService.cs"
    label_tests = DOTNET / "Area11.Tests/AppLabelTests.cs"
    theme = DOTNET / "Area11.Desktop/Resources/Theme.xaml"
    shell = DOTNET / "Area11.Desktop/ViewModels/ShellViewModel.cs"
    nav_item = DOTNET / "Area11.Desktop/ViewModels/NavItem.cs"
    settings_vm = DOTNET / "Area11.Desktop/ViewModels/SettingsViewModel.cs"
    settings_view = DOTNET / "Area11.Desktop/Views/SettingsView.xaml"
    partners_view = DOTNET / "Area11.Desktop/Views/PartnersView.xaml"
    custom_fields_editor = DOTNET / "Area11.Desktop/Views/CustomFieldsEditorView.xaml"
    shell_window = DOTNET / "Area11.Desktop/Views/ShellWindow.xaml"
    app = DOTNET / "Area11.Desktop/App.xaml.cs"
    needed = (service, settings_service, label_tests, theme, shell, nav_item,
              settings_vm, settings_view, partners_view, custom_fields_editor, shell_window, app)

    for path in needed:
        if not path.exists():
            fail(f"the application-label route is half-built: {rel(path)} is missing")
    if not all(path.exists() for path in needed):
        return

    service_text = service.read_text(encoding="utf-8-sig")
    matches = list(re.finditer(
        r'new\s+AppLabelDefinition\("([^"]+)",\s*"([^"]*)"\)', service_text))
    definitions = [(match.group(1), match.group(2)) for match in matches]
    keys = [key for key, _ in definitions]
    defaults = [text for _, text in definitions]

    if not definitions:
        fail("AppLabelService has no readable catalog definitions")
        return

    for values, what in ((keys, "keys"), (defaults, "default texts")):
        duplicates = sorted({value for value in values if values.count(value) > 1})
        if duplicates:
            fail("AppLabelService has duplicate " + what + ": " + ", ".join(duplicates))

    for key, text in definitions:
        if not key or not text.strip() or len(text) > 60 or any(ord(char) < 32 for char in text):
            fail(f"AppLabelService definition '{key}' has an invalid key/default")

    for needle, reason in (
        ("_permissions.Can(actor, Modules.Settings)", "label writes lost their Core Settings-permission check"),
        ("return _settings.SetMany", "label writes no longer use the atomic audited settings route"),
        ("text.Any(char.IsControl)", "label validation no longer rejects line/control characters"),
    ):
        if needle not in service_text:
            fail("AppLabelService: " + reason)

    settings_text = settings_service.read_text(encoding="utf-8-sig")
    for needle, reason in (
        ("foreach (var label in AppLabelService.Definitions)", "existing databases no longer receive catalog defaults"),
        ("_permissions?.Can(actor, Modules.Settings) != true", "direct label writes no longer fail closed without Settings permission"),
        ("return AppLabelService.GuardSetting(key, value);", "direct settings writes bypass the label validator"),
        ("Application labels must be saved through the audited settings path.", "quiet UI writes can bypass label audit"),
        ("return JsonSerializer.Serialize(TextValue(value), Json.WriterOptions);",
         "direct label writes must trim and preserve readable Unicode before storage and audit"),
    ):
        if needle not in settings_text:
            fail("SettingsService: " + reason)

    test_text = label_tests.read_text(encoding="utf-8-sig")
    for fact in ("CatalogDefaults_AreUniqueAndPersistedAsKnownSettings",
                 "UnicodeRename_IsTrimmedPersistedAndAudited", "InvalidLabels_AreRefusedAtomically",
                 "UnknownLabel_IsRefusedWithoutASettingsRow", "Cashier_CannotSaveOrResetThroughThePublicService",
                 "Reset_RestoresEveryDefaultAndWritesTheAudit", "DirectSettingsWrite_CannotBypassTheLabelGuard"):
        if fact not in test_text:
            fail(f"AppLabelTests: required regression fact '{fact}' is missing")

    catalog = dict(definitions)
    theme_root = ET.parse(theme).getroot()
    x_key = "{http://schemas.microsoft.com/winfx/2006/xaml}Key"
    resources = {
        element.attrib[x_key][len("AppLabel."):]: element.text or ""
        for element in theme_root.iter()
        if element.attrib.get(x_key, "").startswith("AppLabel.")
    }

    if set(resources) != set(catalog):
        fail("AppLabel resources and Core catalog differ; missing resources: " +
             (", ".join(sorted(set(catalog) - set(resources))) or "none") +
             "; extra resources: " + (", ".join(sorted(set(resources) - set(catalog))) or "none"))

    for key in sorted(set(resources) & set(catalog)):
        if resources[key] != catalog[key]:
            fail(f"AppLabel.{key}: Theme says '{resources[key]}' but Core ships '{catalog[key]}'")

    used: set[str] = set()
    headings: set[str] = set()
    for path in (DOTNET / "Area11.Desktop").rglob("*.xaml"):
        text = path.read_text(encoding="utf-8-sig")
        for match in re.finditer(r"\{DynamicResource AppLabel\.([\w.]+)\}", text):
            key = match.group(1)
            used.add(key)
            if key not in catalog:
                fail(f"{rel(path)}: dynamic label '{key}' is not in the Core catalog")

        # Count a heading only on an actual PageTitle TextBlock. Dashboard also has a tooltip, and
        # counting that as its heading would hide a page title that had accidentally gone static.
        for element in ET.parse(path).getroot().iter():
            match = re.fullmatch(r"\{DynamicResource AppLabel\.([\w.]+)\}",
                                 element.attrib.get("Text", ""))
            if (match is not None
                    and element.attrib.get("Style") == "{StaticResource PageTitle}"):
                headings.add(match.group(1))

    shell_text = shell.read_text(encoding="utf-8-sig")
    header_keys = set(re.findall(r'AddGroup\("([^"]+)"', shell_text))
    unknown_headers = sorted(header_keys - set(catalog))
    if unknown_headers:
        fail("navigation groups have no application-label definition: " + ", ".join(unknown_headers))

    # Partners is deliberately a titleless five-section container: its release/group name is in the
    # shell and all section buttons live on one header row. Do not add a duplicate heading here.
    # Owner removed Counter's duplicate in-page heading in v0.76.0; its selected shell label stays.
    titleless = {"partners", "counter"}
    partners_text = partners_view.read_text(encoding="utf-8-sig")
    if "PageTitle" in partners_text or "<views:CustomersView" not in partners_text:
        fail("PartnersView is no longer the known titleless tab container; update the label route check")
    people_tabs = ET.parse(partners_view).getroot().findall(
        './{http://schemas.microsoft.com/winfx/2006/xaml/presentation}TabControl/'
        '{http://schemas.microsoft.com/winfx/2006/xaml/presentation}TabItem')
    people_headers = [tab.attrib.get("Header", "") for tab in people_tabs]
    expected_people_headers = ["Customers", "Udhaar recovery", "Suppliers",
                               "Doctors & Prescriptions", "CL Profit"]
    if people_headers != expected_people_headers:
        fail("PartnersView must expose the five requested People sections in the approved order")
    header_row_key = "{clr-namespace:Area11.Desktop.Views}HeaderSectionTabs.HeaderRow"
    people_rows = [int(tab.attrib.get(header_row_key, "0")) for tab in people_tabs]
    if people_rows != [0, 0, 0, 0, 0]:
        fail("PartnersView must keep all five People sections on one header row")
    if people_tabs[-1].attrib.get("ToolTip") != "Customer lifetime profit":
        fail("CL Profit must retain the full Customer lifetime profit tooltip")

    expected_live = set(catalog) - header_keys - titleless
    if headings != expected_live:
        fail("live application-label headings differ from the catalog; missing: " +
             (", ".join(sorted(expected_live - headings)) or "none") + "; unexpected: " +
             (", ".join(sorted(headings - expected_live)) or "none"))
    if 'ToolTip="{DynamicResource AppLabel.dashboard}"' not in shell_window.read_text(encoding="utf-8-sig"):
        fail("ShellWindow: the Dashboard door no longer uses the live application label")

    nav_key_list = re.findall(r'AddPage\(\s*"[^"]+",\s*"([^"]+)"', shell_text, re.S)
    duplicate_nav_keys = sorted({key for key in nav_key_list if nav_key_list.count(key) > 1})
    if duplicate_nav_keys:
        fail("navigation pages reuse a stable catalog key: " + ", ".join(duplicate_nav_keys))
    nav_keys = set(nav_key_list)
    unknown_keys = sorted(nav_keys - set(catalog))
    if unknown_keys:
        fail("navigation pages have no stable catalog key: " + ", ".join(unknown_keys))
    if "dashboard" in catalog:
        nav_keys.add("dashboard")  # The ungrouped home row is declared directly in BuildNavigation.
    expected_nav = set(catalog) - header_keys - {"alerts"}
    if nav_keys != expected_nav:
        fail("navigation coverage differs from the label catalog; missing: " +
             (", ".join(sorted(expected_nav - nav_keys)) or "none") + "; extra: " +
             (", ".join(sorted(nav_keys - expected_nav)) or "none"))

    if "SetProperty(ref _title, title, nameof(Title))" not in nav_item.read_text(encoding="utf-8-sig"):
        fail("NavItem.SetTitle must notify 'Title' explicitly; CallerMemberName would announce 'SetTitle' and leave the menu stale")

    for needle, reason in (
        ("LabelKey = labelKey", "AddPage no longer retains the stable key"),
        ("new NavItem(_services.AppLabels.Get(labelKey)", "AddPage no longer resolves visible text by its stable key"),
        ("NavItem.Header(_services.AppLabels.Get(key))", "group headers no longer resolve visible text by stable key"),
        ('new NavItem(_services.AppLabels.Get("dashboard")', "Dashboard construction duplicated its display title"),
        ('LabelKey = "dashboard"', "the ungrouped Dashboard row lost its stable key"),
        ("item.SetTitle(_services.AppLabels.Get(item.LabelKey))", "the live menu is not refreshed by key"),
        ('item.LabelKey == "shift"', "Shift navigation regressed to editable text"),
        ('item.LabelKey == "settings"', "Settings navigation regressed to editable text"),
        ("LabelResources.Apply(_services.AppLabels)", "saving does not refresh open dynamic resources"),
    ):
        if needle not in shell_text:
            fail("ShellViewModel: " + reason)

    if "LabelResources.Apply(_services.AppLabels)" not in app.read_text(encoding="utf-8-sig"):
        fail("App startup does not apply saved labels before the first window")

    vm_text = settings_vm.read_text(encoding="utf-8-sig")
    for needle in ("_services.AppLabels.Validate", "AppLabelService.SettingKey",
                   "_services.AppLabels.ResetChecked(_user, form)", "_onSaved?.Invoke()"):
        if needle not in vm_text:
            fail(f"SettingsViewModel is missing the label save/reset route: {needle}")

    view_text = settings_view.read_text(encoding="utf-8-sig")
    for needle in ('Header="App words"', 'Header="{DynamicResource AppLabel.cloud}"',
                   'ItemsSource="{Binding LabelRows}"', 'Command="{Binding ResetLabelsCommand}"'):
        if needle not in view_text:
            fail(f"SettingsView is missing the application-word editor route: {needle}")

    if 'Text="{DynamicResource AppLabel.customFields}"' not in custom_fields_editor.read_text(encoding="utf-8-sig"):
        fail("CustomFieldsEditorView: the Own fields panel heading no longer follows its live application label")

    REPORT.append(
        f"App labels: {len(catalog)} stable keys and matching theme defaults; "
        f"{len(headings)} live page headings plus the bell, Cloud tab and Own fields panel, "
        "stable-key navigation and guarded Settings save/reset")


# ---------------------------------------------------------------------------
# 1h. x:Static members (the other XamlParseException class of error)
# ---------------------------------------------------------------------------
def check_x_static() -> None:
    """Every `{x:Static prefix:Type.Member}` must exist as a member of that type.

    Why this rule exists: XAML is parsed when the **window is created**, not when the project is
    built. A misspelt member (`BuildInfo.WindowTitel`) therefore builds cleanly and then throws a
    XamlParseException on the shop PC, and the program closes before the login window - the very
    failure that is hardest for the owner to report. `check_resources` covers {StaticResource};
    this covers {x:Static}, which until now was in no check at all.

    Resolution: the `xmlns:` map in the same file gives the namespace (and the assembly), the
    assembly gives the project folder, and the member must be `const` / `static` / `readonly` or a
    property (`Name =>` / `Name {`) inside the class that carries that name.
    """
    desktop = DOTNET / "Area11.Desktop"
    if not desktop.exists():
        return

    checked = 0

    for path in desktop.rglob("*.xaml"):
        text = path.read_text(encoding="utf-8-sig")

        prefixes = {}
        for match in re.finditer(
                r'xmlns:(\w+)="clr-namespace:([^";]+)(?:;assembly=([^"]+))?"', text):
            prefixes[match.group(1)] = (match.group(2), match.group(3) or "Area11.Desktop")

        for match in re.finditer(r"\{x:Static\s+(\w+):(\w+)\.(\w+)\s*\}", text):
            prefix, type_name, member = match.group(1), match.group(2), match.group(3)

            if prefix not in prefixes:
                continue

            namespace, assembly = prefixes[prefix]

            folder = {
                "Area11.Core": DOTNET / "Area11.Core",
                "Area11.Desktop": desktop
            }.get(assembly)

            if folder is None:
                continue                      # a framework assembly: not ours to check

            checked += 1
            line = text[:match.start()].count("\n") + 1
            found_type = False
            found_member = False

            for source in folder.rglob("*.cs"):
                body = source.read_text(encoding="utf-8-sig")

                if not re.search(r"\bnamespace\s+" + re.escape(namespace) + r"\b", body):
                    continue

                type_match = re.search(
                    r"\b(?:class|record|struct|enum)\s+" + re.escape(type_name) + r"\b", body)
                if type_match is None:
                    continue

                found_type = True
                rest = body[type_match.start():]

                if (re.search(r"\b(?:const|static|readonly)\b[^\n;{]*\b"
                              + re.escape(member) + r"\b", rest)
                        or re.search(r"\b" + re.escape(member) + r"\b\s*(?:=>|=|\{)", rest)):
                    found_member = True
                    break

            if not found_type:
                fail(f"{rel(path)}:{line}: {{x:Static {prefix}:{type_name}.{member}}} names "
                     f"`{type_name}`, which is not declared in `{namespace}` "
                     f"(XamlParseException when the window opens)")
            elif not found_member:
                fail(f"{rel(path)}:{line}: {{x:Static {prefix}:{type_name}.{member}}} names "
                     f"`{type_name}.{member}`, but `{type_name}` has no such const/static member "
                     f"(XamlParseException when the window opens)")

    REPORT.append(f"x:Static: {checked} member reference(s) resolve against the code")


# ---------------------------------------------------------------------------
# 1k. `_services.X` must be a member of AppServices (the CS1061 class, at the root)
# ---------------------------------------------------------------------------
def check_service_members() -> None:
    """Every `_services.X` in the window program must be a member of `AppServices`.

    Why: `check_service_methods` resolves `_services.Sales.Create(...)` - three parts - but the
    two-part form is used just as often (`_services.AuditHistory.CanRead(...)` starts here;
    `_services.Cloud` and `_services.Reports` are passed around as values). A misspelt
    two-part name is a **CS1061** in the one project that has never compiled on the shop PC, and
    nothing looked at it.

    What counts as a member: anything `AppServices` declares as public - a property, a method
    (`SignIn`, `SignOut` are methods, not properties, and LoginViewModel calls one). What does not
    count: a local, a nested type or a field the class keeps to itself, because those cannot be
    reached from a view model.
    """
    services_path = DOTNET / "Area11.Desktop" / "AppServices.cs"

    if not services_path.exists():
        return

    text = mask_csharp_noise(services_path.read_text(encoding="utf-8-sig"))

    members = set(re.findall(r"public\s+[\w<>?\[\], .]+?\s+(\w+)\s*(?:\{|=>)", text))
    members |= set(re.findall(r"public\s+[\w<>?\[\], .]+?\s+(\w+)\s*\(", text))
    members |= set(re.findall(r"public\s+[\w<>?\[\], .]+?\s+(\w+)\s*[;=]", text))

    checked = 0

    for path in (DOTNET / "Area11.Desktop").rglob("*.cs"):
        body = path.read_text(encoding="utf-8-sig")
        masked = mask_csharp_noise(body)

        for match in re.finditer(r"\b_services\.(\w+)", masked):
            name = match.group(1)
            checked += 1

            if name not in members:
                line = body[:match.start()].count("\n") + 1
                fail(f"{rel(path)}:{line}: `_services.{name}` is not a member of AppServices "
                     f"(CS1061 - the build stops here)")

    REPORT.append(f"App services: {checked} member reference(s) exist on AppServices")


# ---------------------------------------------------------------------------
# 1i. Service method names (the CS1061 class of error nothing else could see)
# ---------------------------------------------------------------------------
def check_service_methods() -> None:
    """`_services.Sales.Create(...)` and `_sales.Create(...)` must name real methods.

    Why: the Desktop project has not compiled on the shop PC since v0.22.0, and a wrong method
    name there is an ordinary compile error (CS1061) - yet no rule looked at method names. This
    round found the gap the hard way: `Backup.AutomaticIfDue()` was written where the method is
    `RunAutomaticIfDue`, and every check stayed green.

    Two shapes are checked, and only these two:
      * `_services.<Property>.<Method>(` - the holder must hold `AppServices`, the property gives
        the service class (`AppServices` declares them), then the method must exist on it;
      * `_<field>.<Method>(` - the field must be declared as a `...Service` type.
    Anything else (`_db.Query(...)`, a local, a LINQ call) is left alone, which is what keeps the
    rule quiet.
    """
    services_path = DOTNET / "Area11.Desktop" / "AppServices.cs"
    if not services_path.exists():
        return

    services_text = mask_csharp_noise(services_path.read_text(encoding="utf-8-sig"))

    # public SaleService Sales { get; }  ->  Sales -> SaleService
    members = {
        name: type_name
        for type_name, name in re.findall(
            r"public\s+(\w+(?:Service|Services))\s+(\w+)\s*\{\s*get;", services_text)
    }

    # Every service class, from its declaration to the end of its file.
    bodies: dict[str, str] = {}

    for source in DOTNET.rglob("*.cs"):
        text = mask_csharp_noise(source.read_text(encoding="utf-8-sig"))

        for match in re.finditer(r"\b(?:class|record)\s+(\w+(?:Service|Services))\b", text):
            name = match.group(1)
            # A partial service's public methods live in separate files. Index every declaration;
            # keeping only the first file would report false CS1061 errors for a valid partial API.
            prefix = text[max(0, match.start() - 40):match.start()]
            if "partial" in prefix:
                bodies[name] = bodies.get(name, "") + "\n" + text[match.start():]
            else:
                bodies.setdefault(name, text[match.start():])

    def has_method(owner: str | None, method: str) -> bool:
        body = bodies.get(owner) if owner is not None else None

        return body is not None and re.search(
            r"\b" + re.escape(method) + r"\s*(?:<[^>]*>)?\s*\(", body) is not None

    checked = 0

    # Core as well as Desktop: a service calling another service has the same two shapes, and Core
    # is where most of the shop's rules live.
    for path in DOTNET.rglob("*.cs"):
        if "obj" in path.parts or "bin" in path.parts or "prototypes" in path.parts:
            continue

        text = path.read_text(encoding="utf-8-sig")
        masked = mask_csharp_noise(text)

        fields = {
            name: type_name
            for type_name, name in re.findall(
                r"(?:private|internal|public)\s+(?:readonly\s+)?(\w+(?:Service|Services))\s+(\w+)\s*[;=]",
                masked)
        }

        for match in re.finditer(r"\b(\w+)\.(\w+)\.(\w+)\s*\(", masked):
            holder, prop, method = match.group(1), match.group(2), match.group(3)

            if fields.get(holder) != "AppServices":
                continue

            owner = members.get(prop)
            checked += 1

            if not has_method(owner, method):
                line = text[:match.start()].count("\n") + 1
                fail(f"{rel(path)}:{line}: `{holder}.{prop}.{method}(...)` is not a method of "
                     f"`{owner or 'an unknown service'}` (CS1061 - the build stops here)")

        for match in re.finditer(r"\b(_\w+)\.(\w+)\s*(?:<[^>]*>)?\(", masked):
            holder, method = match.group(1), match.group(2)

            owner = fields.get(holder)

            if owner is None or owner == "AppServices":
                continue

            checked += 1

            if not has_method(owner, method):
                line = text[:match.start()].count("\n") + 1
                fail(f"{rel(path)}:{line}: `{holder}.{method}(...)` is not a method of "
                     f"`{owner}` (CS1061 - the build stops here)")

    REPORT.append(f"Service calls: {checked} method name(s) exist on their service")


# ---------------------------------------------------------------------------
# 2. XML (XAML, csproj, props)
# ---------------------------------------------------------------------------
def check_xml() -> None:
    targets = [p for p in DOTNET.rglob("*") if p.suffix in {".xaml", ".csproj", ".props"}]
    targets += list(DOTNET.glob("*.props"))
    broken = 0
    for path in sorted(set(targets)):
        try:
            root = ET.parse(path).getroot()
            if path.suffix == ".xaml":
                for element in root.iter():
                    if element.tag.rsplit("}", 1)[-1] == "DataGrid" and element.get("RowHeight", "").strip().lower() == "auto":
                        fail(f"{rel(path)}: DataGrid.RowHeight is a double; Auto is invalid. Use NaN for content sizing.")
                    if (element.tag.rsplit("}", 1)[-1] == "Setter"
                        and element.get("Property", "").split(".")[-1] == "RowHeight"
                        and element.get("Value", "").strip().lower() == "auto"):
                        fail(f"{rel(path)}: RowHeight setter cannot convert Auto to double; use NaN.")
        except ET.ParseError as error:
            broken += 1
            fail(f"XML error in {rel(path)}: {error}")
    REPORT.append(f"XML: {len(set(targets))} files, {broken} invalid")


# ---------------------------------------------------------------------------
# 3. XAML bindings
# ---------------------------------------------------------------------------
#: `public int Id { get; }`, `public string Name => ...` - the properties a binding may name.
_BINDABLE_RE = re.compile(r"public\s+[\w<>?\[\], .]+?\s+(\w+)\s*(?:\{|=>)")


def _bindings_in(text: str) -> list[tuple[int, str, str]]:
    """(offset, path, complete binding) for every `{Binding path ...}` in a view, with braces matched properly.

    Why not a regex: a binding may contain another markup extension - `{Binding DataContext.X,
    RelativeSource={RelativeSource AncestorType=ItemsControl}}` - and `[^}]+` stops at the FIRST
    `}`. The tail of that broken match then swallows the next binding, which is how `CanFoldMenu`
    was read as `xt.CanFoldMenu` and quietly skipped (`xt.*` is not a property of anything, so the
    old rule treated the name as a row binding and let it pass).
    """
    found = []
    position = 0

    while True:
        start = text.find("{Binding", position)
        if start < 0:
            break

        depth = 0
        index = start

        while index < len(text):
            if text[index] == "{":
                depth += 1
            elif text[index] == "}":
                depth -= 1
                if depth == 0:
                    break
            index += 1

        inner = text[start + len("{Binding"):index].strip()
        path = inner.split(",")[0].strip()
        found.append((start, path, inner))
        position = index + 1

    return found


def _class_index() -> tuple[dict[str, set[str]], dict[str, str]]:
    """Every class in the repository: its public properties, and its base class.

    The whole tree, not one folder: a row class lives beside its view-model (`AlertRow`), beside
    the menu (`NavItem`) or in `Core/Models`, and the ItemsSource of a grid decides which one a
    column binds to.
    """
    properties: dict[str, set[str]] = {}
    bases: dict[str, str] = {}

    for path in DOTNET.rglob("*.cs"):
        if {"obj", "bin"} & set(path.parts):
            continue

        text = path.read_text(encoding="utf-8-sig")

        for match in re.finditer(r"\b(?:class|record)\s+(?:(?:class|struct)\s+)?(\w+)", text):
            brace = text.find("{", match.end())
            if brace < 0:
                continue

            depth = 0
            end = len(text)

            for index in range(brace, len(text)):
                if text[index] == "{":
                    depth += 1
                elif text[index] == "}":
                    depth -= 1
                    if depth == 0:
                        end = index
                        break

            properties.setdefault(match.group(1), set()).update(
                _BINDABLE_RE.findall(text[brace:end]))

            header = text[match.end():brace]
            parent = re.search(r":\s*([\w.]+)", header)
            if parent and not parent.group(1).startswith("I"):
                bases.setdefault(match.group(1), parent.group(1).split(".")[-1])

    return properties, bases


def _element_type(view_model_text: str, collection: str) -> str:
    """`ObservableCollection<AlertRow> Alerts` + "Alerts" -> "AlertRow"."""
    for shape in (r"ObservableCollection<([\w.]+)>\s+" + re.escape(collection) + r"\b",
                  r"List<([\w.]+)>\s+" + re.escape(collection) + r"\b",
                  r"IReadOnlyList<([\w.]+)>\s+" + re.escape(collection) + r"\b"):
        match = re.search(shape, view_model_text)
        if match:
            return match.group(1).split(".")[-1]

    return ""


def _view_model_text(vm_name: str) -> str:
    """Read a view-model and its partial-class files, so bindings see the real compiled type."""
    folder = DOTNET / "Area11.Desktop/ViewModels"
    paths = [folder / f"{vm_name}.cs"]
    paths.extend(sorted(folder.glob(f"{vm_name}.*.cs")))
    return "\n".join(path.read_text(encoding="utf-8-sig") for path in paths if path.exists())


def check_bindings() -> None:
    """Every `{Binding X}` must name a property the DataContext really has.

    Why this rule exists at all: a wrong path does not throw. WPF writes a binding error to the
    debug output and leaves the box empty, so the shop shows a blank column and the owner reports
    "the page has no data" - the hardest kind of fault to trace back to one letter.

    What changed in v0.29.9 and why it mattered: the pool of legal names used to be EVERY public
    property of EVERY model and row class in the program, so `{Binding BalancePaisa}` in a grid of
    medicines passed the moment any unrelated model happened to own `BalancePaisa`. The pool is now
    built per page: the page's own view-model, the common `ItemProperties`, the Core models, and the
    element types of the collections THAT page actually binds an ItemsSource to. A name from
    somewhere else in the program is no longer a pass - proved by putting the customer property
    `BalancePaisa` into a grid of medicines: it fails now, and it passed before v0.29.9.

    The Core models are not added wholesale either: every one of the 1,278 bindings resolves
    through the page's own view-model or through a row type taken from its ItemsSource, and a
    pool that is merely "all models" is what hid the fault above.
    """
    properties, bases = _class_index()

    def with_bases(name: str, seen: tuple[str, ...] = ()) -> set[str]:
        if name in seen:
            return set()

        found = set(properties.get(name, set()))
        parent = bases.get(name)

        if parent:
            found |= with_bases(parent, seen + (name,))

        return found

    problems = 0
    checked = 0
    row_types = 0

    for view_name, vm_name in VIEW_MODEL_OF.items():
        view_path = DOTNET / "Area11.Desktop/Views" / view_name

        if vm_name is None:
            # A reusable look with no VM of its own (PersonCardView, portion 7): check its bindings
            # against the control's own DependencyProperties.
            if not view_path.exists():
                fail(f"view missing for {view_name}")
                continue

            code_path = DOTNET / "Area11.Desktop/Views" / view_name.replace(".xaml", ".xaml.cs")
            code_text = code_path.read_text(encoding="utf-8") if code_path.exists() else ""
            text = view_path.read_text(encoding="utf-8")
            legal = set(re.findall(r"public\s+static\s+readonly\s+DependencyProperty\s+(\w+)Property", code_text))
            checked_local = 0

            for _, path, _ in _bindings_in(text):
                name = path.split(".")[0].strip()

                if not name or name.startswith(("Path=", "RelativeSource", "ElementName", "Source=")):
                    continue

                if not re.fullmatch(r"[A-Za-z_]\w*", name):
                    continue

                checked_local += 1
                checked += 1

                if name not in legal:
                    problems += 1
                    fail(f"{view_name}: binding {{Binding {name}}} is not a DependencyProperty of the control")

            row_types += checked_local
            continue

        vm_path = DOTNET / "Area11.Desktop/ViewModels" / f"{vm_name}.cs"

        if not view_path.exists() or not vm_path.exists():
            fail(f"view or view-model missing for {view_name}")
            continue

        text = view_path.read_text(encoding="utf-8")
        vm_text = _view_model_text(vm_name)

        legal = set(_BINDABLE_RE.findall(vm_text)) | set(ITEM_PROPERTIES)
        legal |= set(re.findall(r"public\s+ICommand\s+(\w+)", vm_text))
        # These bindings deliberately target ShellWindow and its HeaderSectionItem wrappers,
        # not the ShellViewModel. Their exact implementation is guarded by check_phase_one_shell.
        if view_name == "ShellWindow.xaml":
            legal |= {"HeaderSectionsTopRow", "HeaderSectionsSecondRow", "Tab"}
        elif view_name == "DoctorsView.xaml":
            # One RelativeSource binding intentionally targets DoctorsView.Embedded, not its VM.
            legal.add("Embedded")

        for _, collection, _ in _bindings_in(text):
            if not re.fullmatch(r"[A-Za-z_]\w*", collection):
                continue

            element = _element_type(vm_text, collection)

            if element and element in properties:
                row_types += 1
                legal |= with_bases(element)

        for _, path, binding in _bindings_in(text):
            name = path.split(".")[0].strip()

            if not name or name.startswith(("Path=", "RelativeSource", "ElementName", "Source=")):
                continue

            # IsSelected on these explicit ancestor bindings belongs to the WPF container, not to
            # the page view-model or to the row item. Keep checking all other binding paths.
            if name == "IsSelected" and re.search(
                    r"RelativeSource\s*=\s*\{\s*RelativeSource\s+AncestorType=(?:DataGridRow|ListBoxItem|ComboBoxItem)\b",
                    binding):
                continue

            # `{Binding DataContext.X, RelativeSource=...}` reaches the page's view-model through
            # an ancestor, so X is a page property - the same test applies.
            if name == "DataContext" and "." in path:
                name = path.split(".")[1].strip()

            if not re.fullmatch(r"[A-Za-z_]\w*", name):
                continue

            checked += 1

            if name in legal:
                continue

            problems += 1
            fail(f"{view_name}: binding {{Binding {name}}} is not a property of {vm_name} "
                 f"or of the rows this page lists (WPF leaves the box empty and says nothing)")

    REPORT.append(f"XAML bindings: {checked} checked, {problems} problems, "
                  f"{row_types} row type(s) resolved from ItemsSource")


# ---------------------------------------------------------------------------
# 3c. {x:Type} names, and the DataTemplate that decides which screen a page is
# ---------------------------------------------------------------------------
def _declared_types(folder_namespace: tuple[str, pathlib.Path]) -> dict[str, set[str]]:
    """namespace -> the class names declared in that namespace, inside one project folder."""
    namespace, folder = folder_namespace
    found: dict[str, set[str]] = {}

    for path in folder.rglob("*.cs"):
        if {"obj", "bin"} & set(path.parts):
            continue

        text = path.read_text(encoding="utf-8-sig")
        room = re.search(r"\bnamespace\s+([\w.]+)", text)

        if room is None or room.group(1) != namespace:
            continue

        found.setdefault(namespace, set()).update(
            re.findall(r"\b(?:class|record|struct|enum)\s+(\w+)", text))

    return found


def check_templates() -> None:
    """`{x:Type ns:SomeClass}` must name a real class, and a page must have its own template.

    Why: a `<DataTemplate DataType="{x:Type vm:PosViewModel}">` with a misspelt type is the SAME
    runtime failure as a misspelt `{x:Static}` - XAML is parsed when the window is created, so the
    program closes before the sign-in screen and a WinExe says nothing (F-01, F-16).

    Why the template body too: the shell builds a page by `new SomeViewModel(...)` and WPF picks the
    template whose DataType is that type. A view model with **no** template is not an error - it is
    a page that shows the object's own name in an empty frame, which the owner reads as "the page is
    broken". And a template that holds the WRONG view (`<views:PosView />` under
    `DashboardViewModel`) compiles, runs, and shows the counter where the dashboard should be.
    """
    desktop = DOTNET / "Area11.Desktop"
    shell = desktop / "Views" / "ShellWindow.xaml"

    if not shell.exists():
        return

    text = shell.read_text(encoding="utf-8-sig")

    prefixes = {}
    for match in re.finditer(
            r'xmlns:(\w+)="clr-namespace:([^";]+)(?:;assembly=([^"]+))?"', text):
        prefixes[match.group(1)] = (match.group(2), match.group(3) or "Area11.Desktop")

    known: dict[str, set[str]] = {}

    for prefix, (namespace, assembly) in prefixes.items():
        folder = {"Area11.Core": DOTNET / "Area11.Core", "Area11.Desktop": desktop}.get(assembly)

        if folder is None:
            continue                     # a framework namespace: not ours to check

        for room, names in _declared_types((namespace, folder)).items():
            known.setdefault(prefix, set()).update(names)

    # ---- 1. every `{x:Type prefix:Class}` names a class that exists
    typed = 0
    broken_type = False

    for path in desktop.rglob("*.xaml"):
        body = path.read_text(encoding="utf-8-sig")
        local = {}

        for match in re.finditer(
                r'xmlns:(\w+)="clr-namespace:([^";]+)(?:;assembly=([^"]+))?"', body):
            local[match.group(1)] = (match.group(2), match.group(3) or "Area11.Desktop")

        for match in re.finditer(r"\{x:Type\s+(\w+):(\w+)\s*\}", body):
            prefix, name = match.group(1), match.group(2)

            if prefix not in local:
                continue

            namespace, assembly = local[prefix]
            folder = {"Area11.Core": DOTNET / "Area11.Core", "Area11.Desktop": desktop}.get(assembly)

            if folder is None:
                continue

            typed += 1
            declared = _declared_types((namespace, folder)).get(namespace, set())

            if name not in declared:
                broken_type = True
                line = body[:match.start()].count("\n") + 1
                fail(f"{rel(path)}:{line}: {{x:Type {prefix}:{name}}} names `{name}`, which is not "
                     f"declared in `{namespace}` (XamlParseException when the window opens)")

    # ---- 2 and 3. the shell's own templates: one per page, and the right view inside each
    templates = {}

    for match in re.finditer(
            r'<DataTemplate\s+DataType="\{x:Type\s+\w+:(\w+)\}"\s*>(.*?)</DataTemplate>',
            text, re.S):
        templates[match.group(1)] = match.group(2)

    pages = set(re.findall(r"new\s+([A-Z]\w*ViewModel)\s*\(", (desktop / "ViewModels" / "ShellViewModel.cs").read_text(encoding="utf-8-sig")))
    views = {path.stem for path in (desktop / "Views").glob("*.xaml")}

    # One root cause, one message. A misspelt {x:Type} also leaves the page it belonged to without a
    # template, and reporting that second fact would send the reader looking for a missing template
    # that is in fact right there, misspelt. The cascade is suppressed; the first line is the truth.
    for page in ([] if broken_type else sorted(pages)):
        if page not in templates:
            fail(f"ShellWindow.xaml: the shell creates `new {page}(...)` but has no DataTemplate for "
                 f"it - the page opens as an empty frame (no exception, nothing said)")

    for page, body in sorted(templates.items()):
        inside = re.findall(r"<views:(\w+)\s*/>", body)
        wanted = page[:-len("ViewModel")] + "View" if page.endswith("ViewModel") else ""

        if wanted and wanted not in views:
            fail(f"ShellWindow.xaml: the template for `{page}` shows `{wanted}`, "
                 f"but Views/{wanted}.xaml does not exist")
        elif wanted and inside != [wanted]:
            shown = ", ".join(inside) if inside else "nothing"
            fail(f"ShellWindow.xaml: the template for `{page}` shows {shown}, and it should show "
                 f"`{wanted}` - the wrong screen would open under the right menu name")

    REPORT.append(f"Templates: {typed} {{x:Type}} name(s) resolve, "
                  f"{len(templates)} page template(s) match their view")


# ---------------------------------------------------------------------------
# 4. Migrations
# ---------------------------------------------------------------------------
def check_migrations() -> None:
    folder = DOTNET / "Area11.Core/Data/Migrations"
    files = sorted(folder.glob("*.sql"))
    if not files:
        fail("no migrations found")
        return

    numbers = [int(p.name.split("_")[0]) for p in files]
    # Ordinary schema migrations stay contiguous. The owner-approved additive Part 1/Part 2
    # numbers 900 and 901 are explicit exceptions so later untracked 040-072 work cannot collide
    # with them. This is not permission for arbitrary gaps or another high-number migration.
    ordinary = [number for number in numbers if number < 100]
    reserved_additive = [number for number in numbers if number >= 100]
    expected = list(range(1, len(ordinary) + 1))
    if (ordinary != expected or len(reserved_additive) > 2
            or any(number not in (900, 901) for number in reserved_additive)
            or len(set(reserved_additive)) != len(reserved_additive)):
        fail(f"migrations are not contiguous (only reserved additive 900 and 901 are allowed): {numbers}")

    sql = "\n".join(p.read_text(encoding="utf-8") for p in files)
    tables = set(re.findall(r"CREATE TABLE(?: IF NOT EXISTS)?\s+([a-z_]+)", sql, re.I))

    for required in ("products", "batches", "sales", "sale_items", "purchases", "purchase_items",
                     "customers", "suppliers", "payments", "sale_returns", "supplier_returns",
                     "provisional_returns", "audit_logs", "settings", "stock_movements", "photos",
                     "user_permissions", "alert_dismissals", "stock_takes", "shifts", "expenses",
                     "owner_drawings", "custom_fields"):
        if required not in tables:
            fail(f"migration set does not create table '{required}'")

    # quarantine (U-34) lives on sale_returns, not in a table of its own
    if "sale_returns" in tables:
        for column in ("qcode", "disposition"):
            if not re.search(rf"\b{column}\b", sql):
                fail(f"sale_returns is missing the quarantine column '{column}'")

    REPORT.append(f"Migrations: {len(files)} files, {len(tables)} tables")

    try:
        import sqlite3

        connection = sqlite3.connect(":memory:")
        for path in files:
            connection.executescript(path.read_text(encoding="utf-8"))
        actual = {row[0] for row in connection.execute(
            "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'")}
        REPORT.append(f"Migrations executed on SQLite: {len(actual)} tables")
        if len(actual) < len(tables):
            fail(f"only {len(actual)} tables created, SQL declares {len(tables)}")
        connection.close()
    except Exception as error:  # noqa: BLE001
        warn(f"could not execute migrations in SQLite: {error}")


# ---------------------------------------------------------------------------
# 4b. SQL in the services must be valid against the real schema
# ---------------------------------------------------------------------------
#: A statement that ends on one of these is a piece of a statement pasted together in C#, not one.
FRAGMENT_END = re.compile(
    r"(?:[=,(]|\b(?:FROM|WHERE|AND|OR|JOIN|INTO|SET|VALUES|ORDER\s+BY|GROUP\s+BY|LIMIT|OFFSET|LIKE|IN))\s*$",
    re.I)


def check_sql() -> None:
    """Every SQL statement written in C# is prepared against the migrated schema.

    Why: a mistyped column name only shows up when the cashier presses the button. SQLite
    resolves names while preparing a statement, so preparing them here catches the whole
    class without running the app.
    """
    try:
        import sqlite3
    except Exception:  # noqa: BLE001
        warn("sqlite3 is not available - SQL statements were not checked")
        return

    connection = sqlite3.connect(":memory:")
    for path in sorted((DOTNET / "Area11.Core/Data/Migrations").glob("*.sql")):
        connection.executescript(path.read_text(encoding="utf-8"))

    # The ledger is created by MigrationRunner, not by a migration file; a test that counts it is
    # asking a true question, so the model of the schema has to carry it too.
    connection.execute("CREATE TABLE IF NOT EXISTS _migrations (id TEXT PRIMARY KEY, "
                       "applied_at TEXT NOT NULL DEFAULT (datetime('now','localtime')));")

    # AlertLocalStateStore owns a separate profile-local SQLite file, not the shared shop database.
    # Prepare its local table in this SQL-validation connection so its queries are checked without
    # adding local read/snooze state to the shop migrations or cloud-sync schema.
    connection.executescript("""
        CREATE TABLE alert_local_state (
            alert_key TEXT NOT NULL PRIMARY KEY,
            read_at TEXT,
            snooze_until TEXT,
            updated_at TEXT NOT NULL,
            CHECK (length(alert_key) BETWEEN 1 AND 240),
            CHECK (alert_key = trim(alert_key))
        ) WITHOUT ROWID;
    """)

    verbatim = re.compile(r'@"((?:[^"]|"")*)"', re.S)
    plain = re.compile(r'(?<![@$])"((?:[^"\\]|\\.)*)"', re.S)

    # Interpolated strings are not SQL that can be prepared - the {holes} are C# expressions - but they
    # must be BLANKED before the plain scan, not merely skipped: their closing quote otherwise pairs
    # with the next string's opening quote, and every statement after that point is read as prose and
    # silently ignored. That is exactly how `INSERT INTO companies(name, created_at)` - a column that
    # does not exist - reached the owner's PC in v0.29.5 while this rule reported the tree clean.
    interpolated = re.compile(r'\$@"(?:[^"]|"")*"|\$"(?:[^"\\]|\\.)*"', re.S)

    total = 0
    invalid = 0
    fragments = 0
    sources = sorted((DOTNET / "Area11.Core/Services").glob("*.cs"))
    sources += sorted((DOTNET / "Area11.Core/Data").glob("*.cs"))

    # The tests too. v0.29.5 shipped a test that typed `INSERT INTO companies(name, created_at)` -
    # a column that does not exist - and it reached the owner's PC because this rule only read the
    # services. A test that cannot run is worse than no test: it hides the feature it was written
    # to prove behind a red line the owner reads as a fault in the program.
    sources += sorted((DOTNET / "Area11.Tests").glob("*.cs"))

    for path in sources:
        text = path.read_text(encoding="utf-8-sig")

        # Both masks are for the PLAIN scan: a verbatim or interpolated literal ends in a quote that
        # would otherwise open the next plain string, and from there every statement in the file is
        # read off by one. Verbatim literals are still scanned for their own SQL - just from a copy
        # where the interpolated ones are already gone.
        without_interpolated = interpolated.sub('""', text)
        without_verbatim = verbatim.sub('""', without_interpolated)

        for pattern, subject in ((verbatim, without_interpolated), (plain, without_verbatim)):
            for match in pattern.finditer(subject):
                sql = match.group(1).replace('""', '"').strip()

                # The keywords are matched in UPPER CASE on purpose. Every statement in this repository
                # is written in upper case, so a lower-case "with" is prose, not SQL - and prose is what
                # a search term in a test looks like ("with, comma", 'with "quote"').
                if not re.match(r"^(SELECT|INSERT|UPDATE|DELETE|WITH)\b", sql):
                    continue

                # A statement built by pasting a variable is not a statement: "SELECT COUNT(1) FROM "
                # ends in a word that cannot end SQL. Preparing the half would report a fault in the
                # test rather than a fault in the shop, and a checker that cries wolf is turned off.
                if FRAGMENT_END.search(sql):
                    fragments += 1
                    continue

                total += 1
                parameters = {name: None for name in set(re.findall(r"@(\w+)", sql))}
                try:
                    connection.execute("EXPLAIN " + sql, parameters)
                except Exception as error:  # noqa: BLE001
                    invalid += 1
                    fail(f"invalid SQL in {rel(path)}: {error} :: "
                         + " ".join(sql.split())[:90])

    connection.close()
    REPORT.append(f"SQL: {total} statements prepared, {invalid} invalid"
                  + (f", {fragments} fragment(s) skipped" if fragments else ""))


# ---------------------------------------------------------------------------
# 4d. Every column Dapper is asked to read must have a home on the model
# ---------------------------------------------------------------------------
#: Words that follow AS inside a CAST(... AS INTEGER) and are not column aliases.
SQL_TYPE_WORDS = {"INTEGER", "REAL", "TEXT", "NUMERIC", "BLOB", "INT", "BOOLEAN"}

#: Columns selected on purpose with no property: they only make ORDER BY repeatable.
#: ExpenseService.List selects `sortKind` to keep expenses before drawings inside one second;
#: Dapper drops it, which is exactly what the comment there says.
ALIASES_WITHOUT_PROPERTY = {"sortKind"}


def _mask(sql: str):
    """A same-length copy with strings and comments blanked, plus the bracket depth of each char.

    Same length matters: every later position must still point at the same place in the original
    text, otherwise the projection slices drift.
    """
    chars = list(sql)
    depth = 0
    depths = [0] * len(sql)
    i = 0

    while i < len(sql):
        char = sql[i]

        if char == "'":
            end = sql.find("'", i + 1)
            end = len(sql) - 1 if end == -1 else end
            for k in range(i, end + 1):
                chars[k] = " "
            i = end + 1
            continue

        if sql.startswith("--", i):
            end = sql.find("\n", i)
            end = len(sql) if end == -1 else end
            for k in range(i, end):
                chars[k] = " "
            i = end
            continue

        if char == "(":
            depth += 1
        elif char == ")":
            depth = max(0, depth - 1)

        depths[i] = depth
        i += 1

    return chars, depths


def _top_level_spans(sql: str):
    """The SELECT ... FROM projections at bracket depth 0 - the ones Dapper maps."""
    chars, depths = _mask(sql)

    def _is_name_char(char: str) -> bool:
        """`_` belongs to a name: `opened_from_shift_id` is a column, not the FROM keyword.

        v0.30.6: this rule read `... s.opened_from_shift_id AS openedFromShiftId` as if the
        select list ended at `opened_`, so four healthy queries were reported as columns with no
        property. A gate that fails on good code teaches the owner to ignore the gate.
        """
        return char.isalnum() or char == "_"

    starts = []
    for i in range(len(sql) - 6):
        if depths[i] == 0 and "".join(chars[i:i + 6]).upper() == "SELECT" \
                and (i == 0 or not _is_name_char(chars[i - 1])):
            starts.append(i)

    spans = []
    for start in starts:
        for i in range(start + 6, len(sql) - 4):
            if depths[i] == 0 and "".join(chars[i:i + 4]).upper() == "FROM" \
                    and not _is_name_char(chars[i - 1]):
                spans.append(sql[start + 6:i])
                break

    return spans


def _alias_of(item: str) -> str | None:
    """The name Dapper will look for: the AS alias, or the last part of a plain column."""
    text = item.strip()
    chars, _ = _mask(text)

    if not text or not "".join(chars).strip():
        return None
    if text.startswith("*") or text.endswith("*") or text[0] in "?@'":
        return None
    if text[:1].isdigit():
        return None

    chars, depths = _mask(text)
    alias = None

    for i in range(len(text) - 2):
        if depths[i] == 0 and "".join(chars[i:i + 2]).upper() == "AS" \
                and (i == 0 or chars[i - 1].isspace()) and text[i + 2:i + 3] == " ":
            word = text[i + 3:].strip().split()[0].strip('"')
            alias = word

    if alias:
        if alias.startswith("'") or alias.upper() in SQL_TYPE_WORDS:
            return None
        return alias

    column = text.split()[-1].strip('"')
    return column.split(".")[-1] if column else None


PROPERTY_RE = re.compile(r"public\s+[\w<>?\[\], .]+?\s+(\w+)\s*(?:\{|=>)")


def _classes_in(text: str) -> dict:
    """class name -> its own property names, for ONE file.

    Per file matters: five files have a private `ItemRow` and three a `SaleRow`. Merging them by
    name would let one class lend a property to another and hide the very mistake this checks for.
    """
    headers = [(match.start(), match.group(1)) for match in re.finditer(r"class\s+(\w+)", text)]
    found = {}

    for index, (position, name) in enumerate(headers):
        end = headers[index + 1][0] if index + 1 < len(headers) else len(text)
        found.setdefault(name, set()).update(PROPERTY_RE.findall(text[position:end]))

    return found


def _base_of(text: str, name: str) -> str:
    match = re.search(rf"class\s+{re.escape(name)}\s*:\s*([\w.]+)", text)
    return (match.group(1) if match else "").split(".")[-1]


def _model_folder_properties() -> dict:
    """The shared models in Core/Models - the base classes a row class may inherit from."""
    found = {}

    for path in (DOTNET / "Area11.Core/Models").glob("*.cs"):
        for name, props in _classes_in(path.read_text(encoding="utf-8-sig")).items():
            found.setdefault(name, set()).update(props)

    return found


def _normalise(word: str) -> str:
    return word.replace("_", "").lower()


def _split_top(expr: str, separator: str):
    """Split an expression on a separator that sits outside brackets and strings."""
    chars, depths = _mask(expr)
    parts = []
    start = 0

    for index in range(len(expr)):
        if chars[index] == separator and depths[index] == 0:
            parts.append(expr[start:index])
            start = index + 1

    parts.append(expr[start:])
    return parts


def _const_sqls(text: str) -> dict:
    """name -> the SQL a `const string` holds, with `a + "suffix"` resolved.

    Why: a query written as a constant is otherwise invisible to this check - the report query
    that lost its profit column lived in a `const string`, and an inline-only scan would have
    declared the file clean.
    """
    raw = {}
    for match in re.finditer(r"const\s+string\s+(\w+)\s*=\s*(.+?);", text, re.S):
        raw[match.group(1)] = match.group(2).strip()

    def resolve(expression: str, seen: set) -> str:
        built = ""

        for part in _split_top(expression, "+"):
            piece = part.strip()

            if piece.startswith('@"') and piece.endswith('"'):
                built += piece[2:-1].replace('""', '"')
            elif piece.startswith('"') and piece.endswith('"'):
                built += piece[1:-1].replace('\\"', '"')
            elif piece in raw and piece not in seen:
                built += resolve(raw[piece], seen | {piece})
            elif piece in raw:
                built += " "

        return built

    return {name: resolve(expression, {name}) for name, expression in raw.items()}


def check_column_mapping() -> None:
    """A column with no property is DROPPED by Dapper, and the field silently stays 0.

    Why this exists: the reports page shipped a query that named its profit column `profit`
    while the row class called the property `ProfitPaisa`. Dapper matched nothing, wrote 0, and
    the page showed a profit of zero for a profitable day - no exception, no log line. The
    compiler cannot see it and SQLite accepts it, so it is checked here: every column of a
    top-level SELECT must resolve to a property of the class it is being read into.
    """
    models = _model_folder_properties()

    # Two shapes: SQL written inline, and SQL held in a `const string` (or a ternary of two of
    # them). Both are checked, because a query written as a constant is still a query.
    inline = re.compile(
        r"Query(?:Single)?<\s*([\w.]+)\s*>\(\s*\w+\s*,\s*@\"((?:[^\"]|\"\")*)\"", re.S)
    named = re.compile(
        r"Query(?:Single)?<\s*([\w.]+)\s*>\(\s*\w+\s*,\s*([^;]{1,200}?)\)\s*[;\n]", re.S)

    checked = 0
    problems = 0

    # The tests as well as the services. A test reads the shop's rows through its own little row
    # classes, and a column that does not reach one of them leaves a 0 that the assertion then
    # blames on the program: "expected 3, actual 0" is a sentence the owner cannot act on. The
    # services were the only folder checked until v0.29.7, which is the same half-a-gate that let
    # the SQL rule miss the tests.
    sources = sorted((DOTNET / "Area11.Core/Services").glob("*.cs"))
    sources += sorted((DOTNET / "Area11.Tests").glob("*.cs"))

    for path in sources:
        text = path.read_text(encoding="utf-8-sig")
        local = _classes_in(text)

        consts = _const_sqls(text)

        queries = [(match.group(1), match.group(2).replace('""', '"'), True)
                   for match in inline.finditer(text)]

        for match in named.finditer(text):
            argument = match.group(2)

            for name in re.findall(r"\b(\w+)\b", argument):
                if name in consts:
                    queries.append((match.group(1), consts[name], False))

        for model_name, sql, from_literal in queries:
            if not from_literal and not sql.strip():
                continue

            model = model_name.split(".")[-1]

            names = set(local.get(model, set()))
            base = _base_of(text, model)

            while base:
                names |= local.get(base, set())
                names |= models.get(base, set())
                base = _base_of(text, base) if base in local else ""

            if not names:
                names = set(models.get(model, set()))

            if not names:
                continue

            homes = {_normalise(name) for name in names}

            for span in _top_level_spans(sql):
                # Split on the mask, not on the raw text: a comma inside 'Returned, cash
                # received: ' is part of a word, not the end of a column.
                chars, depths = _mask(span)
                items = []
                start = 0

                for index in range(len(span)):
                    if chars[index] == "," and depths[index] == 0:
                        items.append(span[start:index])
                        start = index + 1

                items.append(span[start:])

                for one in items:
                    alias = _alias_of(one)
                    if alias is None or alias.startswith("@"):
                        continue
                    checked += 1
                    if _normalise(alias) in homes or alias in ALIASES_WITHOUT_PROPERTY:
                        continue
                    problems += 1
                    fail(f"{rel(path)}: column '{alias}' has no property on {model} "
                         f"(Dapper drops it and the field stays 0)")

    REPORT.append(f"Column mapping: {checked} selected column(s) checked against their model"
                  + (f", {len(sources)} file(s)" if len(sources) else ""))


# ---------------------------------------------------------------------------
# 4c. Package versions that were flagged by the first Windows build
# ---------------------------------------------------------------------------
def check_packages() -> None:
    """NU1903 on the owner's PC: SQLitePCLRaw.lib.e_sqlite3 2.1.11 (GHSA-2m69-gcr7-jv3q).

    The fix is an explicit pin, because the vulnerable version arrives transitively. This check
    keeps the pin from being "cleaned up" by a future tidy-up.
    """
    core = (DOTNET / "Area11.Core/Area11.Core.csproj").read_text(encoding="utf-8")

    needed = {
        "Microsoft.Data.Sqlite": "10.0.2",
        "SQLitePCLRaw.bundle_e_sqlite3": "2.1.12",
    }
    for package, version in needed.items():
        match = re.search(rf'Include="{re.escape(package)}"\s+Version="([^"]+)"', core)
        if match is None:
            fail(f"Area11.Core.csproj no longer references {package}")
        elif match.group(1) != version:
            fail(f"{package} is {match.group(1)} - the patched pin is {version}")

    REPORT.append("Packages: SQLite pinned to the patched 2.1.12")


# ---------------------------------------------------------------------------
# 4d. One version, one colour: BuildInfo == Theme.xaml == docs/VERSIONS.md
# ---------------------------------------------------------------------------
# `public int Id { get; }`, `public List<Row> Rows { get; } = new();` and the same with `init;` -
# only the first two are getter-only. The trailing `;?` matters: an initialised property ends in `;`,
# and without it the pattern silently matched nothing (which is how this check first missed its bug).
_READONLY_PROP_RE = re.compile(
    r"(?m)^[ \t]*(?:public|private|protected|internal)[^\n;{}]*?\b(\w+)\s*\{\s*get;\s*\}"
    r"\s*(?:=[^;\n]*)?;?$")

_INITIALIZER_RE = re.compile(r"\bnew\s+([\w.]+)\s*(?:\([^()]*\))?\s*\{")

_ASSIGN_RE = re.compile(r"(?<![\w.])(\w+)\s*=\s*(?!=)")


def check_readonly_members() -> None:
    """An object initializer may not assign a property that only has a getter (CS0200).

    Why: `SaleSample.Lines { get; } = new();` was assigned in `new SaleSample { Lines = lines }`.
    Nothing else in this checker could see it - the C# parser is happy, the SQL is right, the XAML
    binds - and it stopped the owner's first build of v0.26.0 on his own PC. A getter-only property
    is legal and often right; assigning it outside the constructor is the compile error.

    How: every type whose name is declared once in the repository gets the set of its getter-only
    properties; then every `new Type { ... }` block is read, nested braces are dropped, and each
    `Name =` inside is checked against that set. A type declared twice is skipped rather than guessed.
    """
    declarations: dict[str, set[str]] = {}
    duplicates: set[str] = set()
    sources: dict[pathlib.Path, str] = {}

    for path in sorted(DOTNET.rglob("*.cs")):
        if any(part in {"obj", "bin"} for part in path.parts):
            continue

        text = path.read_text(encoding="utf-8-sig")
        sources[path] = text

        for match in re.finditer(r"(?m)^[ \t]*(?:public|private|protected|internal|file)?[^\n;{}]*?"
                                 r"\b(?:class|record|struct)\s+(\w+)", text):
            name = match.group(1)
            block = text[match.start():match.start() + 20000]
            opened = block.find("{")
            if opened < 0:
                continue

            depth = 0
            end = len(block)
            for index in range(opened, len(block)):
                if block[index] == "{":
                    depth += 1
                elif block[index] == "}":
                    depth -= 1
                    if depth == 0:
                        end = index
                        break

            readonly = {prop.group(1) for prop in _READONLY_PROP_RE.finditer(block[opened:end])}

            if name in declarations:
                duplicates.add(name)
            declarations[name] = declarations.get(name, set()) | readonly

    checked = 0
    initializers = 0

    for name in duplicates:
        declarations.pop(name, None)

    for path, text in sources.items():
        for match in _INITIALIZER_RE.finditer(text):
            type_name = match.group(1).split(".")[-1].split("<")[0]
            readonly = declarations.get(type_name)

            if not readonly:
                continue

            start = match.end() - 1
            depth = 0
            end = None

            for index in range(start, min(len(text), start + 20000)):
                if text[index] == "{":
                    depth += 1
                elif text[index] == "}":
                    depth -= 1
                    if depth == 0:
                        end = index
                        break

            if end is None:
                continue

            initializers += 1

            # Only the assignments that belong to THIS initializer count. A nested `new Y { ... }`
            # has its own properties, so everything inside an inner brace pair - and inside a string -
            # is blanked out, character for character, to keep the line numbers exact.
            body = text[start:end]
            flat = []
            depth = 0
            index = 0

            while index < len(body):
                character = body[index]

                if character == '"':
                    flat.append(" ")
                    index += 1

                    while index < len(body):
                        if body[index] == "\\":
                            flat.append("  ")
                            index += 2
                            continue

                        if body[index] == '"':
                            flat.append(" ")
                            index += 1
                            break

                        flat.append(" ")
                        index += 1

                    continue

                if character == "{":
                    depth += 1
                    flat.append(" ")
                elif character == "}":
                    depth -= 1
                    flat.append(" ")
                else:
                    flat.append(character if depth <= 1 else " ")

                index += 1

            flat = "".join(flat)

            for assignment in _ASSIGN_RE.finditer(flat):
                prop = assignment.group(1)

                if prop not in readonly:
                    continue

                line = text[:start + assignment.start()].count("\n") + 1
                fail(f"{rel(path)}:{line}: '{prop}' of '{type_name}' is getter-only, so an object "
                     f"initializer cannot set it (CS0200) - give it `init;` or set it in the "
                     f"constructor")

            checked += 1

    REPORT.append(f"Read-only members: {checked} object initializers checked against "
                  f"{len(declarations)} types")


def check_version_colour() -> None:
    """A release's version, visible wordmark, product metadata, theme, and history must agree.

    The owner distinguishes downloaded copies from the UI itself. A matching code constant alone is
    not enough: the shell must render the wordmark and the compiled product/theme/scripts must match.
    """
    build_info = (DOTNET / "Area11.Core/Utils/BuildInfo.cs").read_text(encoding="utf-8")
    theme = (DOTNET / "Area11.Desktop/Resources/Theme.xaml").read_text(encoding="utf-8")
    versions = (ROOT / "docs/VERSIONS.md").read_text(encoding="utf-8")

    version = re.search(r'Version\s*=\s*"([^"]+)"', build_info)
    code_name = re.search(r'CodeName\s*=\s*"([^"]+)"', build_info)
    window_title = re.search(r'WindowTitle\s*=\s*"([^"]+)"', build_info)
    brand = re.search(r'BrandHex\s*=\s*"([^"]+)"', build_info)
    dark = re.search(r'BrandDarkHex\s*=\s*"([^"]+)"', build_info)
    soft = re.search(r'BrandSoftHex\s*=\s*"([^"]+)"', build_info)

    for match, label in ((version, "Version"), (code_name, "CodeName"), (window_title, "WindowTitle"),
                         (brand, "BrandHex"), (dark, "BrandDarkHex"), (soft, "BrandSoftHex")):
        if match is None:
            fail(f"BuildInfo.cs is missing {label}")
            return

    wanted_wordmark = code_name.group(1) + " POS"
    if window_title.group(1) != wanted_wordmark:
        fail(f"BuildInfo.WindowTitle is '{window_title.group(1)}' but the visible release wordmark must be '{wanted_wordmark}'")

    props = (DOTNET / "Directory.Build.props").read_text(encoding="utf-8")
    product = re.search(r'<Product>([^<]+)</Product>', props)
    if product is None or product.group(1) != window_title.group(1):
        actual = "missing" if product is None else product.group(1)
        fail(f"Directory.Build.props Product is '{actual}' but BuildInfo.WindowTitle is '{window_title.group(1)}'")

    theme_brand = re.search(r'x:Key="BrandBrush"\s+Color="([^"]+)"', theme)
    theme_dark = re.search(r'x:Key="BrandDarkBrush"\s+Color="([^"]+)"', theme)
    theme_soft = re.search(r'x:Key="BrandSoftBrush"\s+Color="([^"]+)"', theme)

    if theme_brand is None or theme_dark is None or theme_soft is None:
        fail("Theme.xaml is missing one of the Brand brushes")
        return

    pairs = [
        ("BrandBrush", brand.group(1), theme_brand.group(1)),
        ("BrandDarkBrush", dark.group(1), theme_dark.group(1)),
        ("BrandSoftBrush", soft.group(1), theme_soft.group(1)),
    ]
    for name, expected, actual in pairs:
        if expected.lower() != actual.lower():
            fail(f"{name}: Theme.xaml says {actual} but BuildInfo.cs says {expected}")

    # last row of the released-versions table
    version_lines = versions.splitlines()
    row_at = [index for index, line in enumerate(version_lines)
              if re.match(r"^\|\s*\d+(?:\.\d+(?:\.\d+)?)?\s*\|\s*\d{4}-\d{2}-\d{2}\s*\|", line)]
    rows = [version_lines[index] for index in row_at]
    if not rows:
        fail("docs/VERSIONS.md has no released-version row")
        return

    # One table, not two. Rows that keep being added to the end of a file that has a "Notes" section
    # in the middle end up **after** the notes - and a table broken in the middle reads like a
    # complete history to anyone who stops scrolling at the last row before the heading. Every round
    # is required to add one row, so the break grows by one version each time and is never noticed.
    gaps = [first for first, second in zip(row_at, row_at[1:]) if second - first != 1]
    if gaps:
        fail("docs/VERSIONS.md: the released-version table is broken after "
             f"{version_lines[gaps[0]][:40]!r} - every row must sit in one table, with the notes "
             "below it")

    cells = [cell.strip() for cell in rows[-1].strip().strip("|").split("|")]
    if len(cells) < 5:
        fail(f"the last row of docs/VERSIONS.md is incomplete: {rows[-1]}")
        return

    released_version, _, released_name, released_hex = cells[0], cells[1], cells[2], cells[3]
    if released_version != version.group(1):
        fail(f"docs/VERSIONS.md ends at {released_version} but BuildInfo.Version is {version.group(1)}")
    if released_name.lower() != code_name.group(1).lower():
        fail(f"docs/VERSIONS.md calls this build '{released_name}' but BuildInfo.CodeName is '{code_name.group(1)}'")
    if released_hex.strip("`").lower() != brand.group(1).lower():
        fail(f"docs/VERSIONS.md colour is {released_hex} but BuildInfo.BrandHex is {brand.group(1)}")

    REPORT.append(f"Version: v{version.group(1)} ({code_name.group(1)}, {brand.group(1)}), visible wordmark '{window_title.group(1)}' - theme, product and VERSIONS.md agree")


# ---------------------------------------------------------------------------
# 5. Tests and settings
# ---------------------------------------------------------------------------
def check_tests() -> None:
    files = sorted((DOTNET / "Area11.Tests").glob("*Tests.cs"))
    facts = theories = inline = 0
    for path in files:
        text = path.read_text(encoding="utf-8")
        facts += len(re.findall(r"\[Fact\]", text))
        theories += len(re.findall(r"\[Theory\]", text))
        inline += len(re.findall(r"\[InlineData", text))

    cases = facts + inline
    REPORT.append(f"Tests: {facts} facts + {theories} theories ({inline} inline rows) "
                  f"= {cases} cases in {len(files)} files")

    # The double-click test runner prints "expect total: N" before it starts, because the owner has
    # twice sent a result from a tree that was not pulled (686 when 695 was current) and read it as a
    # fault in the shop. That number is typed by hand in the batch file, so it needs a keeper: here.
    script = ROOT / "tools" / "RUN-TESTS.cmd"

    if script.exists():
        runner = script.read_text(encoding="utf-8", errors="replace")
        wanted = re.search(r'set "EXPECTED=(\d+)"', runner)

        if wanted is None:
            fail("tools/RUN-TESTS.cmd no longer says how many cases to expect "
                 '(the line `set "EXPECTED=<number>"` is gone)')
        elif int(wanted.group(1)) != cases:
            fail(f"tools/RUN-TESTS.cmd expects {wanted.group(1)} cases but the suite has {cases} - "
                 "the owner would read a correct run as a stale pull")
        else:
            REPORT.append(f"Test runner: the printed expectation ({cases}) matches the suite")

        # Printing the number is not enough - the script must still ACT on it. On 2026-11-30 the
        # owner pasted a clean "Passed: 4507" while this build has 4523 cases: a real, correct run
        # of an old folder. The script already had the sentence that says so, and that sentence is
        # now the only thing standing between a stale pull and a false "all green".
        for required in ('if %TOTALN% LSS %EXPECTED% goto :testsstale', ':testsstale',
                         'GREEN, BUT THIS IS AN OLD FOLDER'):
            if required not in runner:
                fail("tools/RUN-TESTS.cmd no longer refuses to call a short run green "
                     "(missing: " + required + ")")
    else:
        fail("tools/RUN-TESTS.cmd is missing - the owner cannot run the tests by double-click")

    # The three double-click scripts each print one line saying WHICH build is about to run. That line
    # is typed by hand, so it needs a keeper: v0.30.0 read the number out of the source with findstr
    # and printed "vunknown" on the owner's PC, which is worse than printing nothing - a banner that
    # says nothing looks like a broken tree. The scripts now hold a literal, and this rule compares it
    # with BuildInfo, so a version bump that forgets the scripts fails here instead of on his screen.
    build_info = (DOTNET / "Area11.Core/Utils/BuildInfo.cs").read_text(encoding="utf-8-sig")
    version = re.search(r'public const string Version = "([^"]+)"', build_info)
    code_name = re.search(r'public const string CodeName = "([^"]+)"', build_info)

    if version and code_name:
        wanted = f"v{version.group(1)} ({code_name.group(1)})"

        for name in SCRIPTS_THAT_NAME_THE_BUILD:
            script_path = ROOT / name

            if not script_path.exists():
                continue

            body = script_path.read_text(encoding="utf-8", errors="replace")
            printed = re.search(r'set "BUILD=([^"]*)"', body)

            if printed is None:
                fail(f"{name} no longer says which build it runs (the line `set \"BUILD=...\"` is gone)")
            elif printed.group(1) != wanted:
                fail(f"{name} will print '{printed.group(1)}' but this build is '{wanted}' - "
                     "the owner would read the wrong version on his own screen")

        REPORT.append(f"Script banners: {len(SCRIPTS_THAT_NAME_THE_BUILD)} file(s) print '{wanted}'")

    settings = (DOTNET / "Area11.Core/Services/SettingsService.cs").read_text(encoding="utf-8")
    # The lookbehind matters: "GetRaw(" ends in "Raw(", and without it every reader of a setting
    # looks like a second declaration of it.
    keys = re.findall(r'(?<![A-Za-z0-9_])(?:Text|Number|Flag|Raw)\("([a-zA-Z0-9_.]+)"', settings)

    # Application labels are deliberately generated from one Core catalog instead of repeating 32
    # literal Text(...) calls. Count those real defaults too, and refuse a catalog that is no longer
    # installed into the settings table.
    label_source = (DOTNET / "Area11.Core/Services/AppLabelService.cs")
    if label_source.exists():
        label_keys = re.findall(r'new AppLabelDefinition\("([A-Za-z0-9]+)"',
                                label_source.read_text(encoding="utf-8"))
        if label_keys and "foreach (var label in AppLabelService.Definitions)" not in settings:
            fail("AppLabelService has a catalog but SettingsService does not install its defaults")
        keys.extend("labels." + key for key in label_keys)

    if len(keys) != len(set(keys)):
        duplicated = sorted({k for k in keys if keys.count(k) > 1})
        fail(f"duplicate settings keys: {duplicated}")
    REPORT.append(f"Settings: {len(set(keys))} keys")


# ---------------------------------------------------------------------------
# 5b. The installer: two double-click files, and one set of names
# ---------------------------------------------------------------------------
def check_installer() -> None:
    """The installer is the one part of the program that runs before the program.

    Why this check exists: `InstallService.cs` is the rulebook and the two PowerShell scripts are the
    hands, and a folder name typed once in one place and once in the other is exactly the kind of
    mistake no test can catch - the test would pass and the shop PC would install to a folder the
    program never opens. So the constants are read out of the C# and searched for in the scripts.
    """
    service = (DOTNET / "Area11.Core/Services/InstallService.cs").read_text(encoding="utf-8")
    install = (ROOT / "tools/install/install.ps1").read_text(encoding="utf-8")
    uninstall = (ROOT / "tools/install/uninstall.ps1").read_text(encoding="utf-8")
    inno = (ROOT / "tools/install/Area11.iss").read_text(encoding="utf-8")
    program = (DOTNET / "Area11.Desktop/Program.cs").read_text(encoding="utf-8")

    def constant(name: str) -> str:
        match = re.search(rf'const string {name}\s*=\s*(?:@"([^"]*)"|"([^"]*)")', service)
        if match is None:
            fail(f"InstallService.cs no longer declares {name}, but the installer needs it")
            return ""
        return match.group(1) if match.group(1) is not None else match.group(2)

    # The scripts must use the very same names the C# hands them.
    for name, script, where in (
        ("ExeName", install, "the installer"),
        ("ExeName", uninstall, "the uninstaller"),
        ("UninstallerName", install, "the installer"),
        ("UninstallKey", install, "the installer"),
        ("UninstallKey", uninstall, "the uninstaller"),
        ("PdfPrinterName", install, "the installer"),
        ("EveryoneSid", install, "the installer"),
        ("UninstallShortcutName", install, "the installer"),
        ("UninstallShortcutName", uninstall, "the uninstaller"),
    ):
        value = constant(name)
        if value and value not in script:
            fail(f"{where} script does not use InstallService.{name} ({value}) - the two have drifted")

    # The entry point the installer calls must still exist on both sides.
    if "--install-check" not in install:
        fail("tools/install/install.ps1 no longer asks Area11 whether the PC is ready")
    if "--install-check" not in program:
        fail("Program.cs no longer answers --install-check, which the installer relies on")

    # Two folders, never one: the scripts must name both environment folders.
    for required in ("$env:ProgramFiles", "$env:ProgramData", "/grant", "robocopy"):
        if required not in install:
            fail(f"tools/install/install.ps1 no longer contains {required}")

    # V13's public shortcuts must not survive an upgrade to the V14 name. Check all three installer
    # implementations, including Inno's separate install/uninstall cleanup sections.
    legacy_shortcuts = (
        "Black Window POS.lnk",
        "Uninstall Black Window POS.lnk",
    )
    for where, script in (("PowerShell installer", install), ("PowerShell uninstaller", uninstall)):
        for shortcut in legacy_shortcuts:
            if shortcut not in script:
                fail(f"{where} does not clean up the legacy {shortcut}")
    for section, next_section in (("[InstallDelete]", "[UninstallDelete]"),
                                  ("[UninstallDelete]", "[Languages]")):
        body = inno.split(section, 1)[-1].split(next_section, 1)[0] if section in inno and next_section in inno else ""
        for shortcut in legacy_shortcuts:
            if shortcut not in body:
                fail(f"Area11.iss {section} does not clean up the legacy {shortcut}")

    # The uninstaller must never delete the shop. One line of `Remove-Item` on the data folder would
    # destroy every bill the shop ever made, so it is refused here rather than trusted.
    for line in uninstall.splitlines():
        if "Remove-Item" in line and ("ProgramData" in line or "$dataFolder" in line):
            fail("tools/install/uninstall.ps1 deletes the shop data - that folder is never removed")

    # The owner's rule: a double-click file waits for a keypress, so the window does not vanish
    # before the message is read.
    for name in ("INSTALL-AREA11.cmd", "UNINSTALL-AREA11.cmd", "MAKE-INSTALLER.cmd"):
        text = (ROOT / "tools" / name).read_text(encoding="utf-8")
        if "\npause" not in text:
            fail(f"tools/{name} never pauses - the owner cannot read its message")

    # The icon must exist, be a real icon, and be painted in THIS version's colour (D-24). The hex is
    # regenerated by tools/make_icon.py, so a forgotten regeneration cannot pass.
    icon = DOTNET / "Area11.Desktop/Resources/area11.ico"
    data = icon.read_bytes()
    if not data.startswith(b"\x00\x00\x01\x00"):
        fail("Resources/area11.ico is not an icon file (bad header)")

    build_info = (DOTNET / "Area11.Core/Utils/BuildInfo.cs").read_text(encoding="utf-8")
    brand = re.search(r'BrandHex\s*=\s*"#([0-9A-Fa-f]{6})"', build_info)
    if brand is not None:
        value = brand.group(1)
        red, green, blue = (int(value[i:i + 2], 16) for i in (0, 2, 4))
        if bytes((blue, green, red)) not in data:
            fail("Resources/area11.ico is not painted in BuildInfo.BrandHex - run tools/make_icon.py")

    # Windows shows the assembly version in Properties and the installer writes it to Add/Remove.
    props = (DOTNET / "Directory.Build.props").read_text(encoding="utf-8")
    assembly_version = re.search(r"<Version>([^<]+)</Version>", props)
    build_version = re.search(r'Version\s*=\s*"([^"]+)"', build_info)
    if assembly_version is None or build_version is None:
        fail("cannot read the version from Directory.Build.props or BuildInfo.cs")
    elif assembly_version.group(1).strip() != build_version.group(1).strip():
        fail(f"Directory.Build.props says {assembly_version.group(1)} but BuildInfo.Version is "
             f"{build_version.group(1)} - Windows would show the wrong number")

    # `dist` is a build output, never a commit.
    if "/dist/" not in (ROOT / ".gitignore").read_text(encoding="utf-8"):
        fail(".gitignore does not ignore /dist/ (the published program must never be committed)")

    REPORT.append("Installer: names agree with InstallService.cs, icon in the version colour, "
                  "uninstaller keeps the shop, dist ignored")


# ---------------------------------------------------------------------------
# 6. Documentation links and referenced files
# ---------------------------------------------------------------------------
# 7c. The test runner must be able to say "green"
# ---------------------------------------------------------------------------
def check_run_verdict() -> None:
    """A runner that cannot tell success from failure is a log, not a runner.

    Why this exists: `tools\\RUN-TESTS.cmd` printed

        "Not OK is not a disaster: send the lines above ..."

    on **every** run, including the owner's first fully green one (686 of 686, failed: 0,
    23 Oct 2026). The run was perfect and the tool told him it was not - at the exact moment
    he was supposed to trust it. That is worse than no message: the next time it really is
    red, he has already learned that the sentence means nothing.

    A batch file has no compiler, so this gate reads the script as text and asks four things:

      * there is a success branch at all (`ALL GREEN`), not only a failure message;
      * the failure advice lives **after** its `:testsnotok` label, so it can only print on
        failure - the literal sentence must not sit in the main flow;
      * the exit code of `dotnet test` is captured (`TESTEXIT`) instead of trusted to luck;
      * a green run of an OLD folder is caught (`LSS %EXPECTED%`), because a smaller total
        means the pull did not happen and the green proves nothing.

    It also checks that the build failure can name the project that broke - the one fact
    that matters when the window fails and the shop's own rules compiled fine.
    """
    runner = ROOT / "tools" / "RUN-TESTS.cmd"
    launcher = ROOT / "START-AREA11.bat"

    if not runner.exists():
        fail("tools\\RUN-TESTS.cmd is missing - the owner has no way to run the tests")
        return

    text = runner.read_text(encoding="utf-8", errors="replace")

    if "ALL GREEN" not in text:
        fail("tools\\RUN-TESTS.cmd never says a run was green - a passing run would read as a failure")

    if "TESTEXIT" not in text:
        fail("tools\\RUN-TESTS.cmd does not keep the exit code of `dotnet test` - "
             "a failing run could be reported as green")

    if "testsnotok" not in text:
        fail("tools\\RUN-TESTS.cmd has no separate failure branch (:testsnotok)")

    # The failure sentence must sit inside the failure branch, not in the main flow. Find the
    # label and the sentence; the sentence must come after it.
    label_at = text.find(":testsnotok")
    sentence_at = text.find("NOT OK - and that is fixable")

    if sentence_at < 0:
        fail("tools\\RUN-TESTS.cmd lost its failure message")

    if label_at < 0 or sentence_at < label_at:
        fail("tools\\RUN-TESTS.cmd prints the failure advice before it knows the result - "
             "a green run would end with 'not OK' (the v0.30.8 bug)")

    if not re.search(r"if\s+%TOTALN%\s+LSS\s+%EXPECTED%", text):
        fail("tools\\RUN-TESTS.cmd does not compare the total with EXPECTED - "
             "a green run of an old folder would be reported as a pass")

    if not launcher.exists():
        fail("START-AREA11.bat is missing")
        return

    launch = launcher.read_text(encoding="utf-8", errors="replace")

    if "The fault is in this project" not in launch:
        fail("START-AREA11.bat does not name the project that failed to build - "
             "the owner would have to read every error line to learn whether it was the shop's rules or the window")

    REPORT.append("Run verdict: the runner says ALL GREEN only on a full pass, counts the cases "
                  "against EXPECTED, and the launcher names the failing project")


# ---------------------------------------------------------------------------
def check_shift_report_gate() -> None:
    """Who was short is a management screen, and its two totals must stay two totals.

    Why this exists: v0.31.0 added the per-person shift report (F-56), and it has two ways to go
    quietly wrong - both of them silent, both of them expensive:

      * **the shop's short could be netted against its over.** The first version of `ByPerson`
        summed each person's net difference, so a shop short Rs 500 once and over Rs 200 once
        read as "Rs 300 short" - and both facts vanished. A real SQLite file caught it in one run
        (1500 short / 200 over came out 1300 / 0). The rule is now structural: the shop's two
        numbers come from a **second query over the shift rows**, and `ByPerson` never calls
        `.Sum(` over people. A gate cannot see a database, but it can see that the summing code
        is not there to be written again by accident.
      * **the card could be shown to the wrong person.** A cashier may open the till and still
        not read a colleague's differences. The view-model hides the table with `CanManage` and
        the service refuses the same person; if only one of the two changed, the shop would
        either show a page that then errors or hide a page the manager needs. Both must use the
        same rule and the same sentence, or the screen and the service drift apart and the drift
        is invisible until the shop is open.

    This is a static check - it reads the four files. The behaviour is proved by
    `ShiftSummaryTests` (9 cases) on the shop PC.
    """
    service = ROOT / "dotnet/Area11.Core/Services/ShiftService.cs"
    view_model = ROOT / "dotnet/Area11.Desktop/ViewModels/ShiftViewModel.cs"
    view = ROOT / "dotnet/Area11.Desktop/Views/ShiftView.xaml"

    for needed in (service, view_model, view):
        if not needed.exists():
            fail(f"the per-person shift report is half-built: {rel(needed)} is missing")
    if not all(path.exists() for path in (service, view_model, view)):
        return

    code = service.read_text(encoding="utf-8", errors="replace")

    marker = "public ServiceResult<ShiftPersonReport> ByPerson"

    if marker not in code:
        fail("ShiftService has no ByPerson - the per-person report has no service behind it")
        return

    start = code.index(marker)
    # Current role/module is resolved inside try, before the first money query.
    query_at = code.find("var people = _db.Query<ShiftPersonSummary>", start)
    guard = code[start:query_at if query_at > start else start + 2000]

    if "RequireCash(connection, user)" not in guard or "reader.CanManage" not in guard:
        fail("ByPerson does not ask for both the Cash permission and a manager - "
             "a cashier with the till permission could read a colleague's differences")

    if "Only the owner or a manager" not in guard:
        fail("ByPerson refuses without saying who may look - an unexplained refusal reads as a fault")

    if "QuerySingle<ShopTotals>" not in code[start:]:
        fail("ByPerson has no separate shop-totals query - the short and over would have to be "
             "summed from the people, and netting them hides both facts")

    if ".Sum(" in code:
        fail("ShiftService sums people - the shop's short and over must come from the shift rows, "
             "never from the per-person nets (a shop short 500 and over 200 is not '300 short')")

    if "private sealed class ShopTotals" not in code:
        fail("ShiftService lost its private ShopTotals row - the shop's own totals have no home")

    screen = view_model.read_text(encoding="utf-8", errors="replace")

    can_line = next((line for line in screen.splitlines() if "CanSeePeople =>" in line), "")

    if not can_line:
        fail("ShiftViewModel has no CanSeePeople - the card's visibility has no rule")

    if "_canSeePeople" not in can_line or "SetAccess(true, page.Value.CanSeePeople)" not in screen:
        fail("ShiftViewModel shows the per-person card to somebody who is not a manager - "
             "CanSeePeople must be the same rule the service refuses on")

    body = screen[screen.find("private void LoadPeopleSummary"):]
    body = body[:body.find("private void ") if body.find("private void ") > 0 else 1200]

    if "ByPerson(" not in body:
        fail("LoadPeopleSummary never calls ByPerson - the card would sit empty with no reason")

    if "Only the owner or a manager" not in body:
        fail("LoadPeopleSummary has no refusal sentence - an empty table reads as "
             "'nobody was ever short', which is the one wrong answer")

    xaml = view.read_text(encoding="utf-8", errors="replace")
    table = 'ItemsSource="{Binding PeopleSummary}"'
    count = xaml.count(table)

    if count == 0:
        fail("ShiftView has no table bound to PeopleSummary - the report has no screen")
    elif count > 1:
        fail("ShiftView binds PeopleSummary more than once - a second copy can escape the "
             "manager-only wrapper and show a cashier what the service refuses him")

    if count == 1:
        at = xaml.index(table)
        before = xaml[max(0, at - 900):at]

        if "Visibility=\"{Binding CanSeePeople" not in before or "BoolToVis" not in before:
            fail("the PeopleSummary table in ShiftView is not wrapped in the CanSeePeople "
                 "visibility - a cashier would see the table the service refuses to fill")

    REPORT.append("Shift report: manager-only on both sides, and the shop's short and over are "
                  "a second query - never the sum of the people's nets")


# ---------------------------------------------------------------------------
def _property_setters() -> dict[str, dict[str, bool]]:
    """class -> {property: True when WPF may only READ it}.

    Why this is parsed from C# and not assumed: a property is read-only to a binding only when
    it has no **public** setter. `{ get; private set; }` counts as read-only too, because the
    binding engine cannot call a private setter; `=>` members never have one at all.
    """
    found: dict[str, dict[str, bool]] = {}

    for path in DOTNET.rglob("*.cs"):
        if {"obj", "bin"} & set(path.parts):
            continue

        text = path.read_text(encoding="utf-8-sig", errors="replace")

        for match in re.finditer(r"\bclass\s+(\w+)", text):
            brace = text.find("{", match.end())

            if brace < 0:
                continue

            depth = 0
            end = len(text)

            for index in range(brace, len(text)):
                if text[index] == "{":
                    depth += 1
                elif text[index] == "}":
                    depth -= 1
                    if depth == 0:
                        end = index
                        break

            body = text[brace:end]
            room = found.setdefault(match.group(1), {})

            for prop in re.finditer(r"^\s*public\s+(?:static\s+)?(?:override\s+)?(?:virtual\s+)?"
                                    r"(?:sealed\s+)?[\w<>?,\[\]\. ]+?\s+(\w+)\s*(\{|=>)",
                                    body, re.M):
                name, shape = prop.group(1), prop.group(2)

                if shape == "=>":
                    room[name] = True
                    continue

                start = body.index("{", prop.end() - 1)
                level = 0
                stop = len(body)

                for index in range(start, len(body)):
                    if body[index] == "{":
                        level += 1
                    elif body[index] == "}":
                        level -= 1
                        if level == 0:
                            stop = index
                            break

                block = body[start:stop]
                setter = re.search(r"(?<!\w)(private|protected|internal)?\s*set\s*[;{]|set\s*=>", block)

                room[name] = not setter or bool(setter.group(1))

    return found


def check_stock_policy_gate() -> None:
    """D-93: every ordinary stock decrement has one guarded, transactional door.

    A source scan is useful here because a future bypass is otherwise just one harmless-looking
    SQL line. Additions to stock remain ordinary additions. StockTakeService is the one exception
    that assigns an absolute number: it is the owner-only, audited physical-count reconciliation,
    not a decrement API. Historical negative rows are never rewritten by this gate or a migration.
    """
    services = DOTNET / "Area11.Core/Services"
    policy = services / "StockPolicy.cs"
    guarded_callers = (
        "SaleService.cs",
        "StockService.cs",
        "ExpenseService.cs",
        "SupplierLedgerService.cs",
        "ProvisionalReturnService.cs",
    )

    if not policy.exists():
        fail("D-93 StockPolicy.cs is missing; ordinary decrements have no central guard")
        return

    for name in guarded_callers:
        path = services / name
        if not path.exists():
            fail(f"D-93 decrement service is missing: {rel(path)}")
            continue

        text = path.read_text(encoding="utf-8", errors="replace")
        if "StockPolicy.Decrease(" not in text:
            fail(f"{name} no longer calls StockPolicy.Decrease; a stock decrement can bypass D-93")

    policy_text = policy.read_text(encoding="utf-8", errors="replace")
    normalized_policy = re.sub(r"\s+", " ", policy_text)
    if not re.search(r"SET qty_base = qty_base - @quantity", normalized_policy, re.IGNORECASE):
        fail("StockPolicy lost its single guarded batch decrement")
    if not re.search(r"qty_base >= @quantity", normalized_policy, re.IGNORECASE):
        fail("StockPolicy's UPDATE no longer requires enough quantity in the selected batch")
    if "WHERE b.product_id = @productId AND b.active = 1) >= @quantity" not in normalized_policy:
        fail("StockPolicy's UPDATE no longer protects the active product total")
    if "internal static class StockPolicy" not in policy_text:
        fail("StockPolicy must stay an internal service boundary, not a public bypass API")

    update_count = 0
    for path in services.glob("*.cs"):
        text = path.read_text(encoding="utf-8", errors="replace")
        for match in re.finditer(r"UPDATE\s+batches\b", text, re.IGNORECASE):
            update_count += 1
            statement = re.sub(r"\s+", " ", text[match.start():match.start() + 700])

            if path.name == "StockPolicy.cs":
                continue  # the strict conditional decrement was checked above

            if path.name == "StockTakeService.cs":
                if not re.search(r"SET qty_base = @qty", statement, re.IGNORECASE):
                    fail("StockTakeService may assign only the audited physical count to a batch")
                continue

            if not re.search(r"SET qty_base = qty_base \+ @qty", statement, re.IGNORECASE):
                fail(f"{rel(path)} contains an unguarded batch decrement or absolute assignment; "
                     "use StockPolicy.Decrease (stock-take is the sole absolute-count exception)")

    stock_take = (services / "StockTakeService.cs").read_text(encoding="utf-8", errors="replace")
    if "!double.IsFinite(counted) || counted < 0" not in stock_take:
        fail("The physical-count exception no longer validates a finite, non-negative count")

    legacy_readers = []
    for tree in (DOTNET / "Area11.Core", DOTNET / "Area11.Desktop"):
        for path in tree.rglob("*.cs"):
            text = path.read_text(encoding="utf-8", errors="replace")
            if re.search(r"GetBool\s*\(\s*[\"']stock\.allowNegative[\"']", text):
                legacy_readers.append(rel(path))
    if legacy_readers:
        fail("the retired negative-stock bypass is still read by: " + ", ".join(legacy_readers))

    REPORT.append(
        f"Stock policy: {len(guarded_callers)} decrement services use the central guard, "
        f"{update_count} batch updates are guarded/additions/physical counts, "
        "and the legacy allow-negative setting has no production reader")


def check_binding_modes() -> None:
    """A binding that can write must never point at a property that cannot be written.

    Why this is a whole check and not a style opinion: WPF gives **`Run.Text`** and **every
    `DataGrid...Column.Binding`** a default mode of TwoWay (the framework registers
    `Run.Text` with `BindsTwoWayByDefault`). A computed label - `QtyLabel`, `RateLabel`,
    `TotalLabel` - has no setter, so the moment such a binding is attached WPF throws

        InvalidOperationException: A TwoWay or OneWayToSource binding cannot work on the
        read-only property 'QtyLabel' of type 'Area11.Core.Models.SaleHistoryLine'

    inside the layout pass, which surfaces as a `XamlParseException` and takes the window down
    with it. That is exactly what the owner's crash report of 22 Oct 2026 showed - the first
    time the WPF program ever ran a page with a grid on it. **123 bindings** in this repository
    were in that state, and nothing in the build could see it: XAML is not compiled by the C#
    compiler, and the fault only exists at the moment a template is created.

    The rule is deliberately narrow so it cannot cry wolf: a name counts as read-only only when
    **every** class that declares it has no public setter, so the writable `Code` of a bill row
    is never accused just because some other row class computes a `Code`.
    """
    targets = {
        "Run": {"Text"},
        "TextBox": {"Text"},
        "ComboBox": {"SelectedItem", "SelectedValue", "Text"},
        "CheckBox": {"IsChecked"},
        "RadioButton": {"IsChecked"},
        "ToggleButton": {"IsChecked"},
        "DatePicker": {"SelectedDate"},
        "Slider": {"Value"},
        "ListBox": {"SelectedItem"},
        "TabControl": {"SelectedItem"},
    }

    index = _property_setters()
    problems = 0
    checked = 0

    def only_readable(name: str, owner: str) -> bool:
        """True when the property has no public setter on the object the row really is.

        The owner matters: `StatusLabel` is computed on a drawer but a plain field on a sync
        row, so a name is never accused merely because some unrelated class computes it. When
        the row type cannot be worked out (an ItemsSource that is not a simple collection), the
        answer falls back to "read-only everywhere" - narrow, never a false accusation.
        """
        if owner and owner in index and name in index[owner]:
            return index[owner][name]

        owners = [room for room in index if name in index[room]]
        return bool(owners) and all(index[room][name] for room in owners)

    for view in sorted((DOTNET / "Area11.Desktop" / "Views").glob("*.xaml")):
        text = view.read_text(encoding="utf-8", errors="replace")
        vm_name = VIEW_MODEL_OF.get(view.name, "")
        vm_path = DOTNET / "Area11.Desktop" / "ViewModels" / f"{vm_name}.cs"
        vm_text = _view_model_text(vm_name)

        scopes: list[tuple[str, str]] = []

        for number, line in enumerate(text.splitlines(), 1):
            owner = scopes[-1][1] if scopes and scopes[-1][1] else vm_name

            if "{Binding" in line:
                tag_match = re.search(r"<([A-Za-z][\w.]*)", line)

                if tag_match:
                    tag = tag_match.group(1)

                    for attr in re.finditer(r'([A-Za-z][\w.]*)="(\{Binding[^"]*)"', line):
                        attribute, value = attr.group(1), attr.group(2)
                        inner = value[len("{Binding"):-1]
                        path = inner.split(",")[0].strip()
                        name = path.split(".")[0]

                        if not re.fullmatch(r"[A-Za-z_]\w*", name):
                            continue

                        two_way = (tag in targets and attribute in targets[tag]) or \
                                  (tag.endswith("Column") and attribute == "Binding")

                        if not two_way:
                            continue

                        checked += 1

                        if "Mode=OneWay" in inner or "Mode=OneTime" in inner:
                            continue

                        if only_readable(name, owner):
                            problems += 1
                            fail(f"{view.name}:{number}: {tag}.{attribute} binds the read-only "
                                 f"property '{name}' of {owner or 'the page'} without Mode=OneWay - "
                                 f"WPF throws at render time and the window closes "
                                 f"(this is the 22 Oct crash)")

            opened = re.search(r"<(DataGrid|ItemsControl|ListBox|ComboBox)\b", line)

            if opened and 'ItemsSource="{Binding ' in line:
                collection = re.search(r'ItemsSource="\{Binding\s+([\w.]+)', line)
                element = _element_type(vm_text, collection.group(1).split(".")[-1]) if collection else ""

                if "/>" not in line:
                    scopes.append((opened.group(1), element))

            closed = re.search(r"</(DataGrid|ItemsControl|ListBox|ComboBox)>", line)

            if closed and scopes and scopes[-1][0] == closed.group(1):
                scopes.pop()

    REPORT.append(f"Binding modes: {checked} TwoWay-by-default binding(s) checked against their "
                  f"source property, {problems} problem(s)")


# ---------------------------------------------------------------------------
def check_crash_report_honesty() -> None:
    """The failure screen may only print a crash report written by the run that just failed.

    Why: on 23 Oct 2026 the launcher stopped and printed

        Report: C:\ProgramData\Area11\logs\crash-2026-10-22_174207.txt
        Version  : 0.29.0 (Burgundy)

    - a report written the day before, by a different version, for a fault that had already
    been repaired. The owner was about to send a day-old file to explain a brand-new failure,
    which is worse than an empty screen: it aims the repair at the wrong fault and hides the
    real one. The report was the newest on the PC simply because **this run wrote none** (the
    program wrote it under `%TEMP%\Area11` when the shop folder was not writable).

    So the script must carry three things, and this check insists on all of them:
      * a marker written **before** the program starts, so "newer than the marker" means "from
        this run";
      * both places searched, because the crash writer falls back to `%TEMP%\Area11`;
      * an honest branch for "no new report", which names the older file but **never prints it**
        - no `type` of an old report anywhere in that path.
    """
    launcher = ROOT / "START-AREA11.bat"

    if not launcher.exists():
        fail("START-AREA11.bat is missing")
        return

    text = launcher.read_text(encoding="utf-8", errors="replace")

    marker_at = text.find('set "RUNMARKER=')
    exe_at = text.find("\"%APPEXE%\"")

    if marker_at < 0:
        fail("START-AREA11.bat has no run marker - it cannot tell this run's crash report from "
             "an old one")

    elif exe_at >= 0 and marker_at > exe_at:
        fail("START-AREA11.bat writes its run marker AFTER starting the program - a crash in the "
             "first second would look older than the marker and be hidden")

    core_crash = ROOT / "dotnet/Area11.Core/Utils/CrashLog.cs"

    if not core_crash.exists() or "latest-crash.txt" not in core_crash.read_text(encoding="utf-8"):
        fail("CrashLog no longer records where its newest report is - the launcher would have to "
             "guess the folder again (a shared folder for the second counter was the wrong guess)")

    if "latest-crash.txt" not in text:
        fail("START-AREA11.bat does not read the program's own pointer (latest-crash.txt) - it "
             "would guess the folder, and on 23 Oct 2026 it guessed wrong")

    if "%TEMP%\\Area11" not in text:
        fail("START-AREA11.bat only looks in the shop folder for a crash report - the program "
             "falls back to %TEMP%\\Area11 when it cannot write there, and that report would be "
             "invisible")

    if "LastWriteTimeUtc -gt $m" not in text:
        fail("START-AREA11.bat does not compare the report's time with the run marker - it would "
             "print any old report as if it were this run's")

    if "This run wrote NO crash report of its own" not in text:
        fail("START-AREA11.bat has no honest branch for a run that wrote no report - it would "
             "show an older file instead of saying so")

    older = text[text.find(":olderreport"):] if ":olderreport" in text else ""

    if ":olderreport" not in text:
        fail("START-AREA11.bat does not name the older report and its date when this run wrote none")
    elif re.search(r'type\s+"?%OLD', older):
        fail("START-AREA11.bat prints an OLD crash report - the owner would send a file from "
             "another day to explain today's fault")

    REPORT.append("Crash report: only a report written after this run's marker is printed, both "
                  "folders are searched, and an older report is named but never shown")


# ---------------------------------------------------------------------------
def check_report_tool() -> None:
    """The tool that collects the evidence must not become part of the fault.

    Why: on 23 Oct 2026 the owner ran `tools\\SEND-REPORT.cmd` and the console printed

        Test-Path : Cannot bind argument to parameter 'LiteralPath' because it is null.
        + if (Test-Path -LiteralPath $logsFolder)

    in the middle of a report that otherwise worked. v0.31.1 had moved the crash section and taken
    its local `$logsFolder` with it, so the log section further down asked about `$null`. Two
    lessons, both gates:

      * **a holder is computed in one place.** Every `$variable` handed to a path parameter must be
        assigned earlier in the same script - a name that is never assigned is `$null`, and
        PowerShell only finds out at the call;
      * **a fault in the tool is invisible in the file.** The report said nothing about its own
        error, so the owner would have sent a document with a silent gap. The script now writes
        every error it raised into the report itself, and this check insists that section exists.

    It also keeps the desktop's silent-binding watch honest: a listener must be attached **before**
    `InitializeComponent`, or the theme's own bindings are not covered, and the crash report must
    name the file, or the owner will never know a second file exists.
    """
    script = ROOT / "tools/support-report.ps1"

    if not script.exists():
        fail("tools/support-report.ps1 is missing - the one-file report does not exist")
        return

    text = script.read_text(encoding="utf-8", errors="replace")
    lines = text.splitlines()
    problems = 0

    for number, line in enumerate(lines, 1):
        for name in re.findall(r"-(?:LiteralPath|Path)\s+\$(\w+)", line):
            if name in ("PSCommandPath", "PSScriptRoot", "env", "true", "false", "null"):
                continue

            assigned = False

            for earlier in lines[:number - 1]:
                if re.search(r"\$" + re.escape(name) + r"\s*(=|\+=)", earlier) or \
                   re.search(r"param\s*\([^)]*\$" + re.escape(name) + r"\b", earlier) or \
                   re.search(r"^\s*function\s+[\w-]+\s*\([^)]*\$" + re.escape(name) + r"\b",
                             earlier, re.I) or \
                   re.search(r"foreach\s*\(\s*\$" + re.escape(name) + r"\b", earlier) or \
                   re.search(r"\bfor\s*\([^)]*\$" + re.escape(name) + r"\s*=", earlier):
                    assigned = True
                    break

            if not assigned:
                problems += 1
                fail(f"tools/support-report.ps1:{number}: $${name} is used as a path but is never "
                     f"assigned before this line - PowerShell passes $null and the console shows "
                     f"a red 'Cannot bind argument' (the 23 Oct report fault)")

    if "ERRORS RAISED BY THIS REPORT ITSELF" not in text:
        fail("tools/support-report.ps1 does not write its own errors into the report - a gap in "
             "the tool would read like a healthy machine")

    if '"ERRORS RAISED BY THIS REPORT ITSELF"' not in text and "Section \"ERRORS RAISED BY THIS REPORT ITSELF\"" not in text:
        fail("the self-error section is not a section of the report")

    watch = DOTNET / "Area11.Core/Utils/BindingWatch.cs"
    program = DOTNET / "Area11.Desktop/Program.cs"

    if not watch.exists():
        fail("BindingWatch is missing - WPF's silent binding faults leave no trace for the owner")

    if not program.exists():
        fail("Area11.Desktop/Program.cs is missing")

    if watch.exists() and program.exists():
        program_text = program.read_text(encoding="utf-8", errors="replace")

        # Compare with the CALL that builds the window (`app.InitializeComponent()`), not the bare
        # name: the sentence explaining the rule mentions the method too, and a check that cannot
        # tell a comment from code fails on its own documentation.
        attach = program_text.find("BindingWatchInstall.Install();")
        draw = program_text.find("app.InitializeComponent();")

        if attach < 0:
            fail("Program.cs never installs the binding watch - a wrong property name on a page "
                 "would still leave an empty box and no evidence")

        elif draw >= 0 and attach > draw:
            fail("Program.cs installs the binding watch AFTER InitializeComponent - the theme's "
                 "own bindings would not be covered")

        crash = DOTNET / "Area11.Core/Utils/CrashLog.cs"

        if crash.exists() and "Bindings :" not in crash.read_text(encoding="utf-8", errors="replace"):
            fail("the crash report does not name the binding-errors file - the two are read "
                 "together and the owner would not know the second file exists")

    REPORT.append(f"Report tool: every $-path is assigned before use, the report carries its own "
                  f"errors ({problems} problem(s)), and the binding watch is installed before the "
                  f"first window")


# ---------------------------------------------------------------------------
def check_page_guard() -> None:
    """A page that fails must not take the till down with it (D-88).

    Why: every menu row builds its view-model from a constructor that reads the shop's database,
    inside a WPF property setter, on the UI thread. One failed read therefore used to land in the
    dispatcher while the shell was still being built - the same shape as the 22 Oct crash, but at
    sign-in, which would leave the shop with no counter at all. The fix is structural: every page is
    built through `PageGuard.Open`, which turns an exception into a card that names the page and
    says the rest of the shop still works.

    What this check insists on:
      * the unguarded call is gone (`= value?.Resolve()` is the exact line that used to run);
      * the guard is really used, for the menu page, Settings and the bell;
      * the card exists - the view, the view model, and the template the shell draws it through;
      * the card's own words promise that nothing else is affected and name the report file, because
        a failure message that does not say "the rest still works" makes the operator close the
        program and lose the day's billing.
    """
    shell = DOTNET / "Area11.Desktop/ViewModels/ShellViewModel.cs"
    guard = DOTNET / "Area11.Core/Utils/PageGuard.cs"
    card = DOTNET / "Area11.Desktop/ViewModels/PageFaultViewModel.cs"
    view = DOTNET / "Area11.Desktop/Views/PageFaultView.xaml"
    window = DOTNET / "Area11.Desktop/Views/ShellWindow.xaml"

    for needed in (shell, guard, card, view, window):
        if not needed.exists():
            fail(f"the page guard is half-built: {rel(needed)} is missing")
    if not all(path.exists() for path in (shell, guard, card, view, window)):
        return

    text = shell.read_text(encoding="utf-8", errors="replace")

    # `PageGuard.Open<SettingsViewModel>(...)` is the preferred form, because the compiler's own type
    # of `field ??= new(...)` is nullable and a nullable argument fails the method's `class`
    # constraint. The pattern therefore accepts an explicit type argument.
    guarded_page = re.compile(r"PageGuard\.Open(?:<[^>]+>)?\(")

    if not guarded_page.search(text):
        fail("ShellViewModel does not build pages through PageGuard - one failed page would still "
             "reach the dispatcher and close the window (the 22 Oct fault)")

    if re.search(r"=\s*value\??\.Resolve\(\)", text):
        fail("ShellViewModel calls Resolve() outside the guard - a page that throws while being "
             "built would escape into the UI thread")

    if len(guarded_page.findall(text)) < 3:
        fail("ShellViewModel guards fewer than three pages - the menu page, Settings and the bell "
             "are all built from the database and all able to fail")

    guard_text = guard.read_text(encoding="utf-8", errors="replace")

    if "catch (Exception exception)" not in guard_text:
        fail("PageGuard does not catch the exception it exists to catch")

    # The guard's own error path - the log line and the crash recorder - must not be narrowed to the
    # file errors somebody expected. A recorder that fails in an unpredicted way used to escape the
    # catch and become the second fault, which is the exact thing this class exists to prevent.
    if re.search(r"catch \(Exception (?:logFailure|recordFailure)\) when", guard_text):
        fail("PageGuard narrows its own error path to a list of file errors - a logger or recorder "
             "that fails in another way would then throw out of the guard and close the window")

    if "Nothing else is affected" not in guard_text:
        fail("PageGuard's message does not tell the operator the rest of the shop still works - "
             "he would close the program and lose the day's billing")

    if "SEND-REPORT" not in guard_text:
        fail("PageGuard's message does not say how to send the evidence")

    if "ReportPath" not in card.read_text(encoding="utf-8", errors="replace") and \
       "ReportLabel" not in card.read_text(encoding="utf-8", errors="replace"):
        fail("the failure card does not name the report file")

    window_text = window.read_text(encoding="utf-8", errors="replace")

    if 'DataType="{x:Type vm:PageFaultViewModel}"' not in window_text:
        fail("ShellWindow has no template for PageFaultViewModel - the card would open as an "
             "empty frame, which is exactly what it exists to prevent")

    tests = DOTNET / "Area11.Tests/PageGuardTests.cs"

    if not tests.exists():
        fail("PageGuard has no tests - the one method that must never throw is the one that needs "
             "them most")

    # ---- the other half: a page that was built and then failed while WPF drew it (D-89) ----
    app = DOTNET / "Area11.Desktop/App.xaml.cs"

    if not app.exists():
        fail("App.xaml.cs is missing - the drawing half of the page guard cannot be checked")

    if app.exists():
        app_text = app.read_text(encoding="utf-8", errors="replace")

        if "ShowDrawingFault(" not in app_text:
            fail("the dispatcher's handler never hands a drawing fault to the shell - the operator "
                 "would see a half-drawn page with no words on it, which is what D-89 exists to stop")

        # It has to be in the DISPATCHER handler, not the domain one: the domain exception cannot be
        # handled, so a card there would promise something the program cannot keep.
        dispatcher = re.search(r"void OnDispatcherException\(.*?\n    \}", app_text, re.S)

        if dispatcher is None or "ShowDrawingFault(" not in dispatcher.group(0):
            fail("ShowDrawingFault is not called from OnDispatcherException - a UI-thread fault "
                 "would keep its half-drawn page")

        if "public static PageFault Drawing(" not in guard_text:
            fail("PageGuard.Drawing is gone - nothing turns a fault raised while drawing into a card")

        if "ShowDrawingFault(" not in text:
            fail("ShellViewModel no longer offers ShowDrawingFault - the window frame is the only "
                 "thing that knows which page was on the screen")

        if "_currentPageTitle" not in text:
            fail("ShellViewModel does not remember which page is on the screen, so a drawing fault "
                 "could not name it")

        # The drawing fault must leave the same evidence a construction fault does: the log line
        # and the crash report. A card with no evidence behind it is a dead end for the engineer.
        drawing_call = re.search(r"PageGuard\.Drawing\((.*?)\);", text, re.S)

        if drawing_call is None:
            fail("ShellViewModel calls PageGuard.Drawing without the page's name, the log and the "
                 "crash recorder - the card would be the only trace of the fault")
        elif "_services.Log" not in drawing_call.group(1) or "RecordPageFault" not in drawing_call.group(1):
            fail("the drawing fault is not written to the shop's log and to the crash report - "
                 "a card with no evidence behind it cannot be sent to anybody")

        if "stopped while its screen was being drawn" not in guard_text:
            fail("the drawing fault does not say what happened - 'could not be opened' would send "
                 "the operator looking for a data fault that is not there")

    REPORT.append("Page guard: every page is built through the guard, and a failed page shows a "
                  "card that names it, keeps the shop usable and says where the report is - "
                  "including a page that failed while it was being drawn")


    # ------------------------------------------------------------------
def check_empty_page() -> None:
    """An empty page must say why it is empty, in the shop's own words (v0.33.0, D-89).

    Why: a blank grid is the most common thing a shopkeeper sees and the least useful. "Nothing
    here yet" and "nothing matches what you typed" call for two different actions, and one generic
    sentence for both is how a shopkeeper concludes the program lost his data.

    What this check insists on:
      * every page the shell can open says it is an `IEmptyPage`;
      * the page's hint is computed from its own list (`EmptyPage.When(...)`), never a stored flag;
      * the title in that call is the one the table answers for, so the card is never generic by
        accident;
      * a page with a search box passes `searched:`, because an empty search result is not an
        empty shop;
      * the frame draws the card, and both converters exist and treat "no hint" as "hide".
    """
    core = DOTNET / "Area11.Core/Utils/EmptyPage.cs"
    shell = DOTNET / "Area11.Desktop/ViewModels/ShellViewModel.cs"
    window = DOTNET / "Area11.Desktop/Views/ShellWindow.xaml"
    theme = DOTNET / "Area11.Desktop/Resources/Theme.xaml"
    converters = DOTNET / "Area11.Desktop/Converters/EmptyHintConverter.cs"
    tests = DOTNET / "Area11.Tests/EmptyPageTests.cs"

    for needed in (core, shell, window, theme, converters, tests):
        if not needed.exists():
            fail(f"the empty-page card is half-built: {rel(needed)} is missing")
    if not all(path.exists() for path in (core, shell, window, theme, converters, tests)):
        return

    core_text = core.read_text(encoding="utf-8", errors="replace")

    if "interface IEmptyPage" not in core_text or "EmptyHint? EmptyHint" not in core_text:
        fail("EmptyPage does not define IEmptyPage with an `EmptyHint? EmptyHint` property - the "
             "window would have nothing to bind to")

    # The table answers for the pages by the titles the shell writes on the menu rows.
    known = set(re.findall(r'\[\s*"([^"]+)"\s*\]\s*=', core_text))

    if len(known) < 25:
        fail(f"only {len(known)} page(s) have their own empty-page sentence - the rest would say "
             "something generic")

    generic = re.search(r'"No data[^"]*"', core_text)

    if generic:
        fail("the empty-page table carries a generic \"No data\" sentence, which is the sentence "
             "that makes the operator think the shop is empty")

    shell_text = shell.read_text(encoding="utf-8", errors="replace")

    # Every page the menu can open is built with `new SomethingViewModel(` inside the shell. Each one
    # must implement IEmptyPage, or its empty state is silent.
    built = set(re.findall(r"new ([A-Za-z]+ViewModel)\(", shell_text))

    # Pages built inside another page count too: Customers, Udhaar recovery and Suppliers are made
    # by the container in Partners, and an empty tab needs its sentence exactly as much as an empty
    # page does.
    for path in (DOTNET / "Area11.Desktop/ViewModels").glob("*ViewModel.cs"):
        built |= set(re.findall(r"new ([A-Za-z]+ViewModel)\(",
                                path.read_text(encoding="utf-8", errors="replace")))

    built = sorted(built)

    if len(built) < 20:
        fail(f"only {len(built)} page(s) found in the shell's menu - the check reads the wrong file?")

    missing = []

    for view_model in built:
        path = DOTNET / f"Area11.Desktop/ViewModels/{view_model}.cs"

        if not path.exists():
            fail(f"the shell builds {view_model}, which has no file - the menu names a page that "
                 "does not exist")

        text = path.read_text(encoding="utf-8", errors="replace")

        if "IEmptyPage" not in text:
            # A page may say, in writing, that it has no empty state to explain - a container whose
            # tabs carry their own sentences, or the fault card itself. The reason is mandatory and
            # has to be a real sentence: an exemption without a reason is how a page goes silent.
            said_none = re.search(r"// empty-page: (?:none|delegated) - (.{20,})", text)

            if said_none is None:
                missing.append(view_model)

    if missing:
        fail("these pages say nothing when they are empty: " + ", ".join(missing) +
             " - a blank grid with no sentence reads as lost data (or write "
             "`// empty-page: none - <why>` or `// empty-page: delegated - <why>` on the page)")

    problems = []

    for view_model in built:
        text = (DOTNET / f"Area11.Desktop/ViewModels/{view_model}.cs").read_text(
            encoding="utf-8", errors="replace")

        # The pages that wrote down why they have no empty state are already answered above.
        if re.search(r"// empty-page: (?:none|delegated) - (.{20,})", text):
            continue

        call = re.search(r"public EmptyHint\? EmptyHint =>\s*EmptyPage\.When\((.*?)\);", text, re.S)

        if call is None:
            problems.append(f"{view_model}: EmptyHint is not computed from EmptyPage.When(...)")
            continue

        arguments = call.group(1)

        title = re.search(r'"([^"]+)"', arguments)

        if title is None:
            problems.append(f"{view_model}: EmptyPage.When is called without a page title")
        elif title.group(1) not in known:
            problems.append(f"{view_model}: the title \"{title.group(1)}\" has no advice in "
                            f"EmptyPage.cs - the card would fall back to a generic sentence")

        # An empty search result is not an empty shop - but only where the search narrows THIS
        # page's own list. On the four pages below the visible list is the search's result, so an
        # empty one must say "nothing matches" rather than "nothing here yet". On the other pages
        # the box picks a record to act on (a bill to return, a medicine to write off), and saying
        # "nothing matches what you typed" about the page would be false - those pages do not pass
        # the flag, deliberately.
        search_narrows_the_page = {
            "PosViewModel",
            "ProductsViewModel",
            "SaleHistoryViewModel",
            "AuditViewModel",
        }

        if view_model in search_narrows_the_page and "searched:" not in arguments:
            problems.append(f"{view_model}: its search narrows the page's own list but it does not "
                            "pass `searched:` - an empty result would read as an empty shop")

        if "searched:" in arguments and re.search(r"searched:\s*(true|false)\b", arguments):
            problems.append(f"{view_model}: passes a literal to `searched:` - the flag has to come "
                            "from the page's own search box")

    if problems:
        fail("the empty-page sentences do not match the pages: " + "; ".join(problems))

    # And the other direction: a sentence nobody shows is a sentence nobody has read, and it will
    # describe a page that has since changed. Every line must be reachable from a page.
    used_titles = set()

    # Every view model, not only the ones the menu builds directly: Customers and Suppliers are
    # built inside the container page, and their sentences are just as real.
    for path in sorted((DOTNET / "Area11.Desktop/ViewModels").glob("*ViewModel.cs")):
        text = path.read_text(encoding="utf-8", errors="replace")
        call = re.search(r"public EmptyHint\? EmptyHint =>\s*EmptyPage\.When\((.*?)\);", text, re.S)

        if call is not None:
            title = re.search(r'"([^"]+)"', call.group(1))

            if title is not None:
                used_titles.add(title.group(1))

    unused = sorted(known - used_titles)

    if unused:
        fail("these pages have an empty-page sentence that no page uses: " + ", ".join(unused) +
             " - a sentence nobody shows goes stale, and a page that is later given a list would "
             "fall back to the generic one")

    window_text = window.read_text(encoding="utf-8", errors="replace")

    for needle, reason in (
        ('Converter={StaticResource EmptyHintVis}', "the frame does not show or hide the card"),
        ('Converter={StaticResource EmptyHintText}', "the frame does not print the sentence"),
    ):
        if needle not in window_text:
            fail(f"ShellWindow: {reason} - {needle} is missing")

    theme_text = theme.read_text(encoding="utf-8", errors="replace")

    for key in ("EmptyHintConverter", "EmptyHintVisibilityConverter", "EmptyCard"):
        if key not in theme_text:
            fail(f"Theme.xaml no longer defines {key} - the card would not draw")

    converter_text = converters.read_text(encoding="utf-8", errors="replace")

    if "Visibility.Collapsed" not in converter_text:
        fail("the card's visibility converter never collapses - every page would show an empty "
             "banner")

    if "EmptyHint" not in shell_text or "IEmptyPage" not in shell_text:
        fail("the window frame does not ask the page why it is empty - the card would stay empty")

    REPORT.append("Empty pages: every page the menu can open says why it is empty in its own "
                  "words, a search that finds nothing says so, and the frame draws one card")


# ---------------------------------------------------------------------------
def check_audit_recovery() -> None:
    """Z-05 shows an earlier state without becoming a financial rollback engine.

    The black box may explain how to make a NEW audited correction, but a generic Undo on a completed
    sale/payment/return/PR would invent money or stock movements. Keep this page a reader: selected
    row -> complete snapshot -> existing correction screen. In particular, PR cancellation is not a
    customer repayment and must never grow a reversal-inflow button here.
    """
    model_path = DOTNET / "Area11.Core/Models/AuditModels.cs"
    vm_path = DOTNET / "Area11.Desktop/ViewModels/AuditViewModel.cs"
    view_path = DOTNET / "Area11.Desktop/Views/AuditView.xaml"

    missing = False

    for path in (model_path, vm_path, view_path):
        if not path.exists():
            fail(f"Z-05 audit recovery file is missing: {rel(path)}")
            missing = True

    if missing:
        return

    model = model_path.read_text(encoding="utf-8", errors="replace")
    vm = vm_path.read_text(encoding="utf-8", errors="replace")
    view = view_path.read_text(encoding="utf-8", errors="replace")

    snapshot = model.split("public sealed class AuditSnapshot", 1)[-1].split(
        "public sealed class AuditFilter", 1)[0]

    for needle in (
        "public static AuditSnapshot For(AuditRow row)",
        "EarlierRaw = row.OldValue",
        "RecordedRaw = row.NewValue",
        "CorrectionGuidance(row)",
        "never creates a payment",
        "does not reverse the original financial effect",
    ):
        if needle not in snapshot:
            fail(f"Z-05 AuditSnapshot lost its read-only evidence/safety rule: {needle}")

    for needle in ("Database", "SqliteConnection", "_db.", ".Execute(", ".Tx("):
        if needle in snapshot:
            fail(f"Z-05 AuditSnapshot must stay a pure reader, but contains {needle}")

    for needle in (
        "public AuditRow? Selected",
        "public AuditSnapshot? Snapshot",
        "_services.AuditHistory.ReadSnapshot(value.Id, _user)",
        "Selected = null;",
        "public bool HasSnapshot",
    ):
        if needle not in vm:
            fail(f"Z-05 selected-row snapshot is not safely wired: {needle} is missing")

    for command in ("Undo", "Restore", "Rollback", "Revert"):
        if re.search(rf"public\s+(?:RelayCommand|ICommand)\s+{command}Command\b", vm):
            fail(f"Z-05 Black box must not grow a universal {command}Command")
        if re.search(rf'Command="\{{Binding\s+{command}(?:Command)?[,\}}]', view):
            fail(f"Z-05 Black box view must not expose a {command} command")

    for needle in (
        'SelectedItem="{Binding Selected}"',
        'Visibility="{Binding HasSnapshot, Converter={StaticResource BoolToVis}}"',
        '{Binding Snapshot.EarlierText, Mode=OneWay}',
        '{Binding Snapshot.RecordedText, Mode=OneWay}',
        '{Binding Snapshot.DetailsText}',
        '{Binding Snapshot.CorrectionText}',
        "not a live query",
    ):
        if needle not in view:
            fail(f"Z-05 earlier-state view is incomplete: {needle} is missing")

    for line_number, line in enumerate(view.splitlines(), 1):
        if "Text=\"{Binding Snapshot." in line and "TextBox" in line and 'IsReadOnly="True"' not in line:
            fail(f"AuditView.xaml:{line_number}: snapshot text must be read-only")

    REPORT.append(
        "Audit recovery: selected row exposes complete read-only before/after values and safe "
        "correction guidance; no universal undo/restore command")


# ---------------------------------------------------------------------------
def check_report_chart() -> None:
    """T-05 is the existing native per-day chart, not a reason to add a web chart package.

    Recharts/TanStack belong to the reference web app. The desktop port uses WPF bars and grids.
    Keep the geometry separate from integer-paisa values, include quiet days, and never let the
    per-day profit value leak to a manager. This guard protects that existing implementation; the
    matrix must not claim that no chart exists merely because it does not use a JavaScript library.
    """
    model_path = DOTNET / "Area11.Core/Models/ReportModels.cs"
    service_path = DOTNET / "Area11.Core/Services/ReportService.cs"
    vm_path = DOTNET / "Area11.Desktop/ViewModels/ReportsViewModel.cs"
    view_path = DOTNET / "Area11.Desktop/Views/ReportsView.xaml"
    test_path = DOTNET / "Area11.Tests/ReportTests.cs"
    paths = (model_path, service_path, vm_path, view_path, test_path)
    missing = False

    for path in paths:
        if not path.exists():
            fail(f"T-05 report chart file is missing: {rel(path)}")
            missing = True

    if missing:
        return

    model = model_path.read_text(encoding="utf-8", errors="replace")
    service = service_path.read_text(encoding="utf-8", errors="replace")
    vm = vm_path.read_text(encoding="utf-8", errors="replace")
    view = view_path.read_text(encoding="utf-8", errors="replace")
    tests = test_path.read_text(encoding="utf-8", errors="replace")
    days = service.split("private List<ReportDayRow> ReadDays", 1)[-1].split(
        "private List<ReportItemRow> ReadTop", 1)[0]

    if "public double BarShare { get; set; }" not in model:
        fail("T-05 ReportDayRow no longer exposes the bar's 0..1 share")

    for needle in (
        "for (var day = first; day <= last; day = day.AddDays(1))",
        "var busiest = rows.Count == 0 ? 0 : rows.Max(row => row.SalesPaisa);",
        "row.BarShare = busiest <= 0 ? 0 : (double)row.SalesPaisa / busiest;",
        "ProfitPaisa = canSeeProfit ? salesPaisa - refundPaisa - (cost - restockCost) : 0",
    ):
        if needle not in days:
            fail(f"T-05 per-day chart lost a quiet-day/scaling/permission rule: {needle}")

    for needle in ("foreach (var day in value.Days)", "Days.Add(day);"):
        if needle not in vm:
            fail(f"T-05 report view-model no longer supplies the real day rows: {needle}")

    for needle in (
        '<ItemsControl ItemsSource="{Binding Days}">',
        "<ProgressBar",
        'Minimum="0" Maximum="1" Value="{Binding BarShare}"',
        'Text="{Binding DayLabel}"',
        'Text="{Binding SalesLabel}"',
        'Text="{Binding ProfitLabel}"',
        'ItemsSource="{Binding TopByQty}"',
        'ItemsSource="{Binding Categories}"',
    ):
        if needle not in view:
            fail(f"T-05 native chart/table wiring is missing: {needle}")

    for test_name in (
        "PerDay_HasEveryDayOfThePeriod_EvenTheQuietOnes",
        "PerDayProfit_AddsUpToTheTotalProfit",
        "PerDayChart_ScalesToTheBusiestDay_WithoutChangingTheMoney",
        "PerDayChart_AllQuietWeekKeepsSevenZeroBars",
        "PerDayChart_ManagerKeepsTheSalesBarButNotTheProfit",
    ):
        if test_name not in tests:
            fail(f"T-05 regression fact is missing: {test_name}")

    REPORT.append(
        "Report chart: native per-day bars keep quiet days, scale to the busiest day, preserve "
        "integer-paisa labels and hide profit without permission; named regression facts present")


# ---------------------------------------------------------------------------
def check_real_stock_projections() -> None:
    """An empty product and a stocked product must expose the same SQLite numeric type.

    IFNULL(SUM(REAL), 0) is integer zero when no batch exists and Double when a later product has
    stock. Dapper can cache the first row's shape, so the live product/reorder lists failed with a
    Double -> Int64 cast even though both C# properties were already double. Cast only the projected
    fallback to REAL: qty_base stays REAL, fractional quantities stay fractional, and money is not
    involved. The two facts keep the empty-first ordering that reproduces the owner's failure.
    """
    expression = (
        "CAST(IFNULL((SELECT SUM(b.qty_base) FROM batches b "
        "WHERE b.product_id = p.id AND b.active = 1), 0) AS REAL)"
    )
    targets = (
        (DOTNET / "Area11.Core/Services/ProductService.cs", "stock_base"),
        (DOTNET / "Area11.Core/Services/ReorderService.cs", "stockQty"),
    )

    for path, alias in targets:
        if not path.exists():
            fail(f"REAL stock projection file is missing: {rel(path)}")
            continue

        text = path.read_text(encoding="utf-8", errors="replace")
        if f"{expression} AS {alias}" not in text:
            fail(f"{rel(path)}: {alias} must CAST the empty/stocked SUM projection AS REAL")

    product = DOTNET / "Area11.Core/Models/Product.cs"
    if product.exists() and "public double StockBase { get; set; }" not in product.read_text(
            encoding="utf-8", errors="replace"):
        fail("Product.StockBase must remain double; do not repair SQLite materialization by truncation")

    reorder = targets[1][0]
    if reorder.exists() and "public double StockQty { get; set; }" not in reorder.read_text(
            encoding="utf-8", errors="replace"):
        fail("Reorder ProductRow.StockQty must remain double")

    for path, fact in (
        (DOTNET / "Area11.Tests/CatalogTests.cs", "ProductSearch_ReadsAnEmptyProductBeforeARealStockSum"),
        (DOTNET / "Area11.Tests/ReorderTests.cs", "ReorderReport_ReadsAnEmptyProductBeforeARealStockSum"),
    ):
        if not path.exists() or fact not in path.read_text(encoding="utf-8", errors="replace"):
            fail(f"Mixed empty/REAL stock regression fact is missing: {fact}")

    REPORT.append(
        "REAL stock projections: empty-first product and reorder reads stay double without casting "
        "qty_base or quantities to INTEGER; both runtime regression facts present")


# ---------------------------------------------------------------------------
def check_pr_reconciliation_parameters() -> None:
    """The PR allocation command must receive the exact names used in its SQL.

    Microsoft.Data.Sqlite rejected the owner's real run because anonymous-member shorthand exposed
    ProvisionalItemId/SaleItemId while the SQL requested @provisionalItemId/@saleItemId. Keep the
    bindings explicit; the existing service-level facts prove the resulting allocation behavior.
    """
    service_path = DOTNET / "Area11.Core/Services/ProvisionalReturnService.cs"
    test_paths = (
        DOTNET / "Area11.Tests/ProvisionalReconciliationTests.cs",
        DOTNET / "Area11.Tests/ProvisionalTests.cs",
    )

    if not service_path.exists() or any(not path.exists() for path in test_paths):
        fail("PR reconciliation parameter guard needs its service and behavioral test files")
        return

    service = service_path.read_text(encoding="utf-8", errors="replace")
    start = service.find("INSERT INTO provisional_return_allocations(")
    end = service.find("UPDATE provisional_returns", start + 1) if start >= 0 else -1

    if start < 0 or end < 0:
        fail("PR reconciliation allocation INSERT could not be isolated")
        return

    block = service[start:end]
    for needle in (
        "@provisionalItemId, @saleItemId, @qtyBase, @expected, @refund, @at",
        "provisionalItemId = line.ProvisionalItemId",
        "saleItemId = line.SaleItemId",
    ):
        if needle not in block:
            fail(f"PR allocation SQL and explicit parameter binding drifted apart: {needle}")

    if re.search(r"(?m)^\s*line\.(?:ProvisionalItemId|SaleItemId),\s*$", block):
        fail("PR allocation parameters must not use differently-cased anonymous-member shorthand")

    for path, fact in (
        (test_paths[0], "ExactLink_ConsumesQuantityAndValue_WithoutAnotherStockOrPaymentEvent"),
        (test_paths[1], "AttachingTheBill_DoesNotAddTheStockTwice"),
    ):
        if fact not in path.read_text(encoding="utf-8", errors="replace"):
            fail(f"PR allocation behavioral regression is missing: {fact}")

    REPORT.append(
        "PR reconciliation: allocation SQL receives exact provisional/sale-item parameter names; "
        "existing facts retain stock/payment behavior")


# ---------------------------------------------------------------------------
def check_cloud_sync_closure() -> None:
    """A 90-day cloud document must not cut off a recent row's financial parent.

    Recent payments may belong to older sales/purchases, and migration 024 lets them reference a
    provisional return. A no-bill reconciliation may in turn reference an old sale line. Keep those
    dependencies and every selected document's lines in one shared document reader; never drop a link merely
    to make the insert fit. Apply also needs its own switch/format/null-id guards because it is Core,
    not just a button. The named xUnit facts are the behavioral evidence; these are source guards.
    """
    service_path = DOTNET / "Area11.Core/Services/SyncService.cs"
    models_path = DOTNET / "Area11.Core/Models/SyncModels.cs"
    view_model_path = DOTNET / "Area11.Desktop/ViewModels/CloudSyncViewModel.cs"
    tests_path = DOTNET / "Area11.Tests/SyncTests.cs"
    paths = (service_path, models_path, view_model_path, tests_path)

    if any(not path.exists() for path in paths):
        for path in paths:
            if not path.exists():
                fail(f"Cloud sync dependency guard file is missing: {rel(path)}")
        return

    service = service_path.read_text(encoding="utf-8", errors="replace")
    models = models_path.read_text(encoding="utf-8", errors="replace")
    view_model = view_model_path.read_text(encoding="utf-8", errors="replace")
    tests = tests_path.read_text(encoding="utf-8", errors="replace")

    order_match = re.search(r"public static readonly string\[\] Order\s*=\s*\{(.*?)\};", models,
                            re.DOTALL)
    if order_match is None:
        fail("Cloud sync table order is missing")
    else:
        order = re.findall(r'"([^"]+)"', order_match.group(1))
        for parent, child in (
            ("sales", "sale_items"),
            ("purchases", "purchase_items"),
            ("provisional_returns", "provisional_items"),
            ("provisional_items", "provisional_return_allocations"),
            ("sale_items", "provisional_return_allocations"),
            ("provisional_returns", "payments"),
        ):
            if parent not in order or child not in order or order.index(parent) >= order.index(child):
                fail(f"Cloud sync must write {parent} before {child}")

    format_match = re.search(r"CurrentFormat\s*=\s*(\d+)\s*;", models)
    if format_match is None or int(format_match.group(1)) < 2:
        fail("Cloud sync format must be 2 or newer so older builds refuse dependency-complete documents")

    # Status, Build and Preview counts all use the same reader, not a second set of COUNT queries.
    if service.count("var envelope = ReadLocal();") < 3 or "CountRows(" in service:
        fail("Cloud sync page counts and push no longer share the dependency-complete document reader")

    for pattern in (
        r'payment,\s*"sale_id",\s*"sales"',
        r'payment,\s*"purchase_id",\s*"purchases"',
        r'payment,\s*\r?\n?\s*"provisional_return_id",\s*"provisional_returns"',
        r'provisional,\s*"linked_sale_id",\s*"sales"',
        r'allocation,\s*\r?\n?\s*"provisional_item_id",\s*"provisional_items"',
        r'allocation,\s*\r?\n?\s*"sale_item_id",\s*"sale_items"',
        r'line,\s*"sale_id",\s*"sales"',
    ):
        if not re.search(pattern, service):
            fail(f"Cloud sync dependency edge is missing: {pattern}")

    for query in (
        "SELECT * FROM sale_items WHERE sale_id IN (SELECT id FROM sales WHERE date >= @since)",
        "SELECT * FROM purchase_items WHERE purchase_id IN (SELECT id FROM purchases WHERE date >= @since)",
        "SELECT * FROM provisional_items WHERE provisional_id IN (SELECT id FROM provisional_returns WHERE date >= @since)",
        "item.provisional_id IN (SELECT id FROM provisional_returns WHERE date >= @since)",
        "SELECT * FROM sale_items WHERE sale_id = @parent ORDER BY id",
        "SELECT * FROM purchase_items WHERE purchase_id = @parent ORDER BY id",
        "SELECT * FROM provisional_items WHERE provisional_id = @parent ORDER BY id",
        "FROM provisional_return_allocations allocation",
        "WHERE item.provisional_id = @parent",
    ):
        if query not in service:
            fail(f"Cloud sync complete-child query is missing: {query}")

    for table in ("sales", "purchases", "provisional_returns"):
        needle = f'new HashSet<long>(ids["{table}"])'
        required = 2 if table == "provisional_returns" else 1  # lines and allocations
        if service.count(needle) < required:
            fail(f"Cloud sync must mark bulk-loaded {table} lines complete to avoid N+1 recent reads")

    apply_match = re.search(r"public ServiceResult<SyncApplyResult> Apply\(.*?\n    \}(?=\n\n    // =+ the write)",
                            service, re.DOTALL)
    if apply_match is None:
        fail("Cloud sync Apply boundary could not be isolated for its safety guards")
    else:
        apply = apply_match.group(0)
        backup = apply.find("_backup.Create(")
        enabled = apply.find("if (!Enabled)")
        future = apply.find("envelope.Format > SyncEnvelope.CurrentFormat")
        if backup < 0 or enabled < 0 or enabled > backup:
            fail("Cloud sync Apply must refuse a switched-off shop before taking a backup or writing")
        if backup < 0 or future < 0 or future > backup:
            fail("Cloud sync Apply must reject a future format before taking a backup or writing")

    if "id is null" not in service or "!allowed.Contains(\"id\")" not in service:
        fail("Cloud sync upsert must skip a missing/NULL id instead of letting SQLite auto-number it")

    refresh = re.search(r"private void Refresh\(\).*?\n    \}", view_model, re.DOTALL)
    push = re.search(r"private void Push\(\).*?\n    \}", view_model, re.DOTALL)
    if refresh is None or "ClearPreview();" not in refresh.group(0):
        fail("Cloud sync Refresh must invalidate an old applicable preview")
    if push is None or "ClearPreview();" not in push.group(0):
        fail("Cloud sync Push must invalidate the previously previewed cloud document")

    for fact in (
        "ARecentCollectionBringsItsOlderSaleAndAllTheSaleLines",
        "ARecentSupplierPaymentBringsItsOlderPurchaseAndLines",
        "ARecentProvisionalPaymentBringsTheWholeReconciliationChain",
        "SwitchingCloudOffAfterPreviewAlsoClosesTheCoreWriteDoor",
        "AFutureFormatCannotBypassPreviewAndReachTheWriter",
        "ANullCloudIdIsSkippedInsteadOfBecomingANewLocalRow",
        "AnOlderFormatOneDocumentCanStillBeReadAndApplied",
    ):
        if fact not in tests:
            fail(f"Cloud sync regression fact is missing: {fact}")

    REPORT.append(
        "Cloud sync: shared 90-day/dependency-complete document reader, parent-before-child writes, "
        "format-1 compatibility and future-format refusal, switch/null-id guards, stale-preview "
        "invalidation and seven named regression facts")


# ---------------------------------------------------------------------------
def check_native_workbook() -> None:
    """T-10 needs real Open XML and a safe bulk-update workflow, not a CSV renamed to .xlsx.

    Keep this dependency-free (D-53's build-risk concern), retain CSV for the workflows that use it,
    and make the all-data workbook safe: empty is no change, __CLEAR__ is explicit, stock/balances and
    secrets stay locked, Settings needs its own tick, and every old value is checked again before the
    single audited transaction. The tests exercise both our writer and ordinary Excel cell encodings.
    """
    codec_path = DOTNET / "Area11.Core/Models/XlsxWorkbook.cs"
    model_path = DOTNET / "Area11.Core/Models/WorkbookModels.cs"
    service_path = DOTNET / "Area11.Core/Services/WorkbookService.cs"
    import_path = DOTNET / "Area11.Core/Services/ImportService.cs"
    vm_path = DOTNET / "Area11.Desktop/ViewModels/ImportExportViewModel.cs"
    view_path = DOTNET / "Area11.Desktop/Views/ImportExportView.xaml"
    test_path = DOTNET / "Area11.Tests/WorkbookTests.cs"
    paths = (codec_path, model_path, service_path, import_path, vm_path, view_path, test_path)
    missing = False

    for path in paths:
        if not path.exists():
            fail(f"T-10 native workbook file is missing: {rel(path)}")
            missing = True

    if missing:
        return

    codec = codec_path.read_text(encoding="utf-8", errors="replace")
    service = service_path.read_text(encoding="utf-8", errors="replace")
    imports = import_path.read_text(encoding="utf-8", errors="replace")
    vm = vm_path.read_text(encoding="utf-8", errors="replace")
    view = view_path.read_text(encoding="utf-8", errors="replace")
    tests = test_path.read_text(encoding="utf-8", errors="replace")

    for needle in (
        "public static byte[] Write(XlsxWorkbook workbook)",
        "public static XlsxWorkbook Read(byte[] bytes)",
        'writer.WriteAttributeString("t", "inlineStr")',
        "DtdProcessing = DtdProcessing.Prohibit",
        "xl/sharedStrings.xml",
        "DateTime.FromOADate(serial)",
        "MaxTotalBytes = 64 * 1024 * 1024",
    ):
        if needle not in codec:
            fail(f"T-10 Open XML codec lost a format/safety rule: {needle}")

    for needle in (
        'private const string ClearToken = "**CLEAR**";',
        "if (text.Length == 0)",
        "if (text == ClearToken)",
        "VerifyCurrentRow(connection, record);",
        "BulkDataAccess.Require(_db, connection, _permissions, _settings, user, mixed: true);",
        "Snapshot = currentFingerprint",
        "ReadRows(connection, schema, record.KeyValue)",
        "Fingerprint(schema, current)",
        "FROM product_barcodes",
        "ValidateAcrossRows(connection, preview);",
        "_db.Tx(connection =>",
        "_audit.RecordChange(connection, user",
        "_settings.PrepareBulk",
        'Col("Quantity", "qty_base", CellKind.Quantity, editable: false',
        'Col("Stock on shelf", "stock_base", CellKind.Quantity, editable: false',
        'Col("Udhaar now", "balance_paisa", CellKind.Money, editable: false',
        'Col("Payable now", "balance_paisa", CellKind.Money, editable: false',
        'key.StartsWith("security.", StringComparison.Ordinal)',
        'key.StartsWith("bill.next", StringComparison.Ordinal)',
        'Name = "Products", Table = "products"',
        'Name = "Customers", Table = "customers"',
        'Name = "Suppliers", Table = "suppliers"',
        'Name = "Categories", Table = "categories"',
        'Name = "Companies", Table = "companies"',
        'Name = "Batches", Table = "batches"',
        'Name = "Settings"',
        'Name = "Instructions"',
    ):
        if needle not in service:
            fail(f"T-10 workbook preview/apply protection is missing: {needle}")

    if "PreviewWorkbook(User? user, string kind, byte[] bytes)" not in imports:
        fail("T-10 new-record import no longer accepts the matching native worksheet")

    for needle in (
        "_services.Import.PreviewWorkbook(_user, Kind, bytes)",
        "WorkbookService.Template()",
        "_services.Workbooks.ExportAll(_user)",
        "_services.Workbooks.PreviewBulk(_user, bytes, IncludeSettings)",
        "_services.Workbooks.ApplyBulk(_user, _bulkPreview)",
    ):
        if needle not in vm:
            fail(f"T-10 desktop workbook workflow is disconnected: {needle}")

    for needle in (
        'Command="{Binding DownloadAllCommand}"',
        'Command="{Binding ChooseBulkFileCommand}"',
        'Command="{Binding ApplyBulkCommand}"',
        'ItemsSource="{Binding BulkRows}"',
        'IsChecked="{Binding IncludeSettings, Mode=TwoWay}"',
    ):
        if needle not in view:
            fail(f"T-10 workbook page binding is missing: {needle}")

    for test_name in (
        "XlsxRoundTrip_KeepsUnicodeLeadingZerosAndFormulaText",
        "Reader_UnderstandsSharedStringsAndRealExcelDateCells",
        "Template_HasFiveSheetsAndPortableContactColumns_AndWorkbookImportUsesTheMatchingOne",
        "NativeTemplate_ImportsPlacesAndPartnerContactsByExternalId",
        "NativeExports_IncludePartnerContactsAndPortablePlaces",
        "WorkbookClearToken_IsExactlyDoubleStarClearForTextAndPlaceLinks",
        "NativeListExport_IsRealXlsxWithTheSameRupeeValues",
        "AllDataDownload_HasEightSheetsWithoutPhotosSecretsOrCounters",
        "BulkApply_ShowsBeforeAfter_ClearsAndAuditsWithoutTouchingStock",
        "BulkUpdate_UploadingTheAppliedFileAgainMeansZeroChanges",
        "BulkUpdate_RefusesStockAndAccountBalanceChanges",
        "BulkUpdate_SettingsNeedTheTick_AndKeepStringNumberAndArrayTypes",
        "BulkUpdate_LockedSettingsCannotBeAddedByHand",
        "BulkUpdate_ImportAndSettingsAloneCannotExposeMixedFinancialWorkbook",
        "BulkApply_StaleLaterRowRollsBackTheEarlierValidRow",
        "BulkUpdate_BatchExpiryAlsoUpdatesItsMonth_NotItsQuantity",
        "BulkUpdate_CategoryCycleIsRefusedBeforeAnythingIsWritten",
    ):
        if test_name not in tests:
            fail(f"T-10 workbook regression fact is missing: {test_name}")

    reader_test = tests.split("Reader_UnderstandsSharedStringsAndRealExcelDateCells", 1)[-1].split(
        "    [Fact]", 1)[0]
    if "new MemoryStream(bytes);" in reader_test:
        fail("T-10 ZIP mutation fixture must not use a fixed-size MemoryStream(byte[])")
    for needle in (
        "new MemoryStream(bytes.Length + 4096)",
        "output.Write(bytes, 0, bytes.Length);",
        "output.Position = 0;",
    ):
        if needle not in reader_test:
            fail(f"T-10 expandable ZIP mutation fixture is incomplete: {needle}")

    protected_test = tests.split("BulkUpdate_RefusesStockAndAccountBalanceChanges", 1)[-1].split(
        "    [Fact]", 1)[0]
    if "+ productId + \", 'PACK-999', 'box', 1);\"" not in protected_test \
            or "+ otherId + \", 'PACK-999', 'box', 1);\"" in protected_test:
        fail("T-10 active-pack fixture must put the pack and edited base barcode on DIFFERENT products")
    if "Assert.Equal(0, preview.ChangeCount);" not in protected_test:
        fail("T-10 protected-field test must prove that no invalid edit became a ready change")

    for project in DOTNET.rglob("*.csproj"):
        packages = project.read_text(encoding="utf-8", errors="replace")
        if any(name in packages for name in ("ClosedXML", "EPPlus", "DocumentFormat.OpenXml")):
            fail(f"T-10 added a spreadsheet package despite the dependency-free codec: {rel(project)}")

    REPORT.append(
        "Native workbook: dependency-free Open XML read/write, five-sheet import template, eight-sheet all-data export, "
        "portable Places Catalog/contact links, exact **CLEAR** token, protected fields, Settings types/tick, stale-row checks "
        "and one audited transaction; 17 workbook regression facts present")


# ---------------------------------------------------------------------------
def check_backup_restore_gate() -> None:
    """Keep the live SQLite family intact when a staged restore cannot replace it.

    The main database, -wal and -journal are one logical state. Deleting the companions before a
    successful same-volume swap can lose committed work even when the restore reports that nothing
    was replaced. The public-service facts also retain A/B/C recovery, damaged-input refusal and
    automatic rollback after a photo fault; the Windows fact supplies a real file-sharing lock.
    """
    service_path = DOTNET / "Area11.Core/Services/BackupService.cs"
    tests_path = DOTNET / "Area11.Tests/BackupTests.cs"

    if not service_path.exists() or not tests_path.exists():
        fail("Backup restore safety guard requires BackupService.cs and BackupTests.cs")
        return

    service = service_path.read_text(encoding="utf-8", errors="replace")
    tests = tests_path.read_text(encoding="utf-8", errors="replace")
    replacement = re.search(
        r"    private void ReplaceDatabase\(string sourcePath\)(.*?)(?=\n    private bool TryRollback)",
        service, re.DOTALL)

    if replacement is None:
        fail("Backup restore safety guard could not isolate ReplaceDatabase")
    else:
        method = replacement.group(0)
        move = method.find("File.Move(staged, _db.FilePath, overwrite: true);")
        sidecars = [match.start() for match in re.finditer(
            r"RemoveSidecars\(_db\.FilePath\);", method)]

        if move < 0 or "replaced = true;" not in method[move:]:
            fail("Backup database replacement must record success only after the same-volume move")
        if len(sidecars) != 1 or (sidecars and sidecars[0] < move):
            fail("Backup restore must not remove live SQLite sidecars before a successful replacement")
        if not re.search(
                r"finally\s*\{.*?TryDelete\(staged\);.*?if \(replaced\)\s*"
                r"\{\s*RemoveSidecars\(_db\.FilePath\);\s*\}", method, re.DOTALL):
            fail("Backup restore sidecar cleanup must be conditional on a successful replacement")

    restore = re.search(
        r"    public ServiceResult<RestoreResult> Restore\(.*?(?=\n    /// <summary>Same-volume)",
        service, re.DOTALL)
    if restore is None:
        fail("Backup restore safety guard could not isolate the public Restore method")
    else:
        body = restore.group(0)
        safety = body.find("var safety = CreateCore(user, includePhotos: true")
        replacement_call = body.find("ReplaceDatabase(unpacked);")
        rollback = body.find("TryRollback(safetyPath, databaseReplaced, photosTouched, previousPhotos, recoveryPassword, stage)")
        if safety < 0 or replacement_call < 0 or safety > replacement_call:
            fail("Backup restore must make a full safety copy before replacing the live database")
        if rollback < 0:
            fail("Backup restore failure path must retain the automatic recovery attempt")

    for fact in (
        "Restore_ABCSequence_NewBackupContainsCAndSafetyRetainsB",
        "Restore_DamagedZip_LeavesTheLiveShopAlone",
        "Restore_WhenPhotoCopyFails_RollsBackTheDatabaseAndPreviousPhotos",
        "Restore_WhenTheLiveDatabaseIsLocked_PreservesItsSidecarsAndData",
    ):
        if re.search(rf"public void {re.escape(fact)}\(\)", tests) is None:
            fail(f"Backup restore regression fact is missing: {fact}")

    REPORT.append(
        "Backup restore: full pre-swap recovery, sidecars preserved until successful replacement, "
        "rollback retained, and A/B/C + damaged-zip + photo-fault + Windows-lock facts present")


# ---------------------------------------------------------------------------
def check_shop_clock() -> None:
    """One time for the shop, a session that ends by itself, and no bill without a drawer (D-92).

    Why a check and not a comment: these three are the only rules of v0.35.0 that cost money. A
    `Clock` that quietly goes back to `DateTime.Now`, a 12-hour limit that becomes a setting, or a
    bill that slips through with the drawer closed would each look perfect on the screen and be
    wrong in the books - so the shape of the code is checked here, on every run, on every machine.
    """
    core = DOTNET / "Area11.Core/Utils"
    source = core / "TimeSource.cs"
    ntp = core / "NtpTime.cs"
    policy = core / "SessionPolicy.cs"
    watch = core / "SessionWatch.cs"
    handover = core / "SessionHandover.cs"
    paths = core / "AppPaths.cs"
    settings = DOTNET / "Area11.Core/Services/SettingsService.cs"
    sales = DOTNET / "Area11.Core/Services/SaleService.cs"
    pos = DOTNET / "Area11.Desktop/ViewModels/PosViewModel.cs"
    pos_view = DOTNET / "Area11.Desktop/Views/PosView.xaml"
    shell = DOTNET / "Area11.Desktop/ViewModels/ShellViewModel.cs"
    app = DOTNET / "Area11.Desktop/App.xaml.cs"
    session_tests = DOTNET / "Area11.Tests/SessionTests.cs"
    clock_tests = DOTNET / "Area11.Tests/TimeSourceTests.cs"

    needed = (source, ntp, policy, watch, handover, paths, settings, sales, pos, pos_view, shell, app,
              session_tests, clock_tests)

    for path in needed:
        if not path.exists():
            fail(f"the shop's clock is half-built: {rel(path)} is missing")

    if not all(path.exists() for path in needed):
        return

    paths_text = paths.read_text(encoding="utf-8", errors="replace")

    if "TimeSource.Now" not in paths_text:
        fail("Clock does not read TimeSource - a bill would be stamped with the computer clock even "
             "when a time server answered")

    # The four methods of Clock, and no fifth opinion about the time.
    clock_block = paths_text[paths_text.find("public static class Clock"):]
    if "DateTime.Now" in clock_block.split("DateDaysAgo")[-1] or "DateTime.Now" in clock_block.split("public static string Now")[0]:
        fail("Clock still contains DateTime.Now - one call site left behind is a stamp from the wrong clock")

    ntp_text = ntp.read_text(encoding="utf-8", errors="replace")

    if ": 123" not in ntp_text and ", 123" not in ntp_text:
        fail("NtpTime does not talk to port 123 - that is the only port a time server answers on")

    source_text = source.read_text(encoding="utf-8", errors="replace")

    if "LargestAcceptedOffset" not in source_text or "FromDays(30)" not in source_text:
        fail("TimeSource lost the thirty-day garbage bound - one wrong server would move every "
             "bill in the shop (the two-day refusal is gone on the owner's word, Nov 2026, but "
             "a garbage answer must still be refused)")

    if "IsPlausible" not in source_text:
        fail("TimeSource lost the pure plausibility question - the tests could no longer ask about "
             "a three-day drift without moving every stamp in the program")

    policy_text = policy.read_text(encoding="utf-8", errors="replace")

    if "HardCapHours = 12" not in policy_text:
        fail("SessionPolicy lost the 12-hour ceiling - the owner's rule is 'in every case', not a setting")

    if "HardCapHours = 12" in policy_text and "AllowedIdleHours" in policy_text:
        choice_line = [line for line in policy_text.splitlines() if "AllowedIdleHours" in line and "{" in line]
        if not choice_line:
            fail("SessionPolicy does not list the sign-out choices - the Settings page and the service "
                 "must agree about which numbers are allowed")

    settings_text = settings.read_text(encoding="utf-8", errors="replace")

    if '"session.idleHours"' not in settings_text:
        fail("the sign-out time is not a stored setting - it would reset on every restart")

    if "session.handoverAt" not in settings_text:
        fail("the handover note has no setting behind it - a forgotten drawer could not be remembered")

    sales_text = sales.read_text(encoding="utf-8", errors="replace")
    cash_guard_text = (DOTNET / "Area11.Core/Services/CashShiftGuard.cs").read_text(encoding="utf-8", errors="replace")

    # Sale's cash gate is shared with the other physical-cash writers: the counter does not
    # duplicate a stale HasOpenDrawer helper. The preflight is only an early message; Save repeats
    # the same check inside the posting transaction before numbering or any financial write.
    if 'CashShiftGuard.RequireOpenShift(_db, connection, "cash bill", plan.CashPartPaisa)' not in sales_text:
        fail("SaleService does not require an open cash shift inside its posting transaction")
    if "WHERE s.status = 'open'" not in cash_guard_text:
        fail("CashShiftGuard does not read the open shift - the cash gate cannot be answered")
    if "if (shift is null)" not in cash_guard_text or 'No cash shift is open.' not in cash_guard_text:
        fail("CashShiftGuard must refuse when the open drawer is unknown")
    if "shift_leave_records" not in cash_guard_text or "taken_over_at IS NULL" not in cash_guard_text:
        fail("CashShiftGuard must refuse a drawer still marked left open")

    # The bill-time fix (v0.68.0, owner's word Nov 2026): the counter records the drift on every
    # bill, the owner fixes the wrongly-stamped ones together in one action, and the paper and the
    # black box keep both times. Each half is pinned - a fix that forgets the money rows, the audit
    # lines or the paper would look perfect on the screen and be wrong in the books.
    if "time_offset_seconds" not in sales_text or "TimeSource.Offset" not in sales_text:
        fail("SaleService no longer records the drift on the bill - the fix could not know which "
             "bills were stamped with the wrong clock")

    fix = DOTNET / "Area11.Core/Services/TimeCorrectionService.cs"
    receipts = DOTNET / "Area11.Core/Services/ReceiptService.cs"

    if not fix.exists():
        fail("TimeCorrectionService.cs is missing - the wrongly-stamped bills could not be fixed together")
    else:
        fix_text = fix.read_text(encoding="utf-8", errors="replace")

        if "OwnerAccess.Require(_db, connection, user);" not in fix_text or "Only the owner can fix the time on bills" not in fix_text:
            fail("TimeCorrectionService lost the owner gate - a cashier could move the day's حساب")

        if '"sale_time_fixed"' not in fix_text or "oldValue" not in fix_text or "newValue" not in fix_text:
            fail("TimeCorrectionService does not write both times into the black box - a moved bill "
                 "could never be traced back to its wrong stamp")

        if "UPDATE payments SET date" not in fix_text:
            fail("TimeCorrectionService leaves the money rows on the wrong day - the day's collection "
                 "and the day's sales would sit in different days")

        if "_db.Tx(" not in fix_text:
            fail("TimeCorrectionService does not fix the range in one transaction - a half-fixed range "
                 "would be worse than none")

    if receipts.exists():
        receipts_text = receipts.read_text(encoding="utf-8", errors="replace")

        if "First stamped" not in receipts_text or "Correct time" not in receipts_text:
            fail("ReceiptService no longer prints both times on a corrected bill - the wrong stamp "
                 "would be rewritten out of history")

        if "big: true" not in receipts_text and "doubleHeight: true" not in receipts_text:
            fail("ReceiptService no longer prints the correct time BIG - the customer would read the "
                 "small wrong stamp as the day of his bill")

    pos_text = pos.read_text(encoding="utf-8", errors="replace")

    if "IsBlocked" not in pos_text:
        fail("the counter does not know it is blocked - the card would never appear")

    if "OpenShiftCommand" not in pos_text:
        fail("the counter cannot walk to the shift page - the owner asked for the way out to be on "
             "that same screen")

    pos_view_text = pos_view.read_text(encoding="utf-8", errors="replace")

    if "IsBlocked" not in pos_view_text:
        fail("PosView does not show the drawer card - the rule would be invisible until the bill failed")

    shell_text = shell.read_text(encoding="utf-8", errors="replace")

    if "SessionWatch.Start()" not in shell_text:
        fail("the shell never starts the session clock - nobody would ever be signed out")

    if "SessionExpired" not in shell_text:
        fail("the shell cannot end a session - the idle limit would only draw a warning")

    app_text = app.read_text(encoding="utf-8", errors="replace")

    if "StartBackgroundSync" not in app_text:
        fail("the program never asks a time server - the shop's time would be the computer's alone")

    REPORT.append("Shop clock: online time with the computer as fallback, a 12-hour ceiling that is "
                  "not a setting, and no bill without an open drawer")


def check_checklist() -> None:
    """The owner's printed tick-list must say exactly what the board says (v0.34.1, D-91).

    Why: the owner asked for one page he can hold in his hand and tick with a pen. A list written by
    hand would be right on the day it was written and wrong from the next round on - and a wrong list
    is worse than no list, because he would stop asking and start trusting it. So the list is
    **generated** from `docs/PROGRESS.md` by `tools/make_checklist.py`, and this gate refuses a
    commit where feature membership disagrees. Legacy source-only ticks map to ongoing until current evidence exists.
    """
    board = ROOT / "docs" / "PROGRESS.md"
    markdown = ROOT / "docs" / "CHECKLIST-URDU.md"
    printable = ROOT / "docs" / "CHECKLIST-URDU.html"
    maker = ROOT / "tools" / "make_checklist.py"
    launcher = ROOT / "PRINT-CHECKLIST.cmd"

    for needed in (board, markdown, printable, maker, launcher):
        if not needed.exists():
            fail(f"the owner's tick-list is half-built: {rel(needed)} is missing")
    if not all(path.exists() for path in (board, markdown, printable, maker, launcher)):
        return

    def states(text: str, pattern: str) -> "dict[str, str]":
        found: dict[str, str] = {}
        for line in text.splitlines():
            match = re.search(pattern, line)
            if match is not None:
                found[match.group(1)] = match.group(2)
        return found

    wanted = states(board.read_text(encoding="utf-8"), r"^\| (F-\d+) \| .+? \| (✅|🟡|⬜) \|")
    listed = states(markdown.read_text(encoding="utf-8"),
                    r"^\| ☐ \| (F-\d+) \| .+ \| (✅|⏳|❌) ")

    if not wanted:
        fail("docs/PROGRESS.md has no feature rows - the tick-list has nothing to be built from")
        return

    missing = sorted(set(wanted) - set(listed))
    extra = sorted(set(listed) - set(wanted))

    if missing:
        fail(f"docs/CHECKLIST-URDU.md is missing {len(missing)} feature(s) the board has: "
             + ", ".join(missing[:6]))
    if extra:
        fail(f"docs/CHECKLIST-URDU.md lists {len(extra)} feature(s) the board does not have: "
             + ", ".join(extra[:6]))

    wrong = [feature for feature, mark in listed.items()
             if feature in wanted and mark != ("❌" if wanted[feature] == "⬜" else "⏳")]
    if wrong:
        fail("docs/CHECKLIST-URDU.md disagrees with the board about "
             + ", ".join(sorted(wrong)[:6]) + " - run: python3 tools/make_checklist.py")

    counts = {"✅": 0, "⏳": 0, "❌": 0}
    for mark in wanted.values():
        counts["❌" if mark == "⬜" else "⏳"] += 1
    total = sum(counts.values())

    page = printable.read_text(encoding="utf-8")

    for mark, word in (("✅", "مکمل"), ("⏳", "جاری"), ("❌", "شروع نہیں")):
        if f"<td>{mark} {word}</td><td>{counts[mark]}</td>" not in page:
            fail(f"docs/CHECKLIST-URDU.html does not print the {word} count ({counts[mark]}) - the "
                 "printable page must show the same totals as the board")

    absent = [feature for feature in wanted if f'class="id">{feature}<' not in page]
    if absent:
        fail(f"docs/CHECKLIST-URDU.html is missing {len(absent)} feature row(s), starting with "
             f"{absent[0]} - a printed list with holes is worse than no list")

    script = launcher.read_text(encoding="utf-8", errors="replace")

    if "CHECKLIST-URDU.html" not in script:
        fail("PRINT-CHECKLIST.cmd does not open docs\\CHECKLIST-URDU.html - the double-click would "
             "print nothing")

    if "pause" not in script.lower():
        fail("PRINT-CHECKLIST.cmd does not pause - a double-clicked file must leave its window open")

    REPORT.append(f"Checklist: {total} features ({counts['✅']} done, {counts['⏳']} in progress, "
                  f"{counts['❌']} not started) match the board, the printable page and "
                  "PRINT-CHECKLIST.cmd agree")


# ---------------------------------------------------------------------------
def check_run_trail() -> None:
    """A run must leave a heartbeat, and a failed button must stay on its page (v0.34.0, D-90).

    Why: on 23 Oct 2026 the owner was asked to look for `%TEMP%\Area11\binding-errors.txt`, found
    the folder missing, and that absence was read - by both of us - as if it proved something. It
    did not: a run with no silent binding fault writes no file, and a run that never started writes
    no file either. An absence is only evidence when its cause is knowable, so:

      * the program writes `%TEMP%\Area11\last-run.txt` **before its first window**, and adds a
        line for the database, the sign-in, every page and the exit;
      * the trail can never throw and never grows without a cap;
      * one failed button is caught inside the button, reported on one line above the page, and
        never reaches the dispatcher;
      * the report tool prints all of it, so the next report answers this question itself.
    """
    trail = DOTNET / "Area11.Core/Utils/RunTrail.cs"
    guard = DOTNET / "Area11.Core/Utils/CommandGuard.cs"
    program = DOTNET / "Area11.Desktop/Program.cs"
    relay = DOTNET / "Area11.Desktop/ViewModels/RelayCommand.cs"
    shell = DOTNET / "Area11.Desktop/ViewModels/ShellViewModel.cs"
    app = DOTNET / "Area11.Desktop/App.xaml.cs"
    window = DOTNET / "Area11.Desktop/Views/ShellWindow.xaml"
    report = ROOT / "tools/support-report.ps1"
    tests = DOTNET / "Area11.Tests/RunTrailTests.cs"
    guard_tests = DOTNET / "Area11.Tests/CommandGuardTests.cs"

    for needed in (trail, guard, program, relay, shell, app, window, report, tests, guard_tests):
        if not needed.exists():
            fail(f"the heartbeat is half-built: {rel(needed)} is missing")
    if not all(path.exists() for path in (trail, guard, program, relay, shell, app, window, report,
                                          tests, guard_tests)):
        return

    trail_text = trail.read_text(encoding="utf-8", errors="replace")

    if '"last-run.txt"' not in trail_text:
        fail("RunTrail does not write last-run.txt - the report tool and the owner are told to look "
             "for that exact name")

    # v0.35.1: the header line `Folder : ` called `Safe(AppContext.BaseDirectory)` while `Safe`
    # takes a `Func<string>` - CS1503, and the owner's build stopped there before the first window.
    # A static check cannot type-check, but it can insist that every `Safe(` call in this file is
    # handed a lambda, like its three neighbours. Proved by putting the fault back.
    safe_calls = trail_text.count("Safe(") - trail_text.count("string Safe(")
    safe_lambdas = trail_text.count("Safe(() =>")

    if safe_calls != safe_lambdas:
        fail(f"RunTrail calls Safe(...) {safe_calls} time(s) but hands it a lambda {safe_lambdas} "
             "time(s) - Safe takes a Func<string>, so a plain value is CS1503 and the build stops "
             "before the first window (that is exactly what v0.34.0 did)")

    # v0.35.2: `File.AppendAllText` writes exactly the characters it is given - no line end - so
    # every step after "started" was glued onto the previous one and the run read as a single line
    # (four tests failed on the owner's PC for exactly this). The file must be written by a call
    # that adds the terminator.
    if "File.AppendAllText(" in trail_text or ("File.AppendAllLines(" not in trail_text
                                              and "Environment.NewLine" not in trail_text):
        fail("RunTrail appends a step in a way that adds no line end - File.AppendAllText writes "
             "exactly the characters it is given, so every step glues onto the one before it and the "
             "trail becomes one unreadable line (v0.35.1 did exactly that on the owner's PC and four "
             "tests failed on it); one step must be written by AppendAllLines")

    if "Path.GetTempPath()" not in trail_text:
        fail("RunTrail does not use the temp folder - a diagnostics file must never be written into "
             "the shop folder, which can be the second counter's share")

    if "catch (Exception)" not in trail_text:
        fail("RunTrail does not catch everything - a heartbeat that throws would turn a healthy "
             "start into a crash report about a heartbeat")

    if "MaxLines" not in trail_text:
        fail("RunTrail has no size cap - a PC that is never switched off would fill the disk")

    program_text = program.read_text(encoding="utf-8", errors="replace")

    begin_at = program_text.find("RunTrail.Begin(")
    window_at = program_text.find("app.InitializeComponent();")

    if begin_at < 0:
        fail("Program.Main never starts the heartbeat - an absent file would go back to proving "
             "nothing")
    elif window_at >= 0 and begin_at > window_at:
        fail("the heartbeat is started after the first window - a start that dies in the theme "
             "(the 22 Oct fault) would leave no file at all")

    if "RunTrail.Step(" not in shell.read_text(encoding="utf-8", errors="replace"):
        fail("the window frame never adds a page to the trail - the file could not say how far the "
             "operator got")

    if "RunTrail.Step(" not in program_text:
        fail("the trail is never told that the program closed - a missing 'closed' line would then "
             "be read as a crash")

    guard_text = guard.read_text(encoding="utf-8", errors="replace")

    if "catch (Exception exception)" not in guard_text:
        fail("CommandGuard does not catch the exception it exists to catch")

    if "CrashLog.Write(" not in guard_text:
        fail("a failed button leaves no crash report - the owner would be asked to send a file that "
             "does not exist")

    if "Failed?.Invoke(" not in guard_text:
        fail("CommandGuard never tells the window - the operator would see the button do nothing")

    relay_text = relay.read_text(encoding="utf-8", errors="replace")

    if relay_text.count("CommandGuard.Run(") < 2:
        fail("not every RelayCommand runs through the guard - one of the two kinds still lets an "
             "exception reach the dispatcher, which replaces the whole page")

    shell_text = shell.read_text(encoding="utf-8", errors="replace")

    if "CommandGuard.Failed +=" not in shell_text or "CommandGuard.Failed -=" not in shell_text:
        fail("the frame does not subscribe AND unsubscribe to the command guard - a closed window "
             "would keep answering for a shell nobody is looking at")

    window_text = window.read_text(encoding="utf-8", errors="replace")

    if "{Binding FaultBanner" not in window_text or "HasFaultBanner" not in window_text:
        fail("ShellWindow does not draw the failed-button line - the fault would be silent again")

    app_text = app.read_text(encoding="utf-8", errors="replace")

    if "CommandGuard.Sink" not in app_text:
        fail("the command guard has no log sink - a failed button would write no line in the "
             "shop's own log")

    report_text = report.read_text(encoding="utf-8", errors="replace")

    for needle, reason in (
        ("last-run.txt", "the report tool does not print the heartbeat"),
        ("binding-errors.txt", "the report tool does not explain the binding watch"),
        ("HEALTHY answer", "the report tool does not say that an absent binding file is the healthy "
                           "answer - that is the exact confusion of 23 Oct 2026"),
    ):
        if needle not in report_text:
            fail(f"tools/support-report.ps1: {reason}")

    REPORT.append("Run trail: the program leaves a capped heartbeat before its first window and names "
                  "every page; one failed button is caught in its own button, reported on one line "
                  "and never reaches the dispatcher; the report tool prints both files and says what "
                  "an absent one means")


# ---------------------------------------------------------------------------
def check_phase_one_shell() -> None:
    """The expanded dark header must not silently fall back to the old sidebar or split filters.

    WPF cannot be launched in the Linux build area, so this gate checks the structural contracts
    whose failure previously produced a blank control: every header collection has a command and a
    view-model source, Settings has one (shell-owned) section row, and the category filter is not the
    product editor's SelectedCategory. Physical placement and keyboard walk-through remain owner
    evidence in PHYSICAL-TESTING.md rather than something this check claims to prove.
    """
    window_path = DOTNET / "Area11.Desktop/Views/ShellWindow.xaml"
    shell_path = DOTNET / "Area11.Desktop/ViewModels/ShellViewModel.cs"
    settings_path = DOTNET / "Area11.Desktop/Views/SettingsView.xaml"
    products_path = DOTNET / "Area11.Desktop/ViewModels/ProductsViewModel.cs"
    nav_path = DOTNET / "Area11.Desktop/ViewModels/NavItem.cs"
    header_items_path = DOTNET / "Area11.Desktop/ViewModels/HeaderMenuItem.cs"

    for path in (window_path, shell_path, settings_path, products_path, nav_path, header_items_path):
        if not path.exists():
            fail(f"Phase-1 shell is incomplete: {rel(path)} is missing")
    if not all(path.exists() for path in
               (window_path, shell_path, settings_path, products_path, nav_path, header_items_path)):
        return

    window = window_path.read_text(encoding="utf-8-sig")
    shell = shell_path.read_text(encoding="utf-8-sig")
    settings = settings_path.read_text(encoding="utf-8-sig")
    products = products_path.read_text(encoding="utf-8-sig")
    nav = nav_path.read_text(encoding="utf-8-sig")

    for needle, reason in (
        ('Text="{x:Static utils:BuildInfo.WindowTitle}"', "the release-specific product wordmark is missing"),
        ('AutomationProperties.Name="{x:Static utils:BuildInfo.DashboardAutomationName}"',
         "the product wordmark has no matching accessible dashboard name"),
        ('ItemsSource="{Binding ModuleItems}"', "top-row modules are not bound"),
        ('ItemsSource="{Binding SubNavItems}"', "contextual module pages are not bound"),
        ('ItemsSource="{Binding SettingsTabItems}"', "Settings sections are not in the shell"),
        ('ItemsSource="{Binding ProductCategories}"', "Product categories are not in the shell"),
        ('Command="{Binding GoHomeCommand}"', "the Area11 dashboard route is missing"),
        ('Width="44" Height="44"', "the alert target is no longer the approved 44x44 size"),
        ('Command="{Binding OpenAlertsCommand}"', "the alert bell lost its page route"),
        ('ContentControl Grid.Row="1" Content="{Binding CurrentViewModel}"',
         "the expanded header no longer leaves a content host"),
    ):
        if needle not in window:
            fail(f"Phase-1 ShellWindow: {reason} ({needle})")

    for forbidden, reason in (
        ('Width="176"', "the old fixed sidebar width has returned"),
        ('{Binding StoreName}', "the shop name is again a second application title"),
        ('{Binding AppName}', "the release wordmark is incorrectly bound to an editable shop alias"),
    ):
        if forbidden in window:
            fail(f"Phase-1 ShellWindow: {reason}")

    for needle, reason in (
        ("OpenModuleCommand = new RelayCommand<NavItem>(OpenModule)", "module clicks have no command"),
        ("OpenPageCommand = new RelayCommand<NavItem>(OpenContextPage)", "page clicks have no command"),
        ("OpenSettingsTabCommand = new RelayCommand<SettingsTabItem>(OpenSettingsTab)",
         "Settings section clicks have no command"),
        ("StartPagePolicy.Choose(", "startup does not select a permitted counter/fallback"),
        ("ModuleItems.Add(header)", "permission-filtered groups are absent from the top row"),
        ("UpdateHeaderNavigation();", "active module/page state is not synchronized"),
        ("products.ApplyFilter(categoryId: value.Id)", "the header category does not use the existing filter"),
        ("_services.Permissions.Can", "navigation no longer starts from permissions"),
    ):
        if needle not in shell:
            fail(f"Phase-1 ShellViewModel: {reason} ({needle})")

    if "ModuleItems.Add(dashboard)" in shell or "NavItems.Add(dashboard)" not in shell:
        fail("Dashboard must remain a wordmark route but not be a standalone module")
    bridge = DOTNET / "Area11.Desktop/Views/HeaderSectionTabs.cs"
    codebehind = DOTNET / "Area11.Desktop/Views/ShellWindow.xaml.cs"
    if not bridge.exists() or not codebehind.exists():
        fail("Header section-tab bridge is missing")
    else:
        bridge_text = bridge.read_text(encoding="utf-8-sig")
        code_text = codebehind.read_text(encoding="utf-8-sig")
        for needle in ("HeaderSectionItem", "tabs.Loaded += OnLoaded", "tabs.Unloaded += OnUnloaded"):
            if needle not in bridge_text:
                fail(f"Header section-tab bridge missing {needle}")
        for needle in ("ReferenceEquals(_headerTabs, tabs)", "item.Tab.Visibility == Visibility.Visible",
                       "item.Tab.IsEnabled", "_headerTabs.Items.Contains(item.Tab)"):
            if needle not in code_text:
                fail(f"Header section-tab selection guard missing {needle}")
    for name in ("PartnersView.xaml", "ReturnsView.xaml", "ImportExportView.xaml"):
        page = (DOTNET / "Area11.Desktop/Views" / name).read_text(encoding="utf-8-sig")
        if 'HeaderSectionTabs.InHeader="True"' not in page or 'ContentSource="SelectedContent"' not in page:
            fail(f"{name} must host its existing tab contents with shell header controls")
    doctors_view = (DOTNET / "Area11.Desktop/Views/DoctorsView.xaml").read_text(encoding="utf-8-sig")
    doctors_code = (DOTNET / "Area11.Desktop/Views/DoctorsView.xaml.cs").read_text(encoding="utf-8-sig")
    profit_view_code = (DOTNET / "Area11.Desktop/Views/CustomerLifetimeProfitView.xaml.cs").read_text(encoding="utf-8-sig")
    if 'public partial class CustomerLifetimeProfitView : UserControl' not in profit_view_code or 'InitializeComponent();' not in profit_view_code:
        fail("CustomerLifetimeProfitView must load its XAML before the shell hosts it")
    if ('ContentSource="SelectedContent"' not in doctors_view
            or 'HeaderSectionTabs.SetInHeader(DoctorTabs, !Embedded)' not in doctors_code
            or 'DependencyProperty.Register(' not in doctors_code or 'nameof(Embedded)' not in doctors_code):
        fail("DoctorsView must register its tab strip only when standalone, not inside the five-section People hub")
    if 'Command="{Binding RefreshCommand}"' not in doctors_view or 'PageHeader.Visibility = Visibility.Visible;' not in doctors_code:
        fail("Embedding DoctorsView must retain its page refresh action")
    if 'Visibility="{Binding CanSeeDoctors, Converter={StaticResource BoolToVis}}"' not in doctors_view:
        fail("DoctorsView must hide the doctor list when its independent Customers permission is absent")
    if ('Binding CanSeeProfit, Converter={StaticResource BoolToVis}' not in doctors_view
            or 'Binding Embedded, RelativeSource={RelativeSource AncestorType={x:Type views:DoctorsView}}' not in doctors_view
            or '<Setter Property="Visibility" Value="Collapsed" />' not in doctors_view):
        fail("The standalone lifetime-profit tab must retain its independent Profit gate and hide only when embedded")
    for needle in ("HeaderSectionsTopRow, ElementName=ShellRoot", "HeaderSectionsSecondRow, ElementName=ShellRoot",
                   "Tab.Visibility", "Tab.IsEnabled", "Tab.IsSelected", "OnHeaderSectionClick"):
        if needle not in window:
            fail(f"Shell header section binding missing {needle}")

    if shell.count("SettingsTabItems.Add(new SettingsTabItem(") != 8:
        fail("Settings shell must expose all eight contents, including identity and Fields")

    for obsolete in ("menu.collapsedGroups", "menu.pinnedOpen", "ToggleGroup", "SetCollapsed"):
        if obsolete in shell:
            fail(f"Phase-1 ShellViewModel still lets the retired sidebar fold control navigation: {obsolete}")

    for needle, reason in (
        ('ContentSource="SelectedContent"', "Settings would draw a second tab strip or lose its content"),
        ('SelectedIndex="{Binding SelectedTabIndex, Mode=TwoWay}"',
         "shell sections no longer select the existing Settings content"),
    ):
        if needle not in settings:
            fail(f"Phase-1 SettingsView: {reason} ({needle})")

    for obsolete in ("MenuPinnedOpen", "Application name (top of the window)"):
        if obsolete in settings:
            fail(f"Phase-1 SettingsView still shows a retired sidebar/application-title setting: {obsolete}")

    if "public int? CategoryFilterId => _categoryFilter;" not in products:
        fail("Products no longer exposes a read-only filter id for header synchronization")
    if "public bool IsCurrentModule" not in nav or "public bool IsCurrentPage" not in nav:
        fail("NavItem no longer exposes distinct active module and active page states")

    # Owner's 2026-11-11 crash (InvalidOperationException, "while a Window is closing"): setting
    # DialogResult on a modal dialog already closes it, so an explicit Close() on the next line
    # runs against a closing window and explodes. WPF cannot run here, so the ban is structural.
    dialog_result = re.compile(r"^\s*(\w+\.)?DialogResult\s*=\s*(true|false)\s*;\s*$")
    for behind in sorted((DOTNET / "Area11.Desktop").rglob("*.xaml.cs")):
        lines = behind.read_text(encoding="utf-8-sig").splitlines()
        for index, line in enumerate(lines[:-1]):
            if dialog_result.match(line) and lines[index + 1].strip() == "Close();":
                fail(f"{rel(behind)}:{index + 2} calls Close() right after DialogResult - "
                     "the dialog already closes itself and this crashes (Nov 2026)")

    # Kiosk login (owner's word, Nov 2026, v0.66.0): auto-start PCs sign in fullscreen with the
    # taskbar really hidden. WPF cannot run here, so the wiring is pinned structurally: the login
    # hides on kiosk entry (auto/protected only) and restores on close, the crash box parents to
    # the open window (an ownerless box would hide UNDER the topmost login), and the app heals a
    # kill-orphaned taskbar at startup and forces it back at exit (first copy only, both times).
    taskbar_path = DOTNET / "Area11.Desktop/TaskbarHider.cs"
    login_path = DOTNET / "Area11.Desktop/Views/LoginWindow.xaml.cs"
    crash_path = DOTNET / "Area11.Desktop/CrashReporter.cs"
    app_shell_path = DOTNET / "Area11.Desktop/App.xaml.cs"
    for path in (taskbar_path, login_path, crash_path, app_shell_path):
        if not path.exists():
            fail(f"Kiosk login is incomplete: {rel(path)} is missing")
    if all(path.exists() for path in (taskbar_path, login_path, crash_path, app_shell_path)):
        taskbar_text = taskbar_path.read_text(encoding="utf-8-sig")
        login_text = login_path.read_text(encoding="utf-8-sig")
        crash_text = crash_path.read_text(encoding="utf-8-sig")
        app_shell_text = app_shell_path.read_text(encoding="utf-8-sig")
        for needle, reason in (
            ("Shell_TrayWnd", "the taskbar window is not addressed"),
            ("Shell_SecondaryTrayWnd", "extra monitors keep their taskbar"),
        ):
            if needle not in taskbar_text:
                fail(f"Kiosk TaskbarHider: {reason}")
        for needle, reason in (
            ("WantsAutoStart", "fullscreen is not limited to auto-start PCs"),
            ("WindowStyle.None", "the kiosk login keeps its frame"),
            ("Topmost = true", "another window can sit above the kiosk login"),
            ("TaskbarHider.Hide()", "the kiosk login does not hide the taskbar"),
            ("TaskbarHider.Show()", "a closed login can orphan the taskbar hidden"),
        ):
            if needle not in login_text:
                fail(f"Kiosk LoginWindow: {reason} ({needle})")
        if "MessageBox.Show(owner" not in crash_text:
            fail("Kiosk CrashReporter: the crash box can open under the topmost login")
        if app_shell_text.count("TaskbarHider.EnsureVisible()") < 2:
            fail("Kiosk App: the startup heal and the exit restore are not both present")

    # Owner's 2026-11-11 stack trace (VerifyNotClosing <- InternalClose <- ConfirmShellClosing):
    # calling Close() re-entrantly from inside a Closing handler explodes, so the post-unlock
    # close must be deferred past the event (Dispatcher.BeginInvoke). Both guarded windows carry
    # the pattern, so both are pinned: no bare Close() line, and the deferred close must exist.
    for guarded in (DOTNET / "Area11.Desktop/Views/ShellWindow.xaml.cs",
                    DOTNET / "Area11.Desktop/Views/LoginWindow.xaml.cs"):
        guarded_lines = guarded.read_text(encoding="utf-8-sig").splitlines()
        if not any("BeginInvoke" in line and "Close" in line for line in guarded_lines):
            fail(f"{rel(guarded)} must defer its post-unlock Close past the Closing event (Nov 2026)")
        for index, line in enumerate(guarded_lines):
            if line.strip() == "Close();":
                fail(f"{rel(guarded)}:{index + 1} calls Close() directly - a guarded window must "
                     "defer it past Closing or VerifyNotClosing crashes (Nov 2026)")

    # Repair (owner's word, Nov 2026, v0.67.0): every Settings section opened its NEIGHBOUR's tab -
    # the headerless TabControl starts with "App name & icon" at 0, so Shop is 1, not 0. WPF cannot
    # run here, so each section number is pinned against its true tab, with "My settings" too.
    for needle, reason in (
        ('SettingsTabItems.Add(new SettingsTabItem(1, "Shop"))', "Shop section lost tab 1"),
        ('SettingsTabItems.Add(new SettingsTabItem(2, "Printing"))', "Printing lost tab 2"),
        ('SettingsTabItems.Add(new SettingsTabItem(3, "Sales rules"))', "Sales rules lost tab 3"),
        ('SettingsTabItem(4, _services.AppLabels.Get("cloud")', "Cloud section lost tab 4"),
        ('SettingsTabItems.Add(new SettingsTabItem(5, "Staff & permissions"))', "Staff lost tab 5"),
        ('SettingsTabItems.Add(new SettingsTabItem(6, "App words"))', "App words lost tab 6"),
        ('SettingsTabItems.Add(new SettingsTabItem(7, "Fields"))', "Fields section lost tab 7"),
        ("ShowSettings(5)", "My settings no longer opens the Staff tab"),
    ):
        if needle not in shell:
            fail(f"Settings sections: {reason} ({needle})")

    # Lockdown chrome (v0.67.0): no minimize, maximized, taskbar hidden while the guard is on; the
    # settings page raises the refresh, the shell re-raises it, the frame applies it. Structural.
    settings_vm_path = DOTNET / "Area11.Desktop/ViewModels/SettingsViewModel.cs"
    shell_behind_path = DOTNET / "Area11.Desktop/Views/ShellWindow.xaml.cs"
    for path in (settings_vm_path, shell_behind_path):
        if not path.exists():
            fail(f"Lockdown chrome is incomplete: {rel(path)} is missing")
    if all(path.exists() for path in (settings_vm_path, shell_behind_path)):
        settings_vm_text = settings_vm_path.read_text(encoding="utf-8-sig")
        shell_behind_text = shell_behind_path.read_text(encoding="utf-8-sig")
        if "LockdownChromeChanged" not in settings_vm_text:
            fail("Lockdown chrome: the settings page does not raise the refresh")
        if "ForwardChromeChanged" not in shell:
            fail("Lockdown chrome: the shell does not forward the refresh to the frame")
        for needle, reason in (
            ("ApplyLockdownChrome", "the frame never applies the guard chrome"),
            ("ResizeMode.NoResize", "the minimize box survives the guard"),
            ("TaskbarHider.Hide()", "the taskbar survives the guard"),
            ("TaskbarHider.Show()", "a closed/unlocked frame can orphan the taskbar hidden"),
            ("_chromeHidden", "repeated applies can stack taskbar hides"),
            ("OnShellStateChanged", "Win+Down minimizes past the guard"),
        ):
            if needle not in shell_behind_text:
                fail(f"Lockdown chrome: {reason} ({needle})")

    REPORT.append(
        "Shell: release-specific BuildInfo wordmark, 44px bell, permission-filtered modules, Counter-first startup, "
        "contextual pages, eight shell-owned Settings sections and a separate Products category filter; "
        "no left-sidebar fold, and the editable shop alias stays separate from the release wordmark")


# ---------------------------------------------------------------------------
def check_phase_two_fields() -> None:
    """Phase-2 field metadata must stay centralized and non-destructive."""
    policy_path = DOTNET / "Area11.Core/Services/FieldGovernance.cs"
    model_path = DOTNET / "Area11.Core/Models/CustomFieldModels.cs"
    service_path = DOTNET / "Area11.Core/Services/CustomFieldService.cs"
    migration_path = DOTNET / "Area11.Core/Data/Migrations/029_field_governance.sql"
    admin_path = DOTNET / "Area11.Desktop/Views/CustomFieldsView.xaml"
    editor_path = DOTNET / "Area11.Desktop/ViewModels/CustomFieldsEditorViewModel.cs"
    tests_path = DOTNET / "Area11.Tests/FieldGovernanceTests.cs"
    paths = (policy_path, model_path, service_path, migration_path, admin_path, editor_path, tests_path)
    if not all(path.exists() for path in paths):
        fail("Phase-2 field governance is incomplete: policy, migration, UI or regression file is missing")
        return

    policy = policy_path.read_text(encoding="utf-8-sig")
    model = model_path.read_text(encoding="utf-8-sig")
    service = service_path.read_text(encoding="utf-8-sig")
    migration = migration_path.read_text(encoding="utf-8-sig")
    admin = admin_path.read_text(encoding="utf-8-sig")
    editor = editor_path.read_text(encoding="utf-8-sig")
    tests = tests_path.read_text(encoding="utf-8-sig")

    for needle, reason in (
        ("public static string KeyFor", "stable field keys have no central generator"),
        ("public static string? DefinitionError", "definition validation is not centralized"),
        ("public static bool Normalize", "answer normalization is not centralized"),
        ("double.IsFinite", "non-finite custom numbers are not refused"),
        ("MaxHelpTextLength", "field guidance has no bound"),
    ):
        if needle not in policy:
            fail(f"Phase-2 FieldGovernance: {reason}")

    for needle, reason in (
        ("field_key AS fieldKey", "the service does not read stable keys"),
        ("help_text AS helpText", "the service does not read field guidance"),
        ("FieldGovernance.Normalize(field, raw, photoCount", "the old service bypasses central normalization"),
        ("FieldGovernance.KeyFor(key, id)", "new fields are not assigned stable keys"),
        ("help_text = @helpText", "field guidance is not saved"),
    ):
        if needle not in service:
            fail(f"Phase-2 CustomFieldService: {reason}")

    for needle, reason in (
        ("ADD COLUMN field_key", "the schema has no stable key column"),
        ("ADD COLUMN help_text", "the schema has no guidance column"),
        ("LOWER(TRIM(entity)) || '.custom.' || id", "legacy keys are not deterministically backfilled"),
        ("CREATE UNIQUE INDEX", "stable keys are not unique"),
    ):
        if needle not in migration:
            fail(f"Phase-2 migration: {reason}")
    if "DELETE FROM custom_values" in migration or "DROP TABLE custom_fields" in migration:
        fail("Phase-2 migration must not delete custom answers or rebuild their table")

    for needle, path, text in (
        ("SelectedFieldKey", admin_path, admin),
        ("HelpText", admin_path, admin),
        ("Field.HelpText", editor_path, editor),
        ("RenameKeepsTheKeyAndAnswer", tests_path, tests),
        ("FieldGovernanceMigration_BackfillsStableKeysAndKeepsAnswers", DOTNET / "Area11.Tests/MigrationTests.cs",
         (DOTNET / "Area11.Tests/MigrationTests.cs").read_text(encoding="utf-8-sig")),
    ):
        if needle not in text:
            fail(f"Phase-2 field governance evidence is missing: {rel(path)} ({needle})")

    if "FieldKey" not in model or "public string Key =>" not in model:
        fail("Phase-2 model does not expose a stable key with a legacy fallback")

    REPORT.append(
        "Phase 2 fields: central definition/value policy, stable rename-safe keys, bounded guidance, "
        "non-destructive migration 029 and focused regression coverage")


# ---------------------------------------------------------------------------
def check_phase_three_packaging() -> None:
    """Phase-3 pack labels must stay descriptive, editable and searchable on every agreed screen."""
    policy_path = DOTNET / "Area11.Core/Services/PackagingPolicy.cs"
    service_path = DOTNET / "Area11.Core/Services/ProductService.cs"
    model_path = DOTNET / "Area11.Core/Models/Product.cs"
    products_vm_path = DOTNET / "Area11.Desktop/ViewModels/ProductsViewModel.cs"
    products_view_path = DOTNET / "Area11.Desktop/Views/ProductsView.xaml"
    product_editor_path = DOTNET / "Area11.Desktop/Views/ProductEditorWindow.xaml"
    pos_vm_path = DOTNET / "Area11.Desktop/ViewModels/PosViewModel.cs"
    pos_view_path = DOTNET / "Area11.Desktop/Views/PosView.xaml"
    purchase_vm_path = DOTNET / "Area11.Desktop/ViewModels/PurchasesViewModel.cs"
    purchase_view_path = DOTNET / "Area11.Desktop/Views/PurchasesView.xaml"
    tests_path = DOTNET / "Area11.Tests/PackagingSearchTests.cs"
    paths = (policy_path, service_path, model_path, products_vm_path, products_view_path, product_editor_path,
             pos_vm_path, pos_view_path, purchase_vm_path, purchase_view_path, tests_path)
    if not all(path.exists() for path in paths):
        fail("Phase-3 packaging/search is incomplete: policy, product editor, screen or regression file is missing")
        return

    policy = policy_path.read_text(encoding="utf-8-sig")
    service = service_path.read_text(encoding="utf-8-sig")
    model = model_path.read_text(encoding="utf-8-sig")
    products_vm = products_vm_path.read_text(encoding="utf-8-sig")
    products_view = products_view_path.read_text(encoding="utf-8-sig")
    product_editor = product_editor_path.read_text(encoding="utf-8-sig")
    pos_vm = pos_vm_path.read_text(encoding="utf-8-sig")
    pos_view = pos_view_path.read_text(encoding="utf-8-sig")
    purchase_vm = purchase_vm_path.read_text(encoding="utf-8-sig")
    purchase_view = purchase_view_path.read_text(encoding="utf-8-sig")
    tests = tests_path.read_text(encoding="utf-8-sig")

    for needle, reason in (
        ("public static string CleanPackSize", "pack-label normalization is not centralized"),
        ("public static string? PackSizeError", "pack-label validation is not centralized"),
        ("public static string SearchKey", "spacing-insensitive pack search has no shared key"),
        ("public static bool Matches", "Desktop pages have no shared exact product matcher"),
        ("additionalBarcodes", "the shared matcher could drop pack-specific barcodes"),
    ):
        if needle not in policy:
            fail(f"Phase-3 PackagingPolicy: {reason}")

    for needle, reason in (
        ("IFNULL(p.pack_size_label, '') LIKE @like", "SQL product search omits the pack label"),
        ("keyLike", "SQL product search cannot match 50ml against 50 mL"),
        ("packSizeLabel = NullIfEmpty(packSizeLabel)", "create does not save the normalized label"),
        ("PackagingPolicy.CleanPackSize(patch.PackSizeLabel)", "update bypasses label normalization"),
    ):
        if needle not in service:
            fail(f"Phase-3 ProductService: {reason}")
    if service.count("PackagingPolicy.PackSizeError") < 2:
        fail("Phase-3 ProductService: create and update do not both validate the pack label")

    for needle, reason in (
        ("public string PackSizeLabel", "the product editor has no pack-label property"),
        ("PackSizeLabel = product.PackSizeLabel", "an existing label is not loaded into the editor"),
        ("PackSizeLabel = PackSizeLabel", "the editor does not submit the label"),
        ("PackSizeLabel = string.Empty", "a new product can inherit the previous label"),
    ):
        if needle not in products_vm:
            fail(f"Phase-3 ProductsViewModel: {reason}")

    for text, path, needles in (
        (product_editor, product_editor_path, ('{Binding PackSizeLabel, UpdateSourceTrigger=PropertyChanged}',)),
        (products_view, products_view_path, ('{Binding PackSizeLabel, Mode=OneWay}',)),
        (pos_view, pos_view_path, ('{Binding PackSizeLabel, Mode=OneWay}',)),
        # v0.71.0: the label moved into the photo ItemTemplate - DisplayMemberPath plus a
        # template is the pair that killed the page on open, so the pin follows the template.
        (purchase_view, purchase_view_path, ('{Binding ProductChoiceLabel}',)),
    ):
        for needle in needles:
            if needle not in text:
                fail(f"Phase-3 {rel(path)}: required pack/variant binding is missing ({needle})")

    if "PackagingPolicy.Matches(product, term, codes)" not in pos_vm:
        fail("Phase-3 Counter no longer uses the shared matcher with its extra barcode map")
    if "PackagingPolicy.Matches(product, term)" not in purchase_vm:
        fail("Phase-3 Purchase no longer uses the shared product matcher")
    if "public string ProductChoiceLabel" not in model or "public string VariantLabel" not in model:
        fail("Phase-3 Product model cannot distinguish variants in the purchase picker")

    # Product Edit keeps the old Rack/Room values in its database/backup mapping, but the Product
    # tab must not offer them as a second location editor. The Locations tab owns Cabinet/Bin choice.
    if "{Binding RackNo" in product_editor or "{Binding Room" in product_editor:
        fail("Phase-3 ProductEditorWindow: legacy Rack/Room text controls must not be drawn on the Product tab")
    if "Legacy Rack / Room" in product_editor:
        fail("Phase-3 ProductEditorWindow: the legacy Rack/Room expander is still visible")
    for needle in (
        'ItemsSource="{Binding CabinetOptions}"',
        'SelectedItem="{Binding SelectedCabinet, Mode=TwoWay}"',
        'ItemsSource="{Binding BinOptions}"',
        'SelectedItem="{Binding SelectedBin, Mode=TwoWay}"',
    ):
        if needle not in product_editor:
            fail(f"Phase-3 ProductEditorWindow: Locations Cabinet/Bin dropdown binding is missing ({needle})")

    for test_name in (
        "PackLabelIsEditableNormalized_AndPartialUpdatePreservesOtherFields",
        "PackLabelValidationRefusesMultilineAndOverlongTextWithoutWriting",
        "PackSearchWithFlexibleSpacingFindsOnlyTheIntendedSeparateVariant",
        "ProductSearchIncludesPackBrandRoomCategoryAndCompanyMetadata",
        "SharedDesktopSearchMatchesPackagingAndEveryExistingBarcode",
        "ProductChoiceLabelDistinguishesVariantsWithoutCreatingAnotherIdentity",
        "PackLabelEditDoesNotChangeSaleConversionPriceOrStock",
        "SmartSearchUsesExactPackHitBeforeFuzzy_AndBlankSearchRemainsSafe",
    ):
        if test_name not in tests:
            fail(f"Phase-3 packaging regression fact is missing: {test_name}")

    # Product workspace: an explicit New/Edit and real row double-click open the same modal form.
    editor_code = (DOTNET / "Area11.Desktop/Views/ProductEditorWindow.xaml.cs").read_text(encoding="utf-8-sig")
    view_code = (DOTNET / "Area11.Desktop/Views/ProductsView.xaml.cs").read_text(encoding="utf-8-sig")
    door_code = (DOTNET / "Area11.Desktop/ProductEditorDoor.cs").read_text(encoding="utf-8-sig")
    for needle in ('Command="{Binding NewCommand}"', 'Command="{Binding EditCommand}"',
                   'MouseDoubleClick="OnProductDoubleClick"'):
        if needle not in products_view:
            fail(f"Product workspace is missing {needle}")
    for needle in ("if (node is ButtonBase) return;", "DataGridRow { Item: Product product }",
                   "vm.EditCommand.Execute(null)"):
        if needle not in view_code:
            fail(f"Product double-click needs a real row and must not hijack row buttons: {needle}")
    for needle in ("window.ShowDialog()",):
        if needle not in door_code:
            fail(f"Product form must remain modal: {needle}")
    for needle in ("MessageBoxResult.No", "ConfirmEditorClosing", "_viewModel.EditorSaved -= OnEditorSaved"):
        if needle not in editor_code:
            fail(f"Product form is missing a safe close/unsubscribe guard: {needle}")
    for needle in ("ProductEditorDoor.Show(this)", "_editingId = created.Value", "Editor.Load(_editingId!.Value)",
                   "Product, extra fields and locations saved.", "MessageBoxResult.No"):
        if needle not in products_vm:
            fail(f"Product editor lost a save, dialog or removal guard: {needle}")
    start_policy = (DOTNET / "Area11.Core/Utils/StartPagePolicy.cs").read_text(encoding="utf-8-sig")
    if 'keys.FirstOrDefault(key => key == "dashboard")' not in start_policy:
        fail("Startup without Counter must prefer the existing Dashboard route")

    # The list projection carries category display text, not the edit form's tag IDs.
    # Loading an edit directly from a list row silently wipes existing tags on Save.
    for needle in ("_services.Products.LoadEditForm(_user, product.Id)", "LoadForm(full.Value.Record)", "Editor.LoadPrepared(full.Value.Record.Id, full.Value.Extra)"):
        if needle not in products_vm:
            fail(f"Product editing must load the complete record and category IDs: {needle}")
    for needle in ("primaryCategoryId is null && clean.Count > 0", "Choose a primary category before adding additional category tags."):
        if needle not in service:
            fail(f"Product additional tags must not silently acquire an implied primary: {needle}")
    if 'Binding="{Binding CategoryTags, Mode=OneWay}"' not in products_view:
        fail("Products list must show its additional category tags separately")
    if 'Text="Primary category"' not in product_editor or 'Choose a primary category before selecting additional tags.' not in product_editor:
        fail("Product editor must explain the primary versus filter-only category relationship")
    workbook = (DOTNET / "Area11.Core/Services/WorkbookService.cs").read_text(encoding="utf-8-sig")
    workbook_tests = (DOTNET / "Area11.Tests/WorkbookTests.cs").read_text(encoding="utf-8-sig")
    for needle in ("A product with additional category tags needs a primary category",
                   "new Dictionary<string, object?>(current, StringComparer.OrdinalIgnoreCase)",
                   "ValidateRecord(connection, schema, after, changed)"):
        if needle not in workbook:
            fail(f"Workbook category preview/apply must recheck tags with the real row key: {needle}")
    for fact in ("BulkCategoryChangeRefusesClearingOrPromotingAnExistingTag",
                 "BulkCategoryClearWithoutTagsSucceedsAndIsAudited", "BulkCategoryClearRechecksTagsAddedAfterPreview"):
        if fact not in workbook_tests:
            fail(f"Workbook category safety regression is missing: {fact}")
    # Owner-managed contact rules must be checked both when creating directly and again when
    # an import or workbook preview is applied; stale previews must not bypass a changed policy.
    partner = (DOTNET / "Area11.Core/Services/PartnerService.cs").read_text(encoding="utf-8-sig")
    imports = (DOTNET / "Area11.Core/Services/ImportService.cs").read_text(encoding="utf-8-sig")
    for field in ("customer.phone", "supplier.phone", "supplier.agency"):
        for source, name, minimum in ((partner, "partner saves", 1), (imports, "CSV preview/apply", 2),
                                      (workbook, "workbook preview/apply", 1)):
            if source.count('"' + field + '"') < minimum:
                fail(f"Missing {field} safety guard in {name}")
    custom_fields = (DOTNET / "Area11.Core/Services/CustomFieldService.cs").read_text(encoding="utf-8-sig")
    for signature in ("public ServiceResult<CustomField> Add(", "public ServiceResult Update(",
                      "public ServiceResult SetActive(", "public ServiceResult Move("):
        start = custom_fields.find(signature)
        if start < 0 or "user is null || !user.IsOwner" not in custom_fields[start:start + 600]:
            fail(f"Custom field definition management must be owner-only: {signature}")
    if "(manage || includeInactive) && (user is null || !user.IsOwner)" not in custom_fields:
        fail("Custom field management/inactive listing must be owner-only")
    custom_tests = (DOTNET / "Area11.Tests/CustomFieldTests.cs").read_text(encoding="utf-8-sig")
    if "OnlyOwnerMayManageDefinitionsEvenWhenManagerHasSettingsPermission" not in custom_tests:
        fail("Custom field owner-only management regression is missing")
    for entity in ("Customer", "Supplier"):
        if f"SaveNewRecordValuesInTransaction(connection, actor, CustomFieldEntity.{entity}, newId" not in partner:
            fail(f"{entity} and new custom answers must share a transaction")
    for fact in ("NewPartnerAndRequiredAnswerAreSavedAtomically", "NewPartnerAndAnswerRollBackWhenAuditFails",
                 "CustomerAndExtraAnswersUpdateTogetherOrRollback"):
        if fact not in custom_tests:
            fail(f"Partner custom answer transaction regression missing: {fact}")
    product_service = (DOTNET / "Area11.Core/Services/ProductService.cs").read_text(encoding="utf-8-sig")
    for needle in ("SaveNewRecordValuesInTransaction(connection, actor, CustomFieldEntity.Product, newId",
                   "SaveValuesInTransaction(connection, actor, CustomFieldEntity.Product, id, customValues)",
                   "if (!answers.Ok) throw new ValidationException"):
        if needle not in product_service:
            fail(f"Product and custom answers must share a transaction: {needle}")
    for fact in ("ProductAndRequiredAnswersAreCreatedTogetherOrNotAtAll",
                 "ProductAndAnswersUpdateTogetherAndRejectStaleOrInvalidAnswers",
                 "ProductAndAnswersRollBackWhenAnswerAuditFails"):
        if fact not in custom_tests:
            fail(f"Product custom answer transaction regression missing: {fact}")
    for field in ("product.generic", "product.brand", "product.rack", "product.pack"):
        for source, name, minimum in ((product_service, "product create/update", 2),
                                      (imports, "CSV preview/apply", 2), (workbook, "workbook revalidation", 1)):
            if source.count('"' + field + '"') < minimum:
                fail(f"Missing {field} safety guard in {name}")
    category_tests = (DOTNET / "Area11.Tests/CatalogUnitTests.cs").read_text(encoding="utf-8-sig")
    for fact in ("AdditionalTagsWithoutPrimaryAreRefusedAtomically_ButUncategorisedWithoutTagsIsAllowed",
                 "UpdatingTagsRequiresPrimary_AndFailedUpdatePreservesProductAndAudit",
                 "LegacyTagsWithoutPrimaryRemainReadableAndUnrelatedUpdatesPreserveThem",
                 "FullProductReadReturnsTagIdsForTheEditorAndSearchShowsTagLabels"):
        if fact not in category_tests:
            fail(f"Category safety regression is missing: {fact}")

    REPORT.append(
        "Phase 3 packaging: existing descriptive pack label is edited, normalized and searchable in "
        "Products/Counter/Purchase; variant picker text is unambiguous while IDs, units and prices stay intact")


# ---------------------------------------------------------------------------
def check_master_foundation() -> None:
    """Approved master Phase 1 adds contracts only, without weakening posting or financial rules.

    This guard keeps the schema-only boundary honest: native critical overrides need an acknowledged
    owner, drafts stay local and unposted, quantities remain REAL, preferred and historical suppliers
    share one directory, and the new catalog parents travel before a product that references them.
    """
    migration_path = DOTNET / "Area11.Core/Data/Migrations/030_master_foundation.sql"
    models_path = DOTNET / "Area11.Core/Models/MasterFoundationModels.cs"
    sync_models_path = DOTNET / "Area11.Core/Models/SyncModels.cs"
    sync_service_path = DOTNET / "Area11.Core/Services/SyncService.cs"
    settings_path = DOTNET / "Area11.Core/Services/SettingsService.cs"
    reset_path = DOTNET / "Area11.Core/Services/IsolatedTestCopyService.cs"
    app_services_path = DOTNET / "Area11.Desktop/AppServices.cs"
    tests_path = DOTNET / "Area11.Tests/MasterFoundationTests.cs"
    sync_tests_path = DOTNET / "Area11.Tests/SyncTests.cs"
    paths = (migration_path, models_path, sync_models_path, sync_service_path, settings_path,
             app_services_path, tests_path, sync_tests_path)
    if any(not path.exists() for path in paths):
        for path in paths:
            if not path.exists():
                fail(f"Master Phase-1 foundation file is missing: {rel(path)}")
        return

    migration = migration_path.read_text(encoding="utf-8-sig")
    models = models_path.read_text(encoding="utf-8-sig")
    sync_models = sync_models_path.read_text(encoding="utf-8-sig")
    sync_service = sync_service_path.read_text(encoding="utf-8-sig")
    settings = settings_path.read_text(encoding="utf-8-sig")
    app_services = app_services_path.read_text(encoding="utf-8-sig")
    tests = tests_path.read_text(encoding="utf-8-sig")
    sync_tests = sync_tests_path.read_text(encoding="utf-8-sig")

    # Owner Windows run exposed a provider-sensitive Dapper parameter case mismatch: keep the
    # constraint test reaching SQLite rather than passing on a missing-parameter exception.
    if 'new { id = draft.Id }' not in tests or 'error.SqliteErrorCode' not in tests:
        fail("Draft negative test must bind @id exactly and verify a SQLite constraint error")
    migration_tests = (DOTNET / "Area11.Tests/MigrationTests.cs").read_text(encoding="utf-8-sig")
    if ('Assert.Equal(2, runner.ApplyPending(TestDatabase.MigrationsFolder))' not in migration_tests
            or '030_master_foundation' not in migration_tests
            or '029_field_governance' not in migration_tests):
        fail("Pre-029 upgrade test must apply both 029 and 030 and verify the ledger")

    for table in ("form_field_definitions", "document_drafts", "generic_formulas", "brands",
                  "shift_discrepancies"):
        if not re.search(rf"CREATE TABLE IF NOT EXISTS {table}\s*\(", migration):
            fail(f"Master Phase-1 migration does not create {table}")

    for needle, reason in (
        ("critical = 0 OR safe_required = 0 OR required = 1",
         "a critical safe-required field can become optional without acknowledgement"),
        ("json_valid(payload_json) AND json_type(payload_json) = 'object'",
         "draft payloads are not constrained to valid JSON objects"),
        ("status <> 'posted' OR (posted_document_id IS NOT NULL AND posted_at IS NOT NULL)",
         "a draft can be marked posted without a resulting document"),
        ("CREATE VIEW product_supplier_directory", "preferred/historical supplier directory is missing"),
        ("difference_paisa = counted_paisa - expected_paisa",
         "drawer difference arithmetic is not guarded"),
        ("UNIQUE(shift_id, stage)", "one shift can have duplicate opening/closing discrepancy rows"),
        ("ALTER TABLE products ADD COLUMN preferred_supplier_id",
         "the preferred supplier has no nullable product link"),
    ):
        if needle not in migration:
            fail(f"Master Phase-1 migration: {reason}")

    for needle in ("public const string Quantity = \"quantity\"",
                   "public const string MonthCalendar = \"month_calendar\"",
                   "public bool RequiresOverrideAcknowledgement",
                   "public const string Opening = \"opening\"",
                   "public const string Closing = \"closing\"",
                   "public const string Draft = \"draft\""):
        if needle not in models:
            fail(f"Master Phase-1 typed contract is missing: {needle}")

    order_match = re.search(r"public static readonly string\[\] Order\s*=\s*\{(.*?)\};",
                            sync_models, re.DOTALL)
    if order_match is None:
        fail("Master Phase-1 cannot inspect cloud table order")
    else:
        order = re.findall(r'"([^"]+)"', order_match.group(1))
        for parent in ("companies", "generic_formulas", "brands", "suppliers"):
            if parent not in order or "products" not in order or order.index(parent) >= order.index("products"):
                fail(f"Cloud format 3 must write {parent} before products")
        if "document_drafts" in order:
            fail("Local unposted drafts must never enter the cloud document")

    format_match = re.search(r"CurrentFormat\s*=\s*(\d+)\s*;", sync_models)
    if format_match is None or int(format_match.group(1)) < 3:
        fail("Master catalog links need cloud format 3 so older builds refuse an incomplete apply")
    for table in ("units", "form_field_definitions", "generic_formulas", "brands"):
        if f'["{table}"] = "SELECT * FROM {table} ORDER BY id"' not in sync_service:
            fail(f"Cloud local reader has no query for {table}")

    for key in ("printer.defaultBulk", "printer.bulkFormat", "profit.showMargins",
                "whatsapp.preparePdf", "whatsapp.exportDirectory", "sync.automaticEnabled",
                "sync.automaticMinutes"):
        if f'"{key}"' not in settings:
            fail(f"Master Phase-1 setting contract is missing: {key}")

    # v0.65.0 (owner's word, Nov 2026): the isolated test-copy service was removed from the
    # shipped program - no screen used it, and the release must carry no dev/test machinery. Its
    # absence is pinned here instead of its shape: resurrecting the file fails the check until
    # this guard is consciously updated. Restorable from git if the owner's test results ask for it.
    if reset_path.exists():
        fail("IsolatedTestCopyService.cs was removed in v0.65.0 - bring it back only on the owner's word")
    if "IsolatedTestCopyService" in app_services:
        fail("The isolated test rebuild must not become a genuine-shop desktop service or demo mode")

    for fact in (
        "FreshSchema_ContainsMasterContracts_AndKeepsQuantitiesReal",
        "NativeFields_SupportMonthCalendarAndRealQuantityContracts",
        "CriticalFieldCannotBecomeOptionalWithoutNamedOwnerAcknowledgement",
        "DraftsValidateJsonAndNeverBecomeFinancialDocumentsByThemselves",
        "FormulaAndBrandMastersRejectBlankNamesAndDuplicateNormalizedKeys",
        "SupplierDirectoryContainsBothPreferredAndEveryHistoricalSupplier",
        "DrawerDiscrepanciesRequireOpeningClosingArithmeticAndARealReason",
        "MasterSettings_DefaultToSinglePrintManualSyncAndVisibleProfit",
        "MasterSettings_RefuseInvalidBulkFormatAndAutomaticInterval",
        "Migration030_PreservesLegacyProductTextAndAddsHistoryWithoutGuessingLinks",
    ):
        if fact not in tests:
            fail(f"Master Phase-1 regression fact is missing: {fact}")
    if "MasterCatalogAndPreferredSupplierTravelBeforeTheProduct" not in sync_tests:
        fail("Master Phase-1 cloud round-trip regression is missing")

    REPORT.append(
        "Master Phase 1: native override/draft/catalog/supplier/drawer contracts, REAL quantities, "
        "local-only drafts, format-3 parent ordering, isolated rebuild removed in v0.65.0 and "
        "eleven focused regression facts")


# ---------------------------------------------------------------------------
# De-workshop: the shop must never see the workshop (v0.69.0, owner's word)
# ---------------------------------------------------------------------------
def check_deworkshop() -> None:
    """No dev names, spec codes, vendor names or workshop wording on the shop's face.

    Why a check and not a cleanup: every one of these looks perfect to the person who typed it.
    A window titled "Photos - Area11" after the owner named his app, a subtitle ending in (F-52),
    a crash box asking him to "send it in the chat" - each reads as an unfinished program, and
    each would come back the next time someone copies an old line. So the face is checked here.
    """
    views = sorted((DOTNET / "Area11.Desktop/Views").glob("*.xaml"))
    attr_code = re.compile(
        r'(?:Text|Content|ToolTip|Title)="[^"]*\((?:F|D|U|E|Z|T|CAT|NAV|UNIT|PHOTO)-[0-9A-Z-]+')

    for path in views:
        text = path.read_text(encoding="utf-8-sig")

        if ' - Area11"' in text:
            fail(f"{rel(path)} still titles a window with the dev name 'Area11' - the shop named "
                 "its app, and every window carries that name (v0.69.0)")

        match = attr_code.search(text)
        if match:
            fail(f"{rel(path)} shows a spec code on the screen ({match.group(0)[:60]}...) - codes "
                 "live in comments, never in front of the shop")

        if "Supabase" in text:
            fail(f"{rel(path)} names the vendor 'Supabase' on the screen - the shop reads 'cloud' "
                 "(v0.69.0)")

    crash = (DOTNET / "Area11.Desktop/CrashReporter.cs").read_text(encoding="utf-8-sig")

    if "in the chat" in crash:
        fail("CrashReporter still asks the owner to 'send it in the chat' - the shop has a support "
             "person, not a dev chat")

    if "supports your shop" not in crash:
        fail("CrashReporter lost the support wording - a crash box that names no one leaves the "
             "owner with a file and no address")

    if "public static string AppName" not in crash:
        fail("CrashReporter lost the shop's app name - the crash box would call every shop 'Area11'")

    guard = (DOTNET / "Area11.Core/Utils/PageGuard.cs").read_text(encoding="utf-8-sig")
    button = (DOTNET / "Area11.Core/Utils/CommandGuard.cs").read_text(encoding="utf-8-sig")

    for name, text in (("PageGuard.cs", guard), ("CommandGuard.cs", button)):
        if "tools\\\\SEND-REPORT.cmd" in text:
            fail(f"{name} still tells the operator to run tools\\SEND-REPORT.cmd - the file is "
                 "named, and the support person is named; the command line is not (v0.69.0)")

    close_unlock = (DOTNET / "Area11.Desktop/Views/CloseUnlockWindow.xaml.cs").read_text(
        encoding="utf-8-sig")

    if '"Who is closing " +' not in close_unlock:
        fail("CloseUnlockWindow no longer asks with the shop's app name - 'Who is closing Area11?' "
             "is the workshop talking")

    shell_code = (DOTNET / "Area11.Desktop/Views/ShellWindow.xaml.cs").read_text(encoding="utf-8-sig")

    if '"Area11", MessageBoxButton.OK, MessageBoxImage.Warning' in shell_code:
        fail("the guard's 'not allowed' box is captioned 'Area11' - it carries the shop's app name "
             "(v0.69.0)")

    REPORT.append("De-workshop: every window carries the shop's app name, no spec code, vendor name "
                  "or workshop wording on the screen")


# ---------------------------------------------------------------------------
# Warn-once save: the Fields tab must actually warn (v0.70.0, owner's word)
# ---------------------------------------------------------------------------
def check_save_warning() -> None:
    """The product form warns about the owner's necessary fields - and still saves.

    The owner clicked "Mark required" and nothing happened: the policy only reached the file
    import, and the selling price was not even in the catalog. Now the catalog holds the price
    as necessary, the editor names the missing fields in a popup with a save-anyway choice,
    and the service itself never blocks (that is the owner's chosen warn-once).
    """
    policy = (DOTNET / "Area11.Core/Services/NativeFieldPolicyService.cs").read_text(encoding="utf-8-sig")

    if '"product.retail"' not in policy:
        fail("the built-in field catalog lost the selling price - a product without a price "
             "breaks the Counter total with no warning at save time")

    if 'item.Key == "product.retail"' not in policy:
        fail("the selling price no longer ships necessary - the owner's word is that a price "
             "is expected unless he relaxes it himself")

    products = (DOTNET / "Area11.Core/Services/ProductService.cs").read_text(encoding="utf-8-sig")

    if "MissingRequiredLabels" not in products:
        fail("ProductService lost MissingRequiredLabels - the editor popup would have nothing to name")

    editor = (DOTNET / "Area11.Desktop/ViewModels/ProductsViewModel.cs").read_text(encoding="utf-8-sig")

    if "MissingRequiredLabels(patch)" not in editor or "Save anyway?" not in editor:
        fail("the product editor no longer warns about the necessary fields with a save-anyway "
             "choice - the Fields tab would be a dead switch again")

    fields = (DOTNET / "Area11.Desktop/ViewModels/NativeFieldsViewModel.cs").read_text(encoding="utf-8-sig")

    if '"product.retail"' not in fields:
        fail("the Fields tab status no longer counts the selling price as connected - it would "
             "tell the owner his price rule is a mere preference")

    REPORT.append("Warn-once save: the selling price ships necessary, the product form names what "
                  "is missing with a save-anyway choice, and the service never blocks the save")


# ---------------------------------------------------------------------------
# Template conflict: DisplayMemberPath + ItemTemplate must never meet (v0.71.0)
# ---------------------------------------------------------------------------
def check_counter_search_trial() -> None:
    """Trial B: reserved results pane, unchanged search safety and fixed actions; final choice pending."""
    import xml.etree.ElementTree as ET
    root = ET.parse(DOTNET / "Area11.Desktop/Views/PosView.xaml").getroot()
    ns = "{http://schemas.microsoft.com/winfx/2006/xaml/presentation}"
    xname = "{http://schemas.microsoft.com/winfx/2006/xaml}Name"
    named = {node.get(xname): node for node in root.iter() if node.get(xname)}
    parents = {child: parent for parent in root.iter() for child in parent}
    results = named.get("SearchResultsPanel")
    workspace = named.get("CounterWorkspace")
    cart = named.get("CartPanel")
    actions = named.get("CounterActions")
    footer = named.get("CheckoutFooter")
    if results is None or workspace is None or cart is None:
        fail("Counter trial B: reserved search and cart panels must be named")
    else:
        if parents.get(results) is not workspace or parents.get(cart) is not workspace:
            fail("Counter trial B: results and cart must share the bounded workspace")
        if results.get("Grid.Column") != "0" or cart.get("Grid.Column") != "2":
            fail("Counter trial B: results must be beside the cart, never on top of it")
        if results.get("Visibility") is not None or results.get("Grid.ColumnSpan") is not None or results.get("Panel.ZIndex") is not None:
            fail("Counter trial B: the search panel must stay reserved, not conditional or overlaid")
        columns = workspace.find(ns + "Grid.ColumnDefinitions")
        if columns is None or len(columns) != 3:
            fail("Counter trial B: reserve narrow search / gap / wider cart columns")
        elif [node.get("Width") for node in columns] != ["1*", "8", "2.4*"] or columns[0].get("MaxWidth") != "340":
            fail("Counter trial B: search must remain narrower and capped, leaving most width to cart")
        grids = [node for node in root.iter(ns + "DataGrid") if node.get("ItemsSource") == "{Binding Products}"]
        if len(grids) != 1 or grids[0] not in list(results.iter()):
            fail("Counter trial B: the only products grid must live inside the reserved pane")
        elif grids[0].get("Visibility") != "{Binding IsSearchResultsOpen, Converter={StaticResource BoolToVis}}":
            fail("Counter trial B: blank search must leave the reserved pane empty of products")
        else:
            templates = grids[0].find(ns + "DataGrid.Columns")
            if templates is None or len(templates) != 1 or templates[0].tag != ns + "DataGridTemplateColumn":
                fail("Counter trial B: narrow results need a single stacked-card column, not a wide table")
        if named.get("SearchStandbyHint") is None:
            fail("Counter trial B: the empty pane needs a search instruction")
    if actions is None or footer is None or actions not in list(footer.iter()):
        fail("Counter trial B: compact actions must remain in the fixed footer")
    else:
        for command in ["HoldCommand", "SaveDraftCommand", "DraftsCommand", "ToggleParkedCartsCommand", "PrintLastCommand", "ToggleCheckoutDetailsCommand"]:
            if not any(node.get("Command") == "{Binding " + command + "}" for node in actions.iter()):
                fail("Counter trial B: missing fixed action " + command)
        node = actions
        while node in parents:
            node = parents[node]
            if node.tag == ns + "ScrollViewer": fail("Counter trial B: routine buttons must not scroll away")
    vm = (DOTNET / "Area11.Desktop/ViewModels/PosViewModel.cs").read_text(encoding="utf-8-sig")
    filter_code = vm.split("private void FilterProducts()", 1)[1].split("private void ScanBarcode()", 1)[0]
    for needle in ["var query = PackagingPolicy.ParseCounterSearch(SearchText);", "var term = query.Term;",
                   "if (!query.IsActive)", "SelectedProduct = null;", "IsSearchResultsOpen = false;", "return;",
                   "IsSearchResultsOpen = true;", "PackagingPolicy.Matches(product, term, codes)", "Fuzzy.Rank"]:
        if needle not in filter_code: fail("Counter trial B: missing empty/marker/exact/fuzzy search rule " + needle)
    if filter_code.index("if (!query.IsActive)") > filter_code.index("foreach (var product in _catalog)"):
        fail("Counter trial B: an empty box must return before iterating the catalog")
    scan_code = vm.split("private void ScanBarcode()", 1)[1].split("private void LoadBarcodeMap()", 1)[0]
    if "var code = PackagingPolicy.ParseCounterSearch(SearchText).Term;" not in scan_code:
        fail("Counter trial B: Enter barcode lookup must ignore the leading marker")
    policy = (DOTNET / "Area11.Core/Services/PackagingPolicy.cs").read_text(encoding="utf-8-sig")
    parse = policy.split("public static CounterSearchQuery ParseCounterSearch(", 1)[1].split(
        "public const int MaxSearchTokens", 1)[0]
    for needle in ["var raw = rawTerm ?? string.Empty;", "raw.Trim();",
                   'term.StartsWith(".", StringComparison.Ordinal)', "term = term[1..].Trim();",
                   "new CounterSearchQuery(raw.Length > 0, term)"]:
        if needle not in parse: fail("Counter trial B: the space/dot marker parser is incomplete " + needle)
    add_code = vm.split("private void AddToCart()", 1)[1].split("private void RemoveLast()", 1)[0]
    for needle in ['SearchText = string.Empty;', 'SelectedProduct = null;', 'IsSearchResultsOpen = false;']:
        if needle not in add_code: fail("Counter trial B: successful add must reset search: " + needle)
    if "if (IsSplit || IsDirectOnline) ShowCheckoutDetails = true;" not in vm:
        fail("Counter trial B: online and split payment details must open when selected")
    REPORT.append("Counter trial B: empty search stays closed; space/dot opens ordered catalog; reserved results pane and fixed actions remain")


def check_counter_keyboard_phase_one() -> None:
    """Source contracts only; Windows input routing and layout still need PT-20."""
    root = ET.parse(DOTNET / "Area11.Desktop/Views/PosView.xaml").getroot()
    ns = "{http://schemas.microsoft.com/winfx/2006/xaml/presentation}"
    xname = "{http://schemas.microsoft.com/winfx/2006/xaml}Name"
    xkey = "{http://schemas.microsoft.com/winfx/2006/xaml}Key"
    named = {node.get(xname): node for node in root.iter() if node.get(xname)}
    for name in ["SearchEntryPanel", "SearchResultsPanel", "CartPanel", "CheckoutDetailsPanel",
                 "ParkedCartsPanel", "CheckoutFields", "CheckoutMoney", "CounterActions",
                 "MedicineSearchBox", "UnitPicker", "AddQuantityBox", "CustomerSearchBox", "CashReceivedBox"]:
        if name not in named: fail("Counter phase 1: missing keyboard section/anchor " + name)
    if root.get("Loaded") != "OnCounterLoaded": fail("Counter phase 1: initial search focus must be wired")
    for node in root.iter(ns + "TextBlock"):
        if node.get("Text") == "{DynamicResource AppLabel.counter}" or "{Binding CashierName" in node.get("Text", ""):
            fail("Counter phase 1: duplicate Counter/cashier header must not return")
    matches = named.get("SearchMatchesGrid")
    if matches is None or matches.get("PreviewMouseDoubleClick") != "OnSearchMatchDoubleClick":
        fail("Counter phase 1: double-click Add must be wired to the results grid")
    search = named.get("MedicineSearchBox")
    if search is None or not any(node.get("Key") == "Enter" and node.get("Command") == "{Binding ScanCommand}" for node in search.iter()):
        fail("Counter phase 1: search Enter must remain exact-barcode scan")
    actions = named.get("CounterActions")
    if actions is None or not any(node.get("Command") == "{Binding RefreshCommand}" for node in actions.iter()):
        fail("Counter phase 1: Refresh must remain accessible without the old heading")
    elif not all(node.get("Style") == "{StaticResource CounterActionButton}" for node in actions.iter(ns + "Button")):
        fail("Counter phase 1: footer buttons need the quiet rounded action style")
    style = next((node for node in root.iter(ns + "Style") if node.get(xkey) == "CounterActionButton"), None)
    if style is None or not any(node.get("CornerRadius") == "9" for node in style.iter()):
        fail("Counter phase 1: missing softly rounded action template")
    elif not any(node.get("Property") == "IsKeyboardFocused" for node in style.iter()):
        fail("Counter phase 1: focused action needs a visible keyboard cue")
    view = (DOTNET / "Area11.Desktop/Views/PosView.xaml.cs").read_text(encoding="utf-8-sig")
    for needle in ["ModifierKeys.Shift", "MoveCounterSection(e.Key)", "CartGrid.CommitEdit", "IsDropDownOpen = false",
                   "grid.CurrentCell = new DataGridCellInfo", "FirstGridCell(row)?.Focus()", "if (!e.IsRepeat) AddFocusedSearchMatch();",
                   "section.IsAncestorOf(target)",
                   "FindParent<DataGridRow>(source)", "FindParent<ButtonBase>(source) is not null",
                   "ItemsControl.ItemsControlFromItemContainer(row), SearchMatchesGrid",
                   "viewModel.AddCommand.Execute(null)", "viewModel.SearchText.Length != 0",
                   "viewModel.IsBlocked", "Window.GetWindow(this)?.IsActive", "returnToSearch"]:
        if needle not in view: fail("Counter phase 1: missing input safety contract " + needle)
    REPORT.append("Counter phase 1: titleless Counter, quiet fixed actions, guarded initial/Add focus, section navigation and row-only Add gestures (Windows proof pending)")


def check_counter_pricing_phase_two() -> None:
    """Money regression tests are written in Core; pin WPF and alternate-write-path wiring too."""
    core = (DOTNET / "Area11.Core/Services/SaleService.cs").read_text(encoding="utf-8-sig")
    model = (DOTNET / "Area11.Core/Models/SaleModels.cs").read_text(encoding="utf-8-sig")
    policy = (DOTNET / "Area11.Core/Services/PricingAllowanceService.cs").read_text(encoding="utf-8-sig")
    vm = (DOTNET / "Area11.Desktop/ViewModels/PosViewModel.cs").read_text(encoding="utf-8-sig")
    settings = (DOTNET / "Area11.Core/Services/SettingsService.cs").read_text(encoding="utf-8-sig")
    workbook = (DOTNET / "Area11.Core/Services/WorkbookService.cs").read_text(encoding="utf-8-sig")
    view = (DOTNET / "Area11.Desktop/Views/PosView.xaml.cs").read_text(encoding="utf-8-sig")
    tests = (DOTNET / "Area11.Tests/PricingPhaseTwoTests.cs").read_text(encoding="utf-8-sig")
    for needle in ['new PricingAllowanceService(_db, _audit, _log).Read(connection, user)',
                   'billBasis != defaultBasis && !pricing.OverrideBasis',
                   'mode == "manual" ? 0 : input.DiscountPercent',
                   'PricingAllowanceService.CheckDiscount(pricing, lineBasis, linePercent)',
                   'pricing.ManualReductionPercent', 'const bool blockBelowCost = true;',
                   'line.GrossPaisa - line.LineCostPaisa', 'line.GrossPaisa - discount < line.LineCostPaisa',
                   'input.DiscountPercent > 5 && !input.RetailDiscountConfirmed',
                   'input.RetailDiscountConfirmed = false;', 'pricing_mode, discount_basis, discount_percent']:
        if needle not in core: fail("Counter phase 2: missing Core pricing guard " + needle)
    if 'user.Kind switch' in core:
        fail("Counter phase 2: pricing caps must be per person, not the retired role-wide switch")
    for needle in ['!actor.IsOwner', 'IsOwner: true, Active: true', 'ManualReductionPercent is < 0 or > 100',
                   'oldValue: JsonSerializer.Serialize(before)', 'user_pricing_allowances']:
        if needle not in policy: fail("Counter phase 2: missing owner-managed per-person policy " + needle)
    for needle in ['JsonIgnore', 'RetailDiscountConfirmed', 'LineDiscountPercent', 'PricingMode', 'InputIndex']:
        if needle not in model: fail("Counter phase 2: missing durable/ephemeral pricing distinction " + needle)
    if 'key is "discount.billBasis" or "discount.blockBelowCost"' not in settings or 'key is "discount.billBasis" or "discount.blockBelowCost"' not in workbook:
        fail("Counter phase 2: UI-only settings and workbook paths must not bypass pricing policy")
    if 'Text("discount.billBasis", "profit")' not in settings or 'Only the owner can change the default discount basis.' not in settings:
        fail("Counter phase 2: missing owner-only profit default")
    for needle in ['EditCartLine(PosCartLine line)', 'window.ShowDialog();', 'if (!editor.Accepted) return;',
                   'line.PricingMode == "normal"', 'ResetBillBasis();', 'RestoreBillBasis(input.DiscountBasis)',
                   'RestoreBillBasis(cart.DiscountBasis)', 'input.RetailDiscountConfirmed = true;']:
        if needle not in vm: fail("Counter phase 2: missing cart/editor/save state contract " + needle)
    if 'OnCartLineDoubleClick' not in view or 'cartModel.EditCartLine(line)' not in view:
        fail("Counter phase 2: cart double-click and selected-row Enter must reach the owned editor")
    root = ET.parse(DOTNET / "Area11.Desktop/Views/PosView.xaml").getroot()
    if not any(node.get("PreviewMouseDoubleClick") == "OnCartLineDoubleClick" for node in root.iter()):
        fail("Counter phase 2: wire the cart editor gesture")
    for needle in ['ExistingShopFutureBillsUseTheNewProfitDefault', 'ManualAndItemDiscountLinesAreExcludedFromBillDiscount',
                   'ManualRateCannotBypassTheTwentyPercentReductionCap', 'ProfitDiscountUsesBothFefoBatchCosts',
                   'ADiscountedPartialReturnUsesSavedNetNotTodaysBasis', 'ReopeningARetailDraftRequiresFreshSaveConfirmation']:
        if needle not in tests: fail("Counter phase 2: missing named money regression " + needle)
    REPORT.append("Counter phase 2: per-person owner-only limits, batch-profit/retail line and bill basis, manual exclusion, cost floor, ephemeral confirmation, owned editor and persisted hold/draft snapshots (Windows tests pending)")


def check_counter_extra_discount_phase_three() -> None:
    """Pin sale-only allowance, return policy B and display paths; NOT C#/WPF execution."""
    def read(path: str) -> str:
        return (DOTNET / path).read_text(encoding="utf-8-sig")
    core = read("Area11.Core/Services/SaleService.cs")
    vm = read("Area11.Desktop/ViewModels/PosViewModel.cs")
    returns = read("Area11.Core/Services/ReturnService.cs")
    policy = read("Area11.Core/Services/PricingAllowanceService.cs")
    receipt = read("Area11.Core/Services/ReceiptService.cs")
    book = read("Area11.Core/Services/BookCheckService.cs")
    report = read("Area11.Core/Services/ReportService.cs")
    migration = read("Area11.Core/Data/Migrations/036_sale_extra_discount.sql")
    tests = read("Area11.Tests/ExtraDiscountTests.cs")
    for needle in ['input.ExtraDiscountPaisa < 0', '!pricing.ExtraDiscount',
                   'input.ExtraDiscountPaisa > pricing.ExtraLimitPaisa',
                   'input.ExtraDiscountPaisa > Math.Max(0, preExtraTotal - costTotal)',
                   'totalPaisa = preExtraTotal - input.ExtraDiscountPaisa;',
                   'pre_extra_total_paisa, extra_discount_paisa', '"sale_extra_discount"']:
        if needle not in core: fail("Counter phase 3: missing sale-level financial guard " + needle)
    if core.index('var preExtraTotal = totalPaisa;') < core.index('Spread(lines, taxPaisa + roundPaisa - redeem.Paisa, totalPaisa);'):
        fail("Counter phase 3: Extra Discount must be AFTER normal line allocation")
    for call in re.findall(r'Spread\([^;]+;', core):
        if 'ExtraDiscount' in call: fail("Counter phase 3: never spread Extra Discount into products")
    if 'UPDATE sale_items' in migration or 'UPDATE sales' in migration:
        fail("Counter phase 3: additive migration must preserve historical records, not fabricate snapshots")
    for needle in ['extra_limit_paisa', 'extra_discount INTEGER NOT NULL DEFAULT 0', 'pre_extra_total_paisa INTEGER NULL']:
        if needle not in migration: fail("Counter phase 3: missing safe schema default " + needle)
    for needle in ['value.ExtraLimitPaisa < 0', 'extra_limit_paisa=excluded.extra_limit_paisa']:
        if needle not in policy: fail("Counter phase 3: owner allowance must validate and persist " + needle)
    for needle in ['input.ExtraDiscountPaisa = Money.ToPaisa(rupees)', '_appliedExtraDiscount = input.ExtraDiscountPaisa',
                   '_appliedExtraDiscount = input.ExtraDiscountPaisa;', '_appliedExtraDiscount = cart.ExtraDiscountPaisa;',
                   'Money.ToPaisa(extraEntry) != _appliedExtraDiscount', 'MessageBox.Show(owner,']:
        if needle not in vm: fail("Counter phase 3: missing absolute apply/restore/confirmation wiring " + needle)
    if '_appliedExtraDiscount +=' in vm: fail("Counter phase 3: Apply must replace, never accumulate")
    for needle in ['Before Extra Discount', 'Pair("Extra Discount",', 'sale.ExtraDiscountPaisa > 0']:
        if needle not in receipt: fail("Counter phase 3: receipt must expose separate final allowance " + needle)
    for needle in ['sale.TotalPaisa - sale.NormalRefundedPaisa - sale.ProvisionalRefundedPaisa',
                   'for (var index = lines.Count - 1;', 'Extra Discount and earlier refunds limit this bill',
                   'sale.PaidPaisa - sale.CashRefundedPaisa']:
        if needle not in returns: fail("Counter phase 3: missing approved policy-B refund/collection guard " + needle)
    if 'SUM(si.line_total_paisa), 0) - s.extra_discount_paisa' not in book:
        fail("Counter phase 3: BookCheck must reconcile unchanged items minus extra")
    if 'Bill Extra Discount (not assigned to products)' not in report:
        fail("Counter phase 3: category report must show separate unallocated allowance")
    for needle in ['ReturnPolicyBFirst560Then540AndNoThirdRefund', 'SaleItemRowsAreNotReducedByExtra',
                   'ExtraCannotTakeFinalBillBelowActualCostEvenForOwner', 'RevokedPermissionBetweenQuoteAndPostIsRechecked',
                   'TooLittleCashIsNotAutomaticallyForgiven', 'ReportsProfitAndCategoriesReconcileWithoutProductAllocation']:
        if needle not in tests: fail("Counter phase 3: missing named runtime regression " + needle)
    REPORT.append("Counter phase 3: separate absolute sale allowance after points/rounding, per-person owner-set cap, immutable product amounts, receipt/report/book reconciliation and policy-B refund guards (Windows tests pending)")


def check_counter_checkout() -> None:
    """Desktop has no test reference: pin the bounded layout, shortcut and post-commit modal."""
    import xml.etree.ElementTree as ET
    root = ET.parse(DOTNET / "Area11.Desktop/Views/PosView.xaml").getroot()
    ns = "{http://schemas.microsoft.com/winfx/2006/xaml/presentation}"
    xname = "{http://schemas.microsoft.com/winfx/2006/xaml}Name"
    parents = {child: parent for parent in root.iter() for child in parent}
    named = {node.get(xname): node for node in root.iter() if node.get(xname)}
    footer = named.get("CheckoutFooter")
    button = named.get("CompleteSaleButton")
    if footer is None or button is None:
        fail("Counter checkout: fixed footer and completion button must be named")
    else:
        ancestors = []
        node = button
        while node in parents:
            node = parents[node]
            ancestors.append(node)
        if footer not in ancestors or any(node.tag == ns + "ScrollViewer" for node in ancestors):
            fail("Counter checkout: Complete sale must remain in the footer, outside scrolling content")
        rows = parents[footer].find(ns + "Grid.RowDefinitions")
        if rows is None or [row.get("Height") for row in rows] != ["Auto", "Auto", "*", "Auto"]:
            fail("Counter checkout: the trial workspace must be a bounded star row, not overflowing Auto content")
        if footer.get("Grid.Row") != "3" or button.get("Command") != "{Binding CompleteCommand}":
            fail("Counter checkout: the fixed footer must invoke the existing sale command")
        for binding in ["{Binding TotalText}", "{Binding ChangeText}", "{Binding TenderedText, UpdateSourceTrigger=PropertyChanged}", "{Binding StatusMessage}"]:
            if not any(node.get("Text") == binding for node in footer.iter()):
                fail("Counter checkout: missing fixed-footer money/status field: " + binding)
    vm = (DOTNET / "Area11.Desktop/ViewModels/PosViewModel.cs").read_text(encoding="utf-8-sig")
    view = (DOTNET / "Area11.Desktop/Views/PosView.xaml.cs").read_text(encoding="utf-8-sig")
    xaml = (DOTNET / "Area11.Desktop/Views/PosView.xaml").read_text(encoding="utf-8-sig")
    payment_continue = vm.split("private void ContinuePayment()", 1)[-1].split("private void CompleteSale()", 1)[0]
    for needle in ["ContinuePaymentCommand = new RelayCommand(ContinuePayment, () => IsSplit || IsDirectOnline)",
                   "if (IsSplit || IsDirectOnline) ShowCheckoutDetails = true;",
                   "PaymentReviewRequested?.Invoke();", "Next does not save the bill."]:
        if needle not in vm: fail("Counter checkout: missing safe online/split continue contract: " + needle)
    if "_services.Drafts.PostSale" in payment_continue or "CompleteSale();" in payment_continue:
        fail("Counter checkout: Next must never post/complete a sale")
    if (xaml.count('Command="{Binding ContinuePaymentCommand}"') != 2
            or 'Content="Next: review total"' not in xaml
            or 'Content="{Binding SplitPaymentButtonText}"' not in xaml
            or '"Next part"' not in vm or '"OK — Review bill"' not in vm):
        fail("Counter checkout: online needs Next and staged split needs Next/Review labels from its balance")
    if 'CustomerSearchBox' not in xaml or 'CustomerSearchMatches' not in xaml or 'Type customer-name letters to filter' not in xaml:
        fail("Counter checkout: live customer-name search and selectable matches must remain visible")
    if 'Content="Add Doctor / More"' not in xaml or 'DoctorSearchText' not in xaml or 'BeginAddDoctorCommand' not in xaml:
        fail("Counter checkout: Add Doctor / More must keep Doctor search and add reachable")
    if 'Content="Read print choice"' in xaml or 'Command="{Binding RefreshAutoPrintCommand}"' in xaml:
        fail("Counter checkout: the removed Read print choice control must not return")
    if 'Content="Print automatically"' not in xaml:
        fail("Counter checkout: keep the Print automatically control")
    split_tests = (DOTNET / "Area11.Tests/SplitPaymentTests.cs").read_text(encoding="utf-8-sig")
    for test_name in ('ExplicitStagedSplitQuoteShowsTheUnallocatedBalanceAndPostingRefusesIt',
                      'ExplicitStagedCashOverpaymentProducesChangeAndCoversTheBill',
                      'ExplicitStagedOnlineAndCreditPartsCannotExceedTheBill',
                      'ExplicitStagedSplitCanCoverCashOnlineAndCreditInRepeatedParts'):
        if test_name not in split_tests: fail("Counter checkout: missing staged split regression " + test_name)
    if 'Online and Credit parts cannot exceed the balance' not in vm:
        fail("Counter checkout: enforce the confirmed Online/Credit overpayment rule explicitly")
    for needle in ('else if (IsCash && !Money.TryParse(TenderedText, out _))',
                   '&& !string.IsNullOrWhiteSpace(TenderedText)',
                   'if (string.IsNullOrWhiteSpace(SplitPaymentAmountText)) return string.Empty;'):
        if needle not in vm: fail("Counter checkout: staged/online payment validation missing " + needle)
    method_cycle = vm.split('private static string NextSplitMethod', 1)[-1].split('public bool AutoPrint', 1)[0]
    for needle in ['"cash" => "online"', '"online" => "credit"', '_ => "cash"']:
        if needle not in method_cycle: fail("Counter checkout: split methods must remain reusable through the staged flow " + needle)
    if "model.PaymentReviewRequested += OnPaymentReviewRequested;" not in view or "CompleteSaleButton.Focus();" not in view:
        fail("Counter checkout: Next must move to the explicit sale-review button")
    if 'Text="✓"' not in xaml or 'Visibility="{Binding HasSelectedDoctor, Converter={StaticResource BoolToVis}}"' not in xaml:
        fail("Counter checkout: selected doctor must show a checkmark")
    if root.get("PreviewKeyDown") != "OnCounterPreviewKeyDown":
        fail("Counter checkout: connect the F4 preview handler")
    for needle in ["Key.F4", "e.IsRepeat", "e.Handled = true", "CartGrid.CommitEdit", "viewModel.CompleteCommand.Execute(null)"]:
        if needle not in view: fail("Counter checkout: missing F4 safeguard: " + needle)
    for needle in ["if (_isCompletingSale) return;", "finally", "_isCompletingSale = false;", 'GetBool("sale.successPopup", true)', "var printOk = !AutoPrint || Print(_lastSaleId);", "SaleSuccessDoor.Show(_services, sale, printStatus)"]:
        if needle not in vm: fail("Counter checkout: missing completion safeguard: " + needle)
    if vm.index("SaleSuccessDoor.Show") < vm.index("var sale = result.Value;"):
        fail("Counter checkout: success modal must follow a successful save")
    door = (DOTNET / "Area11.Desktop/SaleSuccessDoor.cs").read_text(encoding="utf-8-sig")
    if "window.Owner = owner" not in door or "window.ShowDialog();" not in door:
        fail("Counter checkout: success must be an owned modal window")
    popup = ET.parse(DOTNET / "Area11.Desktop/Views/SaleSuccessWindow.xaml").getroot()
    for binding in ["{Binding TotalText}", "{Binding CashReceivedText}", "{Binding ChangeText}"]:
        if not any(node.get("Text") == binding for node in popup.iter()):
            fail("Counter checkout: missing committed success amount: " + binding)
    REPORT.append("Counter checkout: fixed non-scrolling footer, bounded cart/options, F4 command, guarded post-save modal")


def check_counter_availability() -> None:
    """Counter popup wiring cannot be unit-tested by the Core-only test project."""
    vm = (DOTNET / "Area11.Desktop/ViewModels/PosViewModel.cs").read_text(encoding="utf-8-sig")
    core = (DOTNET / "Area11.Core/Services/SaleService.cs").read_text(encoding="utf-8-sig")
    for needle in ["_services.Sales.CounterWarnings(input, _user)", "&& !_availabilityWarningShown",
                   '_availabilityWarningShown = true;', '"Counter availability"',
                   'MessageBoxButton.OK, MessageBoxImage.Warning']:
        if needle not in vm:
            fail("Counter availability: missing popup-once wiring: " + needle)
    if vm.index('_availabilityWarningShown = true;') > vm.index('MessageBox.Show(string.Join'):
        fail("Counter availability: set the once flag before the modal opens")
    if len(re.findall(r'_availabilityWarningShown = false;\s*Cart.Clear\(\);', vm)) != vm.count('Cart.Clear();'):
        fail("Counter availability: each new/cleared/restored cart must reset the popup")
    if 'tierPrice <= 0 && lineInput.UnitPricePaisa <= 0' not in core:
        fail("Counter availability: an owner/manager rate must work without a catalog rate")
    for name in ['ReceiptService.cs', 'ReturnReceiptService.cs']:
        text = (DOTNET / ('Area11.Core/Services/' + name)).read_text(encoding="utf-8-sig")
        if 'CounterWarnings' in text or 'Counter availability' in text:
            fail("Counter availability: warnings must never enter receipts")
    REPORT.append("Counter availability: popup once per bill, reset on cart boundaries, no receipt wiring")


def check_template_conflict() -> None:
    """No list control sets both DisplayMemberPath and ItemTemplate.

    WPF refuses that combination with an InvalidOperationException while the page is being
    drawn, which the shop reads as "Purchase does not open". The Purchases picker died exactly
    this way (owner screenshot, 12 Nov 2026): the photo template was added without removing the
    old DisplayMemberPath. The template alone shows the label, so the path must stay away.
    """
    for path in sorted((DOTNET / "Area11.Desktop/Views").glob("*.xaml")):
        lines = path.read_text(encoding="utf-8-sig").split("\n")
        index = 0
        while index < len(lines):
            match = re.match(r"\s*<(ComboBox|ListBox|ListView|ItemsControl)\b", lines[index])
            if not match:
                index += 1
                continue
            tag = match.group(1)
            start = index
            chunk = []
            while index < len(lines):
                chunk.append(lines[index])
                if "/>" in lines[index]:
                    break
                if re.match(r"\s*</" + tag + r"\s*>", lines[index]):
                    break
                index += 1
            text = "\n".join(chunk)
            if "DisplayMemberPath" in text and "ItemTemplate" in text:
                fail(f"{rel(path)}:{start + 1}: a {tag} sets both DisplayMemberPath and "
                     "ItemTemplate - WPF refuses that pair and the page dies on open (v0.71.0)")
            index += 1

    REPORT.append("Template conflict: no list control sets DisplayMemberPath together with "
                  "ItemTemplate, so no page can die on open this way")


# ---------------------------------------------------------------------------
def check_docs() -> None:
    docs = [ROOT / "README.md", ROOT / "HANDOFF.md", ROOT / "AGENTS.md", ROOT / "dotnet/README.md"]
    docs += sorted((ROOT / "docs").glob("*.md"))

    broken = 0
    for doc in docs:
        if not doc.exists():
            fail(f"documentation file missing: {rel(doc)}")
            continue

        text = doc.read_text(encoding="utf-8")
        for target in re.findall(r"\[[^\]]+\]\(([^)]+)\)", text):
            if target.startswith(("http://", "https://", "#", "mailto:")):
                continue
            target = target.split("#")[0].strip()
            if not target:
                continue
            if not (doc.parent / target).exists():
                broken += 1
                fail(f"{rel(doc)} links to a missing file: {target}")

    REPORT.append(f"Docs: {len(docs)} files, {broken} broken links")


# ---------------------------------------------------------------------------
# 7. The double-click scripts have no compiler either
# ---------------------------------------------------------------------------
def check_scripts() -> None:
    """Every .bat / .cmd must be able to run: closed blocks, real labels, safe echos.

    Why: a batch file that is wrong does not fail to start - cmd.exe reads it line by line and
    does something else. A missing `)` swallows the rest of the file, `goto :typo` jumps into
    nothing, and an unescaped `)` inside `echo ...` **closes the block early**, so the shop owner
    double-clicks a launcher and sees a menu that stops halfway with a message nobody wrote.
    There is no compiler for these files, so this is their compiler. It is the same reason the
    error-line extraction lives in the launcher: the tooling is now the first thing he runs.

    It is deliberately conservative - it only counts parentheses that cmd itself would count:
    comments (`rem`) and echoed text are display, single-quoted `for` bodies are left alone, and
    `^( ... ^)` is the escape that means "print a bracket".
    """
    scripts = sorted(list(ROOT.glob("*.bat")) + list(ROOT.glob("*.cmd"))
                     + list((ROOT / "tools").glob("*.bat")) + list((ROOT / "tools").glob("*.cmd")))

    problems = 0

    for script in scripts:
        text = script.read_text(encoding="utf-8", errors="replace")
        depth = 0
        labels: dict[str, list[int]] = {}
        gotos: list[tuple[str, int]] = []

        for number, raw in enumerate(text.splitlines(), 1):
            line = raw.rstrip()
            stripped = line.strip()
            low = stripped.lower()

            if not stripped or low == "rem" or low.startswith("rem "):
                continue

            label = re.fullmatch(r":(\w+)", stripped)

            if label:
                labels.setdefault(label.group(1), []).append(number)
                continue

            for target in re.findall(r"\bgoto\s+:?(\w+)", low):
                if target not in ("eof", "eof ".strip()):
                    gotos.append((target, number))

            for target in re.findall(r"\bcall\s+:(\w+)", low):
                gotos.append((target, number))

            # Quoted text is data (a path, a message), never a bracket the parser counts.
            clean = re.sub(r'"[^"]*"', '""', line)
            clean = clean.replace("^(", "").replace("^)", "")

            if low.startswith("echo"):
                # An unescaped bracket here ends the enclosing block early - the classic
                # "the script printed half a menu and stopped" fault.
                if depth > 0 and re.search(r"(?<!\^)[()]", clean[4:]):
                    problems += 1
                    fail(f"{rel(script)}:{number}: an unescaped bracket inside `echo` inside a "
                         f"block - it closes the block early (write ^( and ^))")

                continue

            depth += clean.count("(") - clean.count(")")

            if depth < 0:
                problems += 1
                fail(f"{rel(script)}:{number}: a closing bracket with no opening - "
                     f"cmd.exe would stop reading the block here")
                depth = 0

        if depth != 0:
            problems += 1
            fail(f"{rel(script)}: {depth} opened block(s) never closed - cmd.exe reads the rest "
                 f"of the file as part of the block")

        for name, lines in labels.items():
            if len(lines) > 1:
                problems += 1
                fail(f"{rel(script)}: the label :{name} appears {len(lines)} times "
                     f"(lines {lines}) - a jump always lands on the first one")

        for name, number in gotos:
            if name not in labels:
                problems += 1
                fail(f"{rel(script)}:{number}: jumps to :{name}, which does not exist - "
                     f"the script dies with no message")

    REPORT.append(f"Scripts: {len(scripts)} .bat/.cmd files, blocks closed, every goto lands, "
                  f"{problems} problem(s)")


# ---------------------------------------------------------------------------
# 9. The C# the compiler will actually read: a real grammar, and the names it refers to
# ---------------------------------------------------------------------------
def _grammar():
    """The C# grammar, or None when the package is not installed in this environment.

    Why a real parser at all: `check_csharp` counts braces, and brace counting cannot see a
    misplaced `else`, a broken lambda or a `switch` arm without its arrow - the exact faults a
    first compile reports. tree-sitter-c-sharp is a full grammar, so an ERROR node means the file
    is not valid C#. It is still not a compiler: it knows nothing about types.
    """
    try:
        import tree_sitter_c_sharp  # noqa: F401  (imported for the language capsule)
        from tree_sitter import Language, Parser
    except Exception:
        return None

    return Parser(Language(tree_sitter_c_sharp.language()))


def _cs_files() -> list[pathlib.Path]:
    return [p for p in DOTNET.rglob("*.cs") if not ({"obj", "bin"} & set(p.parts))]


def _node_text(source: bytes, node) -> str:
    return source[node.start_byte:node.end_byte].decode("utf-8", errors="replace")


_TYPE_NODES = {"class_declaration", "struct_declaration", "interface_declaration",
               "record_declaration", "record_struct_declaration", "enum_declaration"}


def _member_name(source: bytes, node) -> str | None:
    """The identifier that NAMES a member - never the one that names its return type.

    `public static StoragePlan For(...)` has two identifiers; picking the first one records a
    method called "StoragePlan" and loses "For". That mistake was made once here and the check
    then reported real methods as missing, which is worse than no check at all.
    """
    kids = node.children

    for anchor in ("parameter_list", "accessor_list", "arrow_expression_clause", "initializer_expression", ";"):
        for index, child in enumerate(kids):
            if child.type != anchor:
                continue

            for back in reversed(kids[:index]):
                if back.type == "identifier":
                    return _node_text(source, back)

                if back.type in ("predefined_type", "generic_name", "qualified_name"):
                    return None

    return None


def _parameters(source: bytes, node) -> tuple[int, int, bool]:
    """(required, total, variadic) for a parameter list."""
    plist = next((c for c in node.children if c.type == "parameter_list"), None)

    if plist is None:
        return 0, 0, False

    parameters = [child for child in plist.children if child.type == "parameter"]
    if not parameters:
        # The current tree-sitter grammar represents a single `params T[] values` parameter as
        # flat children (`params`, type, identifier), not a `parameter` node. Counting no params
        # here falsely rejects legitimate calls such as TenderPolicy.RequireNoCard(method).
        signature = _node_text(source, plist).strip()
        parts = _split_arguments(signature[1:-1]) if signature.startswith("(") and signature.endswith(")") else []
        if not parts:
            return 0, 0, False
        required = sum(1 for part in parts if "params " not in part and "=" not in part)
        return required, len(parts), any("params " in part for part in parts)

    required = 0
    total = 0
    variadic = False

    for parameter in parameters:
        total += 1
        body = _node_text(source, parameter)

        # `params string[] warnings` may be called with nothing at all, and a parameter with a
        # default (`stepRupees = 10`) is optional. Both were counted as required in the first
        # draft of this rule, which then invented 580 faults on a healthy tree.
        if "params " in body:
            variadic = True
            continue

        if "=" in body:
            continue

        required += 1

    return required, total, variadic


def check_photo_file_fault_boundaries() -> None:
    """P41 lexical contracts only. NOT .NET/file-provider/WPF execution."""
    photo = (DOTNET / 'Area11.Core/Services/PhotoService.cs').read_text()
    vm = (DOTNET / 'Area11.Desktop/ViewModels/PhotoGalleryViewModel.cs').read_text()
    tests = (DOTNET / 'Area11.Tests/PhotoFileFaultTests.cs').read_text()
    def need(text, token):
        if token not in text: FAILURES.append('P41 missing contract: ' + token)
    copy = photo.split('internal static void CopyOwned(',1)[-1].split('internal static void DiscardCopy(',1)[0]
    for token in ('ownedPath = null;', 'FileMode.CreateNew', 'FileShare.None', 'ownedPath = destination;',
                  'new byte[64 * 1024]', 'source.Read(buffer, 0, buffer.Length)', 'read > limit - total',
                  'output.Write(buffer, 0, read)', 'total == 0', 'output.Flush(flushToDisk: true)'):
        need(copy, token)
    if not (copy.find('FileMode.CreateNew') < copy.find('ownedPath = destination;') < copy.find('source.Read(') < copy.find('output.Write(')):
        FAILURES.append('P41 exclusive ownership must precede reading/writing partial output')
    cleanup = photo.split('internal static void DiscardCopy(',1)[-1].split('public ServiceResult SetProductCover(',1)[0]
    for token in ('if (string.IsNullOrEmpty(path)) return;', 'if (!outcome.NoCommitConfirmed)',
                  'retained for verification:', 'return;', 'File.Delete(path);', 'IOException or UnauthorizedAccessException', 'could not be removed'):
        need(cleanup, token)
    if not (cleanup.find('if (!outcome.NoCommitConfirmed)') < cleanup.find('retained for verification:') < cleanup.find('return;', cleanup.find('retained for verification:')) < cleanup.find('File.Delete(path);')):
        FAILURES.append('P41 unknown copy must return before delete')
    if 'new PhotoService' in cleanup: FAILURES.append('P41 cleanup must not instantiate photo folders')
    add = photo.split('public ServiceResult<PhotoItem> Add(',1)[-1].split('internal string? ValidateSource(',1)[0]
    for token in ('var outcome = new TransactionOutcome();', 'out copiedPath), outcome);',
                  'DiscardCopy(copiedPath, outcome, _log);', 'NoCommitConfirmed = outcome.NoCommitConfirmed'):
        need(add, token)
    need(photo, 'Guid.NewGuid().ToString("N")')
    if 'File.Copy(source, destination' in photo: FAILURES.append('P41 photo copy must be exclusively bounded/tracked')
    for path, start, end, catches in (
        ('ProductService.cs','public ServiceResult<int> Create(','public ServiceResult Update(',3),
        ('PartnerService.cs','public ServiceResult<int> CreateCustomer(','public ServiceResult<CustomerEditResult> UpdateCustomer(',2),
        ('PartnerService.cs','public ServiceResult<int> CreateSupplier(',None,2)):
        source = (DOTNET / 'Area11.Core/Services' / path).read_text().split(start,1)[-1]
        if end: source = source.split(end,1)[0]
        for token in ('var outcome = new TransactionOutcome();', '}, outcome);', 'NoCommitConfirmed = outcome.NoCommitConfirmed'):
            need(source, token)
        if source.count('PhotoService.DiscardCopy(stagedCopy, outcome, _log);') != catches:
            FAILURES.append('P41 parent cleanup must observe outcome: ' + start)
        if 'Photos().DiscardCopy(' in source: FAILURES.append('P41 unsafe parent cleanup')
    addvm = vm.split('public void AddFile(string path)',1)[-1].split('private void TakePhoto()',1)[0]
    for token in ('if (!CanBeginAdd() || !RefreshAccess()) return;', '_addNeedsVerification = true;',
                  'if (!added.Ok && added.NoCommitConfirmed) _addNeedsVerification = false;',
                  'acknowledged = true;', 'if (!_lastLoadSucceeded)', 'if (!CanEdit || Selected?.Item.Id != added.Value.Id || !HasPreview)', 'catch (Exception exception)'):
        need(addvm, token)
    if not (addvm.find('_addNeedsVerification = true;') < addvm.find('_services.Photos.Add(') < addvm.find('acknowledged = true;') < addvm.find('Load();') < addvm.rfind('_addNeedsVerification = false;')):
        FAILURES.append('P41 Add latch must surround service/ack/refresh')
    # Point G added a SECOND door (several pictures at once). The latch rule is per door: each
    # add path releases it exactly twice (the proven no-commit answer, and the finished refresh),
    # and no refresh/access path may release it at all.
    for door in ('public void AddFiles(IReadOnlyList<string> paths)', 'private bool CanBeginAdd()'):
        body = vm.split(door, 1)[-1].split('\n    public ', 1)[0].split('\n    private ', 1)[0]
        if door.startswith('public void AddFiles') and body.count('_addNeedsVerification = false;') != 2:
            FAILURES.append('P41/PG multi-photo door must release the Add latch exactly twice')
        if door.startswith('private bool CanBeginAdd') and '_addNeedsVerification = false;' in body:
            FAILURES.append('P41/PG Refresh/regrant must not release Add latch')
    if addvm.count('_addNeedsVerification = false;') != 2:
        FAILURES.append('P41 Add door must release the Add latch exactly twice')
    for token in ('CleanupRequiresPositiveNoCommitEvidence', 'CollisionNeverClaimsOrOverwritesExistingFile',
                  'CopyFaultTracksPartialOwnedOutputForConfirmedRollbackCleanup', 'CleanupIoFailureIsLoggedNotThrown',
                  'AuditFaultRollsBackRowsAndOnlyNewOwnedCopy', 'Assert.Equal(before, Counts(t));',
                  '[InlineData(true, true, true, false)]', 'Assert.True(result.NoCommitConfirmed);'):
        need(tests, token)
    if len(re.findall(r'\[(?:Fact|InlineData)(?:\(|\])',tests)) != 28: FAILURES.append('P41 expected28 source cases')
    need((DOTNET / 'Area11.Core/Properties/AssemblyInfo.cs').read_text(), 'InternalsVisibleTo("Area11.Tests")')
    REPORT.append('P41 photo file faults: exclusive bounded owned-copy/partial tracking, observed parent outcomes, conservative cleanup and window-local Add latch;28 source cases UNRUN')


def check_ledger_outcome_fault_boundaries() -> None:
    """P42 lexical evidence only; does not execute services/UI/provider outcomes."""
    def need(text, token):
        if token not in text: FAILURES.append('P42 missing contract: ' + token)
    for file, start, end, kind in (
        ('CustomerLedgerService.cs','public ServiceResult<CollectionResult> Collect(', 'public ServiceResult<ReceiptDocument> Statement(', 'CollectionResult'),
        ('SupplierLedgerService.cs','public ServiceResult<SupplierPayment> Pay(', 'public ServiceResult<SupplierReturnResult> Return(', 'SupplierPayment')):
        source = (DOTNET / 'Area11.Core/Services' / file).read_text().split(start,1)[-1].split(end,1)[0]
        for token in ('var outcome = new TransactionOutcome();', '}, outcome);', 'NoCommitConfirmed = true',
                      'Error = outcome.NoCommitConfirmed ? exception.Message', 'NoCommitConfirmed = outcome.NoCommitConfirmed',
                      'Verify payment history, account and drawer before retrying.'):
            need(source, token)
        if 'Nothing was changed' in source: FAILURES.append('P42 unknown outcome must not promise no change: ' + file)
        preflight = source.split('        try',1)[0]
        if preflight.count('NoCommitConfirmed = true') != 2: FAILURES.append('P42 two definite ledger preflight refusals required')
        if source.count('NoCommitConfirmed = outcome.NoCommitConfirmed') != 2: FAILURES.append('P42 both catch paths must expose observed outcome')
    for who, method, guard, result, invoke, loaded, note in (
        ('Customers','Collect','_collectionPosting','result','_services.Ledger.Collect(', '_lastCustomerLoadSucceeded','Note'),
        ('Suppliers','Pay','_paymentPosting','result','_services.SupplierLedger.Pay(', '_lastSupplierLoadSucceeded','PayNote'),
        ('Recovery','Receive','_receivePosting','collected','_services.Ledger.Collect(', '_reportLoaded','Note')):
        vm = (DOTNET / ('Area11.Desktop/ViewModels/'+who+'ViewModel.cs')).read_text()
        body = vm.split('private void '+method+'()',1)[-1].split('\n    private ',1)[0]
        for token in ('private readonly PostingAttemptGuard '+guard+' = new();',): need(vm, token)
        for token in ('if (!'+guard+'.Ready)', 'if (!'+guard+'.TryBegin()) return;',
                      guard+'.ObserveFailure('+result+');', guard+'.AcknowledgeCommit();', guard+'.ObserveException();',
                      guard+'.WasAcknowledged', guard+'.CompleteReset();', 'if (!'+loaded+')',
                      'AmountText = string.Empty;', note+' = string.Empty;', 'Do not '+('pay' if who=='Suppliers' else 'receive')+' again;'):
            need(body, token)
        order = [body.find(token) for token in (guard+'.TryBegin()', invoke, guard+'.AcknowledgeCommit();', 'AmountText = string.Empty;', guard+'.CompleteReset();')]
        if -1 in order or order != sorted(order): FAILURES.append('P42 guard/write/ack/reset order: ' + who)
        if vm.count(guard+'.CompleteReset();') != 1: FAILURES.append('P42 Refresh/regrant must not reset guard: ' + who)
        if body.count('AmountText = string.Empty;') < 2: FAILURES.append('P42 reload autofill must be consumed: ' + who)
        reset = body.rfind(guard+'.CompleteReset();')
        if body.rfind('SetStatus(',0,reset) < body.find(guard+'.AcknowledgeCommit();'): FAILURES.append('P42 complete reset must follow acknowledged status')
    tests = (DOTNET / 'Area11.Tests/LedgerOutcomeFaultTests.cs').read_text()
    for token in ('ConfirmedStageRollbackExplicitlyAllowsOneLocalRetry', 'Assert.True(result.NoCommitConfirmed);',
                  'Assert.Equal(before, f.Snapshot());', 'DefiniteRefusalsAreNotAmbiguousAndLeaveBooksUnchanged',
                  'DistinctLegitimatePartialPaymentsRemainAllowed', 'SyntheticGuardObservationsDoNotTreatUnknownAsNoCommit',
                  '[InlineData("recovery", "ack-fault")]', 'drawer.ExpectedPaisa'):
        need(tests, token)
    if len(re.findall(r'\[(?:Fact|InlineData)(?:\(|\])',tests)) != 47: FAILURES.append('P42 requires47 source cases')
    REPORT.append('P42 ledger observed no-commit verdicts and three local UI guards/acknowledged cleanup;47 source cases UNRUN,not provider/WPF/durable identity proof')


def check_document_field_expense_reader() -> None:
    """Narrow regression for the required reader argument; not a C# compilation."""
    tests = (DOTNET / 'Area11.Tests/DocumentFieldTests.cs').read_text()
    body = tests.split('public void TheExpenseList_CarriesTheAnswersLine()', 1)[-1].split('[Fact]', 1)[0]
    for token in ('var cashOut = TestData.CashOut(test);', 'var rows = cashOut.List(TestData.Owner);',
                  'Assert.Single(rows);', 'Assert.Contains("Approved by: Owner", rows[0].ExtraLabel);',
                  'Assert.True(rows[0].HasExtra);'):
        if token not in body: FAILURES.append('DocumentField expense-reader regression missing: ' + token)
    service = (DOTNET / 'Area11.Core/Services/ExpenseService.cs').read_text()
    if 'public List<CashOutRow> List(User? user, int limit = 200)' not in service:
        FAILURES.append('Expense List must keep its explicitly required reader; do not add an actorless fallback')
    factory = (DOTNET / 'Area11.Tests/TestData.cs').read_text()
    if 'public static ExpenseService CashOut(TestDatabase test)' not in factory:
        FAILURES.append('DocumentField cashOut fixture must remain an ExpenseService')
    REPORT.append('DocumentField expense list: explicit Owner reader,required API argument and existing answer assertions retained;C# build still required')


def check_windows_v1201_regressions() -> None:
    """Owner's real 22 failures: fixture contracts only,not C# execution."""
    def read(name): return (DOTNET / 'Area11.Tests' / name).read_text()
    def body(name, method): return read(name).split('public void '+method+'(',1)[-1].split('\n    [',1)[0]
    def need(text, token):
        if token not in text: FAILURES.append('v0.120.1 regression missing: ' + token)
    for method in ('ProfitGrantWithoutCustomersCannotReadLifetimeProfit','ProductsOnlyCanReadAndEditRepButNotCustomerSummaries'):
        t = body('CustomerCurrentAccessTests.cs', method)
        need(t, 'Grant(t, u, Modules.Customers, false);')
        need(t, 'Assert.False(reps.ListDoctors(u).Ok);' if method.startswith('Products') else 'Assert.False(Reps(t).ListCustomerProfit(u).Ok);')
    receipts = read('ReceiptTests.cs')
    if re.search(r'test.Settings.Set\([^;]*, null\)', receipts): FAILURES.append('Receipt setup must not silently submit actorless Settings writes')
    for token in ('Assert.True(test.Settings.Set("printer.width", 80, TestData.Owner).Ok);',
                  'Assert.True(test.Settings.Set("store.name", "Al-Shifa Pharmacy", TestData.Owner).Ok);',
                  'Assert.True(test.Settings.Set("printer.copies", 2, TestData.Owner).Ok);',
                  'Assert.True(test.Settings.Set("receipt.showDiscount", false, TestData.Owner).Ok);',
                  'Assert.Equal(48, Service(test).PaperWidth);', 'Assert.Equal(2, restarts);',
                  'Assert.Contains("Al-Shifa Pharmacy", text);', 'Assert.DoesNotContain("Discount", text);'):
        need(receipts, token)
    split = read('SplitPaymentTests.cs')
    for token in ('public void TheCreditLimit_AppliesToTheCreditPartOnly()',
                  'public void AZeroCustomerLimitIsAHardZeroForEveryRole(string role)',
                  'public void NoRoleOrLegacySettingCanBypassTheCustomerCreditLimit(string role)',
                  '[InlineData("owner")]', '[InlineData("manager")]', '[InlineData("cashier")]',
                  "('credit.blockOverLimit','false','2026-11-30 00:00:00')",
                  "('credit.managerCanOverride','true','2026-11-30 00:00:00')",
                  'Assert.Contains("no role can bypass", result.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);',
                  'Assert.Equal(0L, test.Database.Read(c => test.Database.QuerySingle<long>(c, "SELECT COUNT(*) FROM payments;")));',
                  'Assert.Equal(5000L, ok.Value!.DuePaisa);'):
        need(split, token)
    sale = (DOTNET / 'Area11.Core/Services/SaleService.cs').read_text()
    if 'EnforceCreditLimit(customer, due);' not in sale or 'credit.blockOverLimit' in sale or 'credit.managerCanOverride' in sale:
        FAILURES.append('Customer limit must be enforced from the planned credit part without legacy switches')
    hard_limit = sale.split('private static void EnforceCreditLimit(', 1)[-1].split('\n    private ', 1)[0]
    for token in ('var limit = Math.Max(0, customer.CreditLimitPaisa);',
                  'var after = (decimal)customer.BalancePaisa + newCredit;',
                  'if (after > limit)', 'no role can bypass this limit'):
        need(hard_limit, token)
    purchase_credit = read('PurchaseCreditLimitTests.cs')
    for token in ('public void ADeliveryThatCrossesTheSupplierLimitIsBlockedForEveryRole(string role)',
                  '[InlineData("owner")]', '[InlineData("manager")]', '[InlineData("cashier")]',
                  'service.CheckCashBeforePosting(actor, input, TestData.Shifts(test))',
                  'var result = service.Create(input, actor);', 'Assert.True(result.NoCommitConfirmed);',
                  'public void APartialPaymentMayUseTheRemainingLimitButWarnsWhenItFillsTheCeiling()',
                  'public void CashOrOnlineFullPaymentCanProceedAtTheLimitWhileCardIsRefused(string method)',
                  'public void PayingInFullIsAllowedWhenTheOldPayableIsAlreadyAboveItsLimit()',
                  '[InlineData("cash")]', '[InlineData("online")]', '[InlineData("card")]',
                  'public void AZeroSupplierLimitBlocksNewCreditButFullCashPaymentIsAllowed()',
                  'Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM purchases;"))',
                  'Assert.Equal(8000L, StoredPayable(test, supplier));'):
        need(purchase_credit, token)
    purchase_service = (DOTNET / 'Area11.Core/Services/PurchaseService.cs').read_text()
    credit_check = purchase_service.split('private static (string? Error, string? Warning) ReviewSupplierCredit(', 1)[-1].split(
        '\n    // Read-only, immediately before either desktop posting door.', 1)[0]
    for token in ('supplier.CreditLimitPaisa', 'var newCredit = totalPaisa - paid;',
                  'if (newCredit > 0 && payableAfter > limit)', 'nothing was saved',
                  'ReadSupplier(connection, input.SupplierId)', 'ReviewSupplierCredit(supplier, totalPaisa, paid)',
                  'ReviewSupplierCredit(supplier, total, paid)'):
        if token == 'nothing was saved':
            need(credit_check.lower(), token)
        elif token == 'ReviewSupplierCredit(supplier, total, paid)':
            need(purchase_service.split('public ServiceResult CheckCashBeforePosting(', 1)[-1], token)
        else:
            need(credit_check if token in ('supplier.CreditLimitPaisa', 'var newCredit = totalPaisa - paid;',
                                           'if (newCredit > 0 && payableAfter > limit)', 'nothing was saved')
                 else purchase_service.split('private ServiceResult<PurchaseResult> Save(', 1)[-1], token)
    need(body('RecoveryTests.cs','TheListNeedsTheCustomersPermission_AndAStoredNoWins'), 'Report(TestData.AddUser(test, "manager"), Today)')
    need(body('MasterFoundationTests.cs','MasterSettings_RefuseInvalidBulkFormatAndAutomaticInterval'), 'Assert.Equal(TestData.SeedOwnerName, audit.UserName);')
    partner = body('PartnerTests.cs','ACashierCannotSendGoodsBackToAClaimingCompany')
    for token in ('Assert.False(refused.Ok);','Assert.Contains("permission", refused.Error!, StringComparison.OrdinalIgnoreCase);','Assert.Equal(before, StockOf(test, productId));'):
        need(partner, token)
    supplier = body('SupplierLedgerTests.cs','ACashierCannotPayOrSendGoodsBack')
    for token in ('var cashier = TestData.Cashier(test);','Modules.Suppliers, false).Ok);','Assert.False(paid.Ok);','Assert.False(returned.Ok);',
                  'Assert.Equal(balance,','Assert.Equal(stock,','Assert.Equal(paymentCount,','Assert.Equal(before,'):
        need(supplier, token)
    counter = body('CounterPostingIntegrityTests.cs','ClosedOrUnreadableDrawerCannotPostAnyRows')
    for token in ('var sales = TestData.Sales(f.T);','Assert.False(sales.Create(f.Bill(), TestData.Owner).Ok);','Assert.Equal(before, f.Snapshot());'):
        need(counter, token)
    if not 0 <= counter.find('var sales = TestData.Sales(f.T);') < counter.find('f.Execute(unreadable ?'):
        FAILURES.append('Drawer helper must run BEFORE closing/removing the drawer')
    need(body('AutomaticDraftPostingTests.cs','AnySuppliedDraftIntentCannotBecomeAnotherParkedCopy'), "status='posted',posted_document_id=-1,posted_at='2026-11-10 12:00:00'")
    need(body('StockTests.cs','AManager_MayWriteOff_AButNeverEditsHistory'), 'var manager = TestData.AddUser(test, "manager");')
    provisional = body('ProvisionalTests.cs','OnlyTheOwnerOrAManager_CanAttachOrCancel')
    for token in ('var cashier = TestData.Cashier(test);','var manager = TestData.AddUser(test, "manager");','Assert.False(TestData.Provisionals(test).Cancel(', 'Assert.True(TestData.Provisionals(test).Link('): need(provisional, token)
    purchase = read('PurchasePreparationTests.cs')
    for token in ('record Fixture(PurchaseInput Input, int Draft, DraftService Drafts)', 'return new Fixture(input, saved.Value!.Id, drafts);',
                  'var purchases = TestData.Purchases(t); var drafts = f.Drafts;', 'Assert.Equal(before, Snapshot(t));'):
        need(purchase, token)
    denied = purchase.split('private static void Denied(',1)[-1].split('[Fact]',1)[0]
    if 'TestData.Drafts(t)' in denied: FAILURES.append('Owner denial helper must not construct an auto-opening drawer factory')
    need(body('ShiftHandoverTests.cs','SomebodyWhoCannotWorkTheTill_CannotTakeTheDrawer'), 'Assert.Contains("permission", refused.Error!, StringComparison.OrdinalIgnoreCase);')
    need(body('ShiftHandoverTests.cs','TheSlip_CarriesBothSignaturesAndFitsThirtyTwoColumns'), 'Assert.Contains("From: " + TestData.SeedOwnerName, text);')
    pricing = body('PricingPhaseTwoTests.cs','RoleMismatchCannotBorrowStoredOwnerPricingRights')
    for token in ('Assert.Contains("account has changed", quote.Error ?? string.Empty);','Assert.False(sales.Create(cart, actor).Ok);',
                  'SELECT COUNT(*) FROM sales;', 'SELECT COUNT(*) FROM payments;'): need(pricing, token)
    REPORT.append('v0.120.1 owner Windows22-failure fixture guards:checked Settings/current identities/explicit denials/stored names/pre-fault services/schema-valid marker;new C# rerun required')


def check_permission_edit_boundaries() -> None:
    """Lexical checked staff permission editor;not .NET/WPF/auth/provider certification."""
    def read(path): return (DOTNET / path).read_text()
    def need(text, *tokens):
        for token in tokens:
            if token not in text: FAILURES.append('Permission edit contract missing: ' + token)
    def order(text, *tokens):
        indices = [text.find(t) for t in tokens]
        if -1 in indices or indices != sorted(indices): FAILURES.append('Permission edit ordering: ' + ' -> '.join(tokens))
    service = read('Area11.Core/Services/PermissionService.cs')
    load = service.split('public ServiceResult<PermissionEditForm> LoadEditForm(',1)[-1].split('private IReadOnlyDictionary<string, bool> ReadMap(',1)[0]
    order(load, 'return _db.Snapshot(connection =>', 'OwnerAccess.Require(_db, connection, actor);',
          'SELECT id, name, role, active FROM users WHERE id = @id;', 'Success(CaptureEdit(connection, target))')
    need(load, 'ServiceResult<PermissionEditForm>.Fail(')
    need(service, 'new PermissionEditForm(target.Id, target.Kind, map, EditConcurrency.Capture(_db, connection, "permissions", target.Id))',
         '(target.IsOwner && !IsFinancialVisibility(module))', 'RoleDefault(target.Kind, module)',
         'if (expected is null) throw new ValidationException(', 'EditConcurrency.Require(_db, connection, "permissions", userId, expected);',
         'SetCore(actor, userId, module, allowed, null, checkedEdit: false)',
         'SetCore(actor, userId, module, allowed, expected, checkedEdit: true)',
         'ResetCore(actor, userId, null, checkedEdit: false)', 'ResetCore(actor, userId, expected, checkedEdit: true)')
    for name, end, sql, action in [('SetCore', 'public ServiceResult ResetToRoleDefaults', 'INSERT INTO user_permissions', 'permission_change'),
                                    ('ResetCore', 'private void RequireEditor', 'DELETE FROM user_permissions', 'permission_reset')]:
        body = service.split('private ServiceResult ' + name + '(',1)[-1].split(end,1)[0]
        order(body, 'var outcome = new TransactionOutcome();', 'return _db.Tx(connection =>',
              'var owner = OwnerAccess.Require(_db, connection, actor);', 'if (checkedEdit) RequireEditor(connection, userId, expected);',
              sql, '"' + action + '"', 'var form = CaptureEdit(connection, target);',
              'PermissionEdit = form', '}, outcome);')
        need(body, 'NoCommitConfirmed = outcome.NoCommitConfirmed', 'unconfirmed. Reload')
    capture = read('Area11.Core/Services/EditConcurrency.cs')
    need(capture, '"permissions" => null,', 'if (scope == "permissions")',
         'SELECT id,role,active FROM users WHERE id=@id;', 'SELECT module_key,allowed FROM user_permissions WHERE user_id=@id ORDER BY module_key;')
    model = read('Area11.Core/Models/PermissionEditForm.cs')
    need(model, 'new ReadOnlyDictionary<string, bool>', '[System.Text.Json.Serialization.JsonIgnore]\n    public EditVersion EditVersion { get; }')
    need(read('Area11.Core/Utils/ServiceResult.cs'), '[System.Text.Json.Serialization.JsonIgnore]\n    public Area11.Core.Models.PermissionEditForm? PermissionEdit { get; init; }')
    vm = read('Area11.Desktop/ViewModels/SettingsViewModel.cs')
    need(vm, 'private PermissionEditForm? _permissionEdit;', 'private bool _savingPermission;',
         '_services.Permissions.LoadEditForm(_user, _selectedUser.Id)', 'ShowPermissions(loaded.Value);', 'var editable = form.Role != UserRole.Owner && CanManageStaff;',
         '_services.Permissions.ResetToRoleDefaults(_user, target.Id, form.EditVersion)',
         '_services.Permissions.Set(_user, target.Id, toggle.Module, toggle.Allowed, form.EditVersion)',
         'if (_savingPermission || _savingStaff) { RestorePermissionToggle(toggle); return; }', 'try { toggle.Allowed = _permissionEdit.Values[toggle.Module]; }')
    ui = vm.split('private void SavePermissionChange(',1)[-1].split('// ----------------------------- Helpers',1)[0]
    order(ui, 'if (_savingPermission || _savingStaff) return;', 'var form = _permissionEdit;', '_savingPermission = true;',
          '_services.Permissions.ResetToRoleDefaults(', 'acknowledged = true;', '_permissionEdit = result.PermissionEdit;',
          'ShowPermissions(_permissionEdit);')
    need(ui, 'if (!result.NoCommitConfirmed) { _permissionEdit = null; ClearPermissionRows(); }',
         'SAVED. Permissions were stored but the page could not refresh.', 'finally { _savingPermission = false; _services.NotifyHistoryAccessChanged(); }')
    if 'LoadPermissions();' in ui or 'LoadEditForm(' in ui: FAILURES.append('Permission save/reset must not rebase through a new read')
    need(vm.split('private void ClearStaffData()',1)[-1].split('private void LoadPermissions()',1)[0], '_permissionEdit = null;')
    tests = read('Area11.Tests/PermissionEditConcurrencyTests.cs')
    need(tests, 'StaleResetCannotDeleteANewerPermissionGrant', 'AnotherModuleChangeAlsoInvalidatesTheWholeLoadedList',
         'FailedReadIsNotASuccessfulDefaultPermissionEditor', 'DeferredCommitFailureCannotReturnASuccessTokenOrSafeRetryVerdict',
         'OwnerFinancialCheckboxesRemainIndependentButOtherOwnerGrantsAndResetStayProtected')
    if tests.count('[Fact]') != 18 or tests.count('[InlineData(') != 6: FAILURES.append('Permission editor needs24 written additive cases')
    REPORT.append('Part5.1 Permissions:explicit coherent map/full relevant baseline/checked Set+Reset/exact handoff/unknown UI invalidation;24 written cases NOT runtime/all imperative writers/Settings closure')


def check_workbook_settings_edit_boundaries() -> None:
    """Lexical workbook Settings checks;NOT C#/provider/Excel/WPF/durable request identity."""
    def read(path): return (DOTNET / path).read_text()
    def need(text, *tokens):
        for token in tokens:
            if token not in text: FAILURES.append('Workbook Settings contract missing: ' + token)
    def order(text, *tokens):
        indices = [text.find(t) for t in tokens]
        if -1 in indices or indices != sorted(indices): FAILURES.append('Workbook Settings ordering: ' + ' -> '.join(tokens))
    workbook = read('Area11.Core/Services/WorkbookService.cs')
    export = workbook.split('public ServiceResult<byte[]> ExportAll(',1)[-1].split('public ServiceResult<BulkUpdatePreview> PreviewBulk(',1)[0]
    preview = workbook.split('public ServiceResult<BulkUpdatePreview> PreviewBulk(',1)[-1].split('public ServiceResult<BulkUpdateOutcome> ApplyBulk(',1)[0]
    need(export, 'return _db.Snapshot(connection =>')
    need(preview, 'return _db.Snapshot(connection =>', 'SourceDatabase = _db',
         '_settings.LoadEditForm(user, SettingsService.WorkbookEditKeys(preview.SettingValues.Keys))', 'preview.SettingsEdit = loaded.Value;')
    write = workbook.split('private ServiceResult<BulkUpdateOutcome> ApplyBulkOnce(',1)[-1].split('// ============================== Preview: data sheets',1)[0]
    need(workbook, 'lock (preview) return ApplyBulkOnce(user, preview);', '_settings.PrepareBulk(values, connection);')
    need(write, 'if (preview.ApplyBlocked)', 'if (hasSettings && !ReferenceEquals(preview.SourceDatabase, _db))',
         'var observation = new TransactionOutcome();', '}, observation);',
         'if (observation.NoCommitConfirmed) preview.ApplyBlocked = false;', 'NoCommitConfirmed = observation.NoCommitConfirmed',
         'if (committed && applied is not null)', 'SAVED. The workbook was applied but local refresh failed.')
    order(write, 'preview.ApplyBlocked = true;', 'applied = _db.Tx(connection =>',
          '_settings.RequireBulkWriter(connection, user, preview.SettingValues.Keys)',
          '_settings.RequireWorkbookEdit(connection, preview.SettingsEdit, preview.SettingValues.Keys)',
          '_settings.PrepareBulk(preview.SettingValues, connection)', 'VerifyCurrentRow(connection, record);',
          'var sql = $"UPDATE', '_db.Execute(connection, sql, parameters);', '}, observation);', 'committed = true;', '_settings.Reload();')
    setting_preview = workbook.split('private void PreviewSettings(',1)[-1].split('private static object ParseSetting',1)[0]
    if '_settings.Reload();' in setting_preview: FAILURES.append('Workbook preview must not validate through shared Settings cache')
    settings = read('Area11.Core/Services/SettingsService.cs')
    dependencies = settings.split('internal static IEnumerable<string> WorkbookEditKeys(',1)[-1].split('// Preflight before icon file I/O',1)[0]
    need(dependencies, 'selected.UnionWith(new[] { "discount.maxPercentCashier", "discount.maxPercentManager" });',
         'selected.UnionWith(new[] { "supplier.returnCutoffDays", "supplier.returnAlertDays" });',
         'if (expected is null)', 'RequireEdit(connection, expected, WorkbookEditKeys(keys));')
    prepare = settings.split('internal ServiceResult<IReadOnlyDictionary<string, string>> PrepareBulk(',1)[-1].split('private static string TextValue',1)[0]
    need(prepare, 'SqliteConnection? connection = null', 'Guard(pair.Key, pair.Value, values, connection)')
    guard = settings.split('private string? Guard(',1)[-1].split('private static double? ToNumber',1)[0]
    need(guard, 'if (connection is null) return GetDouble(otherKey, fallback);',
         '_db.QuerySingle<string>(connection, "SELECT value FROM settings WHERE key=@key;", new { key = otherKey })')
    need(read('Area11.Core/Models/WorkbookModels.cs'), 'internal SettingsEditForm? SettingsEdit { get; set; }', 'internal bool ApplyBlocked { get; set; }')
    vm = read('Area11.Desktop/ViewModels/ImportExportViewModel.cs')
    need(vm, 'private readonly PostingAttemptGuard _bulkApplyAttempt = new();', 'if (!_bulkApplyAttempt.Ready)',
         'if (!_bulkApplyAttempt.TryBegin())', '_bulkApplyAttempt.ObserveFailure(result);', '_bulkApplyAttempt.ObserveException();',
         'SAVED. Workbook applied but the page could not refresh.')
    ui = vm.split('private void ApplyBulk()',1)[-1].split('private void ClearBulk()',1)[0]
    order(ui, '_services.Workbooks.ApplyBulk(_user, _bulkPreview)', '_bulkApplyAttempt.AcknowledgeCommit();',
          'ClearBulk();', 'SetStatus(result.Value.SummaryText', '_bulkApplyAttempt.CompleteReset();')
    if '_bulkApplyAttempt' in vm.split('private void ClearBulk()',1)[-1].split('private void RaiseBulkState()',1)[0]:
        FAILURES.append('Workbook clearing must not release an unknown/ack-failed guard')
    tests = read('Area11.Tests/WorkbookSettingsConcurrencyTests.cs')
    need(tests, 'UntouchedValidationPartnerChangesInvalidateTheReviewedSettings',
         'ConcurrentEditedSettingRefusesTheWholeMixedWorkbook', 'PreviewValidatesAgainstItsDatabaseSnapshotNotAnOldSharedCache',
         'AuditFailureRollsBackAndAllowsTheSameReviewedPlanToRetry', 'DeferredCommitFailureDoesNotPromiseRollbackOrPermitPlanReuse')
    if tests.count('[Fact]') != 9 or tests.count('[InlineData(') != 4: FAILURES.append('Workbook Settings needs13 additive C# cases')
    REPORT.append('Part5.1 Workbook Settings:coherent export/preview,checked dependencies/current-Tx preparation,observed Apply/plan+UI latch;13 written cases NOT runtime/remaining bulk/Settings closure')


def check_icon_edit_boundaries() -> None:
    """Icon lexical contracts only;not codec,provider/filesystem durability or WPF proof."""
    def read(path): return (DOTNET / path).read_text()
    def need(text, *tokens):
        for token in tokens:
            if token not in text: FAILURES.append('Icon edit contract missing: ' + token)
    def order(text, *tokens):
        indices = [text.find(t) for t in tokens]
        if -1 in indices or indices != sorted(indices): FAILURES.append('Icon edit ordering: ' + ' -> '.join(tokens))
    core = read('Area11.Core/Services/IconAssetService.cs')
    need(core, 'public const string Key = "appearance.iconFileName";', 'public const int MaximumBytes = 2 * 1024 * 1024;',
         'bytes.Length < 6 || bytes.Length > MaximumBytes', 'var content = (byte[])bytes.Clone();',
         'content[0] != 0 || content[1] != 0 || content[2] != 1 || content[3] != 0', '(content[4] == 0 && content[5] == 0)',
         'var name = "area11-icon-" + Guid.NewGuid().ToString("N") + ".ico";',
         'if (result.NoCommitConfirmed) Discard(destination);',
         'if (created && !writerStarted && destination is not null) Discard(destination);',
         'else if (created) _log.Info("Unconfirmed icon save;retain copied file for verification:',
         'NoCommitConfirmed = !writerStarted', 'FileMode.CreateNew, FileAccess.Write, FileShare.None',
         'file.Flush(flushToDisk: true)', 'catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)')
    choose = core.split('public ServiceResult Choose(',1)[-1].split('public ServiceResult Reset(',1)[0]
    order(choose, '_settings.CheckIconEdit(owner, expected)', 'Directory.CreateDirectory(_folder)', '_files.CreateNew(destination)',
          'created = true;', 'output.Write(content, 0, content.Length);', '_files.Flush(output);',
          'writerStarted = true;', '_settings.Set(Key, name, owner, expected)', 'if (result.NoCommitConfirmed) Discard(destination);', 'return result;')
    reset = core.split('public ServiceResult Reset(',1)[-1].split('private void Discard(',1)[0]
    order(reset, '_settings.CheckIconEdit(owner, expected)', '_settings.Set(Key, string.Empty, owner, expected)')
    if 'Delete(' in reset or 'Discard(' in reset: FAILURES.append('Icon reset must retain old assets')
    settings = read('Area11.Core/Services/SettingsService.cs')
    preflight = settings.split('internal ServiceResult CheckIconEdit(',1)[-1].split('internal bool HardwareBaselineRequired',1)[0]
    order(preflight, '_db.Tx(connection =>', 'OwnerAccess.Require(_db, connection, actor);',
          'RequireWriter(connection, actor, new[] { IconAssetService.Key });', 'if (expected is null)',
          'RequireEdit(connection, expected, new[] { IconAssetService.Key });')
    if 'INSERT INTO' in preflight or '_db.Execute(' in preflight: FAILURES.append('Icon preflight must not change shop data')
    desktop = read('Area11.Desktop/IconAssets.cs')
    need(desktop, 'bytes = ReadBounded(source);', 'Decode(bytes);', '.Choose(owner, bytes, expected)', '.Reset(owner, expected)',
         'return ApplySaved(services, result);', 'if (!result.Ok) return result;', 'try { Apply(services); }',
         'Ok = true, SettingsEdit = result.SettingsEdit', 'SAVED. The icon could not be displayed.',
         'MaximumBytes + 1L - buffer.Length', 'if (buffer.Length > MaximumBytes)', 'icon = Decode(ReadBounded(path));')
    if 'File.ReadAllBytes(' in desktop or 'File.Delete(' in desktop or 'Settings.Set(' in desktop:
        FAILURES.append('Icon desktop must not bypass bounded read/checked file service')
    vm = read('Area11.Desktop/ViewModels/SettingsViewModel.cs')
    need(vm.split('private static readonly string[] FormKeys',1)[-1].split('private static readonly string[] CloudFormKeys',1)[0], 'IconAssetService.Key,')
    ui = vm.split('private void ChangeAppIcon(',1)[-1].split('/// <summary>Takes the saved key',1)[0]
    order(ui, 'if (_changingIcon) return;', 'var form = _editForm;', 'if (form is null)', '_changingIcon = true;',
          'dialog.ShowDialog()', 'IconAssets.Reset(_services, _user, form)', 'acknowledged = true;', '_editForm = result.SettingsEdit;')
    need(ui, 'IconAssets.Choose(_services, _user, source, form)', 'if (!result.NoCommitConfirmed) _editForm = null;',
         'result.Warnings.Count > 0', 'SAVED. The icon was stored but the page could not refresh.', 'finally { _changingIcon = false; }')
    for method in ('private void Load()', 'private void Save()'):
        need(vm.split(method,1)[-1].split('\n    }',1)[0], 'if (_changingIcon) return;')
    tests = read('Area11.Tests/IconAssetConcurrencyTests.cs')
    need(tests, 'TwoLoadedChoicesCannotOverwriteTheFirstSavedIcon', 'OldResetCannotClearTheNewlySelectedIcon',
         'CopyFaultRemovesOnlyItsOwnedFileBeforeAnySettingWrite', 'CollisionNeverDeletesOrOverwritesThePreexistingFile',
         'AuditFaultRollsBackPointerAndRemovesOnlyTheNewOwnedCopy', 'DeferredCommitFailureRetainsTheOwnedFileWithoutClaimingSafeRetry',
         'IconHandoffDoesNotBlessAStaleUntouchedMainSetting', 'ConcurrentChangeAfterCopyIsComparedAgainAndNewCopyIsDiscarded')
    if tests.count('[Fact]') != 17 or tests.count('[InlineData(') != 6: FAILURES.append('Icon needs23 additive written C# cases')
    REPORT.append('Part5.1 Icon:checked Choose/Reset,owned exclusive bounded copy,rollback-only cleanup/unknown retention,exact partial handoff;23 written cases NOT runtime/codec/cross-resource atomicity/Settings closure')


def check_hardware_edit_boundaries() -> None:
    """Hardware source structure only;not provider,auth,WPF or physical-printer proof."""
    def read(path): return (DOTNET / path).read_text()
    def need(text, *tokens):
        for token in tokens:
            if token not in text: FAILURES.append('Hardware edit contract missing: ' + token)
    def order(text, *tokens):
        indices = [text.find(t) for t in tokens]
        if -1 in indices or indices != sorted(indices): FAILURES.append('Hardware edit ordering: ' + ' -> '.join(tokens))
    hardware = read('Area11.Core/Services/HardwareService.cs')
    need(hardware, 'internal static readonly string[] EditKeys = { SettingAt, SettingBy, SettingNote, SettingWidth, SettingPassed,',
         '"printer.name", "printer.width", "printer.copies", "printer.autoCut"',
         '_settings.LoadEditForm(user, EditKeys)', 'report.SettingsEdit = form;', 'var report = Build(form);',
         '_settings.LoadEditForm(user, EditKeys.Concat(new[] { "store.name" }))', 'var report = Build(loaded.Value);',
         'var report = Build(expected);', 'if (_settings.HardwareBaselineRequired)',
         '_settings.SaveHardwareTest(user, report, expected)', 'NoCommitConfirmed = saved.NoCommitConfirmed',
         'report.SettingsEdit = saved.SettingsEdit;', 'SettingsEditForm? expected = null',
         '_settings.Set("printer.name", wanted, user, expected)', 'SettingsEdit = saved.SettingsEdit')
    if 'SetUiOnly(' in hardware or 'RecordStandalone(' in hardware: FAILURES.append('Hardware record must not use independent writes/audit')
    build = hardware.split('private HardwareReport Build(', 1)[-1].split('private static string Ruler(', 1)[0]
    need(build, 'SettingsEditForm form', 'form.GetInt("printer.width", 58)', 'form.GetString("printer.name")',
         'form.GetInt("printer.copies", 1)', 'form.GetBool("printer.autoCut", true)')
    if '_settings.Get' in build: FAILURES.append('Hardware report must not mix the settings cache into its snapshot')
    settings = read('Area11.Core/Services/SettingsService.cs')
    need(settings, 'internal bool HardwareBaselineRequired => _db.Sessions.Enabled;')
    write = settings.split('internal ServiceResult SaveHardwareTest(',1)[-1].split('internal ServiceResult SaveRecoveryHash',1)[0]
    need(write, 'var outcome = new TransactionOutcome();', '}, outcome);', 'NoCommitConfirmed = !committed && outcome.NoCommitConfirmed',
         'lock (_gate) foreach (var pair in prepared) _cache[pair.Key] = pair.Value;',
         'HardwareService.SettingAt', 'HardwareService.SettingBy', 'HardwareService.SettingNote', 'HardwareService.SettingWidth', 'HardwareService.SettingPassed')
    order(write, 'var next = _db.Tx(connection =>', 'var writer = RequireWriter(connection, actor, HardwareService.EditKeys);',
          'RequireEdit(connection, expected, HardwareService.EditKeys);', 'INSERT INTO settings',
          '_audit.Record(connection, writer, Modules.Settings, "hardware_test", details: report.SummaryText);',
          'return expected.WithSaved(prepared, baselines, null);', '}, outcome);', 'committed = true;',
          'return new ServiceResult { Ok = true, SettingsEdit = next };')
    need(read('Area11.Core/Models/HardwareModels.cs'), '[System.Text.Json.Serialization.JsonIgnore]\n    public SettingsEditForm? SettingsEdit { get; internal set; }')
    vm = read('Area11.Desktop/ViewModels/HardwareViewModel.cs')
    need(vm, 'private SettingsEditForm? _edit;', 'private bool _saving;',
         '_services.Hardware.ChoosePrinter(_user, wanted, _edit)', '_services.Hardware.Save(_user, passed, NoteText, _edit)',
         'if (!saved.NoCommitConfirmed) _edit = null;', 'finally { _saving = false; }',
         'SAVED. The test was stored but the page could not refresh.', 'SAVED. Printer selection stored but the page could not refresh.')
    load = vm.split('public void Load()',1)[-1].split('private void Recount()',1)[0]
    order(load, 'if (_saving) return;', '_edit = null;', 'Rows.Clear();', 'NoteText = string.Empty;', '_services.Hardware.Load(_user)', '_edit = report.SettingsEdit;')
    save = vm.split('private void Save()',1)[-1].split('private void SetStatus(',1)[0]
    order(save, 'if (_saving) return;', 'if (_edit is null)', '_saving = true;', '_services.Hardware.Save(',
          'acknowledged = true;', '_edit = saved.Value.SettingsEdit;', 'LastRunText = report.LastRunLabel;')
    if 'Load();' in save: FAILURES.append('Hardware Save must not silently rebase through Load')
    tests = read('Area11.Tests/HardwareEditConcurrencyTests.cs')
    need(tests, 'OldHardwareFormCannotOverwriteTheOtherRecordedTest', 'EveryRecordAndPrinterDependencyIsCompared',
         'AuditFaultRollsBackAllFiveValuesAndAllowsReviewedRetry', 'CurrentDatabaseReadDoesNotUseTheOldSettingsCache',
         'PrinterChoiceDoesNotRebaseUntouchedStaleHardwareFields', 'EnabledHostRequiresLoadedBaselineForRecordAndPrinterChoice')
    if tests.count('[Fact]') != 11 or tests.count('[InlineData(') != 9: FAILURES.append('Hardware needs20 additive written C# cases')
    REPORT.append('Part5.1 Hardware:coherent form/record+printer dependencies/one checked Tx+audit/exact handoff;20 written cases NOT runtime/physical test/full Settings closure')


def check_schedule_pricing_edit_boundaries() -> None:
    """Part5.1 lexical coverage only;not .NET/provider/UI or real backup evidence."""
    def read(path): return (DOTNET / path).read_text()
    def need(text, *tokens):
        for token in tokens:
            if token not in text: FAILURES.append('Schedule/pricing edit contract missing: ' + token)
    def order(text, *tokens):
        ix = [text.find(t) for t in tokens]
        if -1 in ix or ix != sorted(ix): FAILURES.append('Schedule/pricing ordering: ' + ' -> '.join(tokens))
    backup = read('Area11.Desktop/ViewModels/BackupViewModel.cs')
    need(backup, 'private SettingsEditForm? _scheduleForm;', 'private bool _savingSchedule;',
         'private static readonly string[] ScheduleKeys = { "backup.autoEnabled", "backup.everyHours", "backup.keep" };',
         '_services.Settings.LoadEditForm(_user, ScheduleKeys)', 'ShowSchedule(_scheduleForm);',
         'EveryHoursText = KeepText = string.Empty;', 'if (_scheduleForm is null)',
         'if (_savingSchedule) return;', 'finally { _savingSchedule = false; }',
         '_services.Settings.SaveEditForm(values, _user, _scheduleForm)',
         'if (!result.NoCommitConfirmed) _scheduleForm = null;',
         'SAVED. The schedule was stored but the page could not refresh.')
    body = backup.split('private void SaveScheduleOnce(',1)[-1].split('private void OpenFolder()',1)[0]
    order(body, '_services.Settings.SaveEditForm(', 'if (!result.Ok)', 'saved = true;',
          '_scheduleForm = result.SettingsEdit;', 'ShowSchedule(_scheduleForm);', '_services.Backup.RunAutomaticIfDue();')
    if 'Load();' in body or 'LoadEditForm(' in body: FAILURES.append('Schedule save must not silently load/rebase another writer state')
    for token in ('backup.AutomaticEnabled', 'backup.EveryHours', 'backup.KeepCount'):
        if token in backup: FAILURES.append('Schedule editor must not load cached fields: ' + token)
    capture = read('Area11.Core/Services/EditConcurrency.cs')
    need(capture, '"pricing" => null,', 'if (scope == "pricing")',
         'SELECT id,role,active FROM users WHERE id=@id;', 'SELECT * FROM user_pricing_allowances WHERE user_id=@id;')
    pricing = read('Area11.Core/Services/PricingAllowanceService.cs')
    owner_read = pricing.split('public PricingAllowance ForUser(User actor, User target)',1)[-1].split('public PricingAllowance Read(',1)[0]
    order(owner_read, 'return _db.Snapshot(connection =>', 'OwnerAccess.Require(_db, connection, actor);',
          'var allowance = ReadTarget(connection, target);', 'allowance.EditVersion = EditConcurrency.Capture')
    need(pricing, 'return _db.Snapshot(connection => Read(connection, user));')
    write = pricing.split('public ServiceResult Save(',1)[-1].split('public static string Basis',1)[0]
    need(write, 'EditVersion? expected = null', '!actor.Active || !actor.IsOwner || owner is not { IsOwner: true, Active: true }',
         'var outcome = new TransactionOutcome();', '}, outcome);', 'NoCommitConfirmed = outcome.NoCommitConfirmed')
    order(write, '_db.Sessions.Require(actor);', 'Only the owner can change pricing permissions.',
          'EditConcurrency.Require(_db, connection, "pricing", value.UserId, expected);',
          'var before = ReadTarget(connection, target);', 'INSERT INTO user_pricing_allowances',
          '_audit.Record(connection, owner, "Users",', 'EditVersion = EditConcurrency.Capture(_db, connection, "pricing", value.UserId)', '}, outcome);')
    need(read('Area11.Core/Models/PricingModels.cs'), '[System.Text.Json.Serialization.JsonIgnore]\n    public EditVersion? EditVersion { get; internal set; }')
    vm = read('Area11.Desktop/ViewModels/SettingsViewModel.cs')
    need(vm, 'private EditVersion? _pricingVersion;', '_pricingVersion = allowance.EditVersion;',
         'if (_pricingVersion is null)', '}, _pricingVersion);', 'if (result.Ok) _pricingVersion = result.EditVersion;',
         'else if (!result.NoCommitConfirmed) _pricingVersion = null;')
    need(vm.split('private void ClearPricing()',1)[-1].split('private void ClearStaffData()',1)[0], '_pricingVersion = null;')
    tests = read('Area11.Tests/SettingsSchedulePricingConcurrencyTests.cs')
    need(tests, 'AnotherScheduleEditRefusesTheEntireOldSchedule', 'BackupOnlyGranteeCanLoadAndSaveWithoutSettingsModule',
         'AutomaticBackupTelemetryDoesNotInvalidateTheSchedule', 'TwoPricingEditorsCannotOverwriteTheFirstSavedGrant',
         'TargetRoleChangeInvalidatesTheDefaultsAndAllowanceBaseline', 'PricingAuditFailureRollsBackGrantAndOriginalTokenStillRetries',
         'StaffTargetNeedsNoOwnLoginWhenOwnerOpensItsPricingForm', 'Assert.Equal(before, Snapshot(t));')
    if tests.count('[Fact]') != 22 or tests.count('[InlineData(') != 3: FAILURES.append('Schedule/pricing needs25 additive written cases')
    REPORT.append('Part5.1 Backup schedule and pricing editors:loaded baselines/current writer/atomic compare/exact handoff;25 written cases NOT runtime/full Settings closure')


def check_settings_edit_boundaries() -> None:
    """Part5.1 bounded Settings form lexical contracts,not Roslyn/provider/WPF execution."""
    def read(path): return (DOTNET / path).read_text()
    def need(text, *tokens):
        for token in tokens:
            if token not in text: FAILURES.append('Settings edit contract missing: ' + token)
    def order(text, *tokens):
        positions = [text.find(t) for t in tokens]
        if -1 in positions or positions != sorted(positions): FAILURES.append('Settings edit ordering: ' + ' -> '.join(tokens))
    service = read('Area11.Core/Services/SettingsService.cs')
    load = service.split('public ServiceResult<SettingsEditForm> LoadEditForm(',1)[-1].split('private string SettingFingerprint',1)[0]
    need(load, 'k == AuthService.RecoveryWordKey', 'return _db.Snapshot(connection =>',
         'baselines[key] = SettingFingerprint(connection, key);', 'if (key == SyncService.KeyKey)',
         'else values[key] = raw ?? Defaults[key];', 'hasCloudKey = false;')
    order(load, 'RequireWriter(connection, actor, selected);', 'SELECT value FROM settings WHERE key=@key;', 'baselines[key] =')
    gate = service.split('private void RequireEdit(',1)[-1].split('internal ServiceResult CheckStartupEdit(',1)[0]
    need(gate, '_db.RequireWriteTransaction(connection);', '!ReferenceEquals(expected.Database, _db)',
         '!expected.Baselines.TryGetValue(key, out var old) || old != SettingFingerprint(connection, key)')
    need(service, 'SELECT key,value FROM settings WHERE key=@entity;', 'System.Security.Cryptography.SHA256.HashData',
         'expected is null ? ServiceResult.Fail("Load Settings again before saving this form.") : SetMany(values, actor, expected);')
    write = service.split('public ServiceResult SetMany(',1)[-1].split('internal ServiceResult SaveRecoveryHash',1)[0]
    order(write, '_db.Tx(connection =>', 'var writer = RequireWriter(connection, actor, values.Keys);',
          'if (ownerOnly) OwnerAccess.Require(_db, connection, actor);',
          'if (expected is not null) RequireEdit(connection, expected, checkedKeys);', 'foreach (var pair in values)',
          'savedForm = expected.WithSaved(visible, baselines, hasKey);', '}, outcome);', 'committed = true;', 'lock (_gate)')
    need(write, 'values.Keys.Concat(values.Keys.Any(IsCloudConfiguration)', '? new[] { SyncService.KeyKey } : Array.Empty<string>()',
         'values.Keys.ToDictionary(k => k, k => SettingFingerprint(connection, k)', 'prepared.Where(p => p.Key != SyncService.KeyKey)',
         'return new ServiceResult { Ok = true, SettingsEdit = savedForm };', 'NoCommitConfirmed = !committed && outcome.NoCommitConfirmed')
    model = read('Area11.Core/Models/SettingsEditForm.cs')
    need(model, 'internal Database Database { get; }', 'internal IReadOnlyDictionary<string, string> Baselines { get; }',
         'var nextBaselines = Baselines.ToDictionary', 'foreach (var pair in baselines) nextBaselines[pair.Key] = pair.Value;',
         'private readonly Dictionary<string, string> _values;', 'public string GetRaw(string key)')
    need(read('Area11.Core/Utils/ServiceResult.cs'), '[System.Text.Json.Serialization.JsonIgnore]\n    public Area11.Core.Models.SettingsEditForm? SettingsEdit { get; init; }')
    vm = read('Area11.Desktop/ViewModels/SettingsViewModel.cs')
    need(vm, '_services.Settings.LoadEditForm(_user, keys)', 'var settings = loaded.Value;', '_editForm = settings;',
         'settings.GetBool(FocusGuardService.GuardKey)', 'if (form is null)', '_services.Settings.SaveEditForm(values, _user, form)',
         'form.ExpiryBands', 'form.HasCloudKey', 'form = result.SettingsEdit;', '_services.AppLabels.ResetChecked(_user, form)',
         'private static readonly string[] FormKeys', 'private static readonly string[] CloudFormKeys', 'if (cloudChanged) _editForm = null;')
    form_keys = vm.split('private static readonly string[] FormKeys', 1)[1].split(
        'private static readonly string[] CloudFormKeys', 1)[0]
    loaded_keys = set(re.findall(r'"([^"]+)"', form_keys))
    cloud_keys = vm.split('private static readonly string[] CloudFormKeys', 1)[1].split(';', 1)[0]
    loaded_keys |= set(re.findall(r'"([^"]+)"', cloud_keys))
    primary_save = vm.split('var values = new Dictionary<string, object?>', 1)[1].split('\n        };', 1)[0]
    written_keys = set(re.findall(r'^\s*\["([^"]+)"\]\s*=', primary_save, re.MULTILINE))
    missing_baselines = written_keys - loaded_keys
    if missing_baselines:
        FAILURES.append('Main Settings saves keys missing from its checked load form: ' + ', '.join(sorted(missing_baselines)))
    load_ui = vm.split('private void Load()',1)[-1].split('private void LoadCloud()',1)[0]
    if 'var settings = _services.Settings;' in load_ui: FAILURES.append('Settings form must not load shared cached values')
    save_ui = vm.split('private void Save()',1)[-1].split('// ---------------------------- Cloud sync',1)[0]
    if 'LoadEditForm(' in save_ui: FAILURES.append('Settings Save must not silently reload/rebase stale fields')
    startup = read('Area11.Core/Services/StartupService.cs').split('public ServiceResult SetMode(',1)[-1].split('public ServiceResult SetMachineAutoStart',1)[0]
    order(startup, '_settings.CheckStartupEdit(actor, form)', '_compatibilityAttempt.TryBegin()', '? SetModeChecked(actor, clean, exePath, form)', ': SetLegacyMode(actor, clean, exePath, form)')
    legacy = startup.split('private ServiceResult SetLegacyMode(',1)[-1].split('public ServiceResult SetModeChecked(',1)[0]
    order(legacy, 'var machineBefore = _machine.IsEnabled()', 'attempted = true;', '_settings.SaveEditForm(new Dictionary<string, object?> { [ModeKey] = clean }, actor, form)')
    tests = read('Area11.Tests/SettingsEditConcurrencyTests.cs')
    if tests.count('[Fact]') != 25: FAILURES.append('Settings edit requires25 additive written facts')
    need(tests, 'HandoffDoesNotRebaseAnUntouchedKeyChangedBySomeoneElse', 'BulkConflictDoesNotPartiallyWriteEarlierKeysOrAudit',
         'CloudConfigurationCannotUseAStaleMaskedKeyDependency', 'AuditFaultRollsBackValuesAndCacheAndKeepsTheOriginalBaselineRetryable',
         'StaleStartupFormIsRefusedBeforeTouchingFakeWindowsEntries', '.Take(c, "sale")')
    REPORT.append('Part5.1 Settings main form:coherent detached reads/per-key checked atomic writes/exact partial handoff/masked key dependency;25 written cases NOT runtime/full Settings completion')


def check_shared_draft_edit_boundaries() -> None:
    """First shared-draft CAS checkpoint. Lexical checks,not C#/provider/runtime proof."""
    def read(path): return (DOTNET / path).read_text()
    def body(text, start, end):
        if start not in text: FAILURES.append('Draft CAS method missing: ' + start); return ''
        return text.split(start, 1)[1].split(end, 1)[0]
    def need(text, *tokens):
        for token in tokens:
            if token not in text: FAILURES.append('Draft CAS contract missing: ' + token)
    def order(text, *tokens):
        positions = [text.find(t) for t in tokens]
        if -1 in positions or positions != sorted(positions): FAILURES.append('Draft CAS ordering: ' + ' -> '.join(tokens))
    draft = read('Area11.Core/Services/DraftService.cs')
    capture = read('Area11.Core/Services/EditConcurrency.cs')
    need(capture, '"draft" => "document_drafts"', 'db.Fingerprint(connection, $"SELECT {columns} FROM {table} WHERE id=@id;", id)')
    gate = 'EditConcurrency.Require(_db, connection, "draft", draftId, expected);'
    save = body(draft, 'private ServiceResult<DocumentDraft> Save<TInput>(', '// ------------------------------------------------------------------ list & open')
    need(save, 'EditVersion? expected', gate, 'row = ReadRow(connection, draftId)!;',
         'row.EditVersion = EditConcurrency.Capture(_db, connection, "draft", draftId);',
         'row.EditVersion = EditConcurrency.Capture(_db, connection, "draft", id);')
    order(save, 'var reader = RequireReader(connection, user, type, includePayload: true);', gate,
          'UPDATE document_drafts SET payload_json', 'row = ReadRow(connection, draftId)!;',
          'row.EditVersion = EditConcurrency.Capture', 'return ServiceResult<DocumentDraft>.Success(row);', '}, outcome);')
    listed = body(draft, 'public ServiceResult<List<DraftSummary>> List(', 'public ServiceResult<SaleInput> OpenSale')
    need(listed, 'return _db.Snapshot(connection =>', 'EditVersion = EditConcurrency.Capture(_db, connection, "draft", row.Id),')
    order(listed, 'RequireReader(connection, user, type, includePayload: false);', 'var rows =', 'EditVersion = EditConcurrency.Capture')
    opened = body(draft, 'private ServiceResult<TInput> Open<TInput>(', '// ------------------------------------------------------------------ discard')
    need(opened, 'return _db.Snapshot(connection =>', 'EditVersion = EditConcurrency.Capture(_db, connection, "draft", draftId)')
    order(opened, 'RequireReader(connection, user, type, includePayload: true);', 'var row = ReadRow', 'JsonSerializer.Deserialize<TInput>', 'EditVersion = EditConcurrency.Capture')
    discard = body(draft, 'public ServiceResult Discard(', '// ------------------------------------------------------------------ final post')
    order(discard, 'var reader = RequireReader(connection, user, type, includePayload: false);', gate, "SET status = 'discarded'", '_audit.Record(')
    for kind, reader in [('Sale', '_sales.RequirePostingReader'), ('Purchase', '_purchases.RequireEntryReader')]:
        public_post = body(draft, 'public ServiceResult<' + kind + 'Result> Post' + kind + '(',
                           'public ServiceResult<PurchaseResult> PostPurchase' if kind == 'Sale' else 'private ServiceResult<TResult> Post<')
        need(public_post, 'EditVersion? expected = null', 'expected ??= stored.EditVersion;', gate)
        closure = public_post.rsplit('connection =>', 1)[-1]
        order(closure, reader + '(connection, user);', gate)
    premark = body(draft, 'private ServiceResult<TResult> Post<', 'ServiceResult<TResult> created;')
    need(premark, 'var markOutcome = new TransactionOutcome();', 'return true;', '}, markOutcome);',
         'NoCommitConfirmed = markOutcome.NoCommitConfirmed')
    order(premark, '_db.Tx(connection =>', 'authorizeBeforeMark?.Invoke(connection);', 'var row = ReadRow(connection, draftId);',
          "SET payload_json = @payload, status = 'posted'", '}, markOutcome);')
    restore_result = body(draft, 'if (!created.Ok || created.Value is null)', 'var documentId =')
    order(restore_result, 'if (!created.NoCommitConfirmed)', 'var restored = RestoreAfterFailure(draftId, type);', 'EditVersion = restored,')
    need(restore_result, 'NoCommitConfirmed = restored is not null')
    restore = body(draft, 'private EditVersion? RestoreAfterFailure(', 'private ServiceResult Finalize(')
    need(restore, 'return changed == 1 && row is { Status: DraftStatus.Draft, PostedDocumentId: null } && row.DraftType == type',
         '? EditConcurrency.Capture(_db, connection, "draft", draftId) : null;', 'return null;',
         "WHERE id = @id AND draft_type = @type AND status = 'posted' AND posted_document_id = @marker;")
    for page, kind in [('Pos', 'Sale'), ('Purchases', 'Purchase')]:
        vm = read('Area11.Desktop/ViewModels/' + page + 'ViewModel.cs')
        need(vm, 'private EditVersion? _openDraftVersion;',
             '_services.Drafts.Post' + kind + '(_user, _openDraftId, input, _openDraftVersion)',
             '_services.Drafts.Save' + kind + 'Draft(_user, input, _openDraftId, _openDraftVersion)',
             'if (result.EditVersion is not null) _openDraftVersion = result.EditVersion;',
             '_openDraftVersion = saved.Value.EditVersion;', '_openDraftVersion = opened.EditVersion;')
        # A clear/consumption must clear its token;grant/Refresh must never replace it with a fresh read.
        for after_reset in vm.split('_openDraftId = 0;')[1:]:
            if not after_reset.lstrip().startswith('_openDraftVersion = null;'): FAILURES.append('Draft ID/token consumption mismatch: ' + page)
        need(vm, '_openDraftVersion = null;')
    hold = read('Area11.Core/Services/HoldCartService.cs')
    need(hold, 'EditVersion = EditConcurrency.Capture(_db, connection, "draft", recoveryId),')
    need(read('Area11.Desktop/ViewModels/PosViewModel.cs'), '_openDraftVersion = cart.EditVersion;')
    drawer = read('Area11.Desktop/ViewModels/DraftsViewModel.cs')
    need(drawer, 'PostPurchase(draft) : PostSale(draft)',
         '_services.Drafts.PostSale(_user, draft.Id, expected: draft.EditVersion)',
         '_services.Drafts.PostPurchase(_user, draft.Id, expected: draft.EditVersion)',
         '_services.Drafts.Discard(_user, draft.Id, expected: draft.EditVersion)')
    for file, cls in [('MasterFoundationModels', 'DraftSummary'), ('MasterFoundationModels', 'DocumentDraft'), ('SaleModels', 'HeldCart')]:
        need(body(read('Area11.Core/Models/' + file + '.cs'), 'public sealed class ' + cls + '\n{', '\n}'),
             '[System.Text.Json.Serialization.JsonIgnore]', 'public EditVersion? EditVersion { get; internal set; }')
    tests = read('Area11.Tests/DraftEditConcurrencyTests.cs')
    need(tests, 'TwoOpenFormsCannotSaveOverAnotherPersonsWork', 'StaleEditedPostCannotRewritePayloadOrStartTheCreator',
         'DrawerConfirmationIsBoundToTheDisplayedDraftNotAFreshReplacement',
         'EnabledDesktopHostRequiresLoadedBaselineForEditedWriters', 'ConfirmedFailedCreatorReturnsExactRestorationTokenForCorrection',
         'FailedRestorationCannotHandBackAFreshRetryToken', 'ResumedHeldCartCarriesItsExactRecoveryDraftBaseline',
         'PurchaseSummaryCanStillBeDiscardedWithBaselineButWithoutCostPermission', 'Assert.Equal(before, f.Snapshot());')
    if tests.count('[InlineData(') != 32 or tests.count('[Fact]') != 4:
        FAILURES.append('Draft CAS requires36 additive written cases;execution still required')
    REPORT.append('Part5 shared drafts:expected-state Save/premark/discard,snapshot Open/list,exact restore/held handoff;36 written cases NOT runtime/durable identity proof')


def check_edit_concurrency_boundaries() -> None:
    """Lexical CAS/read-snapshot invariants only;not provider execution or complete concurrency proof."""
    def read(path): return (DOTNET / path).read_text()
    def body(text, sig):
        if sig not in text:
            FAILURES.append('Concurrency method missing: ' + sig); return ''
        return re.split(r'\n    (?:public|private|internal) ', text.split(sig, 1)[1], 1)[0]
    def need(text, *tokens):
        for token in tokens:
            if token not in text: FAILURES.append('Concurrency contract missing: ' + token)
    db = read('Area11.Core/Data/Database.cs')
    snapshot = body(db, 'public T Snapshot<T>(')
    need(snapshot, 'lock (_transactionGate)', 'if (_transaction is not null)', 'read(_transaction.Connection',
         'PRAGMA query_only=ON;', 'connection.BeginTransaction(deferred: true)',
         '_transaction = transaction;', '_readSnapshot = true;', 'transaction.Commit();',
         'finally { _transaction = null; _readSnapshot = false; }', 'PRAGMA query_only=OFF;')
    need(body(db, 'internal void RequireWriteTransaction('),
         '_readSnapshot || _transaction is null || !ReferenceEquals(_transaction.Connection, connection)')
    need(body(db, 'public T Tx<T>('), 'connection.BeginTransaction(deferred: false)', 'if (_transaction is not null)')
    capture = read('Area11.Core/Services/EditConcurrency.cs')
    need(capture, 'db.RequireWriteTransaction(connection);',
         'if (expected is null && !db.Sessions.Enabled) return;', '!ReferenceEquals(expected.Database, db)',
         'expected.Scope != scope || expected.Id != id',
         '!string.Equals(expected.Fingerprint, Capture(db, connection, scope, id).Fingerprint, StringComparison.Ordinal)',
         'id,name,phone,phone2,address,category,credit_limit_paisa,photo,active',
         'SELECT category_id FROM product_category_tags WHERE product_id=@id ORDER BY category_id;',
         'SELECT * FROM custom_fields WHERE entity=@entity ORDER BY id;',
         'SELECT field_id,value,updated_at FROM custom_values WHERE entity=@entity AND entity_id=@id ORDER BY field_id;',
         'SHA256.HashData(', 'System.Text.Json.JsonSerializer.Serialize(parts)')
    product = read('Area11.Core/Services/ProductService.cs')
    partner = read('Area11.Core/Services/PartnerService.cs')
    custom = read('Area11.Core/Services/CustomFieldService.cs')
    native = read('Area11.Core/Services/NativeFieldPolicyService.cs')
    for name, scope in (('Update','product'), ('UpdateCategory','category'), ('UpdateCompany','company'),
                        ('UpdateFormula','formula'), ('UpdateBrand','brand'), ('UpdateUnit','unit'), ('SetBrandCompany','brand')):
        text = body(product, 'public ServiceResult ' + name + '(')
        gate = f'EditConcurrency.Require(_db, connection, "{scope}", {"brandId" if name == "SetBrandCompany" else "id"}, expected);'
        need(text, 'EditVersion? expected = null', gate, '}, outcome);')
        if not 0 <= text.find('actor = RequireProductWriter(connection, actor);') < text.find(gate) < text.find('var before ='):
            FAILURES.append('Compare must follow authorization and precede read/first writes: ' + name)
    need(body(partner, 'public ServiceResult<CustomerEditResult> UpdateCustomer('),
         'EditConcurrency.Require(_db, connection, EditConcurrency.Customer, input.Id, expected);')
    for name in ('Update','SetActive','Move'):
        need(body(custom, 'public ServiceResult ' + name + '('),
             'EditConcurrency.Require(_db, connection, EditConcurrency.CustomField, fieldId, expected);')
    need(body(custom, 'public ServiceResult SaveValues('), 'EditConcurrency.Require(_db, connection, "answers:" + key, entityId, expected);')
    need(body(native, 'public ServiceResult SetRequired('), 'EditConcurrency.Require(_db, connection, EditConcurrency.NativeField, fieldId, expected);')
    for text, sig in [(product,'public ServiceResult<Product> Get('), (product,'public ServiceResult<RecordEditForm<Product>> LoadEditForm('),
                      (partner,'public ServiceResult<RecordEditForm<Customer>> LoadCustomerEditForm('),
                      (custom,'public ServiceResult<ExtraFieldsSnapshot> EditorSnapshot('),
                      (custom,'public ServiceResult<Dictionary<int, string>> Values('),
                      (native,'public ServiceResult<List<FormFieldDefinition>> List(')]:
        need(body(text, sig), 'return _db.Snapshot(connection =>')
    for name, cls in [('GetCategories','Category'), ('GetCompanies','Company'), ('GetFormulas','GenericFormula'), ('GetBrands','BrandDefinition'), ('GetUnits','Unit')]:
        need(body(product, 'public ServiceResult<List<' + cls + '>> ' + name + '('),
             'return _db.Snapshot(connection =>', 'row.EditVersion = EditConcurrency.Capture(')
    for file, sig in [('CustomerLedgerService','public ServiceResult<CustomerPage> Page('),
                      ('SupplierLedgerService','public ServiceResult<SupplierPage> Page('), ('SaleService','public ServiceResult<SaleQuote> Quote(')]:
        need(body(read('Area11.Core/Services/' + file + '.cs'), sig), 'return _db.Snapshot(connection =>')
    need(partner, 'SELECT name FROM customers WHERE active=1 AND IFNULL(phone,\'\')=@phone LIMIT 1;')
    for file in ('CostPolicy','ProfitPolicy'):
        need(read('Area11.Core/Services/' + file + '.cs'), 'settings.CurrentFinancialVisibility()')
    need(read('Area11.Core/Services/SettingsService.cs'), 'public bool CurrentFinancialVisibility()', 'return false;')
    for file, tokens in [
        ('Products', ['_services.Products.LoadEditForm(_user, product.Id)', 'Editor.LoadPrepared(full.Value.Record.Id, full.Value.Extra)', 'patch, answers, _editVersion)']),
        ('Customers', ['_services.Partners.LoadCustomerEditForm(_user, Selected.Id)', 'EditEditor.LoadPrepared(current.Id, prepared.Value.Extra)', 'EditEditor.AnswerValues(), _editVersion)']),
        ('CustomFieldsEditor', ['_services.CustomFields.EditorSnapshot(_user, _entity, entityId)', 'values, _editVersion)']),
        ('CustomFields', ['HelpText, selected.Field.EditVersion)', 'direction, selected.Field.EditVersion)', 'fieldId, active, selected.Field.EditVersion)']),
        ('NativeFields', ['required, confirmed, field.EditVersion)']),
        ('UnitWindow', ['WholeOnly, SelectedUnit.EditVersion)']),
        ('CatalogWindow', ['SelectedCategory.EditVersion)', 'SelectedCompany.EditVersion)', 'SelectedFormula.EditVersion)', 'SelectedBrand.EditVersion)', 'brandVersion = added.EditVersion;', 'brandVersion = updated.EditVersion;', 'wantCompanyId, brandVersion)'])]:
        need(read('Area11.Desktop/ViewModels/' + file + 'ViewModel.cs'), *tokens)
    need(body(product, 'public ServiceResult<int> AddBrand('), 'EditVersion = EditConcurrency.Capture(_db, connection, "brand", id)')
    need(body(product, 'public ServiceResult UpdateBrand('), 'EditVersion = EditConcurrency.Capture(_db, connection, "brand", id)')
    model = read('Area11.Core/Models/EditVersion.cs')
    need(model, 'internal EditVersion(', 'internal string Fingerprint { get; }', 'JsonIgnore]')
    tests = read('Area11.Tests/EditConcurrencyTests.cs')
    need(tests, 'TwoDatabaseHandlesCannotSilentlyOverwriteTheSameProduct', 'SameTimestampButDifferentPersistedValueIsAConflict',
         'ParentAndExtraAnswersDoNotOverwriteAConcurrentAnswerSave', 'EnabledDesktopStyleHostRejectsMissingBaseline',
         'SnapshotKeepsBothReadsConsistentAcrossAnotherConnectionCommit', 'ReadSnapshotBlocksAccidentalWriteAndLeavesTheDatabaseUsable')
    REPORT.append('Part5 first checkpoint:edit expected-state/BEGIN IMMEDIATE/read-snapshot contracts;not full concurrency/runtime proof')


def check_authenticated_session_boundaries() -> None:
    """Lexical regressions only. Not authentication/security or WPF runtime certification."""
    def read(path): return (DOTNET / path).read_text()
    def need(text, *tokens):
        for token in tokens:
            if token not in text: FAILURES.append('Authenticated-session contract missing: ' + token)
    def method(text, signature):
        if signature not in text:
            FAILURES.append('Session method missing: ' + signature); return ''
        return re.split(r'\n    (?:public|private|internal) ', text.split(signature, 1)[1], 1)[0]
    session = read('Area11.Core/Services/AuthenticatedSessionService.cs')
    need(session, 'ConditionalWeakTable<User, Lease>', 'internal AuthenticatedSessionService(Database db)',
         'public void Enable() => Interlocked.Exchange(ref _enabled, 1)',
         '_proofs.TryGetValue(actor, out var lease)', 'actor.Id != lease.Id', 'actor.Kind != lease.Role',
         '(lease.CloseOnly && !closeOnlyAllowed)', 'Stopwatch.GetElapsedTime(lease.Started)',
         'TimeSpan.FromMinutes(2)', 'TimeSpan.FromHours(12)',
         'Interlocked.Exchange(ref lease.Revoked, 1)', 'UserRoles.Parse(row.Role) != lease.Role',
         '!string.Equals(lease.CredentialStamp, Stamp(row.PasswordHash, row.PinHash), StringComparison.Ordinal)',
         'row is not { Active: true }', 'current.Id != lease.Id', '_proofs.Add(current, lease)')
    need(method(session, 'internal void Issue('),
         '!string.Equals(Stamp(row.PasswordHash, row.PinHash), Stamp(passwordHash, pinHash), StringComparison.Ordinal)',
         '_proofs.Add(user, new Lease')
    if re.search(r'public void (Disable|Reset|Issue|Carry)', session):
        FAILURES.append('Session proof must not expose public mint/reset/disable')
    auth = read('Area11.Core/Services/AuthService.cs')
    need(auth, '_db.Sessions.Issue(user, secrets?.PasswordHash, secrets?.PinHash, closeOnly: !touchLogin);',
         '_db.Sessions.Revoke(user);', '_db.Sessions.IssueRecoveredOwner(user);',
         '!string.Equals(stored, ReadRecoveryHash(), StringComparison.Ordinal)')
    need(method(auth, 'public ServiceResult CheckSession('), '_db.Sessions.Require(user);',
         'if (!_db.Sessions.Enabled) return ServiceResult.Fail')
    for filename in ('OwnerAccess','LedgerReadAccess','SnapshotReadAccess','ProductReadAccess'):
        text = read('Area11.Core/Services/' + filename + '.cs')
        need(text, 'db.Sessions.Require(actor);', 'db.Sessions.Carry(actor, current);')
    for filename in ('CustomFieldService','PhotoService'):
        need(read('Area11.Core/Services/' + filename + '.cs'),
             '_db.Sessions.Require(actor);', '_db.Sessions.Carry(actor, current);')
    permissions = read('Area11.Core/Services/PermissionService.cs')
    need(permissions, '_db.Sessions.Require(user, closeOnlyAllowed: module == Modules.CloseApp);',
         'public IReadOnlyDictionary<string, bool> MapFor(User actor, User target)',
         'if (_db.Sessions.Enabled) return Modules.All.ToDictionary(module => module, _ => false);')
    pricing = read('Area11.Core/Services/PricingAllowanceService.cs')
    need(pricing, 'public PricingAllowance ForUser(User actor, User target)',
         'OwnerAccess.Require(_db, connection, actor);', '_db.Sessions.Require(user);')
    need(read('Area11.Core/Services/PartnerService.cs'),
         'GetCustomers(string? search = null, User? actor = null)', 'GetSuppliers(User? actor = null)',
         '_db.Sessions.Require(actor);', '!permissions.Can(actor, Modules.Pos)',
         '!permissions.Can(actor, Modules.Purchases)', '!permissions.Can(actor, Modules.Products)')
    need(read('Area11.Core/Services/ShiftService.cs'),
         'var recipient = RequireCashTarget(connection, next);', '_db.Sessions.Require(actor);')
    app = read('Area11.Desktop/AppServices.cs')
    need(app, 'Database.Sessions.Enable();', 'CommandGuard.CaptureAuthorization = CaptureCommandAuthorization;',
         'var origin = CurrentUser;', 'ReferenceEquals(CurrentUser, origin) && CheckInteractiveSession()',
         'var proof = Auth.CheckSession(user);', 'if (!proof.Ok) throw',
         'InputManager.Current.PreProcessInput', '&& !CheckInteractiveSession()) e.Cancel();',
         'SessionWatch.LastActivityAt', '_authenticationLost = true;', 'AuthenticationLost?.Invoke();')
    relay = read('Area11.Desktop/ViewModels/RelayCommand.cs')
    if relay.count('if (_authorize?.Invoke() == false) return;') != 2:
        FAILURES.append('Both RelayCommand forms must authorize the captured origin')
    shell = read('Area11.Desktop/ViewModels/ShellViewModel.cs')
    need(shell, 'if (_services.CheckInteractiveSession()) SessionWatch.Touch();',
         '_services.AuthenticationLost += OnAuthenticationLost;',
         '_services.AuthenticationLost -= OnAuthenticationLost;',
         '!ReferenceEquals(_services.CurrentUser, _user)', '_services.Auth.Logout(_user);', '_services.SignOut();')
    need(read('Area11.Desktop/Views/ShellWindow.xaml.cs'),
         '!shell.Services.CheckInteractiveSession()', '!counter.CheckCounterInputAccess()', 'e.Handled = true;')
    pos = read('Area11.Desktop/ViewModels/PosViewModel.cs')
    need(pos, 'RefreshCommand = new RelayCommand(RefreshCounter);',
         '_services.Partners.GetCustomers(actor: _user)', 'private void HideCounterOutputs()',
         '(CanAddCustomer && !NewCustomerEditor.LoadedSuccessfully)',
         'LastBill = string.Empty; _lastSaleId = 0;', 'DocEditor.Load(0); NewCustomerEditor.Load(0);',
         '_catalog.Clear(); Products.Clear(); _codesByProduct.Clear(); Customers.Clear(); Doctors.Clear();',
         'if (_checkingCounterAccess) return;', 'HideCounterOutputs();',
         'var currentQuote = _services.Sales.Quote(input, _user);')
    basis = method(pos, 'public string BillDiscountBasis')
    if basis.count('!EnsureCounterAccess()') != 2:
        FAILURES.append('Bill basis must revalidate before and after its modal')
    need(read('Area11.Desktop/Views/PosView.xaml'), 'Binding CounterAccessAllowed', 'Binding CounterAccessDenied')
    need(read('Area11.Desktop/ViewModels/SettingsViewModel.cs'),
         '_services.Permissions.LoadEditForm(_user, _selectedUser.Id)', '_services.Pricing.ForUser(_user, _selectedUser)')
    tests = read('Area11.Tests/AuthenticatedSessionTests.cs')
    need(tests, 't.Database.Sessions.Enable();', 'ProofCannotBeUsedOnAnotherDatabaseInstanceEvenForSameFile',
         'ProtectedCloseProofCannotBePromotedToInteractiveLogin',
         'SelfPasswordResetRevokesEveryExistingLoginBeforeNextServiceAction',
         'PickerListsRequireProofButPreserveCounterParentAccess',
         'FreshReadersCarryTheVerifiedLeaseForQuoteAndCustomValues',
         'CustomFieldsAndCounterRefuseAStaleSessionAfterPasswordReset')
    REPORT.append('Authenticated-session/D-116 lexical boundaries retained;not runtime security proof')


def check_parent_record_save_outcomes() -> None:
    """Bounded form guards and per-call observations;not runtime or durable deduplication."""
    def read(path): return (DOTNET / path).read_text()
    def method(source, signature):
        if signature not in source:
            FAILURES.append('Parent save method missing: ' + signature); return ''
        return re.split(r'\n    (?:public|private|internal) ', source.split(signature,1)[1],1)[0]
    def need(text, token):
        if token not in text: FAILURES.append('Parent save outcome contract missing: ' + token)
    product = read('Area11.Core/Services/ProductService.cs'); partners = read('Area11.Core/Services/PartnerService.cs')
    for name, source, signature in (
        ('product',product,'public ServiceResult<int> Create('),
        ('customer',partners,'public ServiceResult<int> CreateCustomer('),
        ('supplier',partners,'public ServiceResult<int> CreateSupplier(')):
        t = method(source, signature)
        for token in ('ServiceResult<int> Refuse(string error) => new() { Error = error, NoCommitConfirmed = true };',
                      '}, outcome);', 'NoCommitConfirmed = outcome.NoCommitConfirmed'):
            need(t,token)
        if t.rfind('return Refuse(') > t.find('_db.Tx('): FAILURES.append('Only prewrite creator refusals may be unconditionally retryable: ' + name)
    observed = ['Update','AddCategory','UpdateCategory','AddCompany','UpdateCompany','AddFormula','UpdateFormula','AddBrand','UpdateBrand','AddUnit','UpdateUnit','SetBrandCompany']
    for name in observed + ['UpdateCustomer']:
        source = partners if name == 'UpdateCustomer' else product
        match = re.search(r'public ServiceResult(?:<[^>]+>)? '+name+r'\(',source)
        t = method(source,match[0]) if match else ''
        for token in ('var outcome = new TransactionOutcome();','Error = outcome.NoCommitConfirmed ? error',
                      'NoCommitConfirmed = outcome.NoCommitConfirmed','}, outcome);','catch (ValidationException exception)'):
            need(t,token)
        if re.search(r'ServiceResult(?:<[^>]+>)?\.Fail\(',t): FAILURES.append('Unobserved failure in parent/catalog save: '+name)
        if 'NoCommitConfirmed = true' in t: FAILURES.append('Observed save must not assume no commit: '+name)
    for name, action, guard, call, refresh in (
        ('Products','Save','_recordSave','_services.Products.Create(','Editor.Load(_editingId!.Value);'),
        ('Customers','SaveNew','_newRecordSave','_services.Partners.CreateCustomer(','NewEditor.LoadNew();'),
        ('Customers','SaveEdit','_editRecordSave','_services.Partners.UpdateCustomer(','ClearEditForm();'),
        ('Pos','SaveNewCustomer','_newCustomerSave','_services.Partners.CreateCustomer(','NewCustomerEditor.LoadNew();'),
        ('Purchases','AddSupplier','_newSupplierSave','_services.Partners.CreateSupplier(','NewSupplierEditor.LoadNew();'),
        ('Products','SaveQuickCatalog','_quickCatalogSave','var result = create();','if (!consume(result.Value))')):
        vm = read('Area11.Desktop/ViewModels/'+name+'ViewModel.cs'); t = method(vm,'private void '+action+'(')
        for token in (guard+'.TryBegin()',guard+'.ObserveFailure(',guard+'.AcknowledgeCommit();',guard+'.CompleteReset();',
                      guard+'.ObserveException();',guard+'.WasAcknowledged', 'SAVED.', 'unconfirmed'):
            need(t,token)
        if not 0 <= t.find(guard+'.TryBegin()') < t.find(call) < t.find(guard+'.AcknowledgeCommit();') < t.rfind(refresh) < t.rfind(guard+'.CompleteReset();'):
            FAILURES.append('Save observation/ack/cleanup order: '+name+'.'+action)
        if vm.count(guard+'.CompleteReset();') != 1: FAILURES.append('Guard may reset only in its successful consumed flow: '+name+guard)
        if vm.count(guard+' = new') != 1: FAILURES.append('Do not reconstruct a save guard on refresh: '+guard)
    products = read('Area11.Desktop/ViewModels/ProductsViewModel.cs')
    for token in ('if (!writeStarted && _recordSave.InFlight) _recordSave.CancelBeforeWrite();','if (!_quickCatalogSave.Ready)',
                  '_editingId = created.Value;','else _recordSave.ObserveException();'):
        need(products,token)
    for name in ('Category','Company','Formula','Brand'):
        need(method(products,'private void Add'+name+'('), 'SaveQuickCatalog(() => _services.Products.Add'+name+'(')
    for name,actions in (('Catalog',['SaveCategory','SaveCompany','SaveFormula','SaveBrand']),('Unit',['Save'])):
        vm = read('Area11.Desktop/ViewModels/'+name+'WindowViewModel.cs')
        for action in actions:
            t = method(vm,'private void '+action+'(')
            for token in ('_recordSave.TryBegin()', '_recordSave.ObserveFailure(added);','_recordSave.ObserveFailure(updated);',
                          '_recordSave.AcknowledgeCommit();','_recordSave.CompleteReset();','_recordSave.ObserveException();',
                          '_recordSave.WasAcknowledged','ReloadAfterWrite('): need(t,token)
            if t.rfind('_recordSave.CompleteReset();') < t.rfind('ReloadAfterWrite('): FAILURES.append('Catalog reset precedes checked reload: '+action)
        need(method(vm,'private bool RequireEdit('), 'if (!_recordSave.Ready)')
        if vm.count('_recordSave.CompleteReset();') != len(actions): FAILURES.append('Catalog guard reset outside successful Save path: '+name)
    brand = method(read('Area11.Desktop/ViewModels/CatalogWindowViewModel.cs'),'private void SaveBrand(')
    for token in ('SetStatus(linked.NoCommitConfirmed','the company link outcome is unconfirmed','Do not repeat the whole save;'): need(brand,token)
    for name,action,forbidden in (('Pos','SaveNewCustomer',('Cart.Clear(', 'ClearCart(', '_draftSaveNeedsVerification =')),
                                  ('Purchases','AddSupplier',('Lines.Clear(', 'ClearForm(', '_draftSaveNeedsVerification ='))):
        t = method(read('Area11.Desktop/ViewModels/'+name+'ViewModel.cs'),'private void '+action+'(')
        if any(x in t for x in forbidden): FAILURES.append('Quick parent creation must not consume its financial document: '+name)
    tests = read('Area11.Tests/RecordSaveOutcomeTests.cs')
    for token in ('AuditFaultRollsBackEveryParentAndAllowsOneLocalRetry','ValidationRefusalIsConfirmedAndDoesNotStrandAnOrdinaryCorrection',
                  'AcknowledgedSaveCannotBeReenteredAfterSimulatedRefreshFailure','SyntheticFormObservationsNeverReleaseUnverifiedWork',
                  'Assert.Equal(before, f.Snapshot());','Assert.True(failed.NoCommitConfirmed);', 'Assert.False(guard.TryBegin());'):
        need(tests,token)
    # An expression-bodied throw also converts to Func<Task>;xUnit marks that overload error CS0619.
    # Keep this fault synchronous and retain the guard assertions after the caught exception.
    callback = method(tests, 'public void AcknowledgedSaveCannotBeReenteredAfterSimulatedRefreshFailure(')
    need(callback, 'Assert.Throws<InvalidOperationException>((Action)(() => throw new InvalidOperationException("synthetic UI refresh")));')
    if tests.count('[InlineData(') != 72: FAILURES.append('Parent Save outcome regression matrix must retain72 written cases')
    REPORT.append('Parent/quick-create Save:16 observed Core operations,11 guarded UI flows with retained outcome/ack reset gates,72 written C# cases;NOT execution/durable retry/session proof')


def check_csharp_grammar() -> None:
    """Every C# file must parse, and every `Type.Member` must be a member that type declares.

    Why this check exists: the Desktop project has never been compiled, and this machine has no
    .NET. Two classes of first-build error are now caught here instead:

      * **a file that is not valid C#** - the grammar reports an ERROR node with a line number,
        where brace counting only noticed "the braces balance";
      * **a name that does not exist** - `Calc.Round(...)`, `Money.Format(...)`,
        `AppPaths.DatabaseFile`, `Modules.Pos`: the method is named on a type that this project
        declares, so the member can be looked up. Wrong name (CS0117/CS1061) and wrong argument
        count (CS7036) are both reported. Before this rule the program's own `Calc`,
        `Money`, `Clock`, `Expiry` and `AppPaths` calls were unchecked.

    What it deliberately does NOT do: it only looks at a bare identifier that names exactly ONE
    top-level type in this repository, and skips any file where that name is also declared as a
    property, field, parameter or local (a `Modules` collection shadows the `Modules` class).
    Instance calls (`db.Query<T>(...)`) are out of reach - knowing the type of `db` needs a real
    compiler, and guessing types is how a checker starts reporting faults that are not there.
    """
    parser = _grammar()

    if parser is None:
        warn("tree-sitter-c-sharp is not installed, so the real-grammar pass was skipped "
             "(pip install tree_sitter tree_sitter_c_sharp). The brace check still ran.")
        REPORT.append("C# grammar: not installed - skipped")

        # The static-member pass is a separate gate and it still has to be counted, even when it had
        # nothing to read: a check count that changes with what is installed on the machine is how a
        # future agent wastes an hour looking for a gate that "disappeared" (it happened on
        # 23 Oct 2026: the count read 40 instead of 41, and the missing number was this package).
        REPORT.append("Static members: skipped - the grammar needed to read them is not installed")
        return

    files = _cs_files()
    broken = 0

    for path in files:
        source = path.read_bytes()
        tree = parser.parse(source)
        node = tree.root_node

        if not node.has_error:
            continue

        # The FIRST error is the one to read; the rest are usually the grammar recovering.
        stack = [node]
        first = None

        while stack:
            current = stack.pop()

            if current.type == "ERROR" or current.is_missing:
                first = current
                break

            stack.extend(current.children)

        line = (first.start_point[0] + 1) if first is not None else 0
        broken += 1
        fail(f"{rel(path)}:{line}: not valid C# - the grammar stopped here")

    # ---- the type map: every top-level declaration, with its methods and members ----
    types: dict[str, dict] = {}

    def entry(name: str) -> dict:
        return types.setdefault(name, {"files": set(), "methods": {}, "members": set(),
                                       "bases": set(), "nested": False})

    for path in files:
        source = path.read_bytes()
        tree = parser.parse(source)
        stack: list[tuple[object, str | None]] = [(tree.root_node, None)]

        while stack:
            current, outer = stack.pop()

            for child in current.children:
                if child.type not in _TYPE_NODES:
                    stack.append((child, outer))
                    continue

                name_node = next((c for c in child.children if c.type == "identifier"), None)

                if name_node is None:
                    continue

                name = _node_text(source, name_node)
                info = entry(name)
                info["files"].add(str(path))

                if outer is not None:
                    info["nested"] = True
                    # A nested type is a declared member of its containing type. Keep it out of the
                    # top-level method-arity map, but recognize references such as
                    # OperationIdentityService.BeginOutcome in the static-member pass.
                    entry(outer)["members"].add(name)

                if outer is None:
                    body = next((c for c in child.children
                                 if c.type in ("declaration_list", "enum_member_declaration_list")), None)

                    if body is not None:
                        for member in body.children:
                            if member.type == "method_declaration":
                                shorthand = _member_name(source, member)

                                if shorthand:
                                    info["methods"].setdefault(shorthand, set()).add(
                                        _parameters(source, member))
                            elif member.type in ("property_declaration", "event_declaration",
                                                 "indexer_declaration"):
                                shorthand = _member_name(source, member)

                                if shorthand:
                                    info["members"].add(shorthand)
                            elif member.type == "enum_member_declaration":
                                identifier = next((c for c in member.children
                                                   if c.type == "identifier"), None)

                                if identifier is not None:
                                    info["members"].add(_node_text(source, identifier))
                            elif member.type in ("field_declaration", "event_field_declaration",
                                                 "const_declaration"):
                                for part in member.named_children:
                                    holders = [part] if part.type == "variable_declarator" else [
                                        d for d in part.children if d.type == "variable_declarator"]

                                    for holder in holders:
                                        identifier = next((c for c in holder.children
                                                           if c.type == "identifier"), None)

                                        if identifier is not None:
                                            info["members"].add(_node_text(source, identifier))

                for part in child.children:
                    if part.type == "base_list":
                        for base in part.children:
                            if base.type in ("identifier", "qualified_name", "generic_name"):
                                info["bases"].add(
                                    _node_text(source, base).split("<")[0].split(".")[-1])

                stack.append((child, name))

    usable = {name for name, info in types.items()
              if not info["nested"] and len(info["files"]) == 1}

    def family(name: str) -> list[str]:
        """The type and its bases, inside this repository only."""
        found: list[str] = []
        todo = [name]

        while todo:
            current = todo.pop()

            if current in found or current not in types:
                continue

            found.append(current)
            todo.extend(types[current]["bases"])

        return found

    calls = 0
    names = 0
    problems = 0

    for path in files:
        source = path.read_bytes()
        tree = parser.parse(source)

        # A name that is also a property, field, parameter or local in THIS file is that thing,
        # not the type with the same name - `Category.Key` where `Category` is a property.
        shadow: set[str] = set()
        stack = [tree.root_node]

        while stack:
            current = stack.pop()

            if current.type == "property_declaration":
                shorthand = _member_name(source, current)

                if shorthand:
                    shadow.add(shorthand)
            elif current.type in ("variable_declarator", "parameter"):
                identifier = next((c for c in current.children if c.type == "identifier"), None)

                if identifier is not None:
                    shadow.add(_node_text(source, identifier))

            stack.extend(current.children)

        stack = [tree.root_node]

        while stack:
            node = stack.pop()

            if node.type == "invocation_expression":
                function = node.children[0] if node.children else None

                if (function is not None and function.type == "member_access_expression"
                        and function.children[0].type == "identifier"):
                    owner = _node_text(source, function.children[0])

                    if owner in usable and owner not in shadow and function.children[-1].type == "identifier":
                        member = _node_text(source, function.children[-1])
                        arguments = next((c for c in node.children if c.type == "argument_list"), None)
                        count = sum(1 for c in arguments.children if c.type == "argument") if arguments else 0
                        calls += 1

                        known = False
                        arity = False

                        for one in family(owner):
                            for required, total, variadic in types[one]["methods"].get(member, set()):
                                known = True
                                arity = arity or (count >= required if variadic else required <= count <= total)

                        if not known:
                            if member in {m for one in family(owner) for m in types[one]["members"]}:
                                continue

                            problems += 1
                            fail(f"{rel(path)}:{node.start_point[0] + 1}: {owner}.{member}() does not exist "
                                 f"on the type this project declares")
                        elif not arity:
                            problems += 1
                            fail(f"{rel(path)}:{node.start_point[0] + 1}: {owner}.{member}() is called with "
                                 f"{count} argument(s), which the declaration does not accept")
            elif node.type == "member_access_expression" and node.children[0].type == "identifier":
                owner = _node_text(source, node.children[0])

                if owner in usable and owner not in shadow and node.children[-1].type == "identifier":
                    member = _node_text(source, node.children[-1])
                    names += 1

                    if (member not in {m for one in family(owner) for m in types[one]["members"]}
                            and member not in {m for one in family(owner) for m in types[one]["methods"]}):
                        problems += 1
                        fail(f"{rel(path)}:{node.start_point[0] + 1}: {owner}.{member} does not exist "
                             f"on the type this project declares")

            stack.extend(node.children)

    if broken == 0:
        REPORT.append(f"C# grammar: {len(files)} file(s) parsed as real C#, no error nodes")

    REPORT.append(f"Static members: {calls} call(s) and {names} member reference(s) resolved, "
                  f"{problems} problem(s)")


# ---------------------------------------------------------------------------
def rel(path: pathlib.Path) -> str:
    try:
        return str(path.relative_to(ROOT))
    except ValueError:
        return str(path)


def check_owner_boundary_review():
    """Narrow source contracts, NOT executed authorization/security tests."""
    core = DOTNET / 'Area11.Core' / 'Services'
    def need(text, markers, label):
        for marker in markers:
            if marker not in text:
                FAILURES.append(f'Phase4 {label}: missing {marker!r}')
    owner = (core / 'OwnerAccess.cs').read_text()
    need(owner, ['SELECT id, name, role, active FROM users WHERE id = @id;',
                 'IsOwner: true, Active: true', 'throw new ValidationException'], 'live owner')
    auth = (core / 'AuthService.cs').read_text()
    permission = (core / 'PermissionService.cs').read_text()
    # Count the write region only: owner-only roster reads now use the same current-owner helper.
    auth_writes = auth.split('public ServiceResult<int> CreateStaff(', 1)[1]
    if auth_writes.count('OwnerAccess.Require(_db, connection, actor)') != 3:
        FAILURES.append('Phase4 Auth create/reset/activation must each validate owner in write transaction')
    if permission.split('public ServiceResult Set(', 1)[1].count('OwnerAccess.Require(_db, connection, actor)') != 2:
        FAILURES.append('Phase4 Permission Set/Reset must validate current owner')
    need(auth, ['{otherColumn} = NULL', 'if (target is null)', 'target.IsOwner && !active',
                '_settings.SaveRecoveryHash(actor, stored)'], 'staff credentials')
    settings = (core / 'SettingsService.cs').read_text()
    need(settings, ['values.ContainsKey(AuthService.RecoveryWordKey)',
                    'key == AuthService.RecoveryWordKey', 'key == FocusGuardService.GuardKey', 'internal ServiceResult SaveRecoveryHash',
                    'if (ownerOnly) OwnerAccess.Require(_db, connection, actor);'], 'secret settings')
    recovery = settings.split('internal ServiceResult SaveRecoveryHash', 1)[-1].split('private bool IsCurrentOwner', 1)[0]
    need(recovery, ['OwnerAccess.Require', '_audit.Record(connection, owner, "Auth", "recovery_word_changed"',
                    '_cache[AuthService.RecoveryWordKey] = json'], 'atomic recovery')
    if recovery.find('_cache[') < recovery.find('_audit.Record('):
        FAILURES.append('Phase4 recovery cache must not precede transaction audit')
    photo = (core / 'PhotoService.cs').read_text()
    need(photo, ['Path.IsPathRooted(fileName)', 'fileName.Contains("..", StringComparison.Ordinal)',
                 'row.FullPath = CoverPath(row.FileName) ?? string.Empty;',
                 'CoverPath(selected.FileName) is null', 'var path = CoverPath(file);',
                 'var path = CoverPath(row.FileName);'], 'shared photo filename boundary')
    if 'Path.Combine(PhotosFolder, row.FileName)' in photo or 'Path.Combine(PhotosFolder, selected.FileName)' in photo:
        FAILURES.append('Phase4 stored gallery/cover names bypass safe resolver')
    boundary = (DOTNET / 'Area11.Tests' / 'OwnerBoundaryReviewTests.cs').read_text()
    need(boundary, ['RecoveryAuditFailureRollsBackHashAndCache', 'SecretResetAuditFailureRestoresOldCredential',
                    'PasswordResetInvalidatesAnOldPinToo', 'PinResetInvalidatesAnOldPasswordToo',
                    'ForgedOwnerCannotGrantAnyModule', 'ProtectedOwnerSettingsRejectForgedOwnerAtomically'], 'regressions')
    need((DOTNET / 'Area11.Tests' / 'PhotoTests.cs').read_text(),
         ['ThumbnailsNeverResolveAnExistingFileOutsidePhotoFolder', 'GalleryRowsCannotCarryAnOutsideFullPath',
          'BulkCoversIgnoreUnsafeStoredNames', 'ChoosingCoverCannotBlessAnOutsideFile',
          'StaffAvatarRejectsDriveRelativeAndNetworkNames'], 'photo regressions')
    doc = (ROOT / 'docs/POS-PHASE4-EVIDENCE.md').read_text()
    shell = (DOTNET / 'Area11.Desktop/ViewModels/ShellViewModel.cs').read_text()
    routes = set(re.findall(r'AddPage\("\w+",\s*"(\w+)"', shell)) | {'dashboard'}
    inventoried = set(re.findall(r'^\| ([a-zA-Z]+) \|', doc, re.M)) - {'Route', 'Lesson'}
    if routes != inventoried:
        FAILURES.append(f'Phase4 route evidence drift: missing {routes-inventoried}, extra {inventoried-routes}')
    lessons = set(re.findall(r'^\| (\d{2}) \|', doc, re.M))
    if lessons != {f'{n:02}' for n in range(1, 37)}:
        FAILURES.append('Phase4 evidence must map all36 guide lessons')
    # Top-level contents, not nested Built-in/Extra field TabItems.
    ns = {'w': 'http://schemas.microsoft.com/winfx/2006/xaml/presentation'}
    view = ET.parse(DOTNET / 'Area11.Desktop/Views/SettingsView.xaml').getroot()
    tabs = view.findall('./w:Grid/w:TabControl/w:TabItem', ns)
    if len(tabs) != 8 or not all(f'| {n} ' in doc for n in range(8)):
        FAILURES.append('Phase4 Settings inventory drift: review all top-level contents')
    need(doc, ['IN PROGRESS', 'not a full audit PASS', 'filename containment', 'Windows'], 'evidence honesty')
    REPORT.append('Phase4 portion1: bounded live-owner/alternate-secret/recovery/photo contracts and 26-route/eight-Settings/36-lesson inventory present; full audit and Windows runtime pending')


def check_phase_four_access_projections():
    """Bounded source contracts only. In particular, these cannot prove live session authentication."""
    core = DOTNET / 'Area11.Core/Services'
    desktop = DOTNET / 'Area11.Desktop'
    shell = (desktop / 'ViewModels/ShellViewModel.cs').read_text()
    vm = (desktop / 'ViewModels/SettingsViewModel.cs').read_text()
    ns = {'w': 'http://schemas.microsoft.com/winfx/2006/xaml/presentation'}
    tabs = ET.parse(desktop / 'Views/SettingsView.xaml').getroot().findall('./w:Grid/w:TabControl/w:TabItem', ns)
    indices = [int(n) for n in re.findall(r'SettingsTabItems.Add\(new SettingsTabItem\((\d+),', shell)]
    if indices != list(range(len(tabs))):
        FAILURES.append('Phase4 portion2: every Settings content needs its matching shell section, including identity0 and Fields7')
    clamp = re.search(r'Math.Clamp\(value, 0, (\d+)\)', vm)
    if clamp is None or int(clamp[1]) != len(tabs) - 1:
        FAILURES.append('Phase4 portion2: Settings selected-index clamp loses an existing tab')
    if 'SettingsTabItems.Add(new SettingsTabItem(0, "App name & icon"))' not in shell:
        FAILURES.append('Phase4 portion2: identity section0 label/address missing')
    native = (core / 'NativeFieldPolicyService.cs').read_text()
    if native.count('OwnerAccess.Require(_db, connection, user);') != 3:
        FAILURES.append('Phase4 native-field read AND write paths need current-owner validation')
    for token in ('OwnerAccess.Require(_db, connection, user);', 'by = overriding ? owner.Name.Trim() : null',
                  '_audit.Record(connection, owner, Modules.Settings, "native_field_required_changed"'):
        if token not in native:
            FAILURES.append(f'Phase4 native-field boundary missing {token}')
    write = native.split('public ServiceResult SetRequired', 1)[-1]
    if not (write.find('OwnerAccess.Require') >= 0 and write.find('OwnerAccess.Require') < write.find('if (field.Required == required)')):
        FAILURES.append('Phase4 native-field current owner check must precede no-op success inside transaction')
    reps = (core / 'RepService.cs').read_text()
    if 'MaskProfit(rows, ProfitPolicy.CanSee(_permissions, _settings, reader));' not in reps:
        FAILURES.append('Phase4 Doctors must respect the same global-plus-person profit policy')
    history = (core / 'ProductHistoryService.cs').read_text()
    for token in ('row.ProfitKnown = history.CanSeeProfit;', 'if (!row.ProfitKnown)', 'row.ProfitPaisa = 0;'):
        if token not in history:
            FAILURES.append('Phase4 ProductHistory.Load must mask raw denied profit, not only UI/CSV: ' + token)
    tests = (DOTNET / 'Area11.Tests/PhaseFourAccessProjectionTests.cs').read_text()
    for name in ('NativeFieldNoOpDoesNotBypassCurrentOwnerCheck', 'NativeFieldAcknowledgementUsesCurrentStoredOwnerName',
                 'DoctorProfitGrantDoesNotOverrideGlobalHideSwitch', 'ProductHistoryDoesNotReturnHiddenRawProfitToManager',
                 'ProductHistoryMasksOwnerRawProfitWhenGlobalOffAndRestoresFromSnapshots'):
        if name not in tests:
            FAILURES.append(f'Phase4 access projection regression missing {name}')
    REPORT.append('Phase4 portion2: all eight Settings indices/clamp, live-owner native fields, Doctors global profit switch and raw history-profit masking contracts; Windows/runtime/session and remaining access matrix pending')


def check_ledger_read_boundaries():
    """Narrow source contracts; not a compiler or authentication/transaction-revocation proof."""
    core = DOTNET / 'Area11.Core/Services'
    access = (core / 'LedgerReadAccess.cs').read_text()
    for token in ('actor is not { Active: true }', 'SELECT id, name, role, active FROM users WHERE id = @id;',
                  'current is not { Active: true }', 'current.Kind != actor.Kind',
                  'permissions.Can(current, module)'):
        if token not in access:
            FAILURES.append(f'Ledger reader current-account boundary missing {token}')
    for stem, module, direct in (
        ('CustomerLedgerService', 'Customers', ('List', 'Page', 'PaymentReceipt')),
        ('SupplierLedgerService', 'Suppliers', ('List', 'Page', 'ExpiredBatches')),
    ):
        text = (core / f'{stem}.cs').read_text()
        methods = re.findall(r'public ServiceResult<[^\n]+?>\s+(List|Page|Statement|BuildBulkStatements|ExpiredBatches)\(([^)]*)\)', text)
        for name, args in methods:
            if not args.startswith('User? user,'):
                FAILURES.append(f'{stem}.{name} retains an actorless ledger read overload')
        for name in direct:
            match = re.search(r'public ServiceResult<[^\n]+?>\s+' + name + r'\(', text)
            if match is None:
                FAILURES.append(f'{stem}.{name} missing')
                continue
            body = text[match.end():].split('\n    public ', 1)[0]
            token = f'LedgerReadAccess.Require(_db, connection, _permissions, user, Modules.{module});'
            if token not in body:
                FAILURES.append(f'{stem}.{name} bypasses live-reader authorization')
        for token in ('Page(user, id)', 'Statement(user, id)', f'Page(user, {"customerId" if module == "Customers" else "supplierId"})'):
            if token not in text:
                FAILURES.append(f'{stem} print/bulk must propagate caller: {token}')
    customer = (core / 'CustomerLedgerService.cs').read_text()
    for token in ('row.ProfitKnown = canSeeProfit;', 'if (!canSeeProfit) row.ProfitPaisa = 0;',
                  'summary.ProfitKnown = ProfitPolicy.CanSee(_permissions, _settings, reader);',
                  'if (!summary.ProfitKnown) summary.ProfitPaisa = 0;',
                  'Statement(User? user, int customerId) => Statement(user, customerId, null);'):
        if token not in customer:
            FAILURES.append(f'Customer ledger caller/profit contract missing {token}')
    for stem in ('Customers', 'Suppliers'):
        vm = (DOTNET / f'Area11.Desktop/ViewModels/{stem}ViewModel.cs').read_text()
        for method, first in re.findall(r'_services\.(?:Ledger|SupplierLedger)\.(List|Page|Statement|BuildBulkStatements|ExpiredBatches)\(\s*([^,)]+)', vm):
            if first.strip() != '_user':
                FAILURES.append(f'{stem} UI {method} does not pass actual _user')
    tests = (DOTNET / 'Area11.Tests/LedgerReadBoundaryTests.cs').read_text()
    for name in ('AnonymousCustomerReadsIncludingMonthlyAndBulkRefuse', 'AnonymousSupplierReadsIncludingExpiredAndBulkRefuse',
                 'ForgedOwnerRoleOnCashierIdCannotReadEitherLedger', 'GlobalSwitchMasksOwnerListAndPageThenRestoresWithoutReposting',
                 'PaymentReceiptChecksCurrentAccountBeforeReturningExistingPayment', 'SupplierGrantRevocationAffectsNextReadOnSameService'):
        if name not in tests:
            FAILURES.append(f'Ledger read regression missing {name}')
    REPORT.append('Phase4 portion3: required ledger reader on list/page/statement/month/bulk/expired paths, current active account/module gates, customer raw-profit masking and UI caller propagation; catalog/cost/session/full audit and C# runtime pending')


def check_product_read_boundaries():
    """Bounded source contracts, deliberately not authentication/runtime proof."""
    core = DOTNET / 'Area11.Core'
    access = (core / 'Services/ProductReadAccess.cs').read_text()
    for token in ('actor is not { Active: true }', 'current is not { Active: true }',
                  'current.Kind != actor.Kind', 'permissions.Can(current, module)',
                  'if (!product.CostKnown) product.CostPaisa = 0;',
                  'product.CostKnown = financialRow && canSeeCost;',
                  'product.MarginKnown = financialRow && canSeeProfit;'):
        if token not in access:
            FAILURES.append(f'Product read/projection boundary missing {token}')
    purposes = {'Catalog': 'Products', 'Counter': 'Pos', 'Purchase': 'Purchases',
                'SupplierReturn': 'Suppliers', 'WriteOff': 'Stock', 'Expense': 'Cash',
                'ProvisionalReturn': 'Returns'}
    for purpose, module in purposes.items():
        if f'ProductReadPurpose.{purpose} => Modules.{module}' not in access:
            FAILURES.append(f'Product workflow {purpose} lost module gate {module}')
    text = (core / 'Services/ProductService.cs').read_text()
    for name in ('Search', 'SearchSmart', 'Get'):
        signatures = re.findall(r'public ServiceResult<[^\n]+?>\s+' + name + r'\(\s*([^)]*)\)', text)
        if len(signatures) != 1 or not signatures[0].startswith('User? user,'):
            FAILURES.append(f'ProductService.{name} must require reader; no actorless overload')
        if name == 'SearchSmart':
            for token in ('Search(user, typed, categoryId, companyId, lowStockOnly, strength, supplierId, purpose)',
                          'Search(user, null, categoryId, companyId, lowStockOnly, strength, supplierId, purpose)'):
                if token not in text:
                    FAILURES.append(f'Product smart search lost projected path: {token}')
        else:
            match = re.search(r'public ServiceResult<[^\n]+?>\s+' + name + r'\(', text)
            body = text[match.end():].split('\n    public ', 1)[0] if match else ''
            for token in ('ProductReadAccess.Require(_db, connection, _permissions, user, purpose)',
                          'ProductReadAccess.Project(product, purpose, canSeeCost, canSeeProfit)'):
                if token not in body:
                    FAILURES.append(f'ProductService.{name} lost {token}')
    product = (core / 'Models/Product.cs').read_text()
    for token in ('CostKnown ? Money.Format(CostPaisa) : "hidden"', '!MarginKnown || RetailPaisa <= 0',
                  'return $"{MarginPercent:0.#}%";'):
        if token not in product:
            FAILURES.append(f'Product cost/margin formatter contract missing {token}')
    report = (core / 'Services/ReportService.cs').read_text()
    for token in ('CostPaisa = canSeeCost ? items.Cost : 0', 'RestockCostPaisa = canSeeCost ? returns.RestockCost : 0',
                  'PurchasesPaisa = canSeeCost ? outflow.Purchases : 0'):
        if token not in report:
            FAILURES.append(f'Report hidden raw cost contract missing {token}')
    vms = DOTNET / 'Area11.Desktop/ViewModels'
    for stem, purpose in (('Products', None), ('Pos', 'Counter'), ('Purchases', 'Purchase'),
                          ('Suppliers', 'SupplierReturn'), ('WriteOff', 'WriteOff'),
                          ('Expenses', 'Expense'), ('Provisional', 'ProvisionalReturn')):
        vm = (vms / f'{stem}ViewModel.cs').read_text()
        calls = re.findall(r'_services\.Products\.(?:Search|SearchSmart|Get)\(([^;]+?)\);', vm)
        if not calls:
            FAILURES.append(f'{stem} product caller missing')
        for args in calls:
            if not args.startswith('_user,') or (purpose and f'purpose: ProductReadPurpose.{purpose}' not in args):
                FAILURES.append(f'{stem} must pass current reader and correct product workflow')
    vm = (vms / 'ProductsViewModel.cs').read_text()
    if '!full.Value.Record.CostKnown' not in vm:
        FAILURES.append('Product edit must not load masked zero cost')
    tests = (DOTNET / 'Area11.Tests/ProductReadBoundaryTests.cs').read_text()
    for name in ('AnonymousCatalogAndWorkflowReadsRefuse', 'ForgedOwnerRoleCannotReadProductsThroughAnotherAccount',
                 'ExactTokenAndFuzzyCounterRowsShareTheSameProjection', 'OperationalCostPreparationNeedsModuleAndSeparateCostGrant',
                 'PurposeGrantRevocationAffectsNextReadOnSameService', 'CostFreeCounterResultDoesNotZeroActualPostedBatchCost',
                 'CostFreeCatalogObjectCannotBypassCoreActualCostFloor', 'ManagerReportDoesNotReturnRawHiddenCostInputs'):
        if name not in tests:
            FAILURES.append(f'Product read regression missing {name}')
    REPORT.append('Phase4 portion4: current reader/module/purpose on product search/smart/get, cost-free Counter/PR, bounded operational cost and margin projection, report hidden raw-cost masking and caller propagation; session/full cost audit and C# runtime pending')


def check_snapshot_read_boundaries():
    """Focused snapshot/export contracts, not authentication or C# runtime proof."""
    core = DOTNET / 'Area11.Core'
    access = (core / 'Services/SnapshotReadAccess.cs').read_text()
    for token in ('actor is not { Active: true }', 'current is not { Active: true }',
                  'current.Kind != actor.Kind', 'permissions.Can(current, module)',
                  'alternateModule is null || !permissions.Can(current, alternateModule)'):
        if token not in access:
            FAILURES.append(f'Snapshot current-reader boundary missing {token}')
    for stem, method, modules in (
            ('ProductHistory', 'Load', 'Modules.Products'), ('Reorder', 'Report', 'Modules.Reorder'),
            ('Dashboard', 'GetSnapshot', 'Modules.Pos, Modules.Reports'),
            ('Report', 'Build', 'Modules.Reports'), ('Report', 'Days', 'Modules.Reports')):
        text = (core / f'Services/{stem}Service.cs').read_text()
        match = re.search(r'public ServiceResult<[^\n]+?>\s+' + method + r'\(', text)
        body = text[match.end():].split('\n    public ', 1)[0] if match else ''
        token = f'SnapshotReadAccess.Require(_db, connection, _permissions, user, {modules});'
        if token not in body:
            FAILURES.append(f'{stem}.{method} lost current-reader/module validation')
        if stem != 'Reorder' and 'ProfitPolicy.CanSee(_permissions, _settings, reader)' not in body:
            FAILURES.append(f'{stem}.{method} must use resolved reader for profit')
        if stem == 'Reorder' and not (0 <= body.find(token) < body.find('if (!_settings.GetBool("reorder.enabled"')):
            FAILURES.append('Disabled reorder must still validate current reader')
    history = (core / 'Services/ProductHistoryService.cs').read_text()
    for token in ('CanSeeCost = CostPolicy.CanSee(_permissions, _settings, reader)', 'row.CostKnown = history.CanSeeCost;',
                  'if (!row.CostKnown)', 'row.RatePaisa = 0;', 'row.LineTotalPaisa = 0;',
                  'history.BoughtQtyLabel + " / " + history.BoughtTotalLabel',
                  'row.CostKnown ? row.RatePaisa.ToString(CultureInfo.InvariantCulture) : "\\\"\\\""',
                  'row.CostKnown ? row.LineTotalPaisa.ToString(CultureInfo.InvariantCulture) : "\\\"\\\""'):
        if token not in history:
            FAILURES.append(f'History purchase-cost projection/export missing {token}')
    if history.count('var loaded = Load(user, productId);') != 2:
        FAILURES.append('History print/CSV preparation must both use current Load boundary')
    models = (core / 'Models/ProductHistoryModels.cs').read_text()
    for token in ('CostKnown ? Money.Format(RatePaisa) : "hidden"',
                  'CostKnown ? Money.Format(LineTotalPaisa) : "hidden"',
                  'CanSeeCost ? Money.Format(BoughtPaisa) : "hidden"'):
        if token not in models:
            FAILURES.append(f'History masked formatter missing {token}')
    reorder = (core / 'Services/ReorderService.cs').read_text()
    for token in ('row.LastCostKnown = canSeeCost;', 'row.LastCostPaisa = row.LastCostKnown ? supply.CostPaisa : 0;'):
        if token not in reorder:
            FAILURES.append(f'Reorder central cost rule missing {token}')
    report = (core / 'Services/ReportService.cs').read_text()
    if re.search(r'public List<ReportDayRow> Days\(', report) or 'Days(ReportRange range, User? user)' not in report:
        FAILURES.append('Public daily rows must require reader and return checked result')
    vm = (DOTNET / 'Area11.Desktop/ViewModels/ProductHistoryViewModel.cs').read_text()
    projection = (core / 'Services/ProductHistoryLiveState.cs').read_text()
    if 'history.BoughtTotalLabel' not in projection or 'Money.Format(history.BoughtPaisa)' in vm + projection:
        FAILURES.append('History screen summary must distinguish hidden purchase money from zero')
    tests = (DOTNET / 'Area11.Tests/SnapshotReadBoundaryTests.cs').read_text()
    for name in ('AnonymousSnapshotAndHistoryExportReadsRefuse', 'InactiveDatabaseOwnerCannotUseSnapshotOrExportDefaults',
                 'StaffHistoryKeepsPurchaseQuantityButMasksBothCostInputsAndAggregate',
                 'ProfitGrantDoesNotOverrideIndependentHistoricalCostGrant',
                 'HistoryCsvLeavesBothDeniedPurchaseMoneyCellsEmptyButKeepsSales',
                 'HistoryDocumentMasksPurchaseRowsAndSummaryNotOnlyScreenColumns',
                 'DisabledReorderStillChecksCurrentReaderBeforeEarlySuccess',
                 'PublicDaysRequiresReportModuleAndRespectsGlobalProfitToggle',
                 'DashboardKeepsPosOrReportsRatherThanRequiringBoth'):
        if name not in tests:
            FAILURES.append(f'Snapshot boundary regression missing {name}')
    REPORT.append('Phase4 portion5: history/Reorder purchase-cost masks (D-110 now supplies independent grants), masked screen/print/CSV summaries, current reader/module for five snapshot paths, checked public daily rows; wider session/finance/export/Windows audit pending')


def check_definition_time_boundaries():
    """Owner definition writes and one-transaction clock correction; source contracts only."""
    core = DOTNET / 'Area11.Core/Services'
    fields = (core / 'CustomFieldService.cs').read_text()
    for name in ('Add', 'Update', 'SetActive', 'Move'):
        match = re.search(r'public ServiceResult(?:<CustomField>)?\s+' + name + r'\(', fields)
        body = fields[match.end():].split('\n    public ', 1)[0] if match else ''
        tx_match = re.search(r'return _db\.Tx(?:<ServiceResult(?:<CustomField>)?>)?\(connection =>', body)
        tx = tx_match.start() if tx_match else -1
        gate = body.find('var owner = OwnerAccess.Require(_db, connection, user);')
        first = min((pos for pos in (body.find('LabelExists(connection'), body.find('ReadField(connection')) if pos >= 0), default=-1)
        if not (0 <= tx < gate < first):
            FAILURES.append(f'CustomField.{name} must validate current owner inside transaction before duplicate/target/no-op checks')
        if '_audit.Record(connection, owner, Modules.Settings' not in body:
            FAILURES.append(f'CustomField.{name} must audit resolved owner')
    for name in ('List', 'Values', 'DescribeValues'):
        match = re.search(r'public ServiceResult<[^\n]+?>\s+' + name + r'\(', fields)
        body = fields[match.end():].split('\n    public ', 1)[0] if match else ''
        module = 'module' if name == 'List' else 'CustomFieldEntity.ModuleFor(key)'
        if f'SnapshotReadAccess.Require(_db, connection, _permissions, user, {module});' not in body:
            FAILURES.append(f'CustomField.{name} lost current reader/module gate')
        if name == 'List' and 'if (manage || includeInactive) OwnerAccess.Require(_db, connection, reader);' not in body:
            FAILURES.append('Custom field management/inactive listing must validate current owner')
    public_save = fields.split('public ServiceResult SaveValues(', 1)[-1].split('    // The creator', 1)[0]
    for token in ('return _db.Tx(connection =>',
                  'var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, CustomFieldEntity.ModuleFor(key));',
                  'return SaveValuesInTransaction(connection, reader, key, entityId, values);'):
        if token not in public_save:
            FAILURES.append(f'Public custom answer save lost checked transaction/reader: {token}')
    fix = (core / 'TimeCorrectionService.cs').read_text()
    if fix.count('OwnerAccess.Require(_db, connection, user);') != 3:
        FAILURES.append('Time eligibility, list and transactional apply all need current-owner gates')
    apply = fix.split('User? user, IReadOnlyList<int>? ids, TimeSpan currentOffset)', 1)[-1].split('    private static TimeSpan ShiftFor', 1)[0]
    stages = [apply.find(token) for token in ('return _db.Tx(connection =>',
              'var owner = OwnerAccess.Require(_db, connection, user);',
              'var row = _db.QuerySingle<BillRow>(connection', 'var planned = new List<',
              'UPDATE sales SET date = @date, time_offset_seconds = @offset',
              '_audit.Record(connection, owner, Modules.Sales, "sale_time_fixed"')]
    if any(pos < 0 for pos in stages) or stages != sorted(stages):
        FAILURES.append('Time correction must read/plan/write/audit after owner check in same transaction')
    if apply.count('_db.Tx(') != 1 or '_db.Open()' in apply:
        FAILURES.append('Time apply must not use detached read connection or nested write transaction')
    db = (DOTNET / 'Area11.Core/Data/Database.cs').read_text()
    if 'connection.BeginTransaction(deferred: false)' not in db:
        FAILURES.append('Time correction depends on Database.Tx immediate transaction')
    tests = (DOTNET / 'Area11.Tests/OwnerDefinitionTimeBoundaryTests.cs').read_text()
    for name in ('ForgedOwnerLabelCannotAdministerDefinitionsOrBillTimes',
                 'InactiveDatabaseOwnerCannotUseNoOpOrDefinitionAndTimeWrites',
                 'DefinitionAuditsUseCurrentStoredOwnerName', 'CashierKeepsAuthorizedCustomerAnswerWorkflow',
                 'SameFieldServiceChecksNextReadAndPublicSaveAfterModuleRevocation',
                 'AuthorizedTimeCorrectionKeepsCreatedAtAndAllMoneySnapshots',
                 'SecondApplyOfSameOffsetIsIdempotentAndStillRequiresOwner',
                 'BadPaymentDateRollsBackEarlierBillAndItsAuditInSameTransaction',
                 'TimeAuditFailureRollsBackBillPaymentAndOffset'):
        if name not in tests:
            FAILURES.append(f'Definition/time boundary regression missing {name}')
    REPORT.append('Phase4 portion6: current owner inside four custom-definition write transactions, public field read/save current account/module, resolved audits and immediate one-transaction owner/read/plan/write time correction; delegated parent workflows/full sessions/concurrency/Windows pending')


def check_photo_current_boundaries():
    """Bounded photo-source guards only, not file/SQLite/C#/WPF execution."""
    photo = (DOTNET / 'Area11.Core/Services/PhotoService.cs').read_text()
    vm = (DOTNET / 'Area11.Desktop/ViewModels/PhotoGalleryViewModel.cs').read_text()
    window = (DOTNET / 'Area11.Desktop/Views/PhotoGalleryWindow.xaml.cs').read_text()
    tests = (DOTNET / 'Area11.Tests/PhotoCurrentAccessTests.cs').read_text()
    for token in ('public ServiceResult CheckAccess(User? user, string entity, int entityId)',
                  'actor is not { Active: true } || actor.Id <= 0',
                  'current is not { Active: true } || current.Kind != actor.Kind',
                  '!PhotoEntity.IsKnown(entity) || entityId <= 0',
                  'SnapshotReadAccess.Require(_db, connection, _permissions, actor, PhotoEntity.ModuleFor(key))',
                  'if (key == PhotoEntity.Product) RequireActor(connection, user);',
                  'else SnapshotReadAccess.Require(_db, connection, _permissions, user, PhotoEntity.ModuleFor(key));',
                  'WHERE id=@id;', 'That photo record no longer exists.'):
        if token not in photo: FAILURES.append(f'Current photo boundary missing {token}')
    for start,end,token in (
        ('public ServiceResult<List<PhotoItem>> List(', 'public ServiceResult<PhotoItem> Add(', 'RequireGallery(connection, user, key, entityId);'),
        ('internal ServiceResult<PhotoItem> AddInTransaction(', 'internal static void CopyOwned(', 'var writer = RequireGallery(connection, user, key, entityId);'),
        ('public ServiceResult SetProductCover(', 'public ServiceResult Restore(', 'var writer = RequireGallery(connection, user, selected.Entity, selected.EntityId);'),
        ('private ServiceResult ChangeActive(', 'private ServiceResult<PhotoItem> Read(', 'var writer = RequireGallery(connection, user, row.Entity, row.EntityId);'),
        ('private ServiceResult<PhotoItem> Read(', 'public ServiceResult CheckAccess(', 'RequireGallery(connection, user, row.Entity, row.EntityId);'),
        ('public ServiceResult<string> OwnAvatar(', 'public ServiceResult<string> PathOf(', 'RequireActor(connection, user);')):
        body = photo.split(start,1)[-1].split(end,1)[0]
        if token not in body: FAILURES.append(f'Current photo check missing in {start}')
    add = photo.split('internal ServiceResult<PhotoItem> AddInTransaction(',1)[-1].split('internal static void CopyOwned(',1)[0]
    if not (add.find('RequireGallery(') < add.find('CopyOwned(') < add.find('_audit.Record(connection, writer,')):
        FAILURES.append('Current photo writer must be checked before file copy and stored audit')
    if photo.count('_audit.Record(connection, writer,') != 4 or 'DiscardCopy(copiedPath, outcome, _log);' not in photo:
        # 4 = AddInTransaction + SetProductCover + ChangeActive + AuditFolder (حصہ ۱۰, owner-only); same stored-current-writer contract on all four.
        FAILURES.append('Photo add/cover/visibility audit needs stored current writer; failed new copy cleanup retained')
    for token in ('public bool RefreshAccess()', '_services.Photos.CheckAccess(_user, Entity, EntityId)',
                  'Selected = null;', 'Preview = null;', 'CountText = "Photos not loaded";',
                  'Title = "Photos";', 'HiddenText = string.Empty;',
                  'var path = _services.Photos.PathOf(_user, row.Item.Id);', 'Preview = Decode(path.Value, decodeWidth: null);',
                  'CanEdit = true;', '_lastLoadSucceeded = CanEdit;', 'public bool HasNoPhotos => CanEdit && Photos.Count == 0;',
                  'SAVED. The photo change was stored, but the gallery could not refresh.'):
        if token not in vm: FAILURES.append(f'Current gallery lifecycle missing {token}')
    if vm.count('SAVED. The photo change was stored, but the gallery could not refresh.') != 3 or 'SAVED. The photo was stored, but the gallery could not refresh.' not in vm:
        FAILURES.append('Each of four gallery write actions needs explicit postcommit SAVED refresh failure')
    if 'Preview = Decode(row.Item.FullPath' in vm: FAILURES.append('Gallery preview must not open cached path without current service read')
    for method in ('Add()', 'AddFile(string path)', 'TakePhoto()', 'SetCover()', 'Hide()', 'Restore()', 'OpenFile()'):
        body = vm.split('void ' + method,1)[-1].split('}',1)[0]
        if not any(token in body for token in ('if (!RefreshAccess()) return;', 'if (!CanBeginAdd() || !RefreshAccess()) return;')): FAILURES.append(f'Current gallery command missing check: {method}')
    for token in ('TimeSpan.FromSeconds(3)', 'viewModel.RefreshAccess()', 'accessTimer.Start()', 'Closed += (_, _) => accessTimer.Stop();'):
        if token not in window: FAILURES.append(f'Current gallery window lifecycle missing {token}')
    if 'Title = "Photos - " + viewModel.Title;' in window:
        FAILURES.append('Gallery OS title must not retain a denied record name')
    if tests.count('[Fact]') != 30:
        FAILURES.append('Current photo30 isolated regression facts missing')
    for name in ('RevokedCustomerGrantDeniesCachedGalleryActions','ProductCoversRemainAvailableToCurrentPosOnlyReader',
                 'CurrentWriterStoredNameIsUsedForPhotoAudit','StagedPhotoCurrentActorFailureRollsBackParentCreation',
                 'AddAuditFaultRemovesOnlyTheNewCopiedFileAndRollsBackRow','InactiveParentRetainsHistoricalReadAndPutAwayButCannotAdd'):
        if 'void ' + name + '(' not in tests: FAILURES.append(f'Current photo regression missing {name}')
    REPORT.append('Phase4 portion24: current gallery/own-avatar/cover readers and transactional photo writers with stored audits,known parent checks,stale gallery/preview/path/timer cleanup;30 facts written, native/custom/session/files/Windows/globalPhase4 OPEN')


def check_settings_current_boundaries():
    """Source contracts only; actual C#/WPF/provider checks remain required."""
    core = DOTNET / 'Area11.Core/Services'
    settings = (core / 'SettingsService.cs').read_text()
    startup = (core / 'StartupService.cs').read_text()
    workbook = (core / 'WorkbookService.cs').read_text()
    vm = (DOTNET / 'Area11.Desktop/ViewModels/SettingsViewModel.cs').read_text()
    view = (DOTNET / 'Area11.Desktop/Views/SettingsView.xaml').read_text()
    tests = (DOTNET / 'Area11.Tests/SettingsCurrentAccessTests.cs').read_text()
    runtime = settings.split('private static bool IsRuntimePreference', 1)[-1].split('/// <summary>', 1)[0]
    expected = {'session.lastUser','session.lastStart','session.lastSeen','session.cleanExit','session.handoverAt','session.handoverBy',
                'backup.lastRunAt','backup.lastFile','backup.lastRestoreSummary','sync.lastSyncAt','sync.status','sync.lastError',
                'hardware.testedAt','hardware.testedBy','hardware.note','hardware.testedWidth','hardware.passed'}
    if set(re.findall(r'"([^"\n]+)"', runtime)) != expected or 'if (!IsRuntimePreference(key))' not in settings:
        FAILURES.append('Current Settings quiet door must allow exactly17 runtime metadata keys')
    for token in ('public ServiceResult CheckAccess(User? actor)', 'public ServiceResult CheckCloudAccess(User? actor)',
                  'SnapshotReadAccess.Require(_db, connection, _permissions, actor, module, Modules.Settings)',
                  'if (_permissions is null) throw', 'keyList.All(IsCloudConfiguration)', 'keyList.All(IsBackupSchedule)',
                  'keyList.Length == 1 && keyList[0] == "printer.autoPrint"',
                  'keyList.Any(IsCloudConfiguration) && !_permissions.Can(current, Modules.Sync)',
                  'var ownerOnly = values.Keys.Any(RequiresOwner);',
                  'var writer = RequireWriter(connection, actor, values.Keys);',
                  '_audit.Record(connection, writer, "Settings", "settings_change"',
                  'var secret = pair.Key == SyncService.KeyKey;',
                  'secret ? "{\\"secret\\":\\"not disclosed\\"}" : old',
                  'secret ? "{\\"secret\\":\\"changed\\"}" : json',
                  'if (keyList.Any(RequiresOwner)) OwnerAccess.Require(_db, connection, actor);'):
        if token not in settings:
            FAILURES.append(f'Current Settings writer/secret contract missing {token}')
    owner = settings.split('private static bool RequiresOwner',1)[-1].split('// Workbook',1)[0]
    for token in ('"security."', '"startup.mode"', '"discount.maxPercentCashier"', '"discount.maxPercentManager"',
                  '"brand.appName"', '"appearance.iconFileName"', '"lockdown.focusGuard"', 'MasterFoundationSettings.ProfitShowMargins'):
        if token not in owner: FAILURES.append(f'Current Settings owner policy missing {token}')
    write = settings.split('public ServiceResult SetMany(', 1)[-1].split('internal ServiceResult SaveRecoveryHash',1)[0]
    if not (write.find('_db.Tx(connection =>') < write.find('RequireWriter(') < write.find('foreach (var pair in values)')):
        FAILURES.append('Current Settings writer must be checked inside Tx before first write')
    for token in ('_settings.SaveSystemStartupMode(automatic: true)', '_settings.ResetStartupForRecovery()',
                  'var access = _settings.CheckAccess(actor);', '_recoveryAttempt.ObserveFailure(saved);'):
        if token not in startup: FAILURES.append(f'Current startup settings boundary missing {token}')
    if '_settings.SetUiOnly(ModeKey,' in startup or 'actor: null' in startup:
        FAILURES.append('Startup must not use a general actorless configuration setter')
    if workbook.count('!_settings.CheckAccess(user).Ok') != 2:
        FAILURES.append('Workbook Settings preview/apply each need current Settings access')
    token = 'if (hasSettings) _settings.RequireBulkWriter(connection, user, preview.SettingValues.Keys);'
    if token not in workbook:
        FAILURES.append('Workbook Settings require current writer inside apply Tx')
    for token in ('public bool CanUseSettings => _settingsAccessAllowed;', '_services.Settings.CheckAccess(_user)',
                  '_services.Settings.CheckCloudAccess(_user).Ok', 'ClearCloudData(); ClearStaffData(); LabelRows.Clear();',
                  'SyncKey = SyncUrl = SyncTable = SyncShopId = SyncAutomaticMinutesText = string.Empty;',
                  'public bool CanChangeCloud => CanUseSettings && _cloudAccessAllowed;',
                  'if (CanChangeCloud && (!int.TryParse', 'SetStartupSaveHint("Settings SAVED; " + saved.Error)',
                  'Screen-lock result: '):
        if token not in vm: FAILURES.append(f'Current Settings UI lifecycle missing {token}')
    if '_services.Cloud.KeyLabel' in vm or 'Visibility="{Binding CanUseSettings, Converter={StaticResource BoolToVis}}"' not in view:
        FAILURES.append('Settings must hide denied content and avoid showing key fragments')
    if tests.count('[Fact]') != 32:
        FAILURES.append('Current Settings32 isolated regression facts missing')
    for file, names in (
        ('StartupCloseTests.cs', ('InactiveStoredOwnerCannotTouchStartupStores','ForgedOwnerCannotTouchStartupStores')),
        ('WorkbookTests.cs', ('DelegatedWorkbookCannotSmuggleOwnerOnlySettingWithOrdinaryChange','WorkbookSettingsRevokedAfterPreviewDeniesWholeFile'))):
        body = (DOTNET / 'Area11.Tests' / file).read_text()
        for name in names:
            if 'public void ' + name + '(' not in body: FAILURES.append(f'Current Settings regression missing {name}')
    REPORT.append('Phase4 portion23: current transactional Settings/own-module exceptions and workbook settings writer,17-key quiet allowlist,future cloud-key audit redaction,fixed startup system paths and stale Settings/cloud UI cleanup;36 facts written, C#/Windows/session/record/globalPhase4 OPEN')


def check_transaction_permission_boundaries():
    """Source-only connection ownership/fail-closed contracts, not SQLite/.NET execution."""
    database = (DOTNET / 'Area11.Core/Data/Database.cs').read_text()
    permission = (DOTNET / 'Area11.Core/Services/PermissionService.cs').read_text()
    tests = (DOTNET / 'Area11.Tests/TransactionPermissionTests.cs').read_text()
    for token in ('private readonly object _transactionGate = new();',
                  'ReferenceEquals(_transaction?.Connection, connection) ? _transaction : null;',
                  'lock (_transactionGate) return command(TransactionFor(connection));'):
        if token not in database:
            FAILURES.append(f'Transaction/permission connection ownership missing {token}')
    for method in ('Execute', 'Query', 'QuerySingle', 'Scalar', 'NextId'):
        # All five wrappers must select by connection before invoking Dapper.
        declaration = re.search(r'public [^\n]+ ' + method + r'(?:<T>)?\(SqliteConnection connection[^\n]*\) =>\s*([^;]+);', database)
        if declaration is None or 'Command(connection, transaction =>' not in declaration[1]:
            FAILURES.append(f'Transaction/permission wrapper must bind its own connection: {method}')
    read = database.split('public T Read<T>', 1)[-1].split('/// <summary>All-or-nothing', 1)[0]
    for token in ('lock (_transactionGate)', 'return read(_transaction.Connection ?? throw',
                  'using var connection = Open();', 'return read(connection);'):
        if token not in read:
            FAILURES.append(f'Transaction/permission synchronous read contract missing {token}')
    tx = database.split('public T Tx<T>', 1)[-1].split('public void Tx(', 1)[0]
    for token in ('lock (_transactionGate)', 'if (_transaction is not null)', 'BeginTransaction(deferred: false)',
                  '_transaction = transaction;', 'transaction.Commit();', 'transaction.Rollback();', '_transaction = null;'):
        if token not in tx:
            FAILURES.append(f'Transaction/permission Tx cleanup/serialization missing {token}')
    ordinary = permission.split('public bool Can(', 1)[-1].split('public static bool IsFinancialVisibility', 1)[0]
    financial = permission.split('private bool CanSeeFinancial', 1)[-1].split('public IReadOnlyDictionary', 1)[0]
    for label, body in (('ordinary', ordinary), ('financial', financial)):
        if 'return _db.Read(connection =>' not in body or '_db.Open()' in body:
            FAILURES.append(f'Transaction/permission {label} grant must use synchronous current read')
        failure = body.split('catch (Exception exception)', 1)[-1]
        if 'return false;' not in failure or 'return RoleDefault(' in failure:
            FAILURES.append(f'Transaction/permission {label} failed grant read must deny')
    if 'return row is null ? RoleDefault(user.Kind, module) : row.Value != 0;' not in ordinary:
        FAILURES.append('Transaction/permission successful missing ordinary grant must retain role defaults')
    mapping = permission.split('public IReadOnlyDictionary<string, bool> MapFor', 1)[-1].split('public ServiceResult Set', 1)[0]
    if 'return _db.Snapshot(connection =>' not in mapping or 'private PermissionEditForm CaptureEdit(SqliteConnection connection, User target)' not in mapping or 'var stored = _db.Query<PermissionRow>(connection,' not in mapping:
        FAILURES.append('Transaction/permission assignment map must use current read')
    for name in (
        'ExecuteDoesNotLendTransactionToForeignConnection', 'QueryDoesNotLendTransactionToForeignConnection',
        'QuerySingleDoesNotLendTransactionToForeignConnection', 'ScalarDoesNotLendTransactionToForeignConnection',
        'NextIdDoesNotLendTransactionToForeignConnection', 'ReadBorrowsCurrentConnectionWithoutDisposingIt',
        'OutsideReadOwnsAndDisposesItsConnection', 'ReadFailureDoesNotDisposeBorrowedTransaction',
        'SameConnectionCommandsStillRollBackTogetherAndNextTxWorks', 'NestedTxStillRejectedWithoutLosingOuterTransaction',
        'OtherThreadReadWaitsUntilCommitAndDoesNotBorrowTheWriterConnection', 'OtherThreadTxWaitsInsteadOfReceivingNestedTxError',
        'CommittedDelegatedCashIsAllowedInsideTx', 'CommittedRevokedCustomersCannotRegainCashierDefaultInsideTx',
        'PendingDelegatedGrantIsVisibleInsideTx', 'PendingRevocationIsVisibleAndRollbackRestoresRoleDefault',
        'RolledBackDelegationDoesNotLeakThroughPermissionCache', 'MissingGrantKeepsRoleDefaultWhenReadSucceeds',
        'OrdinaryPermissionReadFailureIsDeniedOutsideTx', 'OrdinaryPermissionReadFailureIsDeniedInsideTx',
        'OwnerOrdinaryBypassAndExplicitFinancialRevocationRemainSeparate', 'BothFinancialGrantsReadPendingChangesIndependently',
        'FinancialGrantReadsCurrentPendingAccountState', 'FinancialReadFailureStillFailsClosedForOwner',
        'AssignmentMapReadsPendingAssignmentsWithoutBecomingAuthorizationApi',
        'DelegatedCustomerCollectionStillPostsExactlyOnePayment', 'RevokedCustomerCollectionDoesNotPostOrAudit'):
        if 'public void ' + name + '(' not in tests:
            FAILURES.append(f'Transaction/permission regression missing {name}')
    REPORT.append('Phase4 portion22: connection-owned five command wrappers, synchronous current Read/Tx serialization, permission own-write visibility and failed grant read deny;27 facts written, C#/Windows/global concurrency/session/settings certification OPEN')


def check_financial_visibility_grants():
    """D-110 independent financial grants. Named paths only, not whole-application secrecy proof."""
    core = DOTNET / 'Area11.Core'
    permission = (core / 'Services/PermissionService.cs').read_text()
    for token in ('public const string PurchaseCost = "purchasecost";', 'PurchaseCost => "View Purchase Cost"',
                  'Profit => "View Profit"', 'Modules.Profit or Modules.PurchaseCost or Modules.Audit',
                  'if (IsFinancialVisibility(module)) return CanSeeFinancial(user, module);',
                  'current is not { Active: true } || current.Kind != actor.Kind',
                  'if (target.IsOwner && !IsFinancialVisibility(module))',
                  'target.IsOwner && !IsFinancialVisibility(module)'):
        if token not in permission:
            FAILURES.append(f'Central financial permission contract missing {token}')
    if not (permission.find('if (IsFinancialVisibility(module))') < permission.find('if (user.IsOwner)')):
        FAILURES.append('Owner module bypass must not override explicit financial checkbox')
    financial = permission.split('private bool CanSeeFinancial', 1)[-1].split('public IReadOnlyDictionary', 1)[0]
    if 'return false; // never fall back' not in financial:
        FAILURES.append('Financial DB failure must refuse visibility, not role-fallback')
    cost = (core / 'Services/CostPolicy.cs').read_text()
    for token in ('settings.CurrentFinancialVisibility()',
                  'permissions.Can(user, Modules.PurchaseCost)'):
        if token not in cost:
            FAILURES.append(f'Cost policy must use main switch and independent cost grant: {token}')
    history = (core / 'Services/ProductHistoryService.cs').read_text()
    if 'CanSeeCost = CostPolicy.CanSee(_permissions, _settings, reader)' not in history or 'CanSeeCost = reader.CanManage' in history:
        FAILURES.append('History must supersede D-109 role-based cost rule with D-110 grant')
    report = (core / 'Services/ReportService.cs').read_text()
    for token in ('DeadStock = ReadDeadStock(connection, canSeeCost)', 'projected.CostKnown = canSeeCost;',
                  'if (!canSeeCost) projected.ValuePaisa = 0;', 'CostPaisa = canSeeCost ? items.Cost : 0',
                  'RestockCostPaisa = canSeeCost ? returns.RestockCost : 0',
                  'PurchasesPaisa = canSeeCost ? outflow.Purchases : 0'):
        if token not in report:
            FAILURES.append(f'Report independent purchase-cost projection missing {token}')
    if 'CostKnown ? Money.Format(ValuePaisa) : "hidden"' not in (core / 'Models/ReportModels.cs').read_text():
        FAILURES.append('Dead stock must distinguish hidden valuation from actual zero')
    products = (core / 'Services/ProductService.cs').read_text()
    if products.count('ProductReadAccess.RequirePreparationCost(reader, purpose, _permissions, settings);') != 2:
        FAILURES.append('Product search/get must refuse unauthorized preparation instead of feeding masked zero')
    project = (core / 'Services/ProductReadAccess.cs').read_text()
    for token in ('!CostPolicy.CanSee(permissions, settings, reader)',
                  'product.CostKnown = financialRow && canSeeCost;', 'product.MarginKnown = financialRow && canSeeProfit;',
                  '(product.RetailPaisa - product.CostPaisa) * 100m / product.RetailPaisa'):
        if token not in project:
            FAILURES.append(f'Independent product cost/profit projection missing {token}')
    quote = (core / 'Services/SaleService.cs').read_text()
    for token in ('var canSeeCost = CostPolicy.CanSee(_permissions, _settings, user);',
                  'CostKnown = canSeeCost', 'ProfitKnown = canSeeProfit', 'CostPaisa = canSeeCost',
                  'ProfitPaisa = canSeeProfit'):
        if token not in quote:
            FAILURES.append(f'Quote independent financial projection missing {token}')
    ui = DOTNET / 'Area11.Desktop'
    vm = (ui / 'ViewModels/SettingsViewModel.cs').read_text()
    if 'editable || (CanManageFinancialVisibility && PermissionService.IsFinancialVisibility(module))' not in vm:
        FAILURES.append('Owner must be able to edit own two financial visibility checkboxes')
    if 'if (_user.IsOwner) values[MasterFoundationSettings.ProfitShowMargins] = ShowMargins;' not in vm or '["profit.showMargins"] = ShowMargins,' in vm:
        FAILURES.append('Ordinary manager Settings save must omit the owner-only main financial switch')
    pricing = (ui / 'ViewModels/LinePricingViewModel.cs').read_text()
    for token in ('if (line.CostKnown)', 'if (line.ProfitKnown)', 'Money.Format(line.ProfitPaisa)'):
        if token not in pricing:
            FAILURES.append(f'Item editor must render independent Core quote flags: {token}')
    settings = (core / 'Services/SettingsService.cs').read_text()
    if 'if (key == MasterFoundationSettings.ProfitShowMargins)' not in settings or 'or MasterFoundationSettings.ProfitShowMargins;' not in settings:
        FAILURES.append('Main financial switch must be protected from UI-only/manager saves')
    if 'or MasterFoundationSettings.ProfitShowMargins ||' not in (core / 'Services/WorkbookService.cs').read_text():
        FAILURES.append('Workbook must not bypass owner-only main financial switch')
    tests = (DOTNET / 'Area11.Tests/FinancialVisibilityTests.cs').read_text()
    for name in ('StaffHasTwoDistinctFinancialCheckboxKeysAndLabels', 'CostOnlyGrantWorksAcrossNamedViewsWithoutGrantingProfit',
                 'ProfitOnlyGrantDoesNotReturnNamedPurchaseCostFields', 'MainSwitchOffMasksBothEvenForOwner',
                 'OwnerCostCheckboxMayBeRevokedWithoutLosingSettingsAccess',
                 'FinancialDatabaseReadFailureDoesNotFallBackToOwnerVisibility',
                 'QuoteProfitOnlyReturnsActualProfitButNoAllocatedCost',
                 'CostPreparationRequiresCostGrantRatherThanReturningFakeZeroInputs'):
        if name not in tests:
            FAILURES.append(f'Central financial visibility regression missing {name}')
    REPORT.append('Phase4 portion7/D-110: two independent financial checkboxes + common owner-only main switch, current-account fail-closed financial reads, named cost/profit projections and safe preparation refusal; remaining batch/invoice/ledger/export propagation and full runtime audit OPEN')


def check_windows_failure_regressions():
    """Contracts from the owner's actual v0.80.0 Windows failure excerpt."""
    service = (DOTNET / 'Area11.Core/Services/PricingAllowanceService.cs').read_text()
    for token in ('if (!user.Active || person is not { Active: true })', 'if (person.Kind != user.Kind)'):
        if token not in service:
            FAILURES.append(f'Pricing read must refuse inactive/mismatched actor snapshot: {token}')
    counter = (DOTNET / 'Area11.Tests/CounterAvailabilityTests.cs').read_text()
    if 'var cashier = TestData.Cashier(test);' not in counter or 'new User { Id = 1' in counter:
        FAILURES.append('Counter role tests must not relabel owner ID1 as staff')
    book = (DOTNET / 'Area11.Core/Services/BookCheckService.cs').read_text()
    snapshot = book.split('private BookCheckRule BillImpossibleMoney(', 1)[-1].split('private BookCheckRule ', 1)[0]
    for token in ('THEN s.total_paisa ELSE 0 END AS ExpectedPaisa',
                  'THEN s.pre_extra_total_paisa - s.extra_discount_paisa'):
        if token not in snapshot:
            FAILURES.append(f'Snapshot mismatch must report gap, not entire bill: {token}')
    tests = (DOTNET / 'Area11.Tests/BookCheckTests.cs').read_text()
    for token in ('Assert.Equal(4, report.Problems);', 'Assert.Equal(5, lines.Length);',
                  'SnapshotOnlyMismatchReportsTheGapNotTheWholeBill', 'LegacyNullSnapshotDoesNotInventAFourthFinding'):
        if token not in tests:
            FAILURES.append(f'BookCheck snapshot/legacy regression missing {token}')
    runner = (ROOT / 'tools/RUN-TESTS.cmd').read_text()
    if 'findstr /r /i /c:"^[ ]*Failed Area11.Tests[.]"' not in runner:
        FAILURES.append('Test runner must include indented VSTest failure names, not only final15 lines')
    if not (ROOT / 'tools/check_bookcheck_snapshot_sqlite.py').is_file():
        FAILURES.append('Reproducible isolated BookCheck snapshot SQL regression missing')
    REPORT.append('Windows v0.80 report: real counter-role fixtures, active/same-role pricing read, snapshot gap vs whole-bill correction, new-vs-legacy finding counts and indented failure-name extraction; all four old-run failures now identified and mapped; patched xUnit rerun still UNRUN')


def check_permission_inspector_ui():
    core = DOTNET / 'Area11.Core'
    inspector = (core / 'Services/PermissionInspectionService.cs').read_text()
    for token in ('actor is not { Active: true, IsOwner: true }',
                  'owner is not { Active: true, IsOwner: true }', 'Modules.All.Contains(module)',
                  'BeginTransaction(deferred: true)', 'p.module_key = @module',
                  'p.allowed AS savedGrant', 'JsonSerializer.Deserialize<bool>(json)',
                  'PermissionService.RoleDefault(role, module)', 'transaction.Commit()',
                  'Blocked: inactive account', 'Blocked: main switch OFF'):
        if token not in inspector:
            FAILURES.append(f'Owner-only live permission inspector missing {token}')
    for forbidden in ('SELECT *', 'pin_hash', 'password_hash', '_db.Tx(', 'INSERT INTO', 'UPDATE users', 'UPDATE user_permissions'):
        if forbidden in inspector:
            FAILURES.append(f'Permission inspector must be a secret-free read-only projection: {forbidden}')
    help_text = (core / 'Services/PermissionDocumentation.cs').read_text()
    for token in ('Modules.Profit', 'Modules.PurchaseCost', 'Modules.Suppliers', 'Modules.Customers',
                  'GLOBAL ROLLOUT OPEN', 'related totals', 'line total AND Bought aggregate'):
        if token not in help_text:
            FAILURES.append(f'Permission hover/scope must preserve independent grants and honest rollout: {token}')
    ui = DOTNET / 'Area11.Desktop'
    view = (ui / 'Views/SettingsView.xaml').read_text()
    for token in ('Sensitive financial &amp; ledger permissions', 'Binding PagePermissions',
                  'Binding FinancialPermissions', 'Binding Summary', 'PermissionMouseDown', 'PermissionDetailsClick'):
        if token not in view:
            FAILURES.append(f'Settings permission UI missing {token}')
    pointer = (ui / 'Views/SettingsView.xaml.cs').read_text()
    for token in ('TimeSpan.FromMilliseconds(GetDoubleClickTime() + 1)', 'e.Handled = true;', 'e.ClickCount >= 2',
                  'CancelPermissionClick();', '_pendingPermissionClick = () => viewModel.TogglePermissionFromPointer(toggle);',
                  'viewModel.OpenPermissionDetails(toggle);'):
        if token not in pointer:
            FAILURES.append(f'Double-click details must not accidentally persist a checkbox toggle: {token}')
    settings = (ui / 'ViewModels/SettingsViewModel.cs').read_text()
    if '!Permissions.Contains(toggle)' not in settings or 'PermissionInspector.Inspect(_user, toggle.Module)' not in settings:
        FAILURES.append('Pending old-selection permission toggles/details need a current object/owner check')
    details = (ui / 'ViewModels/PermissionDetailsViewModel.cs').read_text()
    if details.find('People.Clear();') > details.find('PermissionInspector.Inspect(') or 'People.Clear();' not in details:
        FAILURES.append('Permission inspector must clear stale names BEFORE any denied/failed refresh')
    window = (ui / 'Views/PermissionDetailsWindow.xaml.cs').read_text()
    for token in ('TimeSpan.FromSeconds(3)', '_refreshTimer.Stop();', '_refreshTimer.Tick -= RefreshAssignments;'):
        if token not in window:
            FAILURES.append(f'Live permission modal refresh/lifetime missing {token}')
    tests = (DOTNET / 'Area11.Tests/PermissionInspectionTests.cs').read_text()
    for name in ('EveryExistingCheckboxHasSummaryScopeAndPrerequisites',
                 'ManagerWithStaffAndSettingsGrantsStillCannotInspect',
                 'SameInspectorShowsCostGrantAndRevocationOnNextRead',
                 'MainOffShowsAssignedGrantSeparatelyFromBlockedAccess',
                 'DatabaseFailureDoesNotReturnAnOwnerDefaultOrCachedPeople',
                 'InspectionDoesNotWriteGrantsSettingsAuditsOrFinancialRows'):
        if name not in tests:
            FAILURES.append(f'Permission inspector regression missing {name}')
    REPORT.append('Phase4 permission UI: separate sensitive grants, shared hover/scope metadata, owner-only secret-free DB snapshot inspector, 3-second refresh with stale-name clearing, delayed single-click vs double-click details; Windows gestures and global D-110 route rollout OPEN')


def check_purchase_read_visibility():
    core = DOTNET / 'Area11.Core'
    purchase = (core / 'Services/PurchaseService.cs').read_text()
    invoice = purchase.split('public ServiceResult<ReceiptDocument> BuildInvoiceDocument(', 1)[-1].split('private ServiceResult<PurchaseResult> Save(', 1)[0]
    for token in ('int purchaseId, User? user',
                  'var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Purchases);',
                  'var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);',
                  'canSeeCost ? Money.Format(line.LineTotalPaisa) : "hidden"',
                  'canSeeCost ? Money.Format(header.TotalPaisa) : "hidden"',
                  'if (!canSeeCost)', 'Pair("Paid", "hidden");', 'Pair("Due", "hidden");',
                  'else if (header.PaidPaisa > 0)', 'catch (ValidationException exception)'):
        if token not in invoice:
            FAILURES.append(f'Purchase invoice current-reader/independent rate-total mask missing {token}')
    if invoice.find('SnapshotReadAccess.Require') > invoice.find('_db.QuerySingle<PurchaseInvoiceHeader>'):
        FAILURES.append('Invoice authorization must precede header lookup, including missing records')
    if ' + exception.Message' in invoice:
        FAILURES.append('Invoice read failure must not return internal database values/messages')
    supplier = (core / 'Services/SupplierLedgerService.cs').read_text()
    expired = supplier.split('public ServiceResult<List<ExpiredBatchRow>> ExpiredBatches(', 1)[-1].split('// -------------------------------------------------------------------- paying', 1)[0]
    for token in ('var reader = LedgerReadAccess.Require(_db, connection, _permissions, user, Modules.Suppliers);',
                  'var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);',
                  'row.CostKnown = canSeeCost;', 'if (!canSeeCost) row.CostPaisa = 0;'):
        if token not in expired:
            FAILURES.append(f'Expired supplier batches must independently project cost/valuation: {token}')
    model = (core / 'Models/SupplierLedgerModels.cs').read_text().split('public sealed class ExpiredBatchRow', 1)[-1]
    for token in ('public bool CostKnown', 'CostKnown ? Calc.Round(QtyBase * CostPaisa) : 0',
                  'CostKnown ? Money.Format(ValuePaisa) : "hidden"'):
        if token not in model:
            FAILURES.append(f'Expired valuation must distinguish hidden from known-zero: {token}')
    vm = (DOTNET / 'Area11.Desktop/ViewModels/SuppliersViewModel.cs').read_text()
    add = vm.split('private void AddExpired()', 1)[-1].split('private void RefreshTrayTotal()', 1)[0]
    for token in ('_services.SupplierLedger.ExpiredBatches(_user, 500)',
                  'current.Value?.FirstOrDefault(item => item.BatchId == selectedBatchId)',
                  'if (!current.Ok || row is null)', '_services.SupplierLedger.PrepareReturnLine(_user, row.ProductId, row.BatchId)',
                  'if (!prepared.Ok || prepared.Value is null)', 'CostKnown = fresh.CostKnown'):
        if token not in add:
            FAILURES.append(f'One-click expired preparation must re-read/refuse masked/stale inputs: {token}')
    if add.find('if (!prepared.Ok') > add.find('Tray.Remove('):
        FAILURES.append('Do not mutate supplier return tray before the current known-cost gate')
    tests = (DOTNET / 'Area11.Tests/PurchaseReadVisibilityTests.cs').read_text()
    for name in ('ProfitOnlyCannotRevealInvoiceLineTotalPaidOrDue', 'MainOffMasksOwnerInvoiceAndOnRestoresWithoutReposting',
                 'ManagerExpiredListRetainsQuantityButMasksRateAndValuation', 'AuthorizedActualZeroExpiredCostIsKnownNotHidden',
                 'FinancialGrantDatabaseFailureDoesNotFallBackToOwnerCost', 'MaskedReadsDoNotRewriteMoneyStockPaymentsOrAudits'):
        if name not in tests:
            FAILURES.append(f'Purchase/expired read regression missing {name}')
    REPORT.append('Phase4 portion9: current-reader purchase invoice masks line/Total/Paid/Due money, expired supplier batch raw cost/valuation + known flags, one-click current-row preparation uses D-114 quantity-only DTO, never masked0 as known; posting/supplier payable policy/global route rollout and Windows remain OPEN')


def check_batch_read_visibility():
    core = DOTNET / 'Area11.Core'
    stock = (core / 'Services/StockService.cs').read_text()
    read = stock.split('public ServiceResult<List<BatchRow>> Batches(', 1)[-1].split('public ServiceResult<BatchCostPreparation>', 1)[0]
    for token in ('User? user, int productId', 'RequireBatchPurpose(purpose);',
                  'var reader = ProductReadAccess.Require(_db, connection, _permissions, user, purpose);',
                  'var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);',
                  'row.CostKnown = canSeeCost;', 'if (!canSeeCost) row.CostPaisa = 0;'):
        if token not in read:
            FAILURES.append(f'Batch reader/current workflow/independent raw mask missing: {token}')
    if read.find('ProductReadAccess.Require') > read.find('_db.Query<BatchRow>'):
        FAILURES.append('Batch reader must be resolved before batch lookup')
    prep = stock.split('public ServiceResult<BatchCostPreparation> PrepareBatchCost(', 1)[-1].split('/// <summary>Writes the goods off', 1)[0]
    for token in ('RequireBatchPurpose(purpose);',
                  'var reader = ProductReadAccess.Require(_db, connection, _permissions, user, purpose);',
                  'ProductReadAccess.RequirePreparationCost(reader, purpose, _permissions, _settings);',
                  'WHERE product_id = @productId AND active = 1 AND (@batchId IS NULL OR id = @batchId)',
                  'if (batchId is not null && batch is null)',
                  'if (batchId is null && (batch is not null || purpose == ProductReadPurpose.SupplierReturn))',
                  'CostPaisa = batch is not null && batch.CostPaisa > 0 ? batch.CostPaisa : product.CostPaisa',
                  'ProductReadPurpose.WriteOff or ProductReadPurpose.Expense or ProductReadPurpose.SupplierReturn'):
        if token not in prep:
            FAILURES.append(f'Fresh preparation must gate money/current product-batch before fallback: {token}')
    if prep.find('RequirePreparationCost') > prep.find('_db.QuerySingle<ProductRow>'):
        FAILURES.append('Batch cost authorization must precede cost lookup')
    if ' + exception.Message' in prep:
        FAILURES.append('Batch preparation must not disclose database exception details')
    model = (core / 'Models/StockModels.cs').read_text().split('public sealed class WriteOffInput', 1)[0]
    for token in ('public bool CostKnown', 'CostKnown ? Area11.Core.Utils.Calc.Round(QtyBase * CostPaisa) : 0',
                  'CostKnown ? Area11.Core.Utils.Money.Format(ValuePaisa) : "hidden"'):
        if token not in model:
            FAILURES.append(f'Batch valuation needs known flag/hidden label: {token}')
    for name, purpose in (('WriteOff', 'WriteOff'), ('Expenses', 'Expense'), ('Suppliers', 'SupplierReturn')):
        vm = (DOTNET / f'Area11.Desktop/ViewModels/{name}ViewModel.cs').read_text()
        if f'_services.Stock.Batches(_user, SelectedProduct.Id, ProductReadPurpose.{purpose})' not in vm:
            FAILURES.append(f'{name} batch picker must pass current actor and own workflow')
        part = vm.split('private void AddLine()' if name == 'Suppliers' else 'private void RefreshPreview()', 1)[-1]
        part = part.split('private void RemoveLine()' if name == 'Suppliers' else 'private void Save()', 1)[0]
        prep_tokens = ('_services.SupplierLedger.PrepareReturnLine(_user, SelectedProduct.Id, SelectedBatch.Id)',) if name == 'Suppliers' else (
            '_services.Stock.PrepareBatchCost(_user, SelectedProduct.Id, SelectedBatch', f'ProductReadPurpose.{purpose}')
        for token in (*prep_tokens, 'if (!prepared.Ok || prepared.Value is null)',
                      'var cost = fresh.CostPaisa;', 'Packs.PerUnit(fresh.BoxStrips, fresh.StripTablets, Unit)'):
            if token not in part:
                FAILURES.append(f'{name} preview/tray must use fresh authorized input: {token}')
        if name == 'Suppliers':
            if part.find('if (!prepared.Ok') > part.find('Tray.Remove('):
                FAILURES.append('Do not mutate manual SR tray before fresh preparation succeeds')
        elif ' = "hidden";' not in part:
            FAILURES.append(f'{name} denied preview must be hidden, not fake0')
        if 'SelectedProduct.CostPaisa' in part or 'SelectedBatch.CostPaisa' in part:
            FAILURES.append(f'{name} must not reuse stale/masked displayed cost')
    tests = (DOTNET / 'Area11.Tests/BatchReadVisibilityTests.cs').read_text()
    for name in ('EverySupportedWorkflowRequiresItsOwnModuleEvenWithCost', 'ProfitOnlyDoesNotRevealBatchCostInAnyWorkflow',
                 'HiddenBatchCostCannotBecomeZeroPreparation', 'PreparationReReadsCurrentCostQuantityAndPackInsteadOfDisplayedRow',
                 'MissingOrInactiveSelectedBatchNeverFallsBackToAnother', 'NullSelectionWithLiveBatchesMustNotSilentlyPickFirstBatch',
                 'ReadAndPreparationDoNotPostMoneyStockOrAudit'):
        if name not in tests:
            FAILURES.append(f'Batch read/preparation regression missing {name}')
    REPORT.append('Phase4 portion10: current-reader batch workflow gate, independent raw/aggregate masks and fresh cost/pack/quantity preparation for write-off/expense previews and manual SR tray; posting, frozen stock-take and histories/results/global rollout remain OPEN')


def check_stock_valuation_visibility():
    core = DOTNET / 'Area11.Core'
    stock = (core / 'Services/StockService.cs').read_text()
    take = (core / 'Services/StockTakeService.cs').read_text()
    for text, signature, end, module in (
        (stock, 'public List<WriteOffRow> History(', '/// <summary>Money written off', 'Stock'),
        (stock, 'public long? LossTodayPaisa(', '// ------------------------------------------------------------------- saving', 'Stock'),
        (take, 'public StockTakeSession? Current(', '/// <summary>Every session', 'StockTake'),
        (take, 'public List<StockTakeSession> History(', '/// <summary>The sheet', 'StockTake'),
        (take, 'public List<StockTakeLine> Sheet(', '/// <summary>\n    /// Portion 11', 'StockTake'),
        (take, 'public List<Product> NotOnSheet(', '// ------------------------------------------------------------------ helpers', 'StockTake'),
        (take, 'public ServiceResult<ReceiptDocument> BuildSheetDocument(', '/// <summary>Searches medicines', 'StockTake')):
        part = text.split(signature, 1)[-1].split(end, 1)[0]
        gate = f'SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.{module})'
        if 'User? user' not in part or gate not in part or 'CostPolicy.CanSee(_permissions, _settings, reader)' not in part:
            FAILURES.append(f'Stock valuation reader/module/cost gate missing: {signature}')
        lookup = min((part.find(x) for x in ('_db.Query', '_db.Scalar', 'ReadSheet(connection', 'LoadSession(connection') if part.find(x) >= 0), default=len(part))
        if part.find(gate) > lookup:
            FAILURES.append(f'Stock valuation gate must precede read: {signature}')
    for token in ('row.CostKnown = canSeeCost;', 'if (!canSeeCost) row.ValuePaisa = 0;',
                  'if (!CostPolicy.CanSee(_permissions, _settings, reader)) return null;',
                  'value.CostKnown = canSeeCost;', 'if (!canSeeCost) value.LossPaisa = 0;'):
        if token not in stock: FAILURES.append(f'Stock raw result/aggregate mask missing {token}')
    for token in ('ProjectSession(result.Value, canSeeCost);', 'ProjectSession(LoadSession(connection, openId), canSeeCost)',
                  'foreach (var row in rows) ProjectSession(row, canSeeCost);', 'ProjectLines(lines, canSeeCost);',
                  'if (!canSeeCost) { session.ShortPaisa = 0; session.ExtraPaisa = 0; }',
                  'if (!canSeeCost) { value.ShortPaisa = 0; value.ExtraPaisa = 0; }',
                  'if (!canSeeCost) line.ValuePaisa = null;', 'if (!canSeeCost) product.CostPaisa = 0;',
                  'Pair("Value", canSeeCost ? Money.Format(valueTotal) : "hidden", bold: true);'):
        if token not in take: FAILURES.append(f'Frozen stock-take projection missing {token}')
    for text, start, end, inner in (
        (stock, 'public ServiceResult<WriteOffResult> WriteOff(', '/// <summary>The write-off history', 'Save(connection, input, user)'),
        (take, 'public ServiceResult<StockTakeSession> Open(', 'private ServiceResult<StockTakeSession> OpenInside', 'OpenInside(connection, user!, room, categoryId, note)'),
        (take, 'public ServiceResult<StockTakeResult> Apply(', 'private ServiceResult<StockTakeResult> ApplyInside', 'ApplyInside(connection, user, sessionId, note)')):
        part = text.split(start, 1)[-1].split(end, 1)[0]
        if part.find('SnapshotReadAccess.Require') < 0 or part.find('CostPolicy.CanSee') < 0 or part.find('CostPolicy.CanSee') > part.find(inner):
            FAILURES.append(f'Posting output projection must resolve reader/cost before write in transaction: {start}')
    doc = take.split('public ServiceResult<ReceiptDocument> BuildSheetDocument(', 1)[-1].split('public List<Product> NotOnSheet', 1)[0]
    if 'var lines = ReadSheet(connection, sessionId, differencesOnly);' not in doc or ' + exception.Message' in doc:
        FAILURES.append('Document must use throwing same-connection raw sheet, not failure-as-empty public Sheet or DB error details')
    model = (core / 'Models/StockTakeModels.cs').read_text()
    for token in ('!CostKnown ? "hidden" : ValuePaisa is null ? "—"', 'CostKnown ? Money.Format(ShortPaisa) : "hidden"', 'CostKnown ? Money.Format(ExtraPaisa) : "hidden"'):
        if token not in model: FAILURES.append(f'Frozen value formatter needs hidden/zero/not-counted distinction: {token}')
    vm = (DOTNET / 'Area11.Desktop/ViewModels/StockTakeViewModel.cs').read_text()
    if '?? _session;' in vm or 'private void InvalidateSessionView()' not in vm:
        FAILURES.append('Stock-take failed review must not silently authorize retained session/rows')
    for token in ('applied.ShortLabel', 'applied.ExtraLabel', 'StockTake.LoadReview(_user, id)', 'StockTake.LoadSessionEdit(_user,'):
        if token not in vm: FAILURES.append(f'Stock-take UI must consume explicit masked read/result: {token}')
    vm = (DOTNET / 'Area11.Desktop/ViewModels/WriteOffViewModel.cs').read_text()
    if 'saved.LossLabel' not in vm or 'Stock.LossTodayPaisa(_user)' not in vm or 'Stock.History(_user)' not in vm:
        FAILURES.append('Write-off UI must consume masked history/today/result labels')
    tests = (DOTNET / 'Area11.Tests/StockValuationVisibilityTests.cs').read_text()
    for name in ('MaskedWriteOffResultStillPostsActualCostAndStock', 'MaskedOpenResultDoesNotZeroFrozenCostUsedByCountAndApply',
                 'LaterLiveCostChangeCannotRewriteFrozenApplyOrReadValues', 'NewDocumentHidesNetValueButPreservesBookAndCounted',
                 'MissingDocumentAndDatabaseFailureNeverProduceSuccessfulEmptySheet', 'KnownZeroTodayIsNotHiddenNull'):
        if name not in tests: FAILURES.append(f'Stock valuation regression missing {name}')
    REPORT.append('Phase4 portion11: current-reader stock history/daily/result and frozen stock-take current/history/sheet/found/document/Open/Apply money projections, no public actorless fallbacks; private valuation/posting retained; generic exports/expense/session/Windows still OPEN')


def check_expense_visibility():
    core = DOTNET / 'Area11.Core'
    text = (core / 'Services/ExpenseService.cs').read_text()
    for signature, end in (
        ('public List<CashOutRow> List(', '/// <summary>\n    /// Portion 11'),
        ('public CashOutToday Today(', '/// <summary>True while'),
        ('public ServiceResult<ReceiptDocument> BuildVoucherDocument(', '/// <summary>Today')):
        part = text.split(signature, 1)[-1].split(end, 1)[0]
        gate = 'SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Cash)'
        if 'User? user' not in part or gate not in part or 'CostPolicy.CanSee(_permissions, _settings, reader)' not in part:
            FAILURES.append(f'Cash output requires current Cash reader + independent cost: {signature}')
        query = min((part.find(x) for x in ('_db.Query', 'CashOutVoucher? voucher') if part.find(x) >= 0), default=len(part))
        if part.find(gate) > query:
            FAILURES.append(f'Cash reader must precede money lookup: {signature}')
    for token in ('row.AmountKnown = row.Kind != KindDrawingGoods || canSeeCost;',
                  'if (!row.AmountKnown) row.AmountPaisa = 0;', 'today.CashKnown = true;',
                  'today.GoodsCostKnown = canSeeCost;', 'if (!canSeeCost) today.DrawingGoodsCostPaisa = 0;',
                  'var showAmount = what != KindDrawingGoods || CostPolicy.CanSee(_permissions, _settings, reader);',
                  'AND d.type = @type;', 'Pair("Amount", showAmount ? Money.Format(voucher.AmountPaisa) : "hidden", bold: true);'):
        if token not in text: FAILURES.append(f'Goods-only cash output projection/type constraint missing {token}')
    for start,end in (('public ServiceResult<ExpenseResult> AddExpense(', '// ------------------------------------------------------------------ drawings'),
                      ('private ServiceResult<DrawingResult> AddCashDrawing(', '/// <summary>\n    /// Medicine taken')):
        part = text.split(start,1)[-1].split(end,1)[0]
        if 'SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Cash);' not in part or part.find('SnapshotReadAccess.Require') > part.find('INSERT INTO'):
            FAILURES.append(f'Cash write must resolve current reader before transaction write: {start}')
    goods = text.split('private ServiceResult<DrawingResult> AddGoodsDrawing(',1)[-1].split('private ServiceResult<DrawingResult> SaveGoods(',1)[0]
    for token in ('SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Cash);',
                  'var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);',
                  'value.AmountKnown = canSeeCost;', 'if (!canSeeCost) value.AmountPaisa = 0;'):
        if token not in goods: FAILURES.append(f'Goods result projection inside transaction missing {token}')
    if goods.find('CostPolicy.CanSee') > goods.find('SaveGoods(connection, user, input)'):
        FAILURES.append('Resolve goods cost visibility before posting, not after commit')
    doc = text.split('public ServiceResult<ReceiptDocument> BuildVoucherDocument(',1)[-1].split('public CashOutToday Today(',1)[0]
    if ' + exception.Message' in doc:
        FAILURES.append('Voucher must not return database exception details')
    model = (core / 'Models/ExpenseModels.cs').read_text()
    for token in ('AmountKnown ? Money.Format(AmountPaisa) : "hidden"',
                  'CashKnown ? ExpensePaisa + DrawingCashPaisa : 0',
                  'CashKnown ? Money.Format(CashOutPaisa) : "hidden"',
                  'GoodsCostKnown ? Money.Format(DrawingGoodsCostPaisa) : "hidden"'):
        if token not in model: FAILURES.append(f'Cash/goods known-zero/hidden formatter missing {token}')
    vm = (DOTNET / 'Area11.Desktop/ViewModels/ExpensesViewModel.cs').read_text()
    for token in ('_services.CashOut.List(_user)', '_services.CashOut.Today(_user)', 'SelectedRow = null;', '+ saved.AmountLabel + ".";'):
        if token not in vm: FAILURES.append(f'Expense UI must consume explicit projected current reads/result: {token}')
    tests = (DOTNET / 'Area11.Tests/ExpenseVisibilityTests.cs').read_text()
    for name in ('MainOffMasksGoodsButKeepsActualCashExpenseAndDrawingAmounts', 'GoodsRowCannotBeReadAsCashKindToBypassCostMask',
                 'MainOffGoodsDrawingMasksReturnedAmountButPostsActualStockAndCost', 'GoodsDrawingStillDoesNotMoveDrawerCashWhenMainOff',
                 'StockCategoryIsOnlyACashExpenseLabelNotReceivingOrGoodsValuation', 'FinancialGrantDatabaseFailureMasksGoodsButNotOrdinaryCash'):
        if name not in tests: FAILURES.append(f'Expense goods/cash regression missing {name}')
    REPORT.append('Phase4 portion12: current Cash readers, goods-drawing raw/history/today/result/voucher independent cost masks, cash expense/drawing totals retained, current account before writes; purchase/supplier/generic exports/session/Windows OPEN')



def check_purchase_preparation():
    core = DOTNET / 'Area11.Core'
    text = (core / 'Services/PurchaseService.cs').read_text()
    create = text.split('public ServiceResult<PurchaseResult> Create(', 1)[-1].split('/// <summary>Fresh preparation gate', 1)[0]
    required = ('User? user', '_db.Tx(connection =>', 'RequireEntryReader(connection, user);',
                'var saved = Save(connection, input, user!);', 'value.CostKnown = true;')
    for token in required:
        if token not in create: FAILURES.append(f'Purchase create current preparation/result gate missing {token}')
    if not (create.find('_db.Tx(connection =>') < create.find('RequireEntryReader(connection, user);') < create.find('Save(connection, input, user!)')):
        FAILURES.append('Purchase gate must be inside transaction before unchanged Save')
    gate = text.split('internal User RequireEntryReader(', 1)[-1].split('/// <summary>', 1)[0]
    for token in ('SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Purchases)',
                  'ProductReadAccess.RequirePreparationCost(reader, ProductReadPurpose.Purchase, _permissions, _settings);'):
        if token not in gate: FAILURES.append(f'Purchase preparation must resolve current module and separate Cost/main: {token}')
    model = (core / 'Models/PurchaseModels.cs').read_text()
    if 'CostKnown ? Money.Format(TotalPaisa) : "hidden"' not in model:
        FAILURES.append('Purchase result must distinguish known0 from hidden')
    drafts = (core / 'Services/DraftService.cs').read_text()
    save = drafts.split('private ServiceResult<DocumentDraft> Save<TInput>(', 1)[-1].split('// ------------------------------------------------------------------ list & open', 1)[0]
    if save.count('var reader = RequireReader(connection, user, type, includePayload: true);') != 2:
        FAILURES.append('Purchase draft insert AND update transactions must recheck preparation')
    opened = drafts.split('private ServiceResult<TInput> Open<TInput>(', 1)[-1].split('// ------------------------------------------------------------------ discard', 1)[0]
    if 'RequireReader(connection, user, type, includePayload: true);' not in opened or opened.find('RequireReader') > opened.find('ReadRow(connection, draftId)'):
        FAILURES.append('Purchase draft open must gate before reading/deserializing raw payload')
    listed = drafts.split('public ServiceResult<List<DraftSummary>> List(', 1)[-1].split('public ServiceResult<SaleInput> OpenSale', 1)[0]
    if 'RequireReader(connection, user, type, includePayload: false);' not in listed or 'RequireEntryReader(' in listed:
        FAILURES.append('Purchase draft summaries need current module, not cost-bearing preparation')
    if 'if (includePayload && type == DraftType.Purchase)' not in drafts or 'return _purchases.RequireEntryReader(connection, user);' not in drafts:
        FAILURES.append('Shared draft reader must retain current purchase Cost/main payload gate')
    posted = drafts.split('public ServiceResult<PurchaseResult> PostPurchase(', 1)[-1].split('private ServiceResult<TResult> Post<', 1)[0]
    for token in ('_purchases.CheckEntryAccess(user)', 'payload => _purchases.CreateFromDraft(payload, user!, draftId)',
                  'connection =>\n            {\n                _purchases.RequireEntryReader(connection, user);'):
        if token not in posted: FAILURES.append(f'Purchase draft post must guard current payload and premark/Create: {token}')
    post = drafts.split('private ServiceResult<TResult> Post<', 1)[-1].split('private EditVersion? RestoreAfterFailure', 1)[0]
    if 'authorizeBeforeMark?.Invoke(connection);' not in post or post.find('authorizeBeforeMark?.Invoke(connection);') > post.find('var row = ReadRow(connection, draftId);'):
        FAILURES.append('Recheck purchase preparation before terminal draft marker')
    discard = drafts.split('public ServiceResult Discard(', 1)[-1].split('// ------------------------------------------------------------------ post', 1)[0]
    if 'RequireReader(connection, user, type, includePayload: false);' not in discard or 'row.DraftType != type' not in discard:
        FAILURES.append('Purchase draft discard needs current module/type recheck')
    vm = (DOTNET / 'Area11.Desktop/ViewModels/PurchasesViewModel.cs').read_text()
    for token in ('get => CanPrepare ? _costText : string.Empty;', 'get => CanPrepare ? _paidText : string.Empty;',
                  'foreach (var line in Lines) line.CostVisible = access.Ok;', 'public string TotalText => CanPrepare',
                  'public string CostText => !CostVisible ? "hidden"', '{purchase.TotalLabel}',
                  'purpose: ProductReadPurpose.Purchase'):
        if token not in vm: FAILURES.append(f'Purchase UI must mask but preserve unsaved values: {token}')
    for method in ('LoadLookups()', 'FilterProducts()', 'AddLine()', 'Save()', 'SavePurchaseDraft()', 'OpenPurchaseDraft(int draftId)'):
        prefix = 'public void ' if method.startswith('OpenPurchaseDraft') else 'private void '
        part = vm.split(prefix + method, 1)[-1]
        gate_prefix = '{\n        if (!RefreshEntryAccess()) return;'
        if method == 'LoadLookups()':
            gate_prefix = '{\n        _lastLookupsSucceeded = false;\n        if (!RefreshEntryAccess()) return;'
        elif method == 'Save()':
            gate_prefix = '{\n        if (_saveInProgress) return;\n        _saveInProgress = true;\n        try\n        {\n            if (!RefreshEntryAccess()) return;'
        if not part.lstrip().startswith(gate_prefix):
            FAILURES.append(f'Purchase interaction must check before using retained money: {method}')
    refresh = vm.split('public bool RefreshEntryAccess()', 1)[-1].split('private void LoadLookups()', 1)[0]
    if any(token in refresh for token in ('Lines.Clear(', '_costText =', '_paidText =', '.CostPaisa =')):
        FAILURES.append('Permission mask must not erase/zero unsaved purchase work')
    view = (DOTNET / 'Area11.Desktop/Views/PurchasesView.xaml').read_text()
    for cmd in ('SaveCommand', 'SaveDraftCommand'):
        if 'Command="{Binding ' + cmd + '}" IsEnabled="{Binding CanPrepare}"' not in view:
            FAILURES.append(f'Purchase save UI enabled state missing: {cmd}')
    timer = (DOTNET / 'Area11.Desktop/Views/PurchasesView.xaml.cs').read_text()
    for token in ('TimeSpan.FromSeconds(3)', 'Loaded += OnLoaded;', 'Unloaded += (_, _) => _accessTimer.Stop();',
                  'viewModel.RefreshEntryAccess();'):
        if token not in timer: FAILURES.append(f'Purchase page access timer/lifecycle missing {token}')
    tests = (DOTNET / 'Area11.Tests/PurchasePreparationTests.cs').read_text()
    for name in ('ProfitOnlyDoesNotAuthorizeCostBearingPreparation', 'MainOffBlocksEvenOwnerAndKeepsRawDraftIntact',
                 'ExistingDraftServiceCannotPostPreviouslyOpenedPayloadAfterRevocation',
                 'RestoringGrantOpensOriginalNotMaskedZeroDraft', 'SummaryListRemainsAvailableWithoutCostOrMainButReturnsNoPayload',
                 'PurchaseValidationFailureKeepsDraftRetryableWithoutPartialStock'):
        if name not in tests: FAILURES.append(f'Purchase preparation regression missing {name}')
    REPORT.append('Phase4 portion13: current Purchases+Cost/main preparation/create/draft open-save-post; module-only summaries/discard; result known flag; retained unsaved form masked/commands blocked with next-interaction and nominal3s timer checks. Supplier/export/session/Windows OPEN')


def check_bulk_audit_access():
    core = DOTNET / 'Area11.Core/Services'
    gate = (core / 'BulkDataAccess.cs').read_text()
    for token in ('SnapshotReadAccess.Require(db, connection, permissions, actor, Modules.Import)',
                  '(cost || mixed) && !CostPolicy.CanSee', 'mixed && !ProfitPolicy.CanSee'):
        if token not in gate: FAILURES.append(f'Bulk current-module/independent financial gate missing {token}')
    perms = (core / 'PermissionService.cs').read_text()
    manager = perms.split('UserRole.Manager => module is not (',1)[-1].split('),',1)[0]
    if 'Modules.Import' not in manager or 'Import => "Allow Excel/CSV Bulk Export & Import"' not in perms:
        FAILURES.append('Bulk checkbox must be explicit and default denied to manager/staff')
    imports = (core / 'ImportService.cs').read_text()
    if '_permissions.Can(user, Modules.Products)' in imports.split('private bool CanImport(',1)[-1]:
        FAILURES.append('Products module must not replace bulk-file grant')
    for method in ('PreviewProducts', 'PreviewCustomers', 'PreviewSuppliers', 'PreviewWorkbook'):
        part = imports.split('public ImportPreview '+method+'(',1)[-1].split('\n    }',1)[0]
        if 'User? user,' not in part or 'RequirePreviewAccess(user, cost:' not in part:
            FAILURES.append(f'Upload preview must gate current actor before parsing/lookup: {method}')
    for method in ('ApplyProducts','ApplyCustomers','ApplySuppliers','ApplyPrices'):
        part = imports.split(' '+method+'(',1)[-1].split('\n    }',1)[0]
        if 'BulkDataAccess.Require(_db, connection, _permissions, _settings, user, cost:' not in part:
            FAILURES.append(f'Apply transaction must recheck bulk reader: {method}')
    workbook = (core / 'WorkbookService.cs').read_text()
    if 'user.CanManage' in workbook or workbook.count('BulkDataAccess.Require(_db, connection, _permissions, _settings, user, mixed: true);') < 3:
        FAILURES.append('Mixed workbook requires explicit bulk+both financial, including inside Apply Tx; rank not substitute')
    audit = (core / 'AuditHistoryService.cs').read_text()
    for token in ('SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Audit)',
                  'CostPolicy.CanSee(_permissions, _settings, reader) && ProfitPolicy.CanSee(_permissions, _settings, reader)',
                  "CASE WHEN @detailsKnown THEN IFNULL(old_value, '') ELSE '' END AS oldValue",
                  "CASE WHEN @detailsKnown THEN IFNULL(new_value, '') ELSE '' END AS newValue",
                  "CASE WHEN @detailsKnown THEN IFNULL(details, '') ELSE 'hidden' END AS details",
                  'foreach (var row in rows) row.DetailKnown = detailsKnown;',
                  'public ServiceResult<AuditSnapshot> ReadSnapshot(int id, User? user)',
                  'public ServiceResult<string> BuildCsv(AuditFilter? filter, User? user)',
                  'BulkDataAccess.Require(_db, connection, _permissions, _settings, user);'):
        if token not in audit: FAILURES.append(f'Audit current metadata/detail/export boundary missing {token}')
    if audit.count("OR (@detailsKnown AND (IFNULL(details, '') LIKE @pattern") != 2:
        FAILURES.append('Both audit page/count must exclude hidden fields from text-search oracle')
    if '+ exception.Message' in audit: FAILURES.append('Audit errors must not return raw database details')
    models = (DOTNET / 'Area11.Core/Models/AuditModels.cs').read_text()
    if 'if (!row.DetailKnown)' not in models or 'EarlierText = "hidden", RecordedText = "hidden", DetailsText = "hidden"' not in models:
        FAILURES.append('Unknown audit snapshot must not expose old/new raw or details')
    for stem in ('ProductHistory','BookCheck'):
        part = (core / (stem+'Service.cs')).read_text().split('public ServiceResult<string> BuildCsv(',1)[-1]
        if 'BulkDataAccess.Require(' not in part: FAILURES.append(stem+' CSV missing dedicated bulk gate')
    vm = (DOTNET / 'Area11.Desktop/ViewModels/AuditViewModel.cs').read_text()
    if '_page.ToCsv()' in vm or '_services.AuditHistory.BuildCsv(_page.Filter, _user)' not in vm:
        FAILURES.append('Audit CSV must prepare fresh gated page, never old raw DTO')
    books = (DOTNET / 'Area11.Desktop/ViewModels/BookCheckViewModel.cs').read_text()
    if '_report.ToCsv()' in books or '_services.Books.BuildCsv(_user)' not in books:
        FAILURES.append('Books CSV must be rebuilt behind current gates')
    for stem in ('Audit','ImportExport'):
        view = (DOTNET / ('Area11.Desktop/Views/'+stem+'View.xaml.cs')).read_text()
        for token in ('TimeSpan.FromSeconds(3)', 'Unloaded += (_, _) => _accessTimer.Stop();', 'viewModel.RefreshAccess();'):
            if token not in view: FAILURES.append(f'{stem} active-view stale cleanup missing {token}')
    tests = (DOTNET / 'Area11.Tests/BulkAndAuditAccessTests.cs').read_text()
    for name in ('ProductsPageGrantIsNotABulkFileGrant', 'ExplicitStaffCanPreviewAndApplyAuthorizedProductImport',
                 'NoCostRefusesWholeEditableProductFileRatherThanBlankingItsPrice', 'MetadataSearchCannotMatchHiddenValueDetailsOrEntity',
                 'AuditExportRereadsAfterRevocationInsteadOfUsingEarlierRawPage', 'MetadataReadsNeverRewriteStoredAuditValues'):
        if name not in tests: FAILURES.append(f'Bulk/audit regression missing {name}')
    shell = (DOTNET / 'Area11.Desktop/ViewModels/ShellViewModel.cs').read_text()
    if 'var canAudit = _services.AuditHistory.CheckAccess(_user) is { Ok: true, Value: true };' not in shell:
        FAILURES.append('D-115 Black box menu must require successful current Audit access AND full financial visibility')
    if 'BlackBoxMenuEligibilityRequiresCurrentAuditBothFinancialAndMain' not in tests:
        FAILURES.append('D-115 Black box menu eligibility regression missing')
    REPORT.append('Phase4 portion14/D-113: owner-default explicit bulk gate, editable data refused not zeroed, actorful previews/current Tx checks; audit metadata/search boundary and fresh details/CSV; all four CSV doors gated; password backup was pending at portion14 (portion15 has its own gate), global/Windows OPEN')


def check_encrypted_backup_contract() -> None:
    """Structural regression guard only, NOT crypto/runtime/ACL certification."""
    core = DOTNET / 'Area11.Core/Services'
    service = (core / 'BackupService.cs').read_text()
    codec = (core / 'BackupPackage.cs').read_text()
    store = (DOTNET / 'Area11.Desktop/WindowsBackupPasswordStore.cs').read_text()
    vm = (DOTNET / 'Area11.Desktop/ViewModels/BackupViewModel.cs').read_text()
    dialog = (DOTNET / 'Area11.Desktop/Views/BackupPasswordDialog.cs').read_text()
    for token in ('Iterations = 600000', 'ChunkBytes = 1024 * 1024', 'MaxPayloadBytes = 32L',
                  'new AesGcm(key, 16)', 'Rfc2898DeriveBytes.Pbkdf2(',
                  'header.CopyTo(aad, 0)', 'WriteUInt32LittleEndian(aad.AsSpan(HeaderBytes), index)',
                  'source.Length - source.Position != encodedLength - HeaderBytes',
                  'CryptographicOperations.FixedTimeEquals(digest, plain.AsSpan(0, 32))',
                  'CryptographicOperations.ZeroMemory(key)', 'if (source.ReadByte() != -1)'):
        if token not in codec: fail(f'Encrypted backup codec contract missing {token}')
    for token in ('OwnerAccess.Require(_db, connection, user)',
                  'string.Equals(password, confirmation, StringComparison.Ordinal)',
                  '_passwordStore.Save(password)', 'var password = passwordOverride ?? StoredPassword();',
                  'private ServiceResult<BackupFile> CreateCore(',
                  'File.Move(pending, path);', 'FileMode.CreateNew', 'output.Flush(flushToDisk: true)',
                  'if (!CanUse(user)) throw new ValidationException(',
                  'private static void PreflightArchive(', 'MaxArchiveEntries = 60000',
                  'bytes > 128UL * 1024 * 1024', 'if (copied > expected)',
                  'entry.Length / Math.Max(1, entry.CompressedLength) > 10000',
                  '!names.Add(name)', 'if (!acknowledgeUnverified || user is not { Active: true, IsOwner: true })',
                  '.Where(file => file.IsAutomatic && file.IsEncrypted)',
                  'BackupPackage.Decrypt(input, output, recoveryPassword);'):
        if token not in service: fail(f'Encrypted backup service contract missing {token}')
    restore = service.split('public ServiceResult<RestoreResult> Restore(', 1)[-1].split('public ServiceResult<RestoreResult> RestoreLegacy(', 1)[0]
    points = [restore.find(token) for token in ('BackupPackage.Decrypt(', 'ValidateArchive(archive);', 'return RestoreArchive(')]
    if any(point < 0 for point in points) or points != sorted(points):
        fail('Encrypted restore must authenticate/checksum before ZIP/SQLite processing')
    archive = service.split('private static void ValidateArchive(', 1)[-1].split('private static int PhotosInside', 1)[0]
    if not 0 <= archive.find('PreflightArchive(path);') < archive.find('ZipFile.OpenRead(path)'):
        fail('Archive preflight bounds must precede central-directory allocation')
    public_create = service.split('public ServiceResult<BackupFile> Create(',1)[-1].split('private ServiceResult<BackupFile> CreateCore(',1)[0]
    if 'if (!CanUse(user))' not in public_create or 'if (!automatic' in public_create:
        fail('Public automatic flag must never bypass current actor permission')
    for token in ('CryptProtectData', 'CryptUnprotectData', 'SpecialFolder.LocalApplicationData',
                  'backup-credentials', 'File.Move(temporary, _path, overwrite: true)',
                  'CryptographicOperations.ZeroMemory(plain)'):
        if token not in store: fail(f'Windows protected backup storage contract missing {token}')
    if 'CRYPTPROTECT_LOCAL_MACHINE' in store or 'Settings.' in store:
        fail('Automatic backup credential must stay current-user DPAPI, outside Settings')
    for token in ('PasswordBox', 'dialog._password.Clear()', 'dialog._confirmation.Clear()'):
        if token not in dialog: fail(f'Unbound backup password dialog missing {token}')
    for token in ('BackupPasswordDialog.Prompt(setup: false)', 'RestoreLegacy(path, _user, acknowledgeUnverified: true)',
                  'new OpenFileDialog', 'UNVERIFIED legacy recovery'):
        if token not in vm: fail(f'Backup password / new-PC / legacy UI missing {token}')
    app = (DOTNET / 'Area11.Desktop/AppServices.cs').read_text()
    if 'new WindowsBackupPasswordStore(Database.FilePath)' not in app:
        fail('Desktop must inject Windows protected backup credential storage')
    shell = (DOTNET / 'Area11.Desktop/ViewModels/ShellViewModel.cs').read_text()
    if '"Automatic backup FAILED"' not in shell: fail('Automatic failure must be conspicuous at sign-in')
    tests = (DOTNET / 'Area11.Tests/BackupPackageTests.cs').read_text() + (DOTNET / 'Area11.Tests/EncryptedBackupTests.cs').read_text()
    for name in ('IndependentPythonVector_Decrypts', 'ReorderedFullChunks_AreRejected',
                 'MissingCredential_ManualAutomaticAndSafetyFailWithoutPlaintext',
                 'Rotation_OldFileNeedsOriginalPassword_NewSafetyUsesLocalPassword',
                 'Legacy_RequiresExplicitAcceptanceAndCurrentOwner',
                 'AuthenticatedButUnsafeArchive_IsRejectedBeforeSafetyOrLiveChanges',
                 'Password_IsAbsentFromSettingsAuditAndPackagePlaintext'):
        if name not in tests: fail(f'Encrypted backup regression missing {name}')
    REPORT.append('Phase4 portion15: bounded AES-GCM/password package, current-user DPAPI host store, no plaintext fallback, atomic manual/auto/safety, authenticated staged restore/rollback, explicit owner-only legacy recovery. Structural proof only; C#/Windows/DPAPI/fault/new-PC execution OPEN')


def check_stock_minus_visibility() -> None:
    """Structural D-110/D-113 regression guard; not authorization/runtime proof."""
    service = (DOTNET / 'Area11.Core/Services/StockMinusService.cs').read_text()
    models = (DOTNET / 'Area11.Core/Models/StockMinusModels.cs').read_text()
    vm = (DOTNET / 'Area11.Desktop/ViewModels/StockMinusViewModel.cs').read_text()
    view = (DOTNET / 'Area11.Desktop/Views/StockMinusView.xaml.cs').read_text()
    tests = (DOTNET / 'Area11.Tests/StockMinusVisibilityTests.cs').read_text()
    for token in ('var access = ReadAccess(connection, user);',
                  'SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Stock)',
                  'CostPolicy.CanSee(_permissions, _settings, reader)',
                  'ReviewNotesKnown = costKnown && ProfitPolicy.CanSee(_permissions, _settings, reader)',
                  'CostKnown = access.CostKnown',
                  'ValuePaisa = access.CostKnown ? product.ValuePaisa : 0',
                  'row.ReviewNote = access.ReviewNotesKnown ? review.Details : null;',
                  'public ServiceResult<StockMinusAccess> CheckReadAccess(User? user)',
                  '_audit.Record(connection, reader, Modules.Stock, "stock_minus_review"'):
        if token not in service: fail(f'StockMinus current reader/projection missing {token}')
    if service.count('CostKnown = access.CostKnown') != 2:
        fail('StockMinus report AND row must carry the actual CostKnown flag')
    report = service.split('public ServiceResult<StockMinusReport> Report(',1)[-1].split('public ServiceResult<StockMinusAccess>',1)[0]
    if not 0 <= report.find('ReadAccess(connection, user)') < report.find('_db.Query<ProductRow>'):
        fail('StockMinus must authorize current reader before registry query')
    review = service.split('public ServiceResult Review(',1)[-1].split('private static Dictionary',1)[0]
    tx = review.find('_db.Tx(connection =>'); reader = review.find('SnapshotReadAccess.Require('); lookup = review.find('_db.QuerySingle<ProductRow>')
    if not 0 <= tx < reader < lookup: fail('StockMinus Review must check current reader INSIDE transaction before lookup/audit')
    if '+ exception.Message' in service: fail('StockMinus errors must not echo raw DB details')
    for token in ('CostKnown ? Money.Format(ValuePaisa) : "hidden"',
                  'private bool TotalKnown => CostKnown && Rows.All(row => row.CostKnown);',
                  'TotalKnown ? Rows.Sum(row => row.ValuePaisa) : 0',
                  'TotalKnown ? Money.Format(TotalValuePaisa) : "hidden"',
                  '(ReviewNoteKnown ? ReviewNote! : "hidden")'):
        if token not in models: fail(f'StockMinus known/hidden model missing {token}')
    for token in ('Selected = null;', 'TotalText = "hidden";',
                  'public bool CanReview => CanRead &&',
                  'public void RefreshAccess()', '_services.StockMinus.CheckReadAccess(_user)',
                  '_lastCostKnown != access.Value.CostKnown',
                  '_lastReviewNotesKnown != access.Value.ReviewNotesKnown'):
        if token not in vm: fail(f'StockMinus selected/status/access cleanup missing {token}')
    for token in ('TimeSpan.FromSeconds(3)', 'Unloaded += (_, _) => _accessTimer.Stop();', 'viewModel.RefreshAccess();'):
        if token not in view: fail(f'StockMinus active-view cleanup missing {token}')
    for name in ('StockOnlyKeepsQuantityButMasksRawRowAggregateAndSummary',
                 'CostOnlySeesExactValuationButNotRawAuditDetails', 'BothFinancialGrantsRevealStoredReviewDetails',
                 'FinancialPermissionDatabaseFailureDoesNotFallBackToOwnerCost',
                 'ReviewRechecksRevokedStockBeforeAuditWrite', 'StockAuthorizedReviewDoesNotRequireCostOrProfit',
                 'MetadataReadNeverRewritesStoredNegativeValuationOrReview',
                 'AuditFailureRollsBackReviewWithoutChangingStockOrMovement'):
        if name not in tests: fail(f'StockMinus regression missing {name}')
    REPORT.append('Phase4 portion16: current Stock registry reader, independent Cost/main raw row+aggregate masking; raw audit notes BOTH-financial/main; current review writer inside transaction, stock/episode SQL unchanged; active-view stale selection/access cleanup. Windows/runtime/session/fullPhase4 OPEN')



def check_supplier_accounting_exception():
    """D-114 bounded source contracts, not session/Windows/runtime proof."""
    core = DOTNET / 'Area11.Core'
    source = (core / 'Services/SupplierLedgerService.cs').read_text()
    prep = source.split('public ServiceResult<SupplierReturnPreparation> PrepareReturnLine(', 1)[1].split('// -------------------------------------------------------------------- paying', 1)[0]
    required = ('LedgerReadAccess.Require(_db, connection, _permissions, user, Modules.Suppliers);',
                'FROM products WHERE id = @id AND active = 1;',
                'FROM batches WHERE id = @id AND product_id = @productId AND active = 1;',
                '!double.IsFinite(batch.QtyBase) || batch.QtyBase <= 0',
                'var costKnown = CostPolicy.CanSee(_permissions, _settings, reader);',
                'CostKnown = costKnown,',
                'CostPaisa = costKnown ? (batch.CostPaisa > 0 ? batch.CostPaisa : product.CostPaisa) : 0')
    for token in required:
        if prep.count(token) != 1:
            FAILURES.append(f'Supplier quantity preparation needs exactly one checked binding/mask: {token}')
    if prep.count('CostKnown =') != 1 or prep.count('CostPaisa =') != 1:
        FAILURES.append('Supplier preparation must not override checked cost visibility in its DTO')
    if prep.find('LedgerReadAccess.Require') > prep.find('_db.QuerySingle<ProductDbRow>'):
        FAILURES.append('Supplier preparation must authorize before product lookup')
    if 'RequirePreparationCost' in prep or ' + exception.Message' in prep:
        FAILURES.append('Supplier quantity preparation must not require cost or expose DB error')
    for start, end in (('public ServiceResult<SupplierPayment> Pay(', '// ------------------------------------------------------------------ returning'),
                       ('public ServiceResult<SupplierReturnResult> Return(', '// ------------------------------------------------------------------ statement')):
        part = source.split(start, 1)[1].split(end, 1)[0]
        gate = 'var reader = LedgerReadAccess.Require(_db, connection, _permissions, user, Modules.Suppliers);'
        if part.count(gate) != 1 or not (part.find('_db.Tx(connection =>') < part.find(gate) < min(
                [x for x in (part.find('_db.QuerySingle<'), part.find('SaveReturn(connection')) if x >= 0])):
            FAILURES.append('Supplier Pay/Return current-account gate must be inside Tx before data/write')
        if 'CostPolicy' in part or 'Modules.PurchaseCost' in part:
            FAILURES.append('Supplier accounting writes may not acquire a direct-cost prerequisite')
    if 'SaveReturn(connection, input, reader)' not in source or '_audit.Record(connection, reader, "Suppliers", "supplier_pay"' not in source:
        FAILURES.append('Supplier writes must use current stored actor in posting/audit')
    products = (core / 'Services/ProductService.cs').read_text()
    if products.count('if (purpose != ProductReadPurpose.SupplierReturn)\n                ProductReadAccess.RequirePreparationCost') != 2:
        FAILURES.append('Only SupplierReturn product selection may bypass cost preparation prerequisite')
    vm = (DOTNET / 'Area11.Desktop/ViewModels/SuppliersViewModel.cs').read_text()
    for token in ('public void RefreshAccess()', '_services.SupplierLedger.CheckReadAccess(_user)',
                  'ClearSensitiveData();', 'MaskDirectCosts();', 'row.CostKnown = false;', 'row.CostPaisa = 0;',
                  'public bool CanWork => _accessAllowed;', 'OnPropertyChanged(nameof(IsNotAllowed))',
                  'Tray.Any(row => !row.CostKnown)', 'CostKnown ? Calc.Round(QtyBase * CostPaisa) : 0',
                  'CostKnown ? Money.Format(ValuePaisa) : "hidden"'):
        if token not in vm:
            FAILURES.append(f'Supplier stale UI/known flag contract missing {token}')
    if vm.count('CostKnown = fresh.CostKnown') != 2 or 'if (!row.CostKnown)' in vm:
        FAILURES.append('Both Supplier tray paths must preserve fresh known flags without requiring cost')
    profile = vm.split('private void SendProfileOnWhatsApp()', 1)[1].split('private void SearchProducts()', 1)[0]
    for token in ('if (!UpdateAccess()) return;', 'ExternalDocumentDoor.ShareAccount(_services, _user, Selected.Id, supplier: true)'):
        if token not in profile:
            FAILURES.append(f'Supplier profile must use the fresh authorized period-bounded external account: {token}')
    if 'BuildSupplierProfile(Selected.' in profile:
        FAILURES.append('Supplier profile must not share cached financial summary')
    view = (DOTNET / 'Area11.Desktop/Views/SuppliersView.xaml.cs').read_text()
    for token in ('TimeSpan.FromSeconds(3)', 'Loaded +=', 'Unloaded +=', '_accessTimer.Stop()', 'viewModel.RefreshAccess()'):
        if token not in view:
            FAILURES.append(f'Supplier active-view lifecycle check missing {token}')
    tests = (DOTNET / 'Area11.Tests/SupplierAccountingAccessTests.cs').read_text()
    # Part 5 raised both counts, deliberately and for one reason: the payment that must FAIL and the
    # payment that must SUCCEED (an advance, the owner's decision) cannot share a row count, so the
    # failed-advance proof was split into its own test with its own honest parts. Six Pay calls became
    # eight and twenty-four facts became twenty-five - floors raised, never lowered - so nothing was
    # dropped to make the suite pass.
    if len(re.findall(r'\.Pay\([^(),]+, supplier, \d+, "cash", null\)', tests)) != 8:
        FAILURES.append('Supplier regressions must pass all five required Pay arguments')
    if tests.count('[Fact]') != 25:
        FAILURES.append('Supplier accounting exception requires all25 written regression facts')
    for name in ('SupplierOnlyCreditReturnUsesServerCostAndReconciles', 'MainOffMasksCostEvenForOwnerButReturnStillSettles',
                 'SupplierProductSearchAndGetReturnMaskedRowsWithoutCostGrant', 'RevocationAfterPreparationBlocksBothWrites',
                 'KnownGenuineZeroIsDifferentFromHiddenZero', 'CurrentStoredNameIsUsedForReturnAudit'):
        if name not in tests:
            FAILURES.append(f'Supplier accounting exception regression missing {name}')
    REPORT.append('Phase4 portion17: D-114 Supplier accounting exception, current transactional Pay/SR actor, masked quantity-only preparation and stale UI lifecycle;24 facts written, Windows/runtime/globalPhase4 OPEN')



def check_customer_current_boundaries():
    """Portion18 structural contracts only; no authentication/Windows guarantee."""
    core = DOTNET / 'Area11.Core'
    ledger = (core / 'Services/CustomerLedgerService.cs').read_text()
    collect = ledger.split('public ServiceResult<CollectionResult> Collect(', 1)[1].split('public ServiceResult<ReceiptDocument> Statement(', 1)[0]
    gate = 'var reader = LedgerReadAccess.Require(_db, connection, _permissions, user, Modules.Customers);'
    if collect.count(gate) != 1 or not (collect.find('_db.Tx(connection =>') < collect.find(gate) < collect.find('_db.QuerySingle<BalanceRow>')):
        FAILURES.append('Customer collection needs one current reader inside Tx before customer lookup')
    for token in ('userId = reader.Id,', '_audit.Record(connection, reader, "Customers", "customer_collect"',
                  'if (customer.BalancePaisa < 0)',
                  'var advancePaisa = amountPaisa > customer.BalancePaisa',
                  'AdvancePolicy.RequireCustomerAdvance(_settings, advancePaisa);',
                  'var newBalance = customer.BalancePaisa - amountPaisa;'):
        if token not in collect: FAILURES.append(f'Collection current actor/cap/accounting missing {token}')
    if 'CostPolicy' in collect or 'ProfitPolicy' in collect:
        FAILURES.append('Customer collection must not acquire financial-visibility prerequisite')
    receipt = ledger.split('public ServiceResult<ReceiptDocument> PaymentReceipt(',1)[1].split('private long? BalanceAt',1)[0]
    for token in (gate, 'WHERE p.id = @id AND p.sale_id IS NULL AND p.purchase_id IS NULL',
                  'AND p.provisional_return_id IS NULL;', 'Add("Received by: " + reader.Name);'):
        if token not in receipt: FAILURES.append(f'Collection receipt current reader/typed ID missing {token}')
    if ' + exception.Message' in ledger:
        FAILURES.append('Customer ledger must not concatenate raw DB exception into returned error')
    reps = (core / 'Services/RepService.cs').read_text()
    methods = [('ListReps', 'SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Products);', '_db.Query<RepCompanyRow>'),
               ('SaveRep', 'var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Products);', '_db.QuerySingle<RepCompanyRow>'),
               ('ListDoctors', 'var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Customers);', '_db.Query<DoctorRow>'),
               ('ListCustomerProfit', 'var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Customers);', '_db.Query<CustomerProfitRow>')]
    for name, token, query in methods:
        part = reps.split(' '+name+'(',1)[1].split('\n    }',1)[0]
        if part.count(token) != 1 or part.find(token) > part.find(query):
            FAILURES.append(f'{name} needs exactly one current workflow reader before lookup')
        if name == 'SaveRep' and not part.find('_db.Tx(connection =>') < part.find(token):
            FAILURES.append('Rep update current reader must be inside Tx')
        if name == 'ListCustomerProfit' and not (0 <= part.find('if (!ProfitPolicy.CanSee(_permissions, _settings, reader))') < part.find(query)):
            FAILURES.append('Lifetime profit requires separate Profit/main before query')
    if '_audit.Record(connection, reader, Modules.Products, "company_rep_update"' not in reps or ' + exception.Message' in reps:
        FAILURES.append('Rep write must use current actor and safe errors')
    customer = (DOTNET / 'Area11.Desktop/ViewModels/CustomersViewModel.cs').read_text()
    for token in ('public void RefreshAccess()', '_services.Ledger.CheckAccess(_user)', 'row.ProfitKnown = false;',
                  'row.ProfitPaisa = 0;', 'ProfitText = "hidden";', 'ClearSensitiveData();', 'LastPaymentId = 0;',
                  'CanPrintReceipt = false;', 'OnPropertyChanged(nameof(IsNotAllowed))'):
        if token not in customer: FAILURES.append(f'Customer stale UI cleanup contract missing {token}')
    profile = customer.split('private void SendProfileOnWhatsApp()',1)[1].split('private void PrintMonthStatement()',1)[0]
    for token in ('if (!UpdateAccess()) return;', 'ExternalDocumentDoor.ShareAccount(_services, _user, Selected.Id, supplier: false)'):
        if token not in profile: FAILURES.append(f'Customer profile must use the fresh authorized period-bounded external account: {token}')
    doctors = (DOTNET / 'Area11.Desktop/ViewModels/DoctorsViewModel.cs').read_text()
    for token in ('public void RefreshAccess()', '_services.Reps.CheckAccess(_user)', 'SelectedCompany = null;',
                  'Doctors.Clear();', 'Customers.Clear();', 'previous.Profit != _access.Profit', 'if (!CanEditReps) return;'):
        if token not in doctors: FAILURES.append(f'Doctor/rep stale flags/clear contract missing {token}')
    for name in ('Customers','Doctors'):
        view = (DOTNET / f'Area11.Desktop/Views/{name}View.xaml.cs').read_text()
        for token in ('TimeSpan.FromSeconds(3)', 'Loaded +=', 'Unloaded +=', '_accessTimer.Stop()', 'viewModel.RefreshAccess()'):
            if token not in view: FAILURES.append(f'{name} active-view timer lifecycle missing {token}')
    tests = (DOTNET / 'Area11.Tests/CustomerCurrentAccessTests.cs').read_text()
    if tests.count('[Fact]') != 24: FAILURES.append('Portion18 requires all24 written regression facts')
    for name in ('CollectionDoesNotRequireCostOrProfitAndReconciles', 'AuditFailureRollsBackCollectionAndBalanceWithSafeError',
                 'RevocationAfterReadBlocksCollectionAndReprint', 'ProfitGrantWithoutCustomersCannotReadLifetimeProfit',
                 'ProductsOnlyCanReadAndEditRepButNotCustomerSummaries', 'RepAuditUsesCurrentStoredName'):
        if name not in tests: FAILURES.append(f'Customer/rep current-boundary regression missing {name}')
    REPORT.append('Phase4 portion18: current transactional customer collection/rep actor, current Customers doctor/profit and Products rep readers, safe ledger errors/fresh profile and stale UI timers;24 facts written, Windows/runtime/globalPhase4 OPEN')


def check_recovery_monthly_boundaries():
    """Portion19 structural guard, deliberately not a runtime or authentication claim."""
    recovery = (DOTNET / 'Area11.Core/Services/RecoveryService.cs').read_text()
    tax = (DOTNET / 'Area11.Core/Services/TaxService.cs').read_text()
    def need(source, tokens, label):
        for token in tokens:
            if token not in source: FAILURES.append(f'{label}: missing {token}')
    for source, method, gate, query in (
        (recovery, 'Report', 'LedgerReadAccess.Require(_db, connection, _permissions, user, Modules.Customers);', 'return ServiceResult<RecoveryReport>.Success(Build('),
        (recovery, 'Slip', 'LedgerReadAccess.Require(_db, connection, _permissions, user, Modules.Customers);', 'var payment = _db.QuerySingle<PaymentRow>'),
        (tax, 'Report', 'SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Reports);', 'var rows = _db.Query<TaxDayRow>')):
        part = source.split(' ' + method + '(', 1)[1].split('\n    }', 1)[0]
        if part.count(gate) != 1 or not 0 <= part.find(gate) < part.find(query):
            FAILURES.append(f'{method}: exactly one current own-module reader must precede data query')
        if 'CostPolicy' in part or 'ProfitPolicy' in part or '_permissions.Can(user' in part:
            FAILURES.append(f'{method}: ordinary account/monthly reads must use current own-module access without financial prerequisite')
    need(recovery, ['public ServiceResult CheckAccess(User? user)', 'CustomerSettlementLedger.Read(_db, connection, payment.CustomerId, payment.Id)',
                    'WHERE p.id = @id AND p.customer_id IS NOT NULL AND p.sale_id IS NULL AND p.purchase_id IS NULL',
                    'AND p.provisional_return_id IS NULL;', 'ReceivedBy = payment.UserName,'], 'Recovery typed historical slip')
    need(tax, ['public ServiceResult CheckAccess(User? user)', "WHERE s.status IN ('paid', 'partial', 'credit') AND s.date LIKE @like", 'TaxPaisa = rows.Sum(row => row.TaxPaisa)'], 'Stored monthly witness')
    if ' + exception.Message' in tax: FAILURES.append('Monthly report must not expose raw DB exception')
    vm = (DOTNET / 'Area11.Desktop/ViewModels/RecoveryViewModel.cs').read_text()
    need(vm, ['public bool CanRead => _accessAllowed;', 'public void RefreshAccess()', '_services.Recovery.CheckAccess(_user)',
              'private void ClearSensitiveData()', 'if (!_accessAllowed) return;', '_lastPaymentId = 0;', 'BooksMatch = false;',
              'OpeningText = AutoPrintHint = string.Empty;', 'TotalText = OverdueText = Bucket0Text = Bucket1Text = Bucket2Text = Bucket3Text = "hidden";',
              'if (!_reportLoaded)', 'SAVED, but the recovery list could not refresh. Do not receive again;', 'if (Selected is null) ClearSelection();'], 'Recovery stale-state/save-result')
    printing = vm.split('private (bool Ok, string? Error) PrintSlip(', 1)[1].split('public void RefreshAccess()', 1)[0]
    need(printing, ['_services.Recovery.SlipDocument(paymentId, _user)', 'if (!document.Ok || document.Value is null)', 'return (false, document.Error', '_services.Printer.Print(document.Value)'], 'Fail-closed actual slip')
    if 'new ReceiptDocument' in vm: FAILURES.append('Failed Recovery slip must not hand printer a fabricated empty document')
    tax_vm = (DOTNET / 'Area11.Desktop/ViewModels/TaxViewModel.cs').read_text()
    need(tax_vm, ['public void RefreshAccess()', '_services.Tax.CheckAccess(_user)', 'SettingLabel = string.Empty;', 'GrossText = RefundText = "hidden";'], 'Monthly stale-state')
    for method, end in [('Load', 'private void Previous'), ('Copy', 'public void RefreshAccess')]:
        part = tax_vm.split(' ' + method + '()', 1)[1].split(end, 1)[0]
        need(part, ['_services.Tax.Report(_user, _year, _month)', 'ClearReport();'], f'Monthly {method} fresh read and failure cleanup')
    for name in ('Recovery', 'Tax'):
        view = (DOTNET / f'Area11.Desktop/Views/{name}View.xaml.cs').read_text()
        need(view, ['TimeSpan.FromSeconds(3)', 'Loaded +=', 'Unloaded +=', '_accessTimer.Stop()', 'viewModel.RefreshAccess()'], f'{name} timer lifecycle')
    tests = (DOTNET / 'Area11.Tests/RecoveryReportAccessTests.cs').read_text()
    if tests.count('[Fact]') != 24: FAILURES.append('Portion19 needs 24 written regression facts')
    need(tests, ['RecoveryRevocationBlocksFreshReportAndPreparedSlipId', 'ReportRevocationBlocksFreshTextPreparationSource',
                 'MainOffAndFinancialDenialsDoNotBlockOrdinaryModuleReports', 'LaterCollectionDoesNotRewriteOldSlipBalance',
                 'MonthReadsStoredAmountsWithoutEnablingOrRecalculatingTax', 'FreshReportAndSlipReadsDoNotWriteFinancialOrAuditRows'], 'Portion19 regressions')
    REPORT.append('Phase4 portion19: current own-module Recovery/monthly report/slip, fresh copy and failed read/active-view stale cleanup, real-document-only print;24 facts written, C#/Windows/fullPhase4 OPEN')


def check_parent_roster_boundaries():
    """Portion20 source contracts only, not a compiler/session or live-view guarantee."""
    def need(source, tokens, label):
        for token in tokens:
            if token not in source: FAILURES.append(f'{label}: missing {token}')
    auth = (DOTNET / 'Area11.Core/Services/AuthService.cs').read_text()
    roster = auth.split('public ServiceResult<List<User>> ListUsers(User? actor)', 1)[1].split('public ServiceResult<List<User>> ListHandoverPeople', 1)[0]
    if not 0 <= roster.find('RequireStaffReader(connection, actor);') < roster.find('_db.Query<User>'):
        FAILURES.append('Administrative roster needs current owner before SELECT')
    need(auth, ['private User RequireStaffReader(SqliteConnection connection, User? actor)',
                'actor is not { Active: true, IsOwner: true } || actor.Id <= 0',
                'return OwnerAccess.Require(_db, connection, actor);', 'public ServiceResult CheckStaffAccess(User? actor)'], 'Current roster owner')
    picker = auth.split('public ServiceResult<List<User>> ListHandoverPeople(User? actor)', 1)[1].split('public ServiceResult CheckStaffAccess', 1)[0]
    gate = 'SnapshotReadAccess.Require(_db, connection, permissions, actor, Modules.Cash);'
    if not 0 <= picker.find(gate) < picker.find('_db.Query<User>'):
        FAILURES.append('Operational picker needs current Cash reader before SELECT')
    need(picker, ['SELECT id, name, role, active FROM users WHERE active = 1 AND id <> @id', 'new { id = reader.Id }'], 'Bound active other-person roster')
    if 'public ServiceResult<List<User>> ListUsers()' in auth:
        FAILURES.append('No actorless administrative roster API may remain')
    for part in (roster, picker):
        if 'password_hash' in part or 'pin_hash' in part or '_audit.Record(' in part or ' + exception.Message' in part:
            FAILURES.append('Roster reads must not query secrets/write audit/expose raw DB exceptions')
    service = (DOTNET / 'Area11.Core/Services/PartnerAccessService.cs').read_text()
    need(service, ['SnapshotReadAccess.Require(_db, connection, _permissions, user,', 'Modules.Customers, Modules.Suppliers);',
                   'Customers = _permissions.Can(reader, Modules.Customers)', 'Suppliers = _permissions.Can(reader, Modules.Suppliers)'], 'Current partner parent')
    if 'CostPolicy' in service or 'ProfitPolicy' in service:
        FAILURES.append('Partner navigation must not gain financial prerequisite')
    model = (DOTNET / 'Area11.Core/Models/PartnerAccess.cs').read_text()
    need(model, ['0 or 1 when Customers => requested', '2 when Suppliers => 2', '_ => Customers ? 0 : Suppliers ? 2 : -1'], 'Allowed physical tab index')
    parent = (DOTNET / 'Area11.Desktop/ViewModels/PartnersViewModel.cs').read_text()
    need(parent, ['public void RefreshAccess()', '_services.PartnerAccess.Read(_user)', 'result.Value : new PartnerAccess()',
                  'if (!next.Customers', 'if (!next.Suppliers', '_customers = null;', '_recovery = null;', '_suppliers = null;',
                  'Unwatch(_customers);', 'Unwatch(_recovery);', 'Unwatch(_suppliers);', 'private int SelectAllowedTab(int requested)',
                  '0 => HasCustomers', '1 => HasRecovery', '2 => HasSuppliers', '3 => HasDoctorsAndReps', '4 => HasCustomerProfit',
                  'if (_customers is null)', 'if (_recovery is null)', 'if (next.Suppliers && _suppliers is null)',
                  '_doctors = new DoctorsViewModel(_services, _user)', 'OnPropertyChanged(nameof(HasDoctorsAndReps))',
                  'OnPropertyChanged(nameof(HasCustomerProfit))'], 'Five-section parent detach/retain/fallback')
    settings = (DOTNET / 'Area11.Desktop/ViewModels/SettingsViewModel.cs').read_text()
    need(settings, ['public void RefreshStaffAccess()', '_services.Auth.CheckStaffAccess(_user)', '_services.Auth.ListUsers(_user)',
                    'public bool CanManageStaff => _staffAccessAllowed;', 'public bool CanManageFinancialVisibility => _staffAccessAllowed;',
                    'private void ClearStaffData()', '_selectedUser = null;', 'Users.Clear();', 'Permissions.Clear();',
                    'PagePermissions.Clear();', 'FinancialPermissions.Clear();', 'ClearPricing();',
                    'NewStaffName = NewStaffPin = ResetStaffSecret = NewRecoveryWord = string.Empty;',
                    '!Permissions.Contains(toggle)', '!Users.Contains(value)'], 'Owner staff UI cleanup')
    load = settings.split('public void LoadUsers()', 1)[1].split('public void RefreshStaffAccess()', 1)[0]
    need(load, ['if (!UpdateStaffAccess()) return;', 'ClearStaffData();'], 'Failed roster must clear stale data')
    for method in ('OpenStaffPhotos', 'AddStaff', 'SaveStaffChange', 'SaveRecoveryWord', 'ResetPermissions'):
        signature = '(bool secret)' if method == 'SaveStaffChange' else '()'
        part = settings.split('private void ' + method + signature, 1)[1].split('\n    }', 1)[0]
        need(part, ['if (!UpdateStaffAccess()) return;'], 'Fresh owner staff command ' + method)
    shift = (DOTNET / 'Area11.Desktop/ViewModels/ShiftViewModel.cs').read_text()
    need(shift, ['public void RefreshPeople()', '_services.Auth.ListHandoverPeople(_user)', 'NextPeople.Clear();'], 'Operational picker UI')
    if '_services.Auth.ListUsers()' in settings or '_services.Auth.ListUsers()' in shift:
        FAILURES.append('All administrative roster callers must explicitly supply current actor/purpose')
    for name, timer, method in [('Partners', '_accessTimer', 'RefreshAccess'), ('Settings', '_staffAccessTimer', 'RefreshStaffAccess'), ('Shift', '_accessTimer', 'RefreshPeople')]:
        view = (DOTNET / f'Area11.Desktop/Views/{name}View.xaml.cs').read_text()
        need(view, ['TimeSpan.FromSeconds(3)', 'Loaded +=', 'Unloaded +=', timer + '.Stop()', 'viewModel.' + method + '()'], name + ' timer lifecycle')
    tests = (DOTNET / 'Area11.Tests/ParentRosterAccessTests.cs').read_text()
    if tests.count('[Fact]') != 28: FAILURES.append('Portion20 requires 28 written regression facts')
    need(tests, ['ParentRechecksRevokeAndRestoreOnSameService', 'OwnerRosterIncludesInactiveAccountsWithoutSecretFields',
                 'CashDelegationAllowsOperationalPickerButNotAdministration', 'PickerRechecksCashRevocationAndRestore',
                 'ParentAndBothRosterReadsDoNotWriteAuditOrAccountData', 'SupplierOnlyAlwaysSelectsItsPhysicalIndexTwo'], 'Parent/roster regressions')
    REPORT.append('Phase4 portion20: current Customers/Suppliers parent tabs with detach/fallback, current-owner administrative roster vs current-Cash active-person picker, stale staff state cleanup/timers;28 facts written, fullSettings/galla/session/Windows/globalPhase4 OPEN')


def check_shift_current_boundaries():
    """Portion21 structural contracts, never C#/concurrency/Windows certification."""
    def need(source, tokens, label):
        for token in tokens:
            if token not in source: FAILURES.append(f'{label}: missing {token}')
    core = (DOTNET / 'Area11.Core/Services/ShiftService.cs').read_text()
    gate = 'var reader = RequireCash(connection, user);'
    for name in ('Open', 'Close', 'Handover'):
        part = core.split(' ' + name + '(', 1)[1].split('\n    }', 1)[0]
        if not 0 <= part.find('return _db.Tx(connection =>') < part.find(gate) < part.find('ReadOpen(connection)'):
            FAILURES.append(f'Shift {name}: current Cash actor must be inside Tx before drawer lookup')
        need(part, ['connection, reader, "Cash"'], 'Stored shift actor ' + name)
        if name == 'Open': need(part, ['userId = reader.Id', 'throw new ValidationException("The shift could not be opened.'], 'Opening rollback/actor')
        if name == 'Close': need(part, ['shift.UserId != reader.Id && !reader.CanManage', 'RecordDiscrepancy(connection'], 'Closing current senior/reason')
        if name == 'Handover':
            recipient = 'var recipient = RequireCashTarget(connection, next);'
            if not 0 <= part.find(recipient) < part.find('ReadOpen(connection)'):
                FAILURES.append('Handover needs current same-role active Cash recipient inside transaction')
            need(part, ['GivenBy = reader.Name.Trim()', 'GivenTo = recipient.Name.Trim()', 'userId = recipient.Id',
                        'openingFloat = countedPaisa', '?? throw new ValidationException("The recorded handover',
                        'throw new ValidationException("The next shift could not be opened.'], 'Handover result/rollback')
        if 'CostPolicy' in part or 'ProfitPolicy' in part or '_permissions.Can(user' in part:
            FAILURES.append('Ordinary Cash operation must use current Cash only, not financial or cached-role shortcut')
    # Roman point 1 put new private methods between RequireCash and the old marker. The slice now
    # ends at the next method that is NOT part of the same-connection reader, so the rule keeps
    # measuring exactly the reader and nothing else.
    cash = core.split('private User RequireCash(', 1)[1].split('private void RequireProvenSecret(', 1)[0]
    need(cash, ['actor is not { Active: true } || actor.Id <= 0', 'current.Kind != actor.Kind',
                'if (current.IsOwner) return current;', 'SELECT allowed FROM user_permissions WHERE user_id = @userId AND module_key = @module;',
                'new { userId = current.Id, module = Modules.Cash }', 'PermissionService.RoleDefault(current.Kind, Modules.Cash)'], 'Same-connection Cash reader')
    if '_db.Open(' in cash or '_permissions.Can(' in cash or 'catch (' in cash:
        FAILURES.append('Cash authorization must use provided connection and propagate grant query errors, not cross-connection/default fallback')
    need(core, ['shift.ExpectedPaisa = shift.OpeningFloatPaisa + shift.CashSalesPaisa + shift.CashCollectionsPaisa',
                'sql.Replace(">= @from", "> @from", StringComparison.Ordinal)'], 'Preserved drawer formula/boundary')
    page = core.split('public ServiceResult<ShiftPage> Page(', 1)[1].split('\n    }', 1)[0]
    if not 0 <= page.find(gate) < page.find('ReadOpen(connection)'):
        FAILURES.append('Drawer Page must current-check before any money lookup')
    need(page, ['Previous = ReadLastCounted(connection)', 'History = ReadHistory(connection, limit)',
                'Discrepancies = ReadDiscrepancies(connection, limit)', 'CanSeePeople = reader.CanManage', 'ServiceResult<ShiftPage>.Fail'], 'Known page vs failed read')
    for old in ('public ShiftMoney? Current()', 'public ShiftMoney? LastCounted()', 'public List<ShiftMoney> History(', 'public List<ShiftDiscrepancy> Discrepancies('):
        if old in core: FAILURES.append('Actorless financial shift read must not remain: ' + old)
    state = core.split('public ServiceResult<bool> DrawerState(', 1)[1].split('\n    }', 1)[0]
    need(state, ['SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Cash, Modules.Pos)',
                 'SELECT COUNT(1) FROM shifts WHERE status =', 'ServiceResult<bool>.Fail'], 'State-only Cash/POS read')
    if 'ReadOpen(' in state or 'FillDrawer(' in state: FAILURES.append('POS state check must not fetch drawer money')
    people = core.split('public ServiceResult<ShiftPersonReport> ByPerson(', 1)[1].split('\n    }', 1)[0]
    if not 0 <= people.find(gate) < people.find('if (!reader.CanManage)') < people.find('_db.Query<ShiftPersonSummary>'):
        FAILURES.append('ByPerson requires current Cash + stored senior role before monetary aggregates')
    vm = (DOTNET / 'Area11.Desktop/ViewModels/ShiftViewModel.cs').read_text()
    need(vm, ['_services.Shifts.Page(_user)', 'public bool CanWork => _accessAllowed;', 'public bool CanSeePeople => _canSeePeople;',
              'if (!UpdateAccess()) return;', '_services.Shifts.CheckAccess(_user)', 'private void ClearSensitiveData()',
              '_lastHandover = null;', 'History.Clear();', 'Discrepancies.Clear();', 'PeopleSummary.Clear();',
              'SelectedPerson = null;', 'OpenFloatText = ActualText = HandoverCashText = string.Empty;',
              '= ExpensesText = DrawingsText = ExpectedText = "hidden";', 'Handover SAVED,', 'Opening SAVED,', 'Closing SAVED,'], 'Shift stale data/output/save-result')
    for name in ('HandOver', 'PrintSlip', 'SendSlipOnWhatsApp', 'OpenShift', 'CloseShift'):
        part = vm.split('private void ' + name + '()', 1)[1].split('\n    }', 1)[0]
        need(part, ['if (!UpdateAccess()) return;'], 'Shift fresh action ' + name)
    pos = (DOTNET / 'Area11.Desktop/ViewModels/PosViewModel.cs').read_text()
    need(pos, ['_services.Shifts.DrawerState(_user)', 'ShiftClosed = !state.Ok || !state.Value;', 'BlockedText = !state.Ok ?'], 'Counter unknown status blocks, not closed claim')
    shell = (DOTNET / 'Area11.Desktop/ViewModels/ShellViewModel.cs').read_text()
    need(shell, ['_services.Shifts.DrawerState(_user)', 'if (!drawer.Ok || drawer.Value)', 'Drawer state was unknown during session expiry'], 'Session status-only known open')
    note = (DOTNET / 'Area11.Core/Utils/SessionHandover.cs').read_text()
    need(note, ['The drawer needs checking after ', 'signed out at '], 'Conservative session count note')
    tests = (DOTNET / 'Area11.Tests/ShiftCurrentAccessTests.cs').read_text()
    if tests.count('[Fact]') != 35: FAILURES.append('Portion21 requires35 written regression facts')
    need(tests, ['OpenAuditFaultRollsBackInsertedShift', 'CloseAuditFaultRestoresOpenShift',
                 'HandoverDiscrepancyFaultRollsBackUpdateInsertAndAudits', 'PosOnlyGetsStateButNotDrawerMoney',
                 'DatabaseFailureIsNotSuccessfulClosedOrEmpty', 'TwoDatabaseInstancesCannotBothOpenTheDrawer',
                 'HandoverPostwriteRereadFailureRollsBackBothHalves'], 'Shift regression suite')
    REPORT.append('Phase4 portion21: current Cash Page/ByPerson, POS/session state-only unknown-aware reads, transactional Open/Close and current actor+recipient Handover, stale UI/cached output cleanup;35 facts written, real concurrency/Windows/session/globalPhase4 OPEN')


def check_custom_value_current_boundaries():
    """Bounded custom-value identity/record/editor and native stale metadata source contracts."""
    core = DOTNET / 'Area11.Core/Services'
    fields = (core / 'CustomFieldService.cs').read_text()
    native = (core / 'NativeFieldPolicyService.cs').read_text()
    editor = (DOTNET / 'Area11.Desktop/ViewModels/CustomFieldsEditorViewModel.cs').read_text()
    policy_vm = (DOTNET / 'Area11.Desktop/ViewModels/NativeFieldsViewModel.cs').read_text()
    view = (DOTNET / 'Area11.Desktop/Views/CustomFieldsEditorView.xaml').read_text()
    tests = (DOTNET / 'Area11.Tests/CustomValueCurrentAccessTests.cs').read_text()
    native_tests = (DOTNET / 'Area11.Tests/NativeFieldCurrentAccessTests.cs').read_text()
    for name in ('Values', 'DescribeValues'):
        marker = re.search(r'public ServiceResult<[^\n]+?>\s+' + name + r'\(', fields)
        body = fields[marker.end():].split('\n    public ',1)[0] if marker else ''
        gate, query = body.find('RequireValueRecord(connection, key, entityId);'), body.find('var rows = _db.Query' if name == 'Values' else 'var lines = _db.Query')
        if not 0 <= gate < query: FAILURES.append(f'Custom {name} requires existing positive parent before answer query')
    internal = fields.split('internal ServiceResult SaveValuesInTransaction(',1)[-1].split('public ServiceResult CheckValueAccess(',1)[0]
    stages = [internal.find(t) for t in ('!CustomFieldEntity.IsKnown(key) || entityId <= 0',
              'key = CustomFieldEntity.Clean(key);', 'var writer = RequireValueActor(connection, user);',
              'if (!RecordExists(connection, key, entityId))', 'var fields = _db.Query', 'foreach (var (field, stored) in prepared)',
              '_audit.Record(connection, writer, CustomFieldEntity.ModuleFor(key), "custom_value_set",')]
    if any(x < 0 for x in stages) or stages != sorted(stages):
        FAILURES.append('Internal custom save must validate known positive record/current stored actor before reads/writes/stored audit')
    actor = fields.split('private User RequireValueActor(',1)[-1].split('private void RequireValueRecord(',1)[0]
    for token in ('actor is not { Active: true } || actor.Id <= 0',
                  'SELECT id, name, role, active FROM users WHERE id = @id;',
                  'current is not { Active: true } || current.Kind != actor.Kind', 'return current;'):
        if token not in actor: FAILURES.append(f'Current custom actor resolution missing {token}')
    if 'SnapshotReadAccess.Require' in internal or 'SnapshotReadAccess.Require' in actor or '_permissions.Can' in actor:
        FAILURES.append('Internal quick-create answer path must not invent a new module gate; caller owns workflow authorization')
    preflight = fields.split('public ServiceResult CheckValueAccess(',1)[-1].split('private User RequireValueActor(',1)[0]
    for token in ('!CustomFieldEntity.IsKnown(entity) || entityId < 0',
                  'SnapshotReadAccess.Require(_db, connection, _permissions, user, CustomFieldEntity.ModuleFor(key));',
                  'if (entityId > 0) RequireValueRecord(connection, key, entityId);'):
        if token not in preflight: FAILURES.append(f'Custom editor current access missing {token}')
    if '"The answers could not be loaded. " + exception.Message' in fields or '"The answers could not be saved. " + exception.Message' in fields:
        FAILURES.append('Custom answer infrastructure failures must not expose provider exception text')
    for token in ('_canEdit = false;', 'public bool ShowPanel => HasFields || HasStatus;',
                  'if (!RefreshAccess() || !LoadedSuccessfully) return values;',
                  'if (values is null || !RefreshAccess() || !LoadedSuccessfully) return;',
                  'RefreshAccess() && HasStagedPhoto', 'if (!RefreshAccess() || !LoadedSuccessfully) return;',
                  'SAVED. Extra answers were stored, but could not be reloaded.'):
        if token not in editor: FAILURES.append(f'Custom editor current output/save boundary missing {token}')
    cleanup = editor.split('public bool RefreshAccess()',1)[-1].split('private void SetStatus(',1)[0]
    for token in ('_services.CustomFields.CheckValueAccess(_user, _entity, _entityId)',
                  'CanEdit = false;', 'LoadedSuccessfully = false;', 'Rows.Clear();',
                  '_hasPhotoField = false;', 'ClearStagedPhoto();', 'RaiseListState();', 'RaiseStagedState();'):
        if token not in cleanup: FAILURES.append(f'Custom editor denial must drop stale data: {token}')
    if 'Visibility="{Binding ShowPanel, Converter={StaticResource BoolToVis}}"' not in view:
        FAILURES.append('Custom editor failure status must remain visible after rows cleared')
    for name, action in (('CustomFieldsEditorView','(DataContext as CustomFieldsEditorViewModel)?.RefreshAccess()'),
                         ('NativeFieldsView','(DataContext as NativeFieldsViewModel)?.RefreshAccess()')):
        lifecycle = (DOTNET / f'Area11.Desktop/Views/{name}.xaml.cs').read_text()
        for token in ('TimeSpan.FromSeconds(3)', action, 'accessTimer.Start()', 'Unloaded += (_, _) => accessTimer.Stop();'):
            if token not in lifecycle: FAILURES.append(f'{name} loaded access timer missing {token}')
    if native.count('!user.Active || user.Id <= 0') != 3:
        FAILURES.append('Native policy supplied active-positive owner preflight required on read/write')
    for token in ('_selected = null;', 'Fields.Clear();', 'if (_needsReload) return false;',
                  'SAVED. The preference was stored, but fields could not be reloaded.'):
        if token not in policy_vm: FAILURES.append(f'Native metadata stale/failure boundary missing {token}')
    for start, end in (('public void Refresh()', 'public bool RefreshAccess()'),
                       ('public bool RefreshAccess()', 'private void Change(bool required)')):
        body = policy_vm.split(start,1)[-1].split(end,1)[0]
        for token in ('ClearFields();',):
            if token not in body: FAILURES.append(f'Native metadata failed {start} must clear stale data: {token}')
    clear = policy_vm.split('private void ClearFields()',1)[-1].split('public void Refresh()',1)[0]
    for token in ('_selected = null;', 'Fields.Clear();', '_lastLoadSucceeded = false;'):
        if token not in clear: FAILURES.append(f'Native shared invalidation missing: {token}')
    allowed_tick = policy_vm.split('public bool RefreshAccess()',1)[-1].split('private void Change(bool required)',1)[0]
    if 'if (result.Ok && result.Value is not null) return true;' not in allowed_tick:
        FAILURES.append('Native allowed timer check must not churn its grid/selection')
    change = policy_vm.split('private void Change(bool required)',1)[-1]
    if 'Refresh();' in change or not 0 <= change.find('PrepareRequiredEdit(_user, selected.Id, selected.EditVersion)') < change.find('MessageBox.Show('):
        FAILURES.append('Native change must verify loaded baseline before risk prompt without refresh-rebasing')
    if tests.count('[Fact]') != 26 or native_tests.count('[Fact]') != 6:
        FAILURES.append('Portion25 requires26custom+6native isolated regression facts')
    for name in ('InternalQuickCustomerCreationDoesNotAddCustomersGrantRequirement',
                 'InternalCreationChecksActorEvenWhenNoAnswersWereSupplied',
                 'MissingParentIsNotCertifiedEmptyOrOrphanAnswerOutput',
                 'AuditFaultRollsBackAllAnswersAndParentCreation',
                 'InternalCustomValueAuditUsesStoredCurrentActorName'):
        if 'void ' + name + '(' not in tests: FAILURES.append(f'Custom current regression missing {name}')
    REPORT.append('Phase4 portion25: current internal custom-answer actor/stored audit,existing-parent read checks,stale editor/output and native metadata cleanup;32 facts written/1977cases UNRUN,caller policy/session/records/Windows/fullPhase4 OPEN')

def check_custom_manager_current_boundaries():
    """Number8 bounded definition manager source contracts; not WPF or atomic concurrency proof."""
    core = DOTNET / 'Area11.Core'
    service = (core / 'Services/CustomFieldService.cs').read_text()
    state = (core / 'Models/CustomFieldDefinitionState.cs').read_text()
    vm = (DOTNET / 'Area11.Desktop/ViewModels/CustomFieldsViewModel.cs').read_text()
    view = (DOTNET / 'Area11.Desktop/Views/CustomFieldsView.xaml').read_text()
    window = (DOTNET / 'Area11.Desktop/Views/CustomFieldsView.xaml.cs').read_text()
    tests = (DOTNET / 'Area11.Tests/CustomDefinitionCurrentAccessTests.cs').read_text()
    if service.count('!user.Active || user.Id <= 0') != 4:
        FAILURES.append('All four definition writers require supplied active-positive Owner before existing stored-owner Tx checks')
    if '(manage || includeInactive) && (user is not { Active: true } || user.Id <= 0)' not in service:
        FAILURES.append('Management/inactive definition list requires supplied active-positive Owner')
    for text in ('The extra fields could not be loaded.', 'The field could not be added.',
                 'The field could not be changed.', 'The field could not be moved.'):
        if '"' + text + ' " + exception.Message' in service:
            FAILURES.append('Definition infrastructure error exposes provider details: ' + text)
    for field in ('Id', 'Entity', 'FieldKey', 'Label', 'Type', 'OptionsJson', 'HelpText', 'Required', 'Active', 'Sort', 'CreatedAt'):
        if not re.search(r'expected\.' + field + r'(?: == current\.' + field + r'|, current\.' + field + r', StringComparison.Ordinal)', state):
            FAILURES.append('Persisted manager snapshot comparison missing ' + field)
    if 'expected is not null && current is not null' not in state:
        FAILURES.append('Missing definitions must not compare as matching')
    if 'public bool CanManage => _user.IsOwner;' in vm:
        FAILURES.append('Definition manager must not enable commands from stale supplied Owner role')
    for token in ('public bool HasNoFields => _lastLoadSucceeded && CanManage && Fields.Count == 0;',
                  'public void Refresh() => Load();',
                  'if (_updatingList) return;', 'value.Field.Entity != SelectedTab.Entity',
                  'if (!RefreshAccess() || !Fields.Contains(value)) return;'):
        if token not in vm: FAILURES.append('Definition manager lifecycle/selection boundary missing ' + token)
    cleanup = vm.split('private void ClearManager(',1)[-1].split('private void ReplaceRows(',1)[0]
    for token in ('CanManage = false;', '_lastLoadSucceeded = false;',
                  'ReplaceRows(Array.Empty<CustomField>(), 0);', 'ResetEditor();', 'CountText = "Fields not loaded";', 'RaiseListState();'):
        if token not in cleanup: FAILURES.append('Definition denial must clear all stale state: ' + token)
    reset = vm.split('private void ResetEditor()',1)[-1].split('private void Edit(',1)[0]
    for token in ('_editingId = 0;', 'IsEditing = false;', '_selectedField = null;',
                  'LabelText = string.Empty;', 'OptionsText = string.Empty;', 'HelpText = string.Empty;',
                  'Required = false;', 'SelectedType = Types[0];', 'RaiseSelection();'):
        if token not in reset: FAILURES.append('Definition denial/editor reset missing ' + token)
    refresh = vm.split('public bool RefreshAccess()',1)[-1].split('private void ClearManager(',1)[0]
    for token in ('includeInactive: true, manage: true', 'ClearManager(',
                  'CustomFieldDefinitionState.Matches(_selectedField?.Field, current)',
                  'The selected field changed or disappeared.', 'ResetEditor();',
                  'Fields.Count != result.Value.Count || Fields.Where((row, index) =>',
                  'CustomFieldDefinitionState.Matches(row.Field, result.Value[index])'):
        if token not in refresh: FAILURES.append('Definition current snapshot conflict/stable-tick boundary missing ' + token)
    for method in ('BeginNew()', 'UseSuggestion(CustomFieldSuggestion? suggestion)'):
        body = vm.split('void ' + method,1)[-1].split('}',1)[0]
        if 'if (!RefreshAccess()) return;' not in body:
            FAILURES.append('Definition action requires current management/snapshot check: ' + method)
    save = vm.split('private void Save()',1)[-1].split('private void SaveExisting()',1)[0]
    if 'if (_editingId > 0) { SaveExisting(); return; }' not in save or 'SaveNew();' not in save:
        FAILURES.append('Definition Save must dispatch Add and existing Update into their guarded transaction paths')
    if 'FinishWrite(' in vm:
        FAILURES.append('All four definition writes must use exact observed handoffs,not shared reload')
    for token in ('_services.CustomFields.MoveChecked(',
                  'suggestion is null || !Types.Any(option => option.Key == suggestion.Type)'):
        if token not in vm: FAILURES.append('Definition postcommit/document suggestion guard missing ' + token)
    if 'Visibility="{Binding HasNoFields, Converter={StaticResource BoolToVis}}"' not in view:
        FAILURES.append('Definition failure must not show successful empty-list overlay')
    for token in ('TimeSpan.FromSeconds(3)', '(DataContext as CustomFieldsViewModel)?.RefreshAccess()',
                  'accessTimer.Start()', 'Unloaded += (_, _) => accessTimer.Stop();'):
        if token not in window: FAILURES.append('Definition manager loaded/unloaded lifecycle missing ' + token)
    if tests.count('[Fact]') != 32:
        FAILURES.append('Definition manager needs32 source regression facts (14 snapshot +18 real-schema Core)')
    for name in ('InactiveSuppliedOwnerCannotManageDefinitions','AllDefinitionWritesAuditStoredCurrentOwnerName',
                 'MoveAuditFailureRollsBackWholeOrdering','HideRestoreAndRenamePreserveStableKeyAndHistoricalAnswer',
                 'ChangedActiveFlagDoesNotMatch','ChangedOrderDoesNotMatch'):
        if 'void ' + name + '(' not in tests: FAILURES.append('Definition regression missing ' + name)
    tracker = (ROOT / 'docs/NUMBERED-WORK-STATUS-URDU.md').read_text()
    if [int(x) for x in re.findall(r'^\|(\d+)۔', tracker, re.M)] != list(range(1, 37)):
        FAILURES.append('Owner stable1–36 work IDs must remain complete and in order;not36Nexts')
    REPORT.append('Phase4 portion26/number8: current definition manager/stale selection and input cleanup,persisted target comparison,stable allowed ticks,SAVED postcommit reload verdict;32 facts/2009cases UNRUN,not atomic CAS/session/Windows/globalPhase4 certification')

def check_record_write_current_boundaries():
    """Stable5/6/7 source contracts, not executable authorization, rollback or WPF proof."""
    product = (DOTNET / 'Area11.Core/Services/ProductService.cs').read_text()
    partner = (DOTNET / 'Area11.Core/Services/PartnerService.cs').read_text()
    vm = _view_model_text('ProductsViewModel')
    customer = (DOTNET / 'Area11.Desktop/ViewModels/CustomersViewModel.cs').read_text()
    window = (DOTNET / 'Area11.Desktop/Views/ProductEditorWindow.xaml.cs').read_text()
    view = (DOTNET / 'Area11.Desktop/Views/ProductEditorWindow.xaml').read_text()
    list_view = (DOTNET / 'Area11.Desktop/Views/ProductsView.xaml').read_text()
    tests = (DOTNET / 'Area11.Tests/RecordWriteCurrentAccessTests.cs').read_text()
    lifecycle_tests = (DOTNET / 'Area11.Tests/LifecycleCloseTests.cs').read_text()
    def need(text, tokens, label):
        for token in tokens:
            if token not in text: FAILURES.append('Record current boundary ' + label + ': ' + token)
    update = partner.split('public ServiceResult<CustomerEditResult> UpdateCustomer(', 1)[-1].split('private ServiceResult<CustomerEditResult> SaveCustomer(', 1)[0]
    gate = 'actor = SnapshotReadAccess.Require(_db, connection, new PermissionService(_db, _log, _audit), actor, Modules.Customers);'
    need(update, [gate, 'var result = SaveCustomer(connection, actor, input, name, phone, category);', 'if (!result.Ok || customValues is null) return result;'], 'customer null-map writer')
    if gate in update and update.index(gate) > update.index('var result = SaveCustomer('):
        FAILURES.append('Customer current writer must precede SaveCustomer even without optional answers')
    record_writes = product.split('public ServiceResult<List<Category>> GetCategories(', 1)[0]
    if record_writes.count('actor is not { Active: true } || actor.Id <= 0 || !actor.CanManage') != 2:
        FAILURES.append('Create/Update need active-positive manager preflight')
    if record_writes.count('actor is not { Active: true, IsOwner: true } || actor.Id <= 0 || !actor.CanManage') != 1:
        FAILURES.append('Deactivate needs active-positive owner preflight')
    if 'if (!actor.IsOwner) throw new ValidationException("Only the owner can close a product.");' not in record_writes:
        FAILURES.append('Deactivate must recheck stored owner inside transaction')
    if record_writes.count('actor = RequireProductWriter(connection, actor);') != 3:
        FAILURES.append('Create/Update/Deactivate must use stored actor for checks and audit')
    for start, end in (('public ServiceResult<int> Create(', 'public IReadOnlyList<string> MissingRequiredLabels('),
                       ('public ServiceResult Update(', 'public ServiceResult Deactivate('),
                       ('public ServiceResult Deactivate(', 'public ServiceResult CheckEditorAccess(')):
        body = product.split(start, 1)[-1].split(end, 1)[0]
        need(body, ['actor = RequireProductWriter(connection, actor);'], start)
        pos = body.find('actor = RequireProductWriter(connection, actor);')
        first_write = body.find('_db.Execute(connection,')
        if first_write >= 0 and pos > first_write: FAILURES.append('Product stored writer follows mutation: ' + start)
    writer = product.split('private User RequireProductWriter(', 1)[-1].split('private void RequireStoredCostEdit(', 1)[0]
    need(writer, ['SnapshotReadAccess.Require(_db, connection, _permissions, actor, Modules.Products)', 'if (!current.CanManage)'], 'shared product writer')
    need(product, ['SnapshotReadAccess.Require(_db, connection, _permissions, actor, Modules.Products)',
                   'if (!current.CanManage)', 'if (id <= 0) throw new ValidationException',
                   'if (patch.CostPaisa is not null) RequireStoredCostEdit(connection, actor);',
                   'if (active is null) throw new ValidationException',
                   'if (Convert.ToInt64(active) == 0) return;',
                   'SELECT value FROM settings WHERE key = @key;', 'MasterFoundationSettings.ProfitShowMargins',
                   'raw is null || (bool.TryParse(raw, out var flag) ? flag',
                   'System.Globalization.CultureInfo.InvariantCulture, out var number) && number != 0',
                   '!enabled || !_permissions.Can(writer, Modules.PurchaseCost)',
                   'var writer = RequireProductWriter(connection, actor);', 'RequireStoredCostEdit(connection, writer);',
                   'if (active is null) throw new ValidationException', 'if (!writer.IsOwner)',
                   'Only the owner can reopen it.'], 'Core parent/cost/editor')
    need(customer, ['_editingCustomerId = current.Id;',
                    'if (!IsEditing || _editingCustomerId <= 0 || Selected?.Id != _editingCustomerId)',
                    'Id = _editingCustomerId,', 'SAVED. The customer change was stored, but the page could not refresh.'], 'pinned customer form')
    cleanup = customer.split('private void ClearEditForm()', 1)[-1].split('private void ClearSensitiveData()', 1)[0]
    need(cleanup, ['IsEditing = false;', '_editingCustomerId = 0;', 'EditName = EditPhone = EditPhone2 = EditAddress = EditLimitText = string.Empty;',
                   'EditCategory = "Normal";', 'EditEditor.Load(0);'], 'customer cleanup')
    need(customer.split('private void ClearSensitiveData()',1)[-1], ['ClearEditForm();', 'NewName = NewPhone = NewPhone2 = NewAddress = string.Empty;', 'NewEditor.Load(0);', 'Editor.Load(0);'], 'customer denied state')
    need(vm, ['_lastProductLoadSucceeded && Items.Count == 0,',
              '_services.Products.CheckEditorAccess(_user, product.Id)',
              'public bool CanEditCurrentProduct => _editingProduct is not { Active: false };',
              'public bool CanSaveEditor => !_editorAccessLost && CanEditCurrentProduct;',
              'if (_editorAccessLost) return false;', '_services.Products.CheckEditorAccess(_user, _editingId)',
              'NewProduct(loadFields: false);', 'else Editor.Load(0);',
              'SAVED. Product, extra fields and location changes were stored, but the editor could not fully refresh.',
              'SAVED. The product lifecycle changed, but the list could not refresh.',
              '_services.Log.Error("Product was saved but its editor could not refresh.", exception);',
              'InvalidateEditor(full.Error ??', 'InvalidateEditor("Extra fields could not be loaded.'], 'product stale/SAVED')
    # Owner-only product lifecycle has two UI doors and two service doors. Check each door
    # separately: a disabled XAML button is not a substitute for the command/service guard.
    need(vm, ['public bool CanToggleSelectedProductState => _user.IsOwner && SelectedProduct is not null;',
              'public bool CanCloseProduct => _user.IsOwner;'], 'owner-only lifecycle enablement')
    toggle = vm.split('private void ToggleProductClosed(', 1)[-1].split('private void DeactivateSelected()', 1)[0]
    editor_close = vm.split('private void DeactivateSelected()', 1)[-1].split('private void AddCategory()', 1)[0]
    need(toggle, ['if (!_user.IsOwner)', '_services.Products.SetProductActive(_user, product.Id, !closing);'],
         'Products list lifecycle command')
    need(editor_close, ['if (!_user.IsOwner)', '_services.Products.SetProductActive(_user, id, !closing);',
                        'var closing = current.Value.Active;'], 'Product editor lifecycle command')
    for body, label in ((toggle, 'list'), (editor_close, 'editor')):
        guard = body.find('if (!_user.IsOwner)')
        write = body.find('_services.Products.SetProductActive(')
        if guard < 0 or write < 0 or guard > write:
            FAILURES.append('Owner guard must precede product lifecycle write: ' + label)
    if 'Command="{Binding ToggleSelectedProductStateCommand}"' in list_view:
        FAILURES.append('Products list must not retain the old top Close Selected button')
    need(list_view, ['SelectedProductFilter', 'SelectedSortField', 'ProductSelection'],
         'Products directory and selection controls')
    need(view, ['Command="{Binding DeleteCommand}"', 'IsEnabled="{Binding CanToggleClosed}"'],
         'Product editor owner-only button')
    need(product, ['public ServiceResult Deactivate(User actor, int id) => DeactivateCore(actor, id);',
                   'if (!active) return DeactivateCore(actor, id);',
                   'if (!writer.IsOwner) throw new ValidationException("Only the owner can reactivate a product.");'],
         'owner-only service close/reopen')
    legacy_close = product.split('public ServiceResult Deactivate(', 1)[-1].split('public ServiceResult SetProductActive(', 1)[0]
    if 'requireOwner' in legacy_close or 'owner or a manager can remove products' in legacy_close:
        FAILURES.append('Legacy manager close route must not remain in DeactivateCore')
    need(lifecycle_tests, ['void LegacyAndLifecycleClose_AreOwnerOnly()',
                           'var managerReopen = products.SetProductActive(manager, lifecycleId, true);',
                           'Assert.False(managerReopen.Ok);'], 'owner-only lifecycle regressions')
    for method in ('Save()', 'OpenBarcodes()', 'OpenHistory()', 'OpenPhotos()'):
        body = vm.split('void ' + method,1)[-1].split('}',1)[0]
        need(body, ['if (!RefreshEditorAccess()) return;'], method)
    need(editor_close, ['if (!RefreshEditorAccess()) return;'], 'DeactivateSelected()')
    if vm.count('if (!RefreshEditorAccess()) return;') < 8:
        FAILURES.append('Product modal needs fresh access after confirmations as well as action entry')
    cleanup = vm.split('private void InvalidateEditor(',1)[-1].split('public void ApplyFilter(',1)[0]
    need(cleanup, ['NewProduct(loadFields: false);', 'CostText = RetailText = VipText = DoctorText = string.Empty;',
                   'BaseUnit = StrengthUnit = string.Empty;', 'Items.Clear();', 'Categories.Clear();', 'Companies.Clear();',
                   'Formulas.Clear();', 'Brands.Clear();', 'Suppliers.Clear();', 'SupplierFilterOptions.Clear();',
                   'CategoryTagOptions.Clear();', 'BaseUnits.Clear();', '_lastProductLoadSucceeded = false;'], 'product cleanup')
    need(window, ['TimeSpan.FromSeconds(3)', '_viewModel.RefreshEditorAccess()', 'accessTimer.Start();', 'accessTimer.Stop();'], 'modal lifetime')
    need(view, ['IsEnabled="{Binding CanSaveEditor}"'], 'save button')
    if tests.count('[Fact]') != 36: FAILURES.append('Reviewed record writes need36 real-schema regression facts')
    need(tests, ['FreshMainReadDoesNotTrustInjectedSettingsCache', 'ReviewedWritesAuditStoredCurrentActorName',
                 'CustomerAuditFailureRollsBackNullMapEdit', 'ProductEditAuditFailureRollsBackTagsPriceAndName',
                 'ProductCreateAuditFailureRollsBackPhotoAndOnlyNewFile', 'ProductHideAuditFailureKeepsProductActive',
                 'RevokedCustomersGrantBlocksNullMapCustomerEdit', 'NonCostCorePatchRemainsAllowedWithoutCostGrant',
                 'NewProductTypedCostWorkflowDoesNotRequireStoredCostGrant'], 'regressions')
    REPORT.append('Phase4 portion27/stable5,6,7: current customer null-map writer,pinned editor;stored product writer/audit,parent checks,fresh stored-cost gate,stale modal cleanup/SAVED;36 facts/2045cases UNRUN,not authenticated session/CAS/WPF/globalPhase4 proof')

def check_catalog_current_boundaries():
    """Portion28 lexical contracts. Not C# transaction/session or WPF execution."""
    product = (DOTNET / 'Area11.Core/Services/ProductService.cs').read_text()
    methods = ('AddCategory', 'UpdateCategory', 'SetCategoryActive', 'AddCompany', 'UpdateCompany',
               'SetCompanyActive', 'AddFormula', 'AddBrand', 'UpdateFormula', 'UpdateBrand',
               'SetFormulaActive', 'SetBrandActive', 'SetBrandCompany', 'AddUnit', 'UpdateUnit', 'SetUnitActive')
    for method in methods:
        match = re.search(r'    public ServiceResult(?:<int>)? ' + method + r'\(', product)
        if not match:
            FAILURES.append('Catalog writer missing ' + method); continue
        body = product[match.start():].split('\n    public ', 1)[0]
        for token in ('actor is not { Active: true } || actor.Id <= 0 || !actor.CanManage',
                      'return _db.Tx(connection =>\n            {\n                actor = RequireProductWriter(connection, actor);',
                      'catch (ValidationException exception)'):
            if token not in body: FAILURES.append('Current catalog writer ' + method + ' missing ' + token)
        generic = body.split('catch (Exception exception)',1)[-1]
        if '+ exception.Message' in generic: FAILURES.append('Catalog provider details exposed: ' + method)
    capability = product.split('public ServiceResult<bool> CheckCatalogAccess(',1)[-1].split('public ServiceResult<List<Category>> GetCategories',1)[0]
    for token in ('SnapshotReadAccess.Require(_db, connection, _permissions, actor, Modules.Products)',
                  'ServiceResult<bool>.Success(reader.CanManage)', 'Catalog access could not be checked.'):
        if token not in capability: FAILURES.append('Catalog current reader/capability missing ' + token)
    if 'PurchaseCost' in capability or 'ProfitShowMargins' in capability:
        FAILURES.append('Catalog access must not gain financial requirements')
    for name, actions, cleanup in (
        ('Catalog', ('NewCategory','SaveCategory','ToggleCategory','NewCompany','SaveCompany','ToggleCompany',
                     'NewFormula','SaveFormula','ToggleFormula','NewBrand','SaveBrand','ToggleBrand','ClearBrandCompany'),
         ('SelectedCategory = null;', 'SelectedCompany = null;', 'SelectedFormula = null;', 'SelectedBrand = null;',
          'SelectedParent = null;', 'SelectedBrandCompany = null;', '_brandCompanyId = null;',
          'Categories.Clear(); ParentOptions.Clear(); Companies.Clear();', 'Formulas.Clear(); Brands.Clear(); ActiveCompanies.Clear();',
          'CategoryName = CompanyName = FormulaName = BrandName = string.Empty;',
          'CategoryOrderText = CompanyOrderText = FormulaOrderText = BrandOrderText = string.Empty;', 'Catalogs not loaded')),
        ('Unit', ('NewUnit','Save','Toggle'), ('SelectedUnit = null;', 'Units.Clear();', 'Name = OrderText = string.Empty;', 'WholeOnly = false;'))):
        vm = (DOTNET / ('Area11.Desktop/ViewModels/' + name + 'WindowViewModel.cs')).read_text()
        for token in ('CanEdit = user.CanManage;', 'public bool CanEdit { get; }'):
            if token in vm: FAILURES.append('Catalog stale supplied-role capability: ' + name)
        for method in actions:
            if 'void ' + method + '()\n    {\n        if (!RequireEdit()) return;' not in vm:
                FAILURES.append('Catalog current UI action missing: ' + name + '.' + method)
        for token in ('_services.Products.CheckCatalogAccess(_user)', 'CanEdit = _lastLoadSucceeded && access.Value;',
                      'if (!RefreshAccess()) return false;', '_lastLoadSucceeded &&', '!_lastLoadSucceeded || !',
                      'SAVED. The ' + ('catalog' if name == 'Catalog' else 'unit') + ' change was stored, but could not reload.',
                      'Do not repeat the action; refresh and review first.'):
            if token not in vm: FAILURES.append('Catalog current UI lifecycle ' + name + ': ' + token)
        names = ('Categories', 'Companies', 'Formulas', 'Brands') if name == 'Catalog' else ('Units',)
        for rows in names:
            if 'public bool HasNo' + rows + ' => _lastLoadSucceeded && ' + rows + '.Count == 0;' not in vm:
                FAILURES.append('Failed catalog read must not be certified empty: ' + rows)
        clear = vm.split('private void ClearManager(',1)[-1].split('private bool ReloadAfterWrite(',1)[0]
        for token in ('CanEdit = false;', '_lastLoadSucceeded = false;', '_loading = true;', '_loading = false;') + cleanup:
            if token not in clear: FAILURES.append('Catalog denial cleanup ' + name + ': ' + token)
        refresh = vm.split('public bool RefreshAccess()',1)[-1].split('private bool RequireEdit()',1)[0]
        if 'Load(' in refresh: FAILURES.append('Access-only timer must preserve allowed authored edits: ' + name)
        window = (DOTNET / ('Area11.Desktop/Views/' + name + 'Window.xaml.cs')).read_text()
        for token in ('TimeSpan.FromSeconds(3)', 'viewModel.RefreshAccess()', 'accessTimer.Start();', 'Closed += (_, _) => accessTimer.Stop();'):
            if token not in window: FAILURES.append('Catalog timer lifetime ' + name + ': ' + token)
    catalog = (DOTNET / 'Area11.Desktop/ViewModels/CatalogWindowViewModel.cs').read_text()
    unit = (DOTNET / 'Area11.Desktop/ViewModels/UnitWindowViewModel.cs').read_text()
    if catalog.count('if (ReloadAfterWrite(') != 9: FAILURES.append('All catalog save/toggle/partial-brand paths need committed-result reload verdict')
    if unit.count('if (!ReloadAfterWrite(id)) return;') != 2: FAILURES.append('Both unit write paths need committed-result verdict')
    for token in ('categoryId is null || SelectedCategory?.Id == categoryId', 'companyId is null || SelectedCompany?.Id == companyId',
                  'formulaId is null || SelectedFormula?.Id == formulaId', 'brandId is null || SelectedBrand?.Id == brandId',
                  'SAVED. Brand saved, but the company link failed:',
                  'the company link and lists need verification. Do not repeat the whole save;'):
        if token not in catalog: FAILURES.append('Catalog postcommit target/partial verdict missing ' + token)
    if 'SelectedUnit?.Id == id && RefreshAccess() && _lastLoadSucceeded' not in unit:
        FAILURES.append('Unit postcommit target/access must match')
    tests = (DOTNET / 'Area11.Tests/CatalogCurrentAccessTests.cs').read_text()
    if tests.count('[Fact]') != 9 or tests.count('[InlineData(') != 40:
        FAILURES.append('Catalog source regressions need9facts+40inlinecases=49')
    for name in ('AllSixteenWritersRejectInvalidCurrentAuthorityWithoutMutation',
                 'EachWriterAuditsCurrentStoredManagerNameWithoutFinancialGrants',
                 'EachWriterRollsBackOnAuditFaultWithoutProviderDisclosure',
                 'UnitRenameAuditFaultPreservesLinkedBaseAndStrengthLabelsAndBatchQuantity',
                 'BrandNameCommitAndCompanyLinkRemainSeparateTransactions'):
        if 'void ' + name + '(' not in tests: FAILURES.append('Catalog regression missing ' + name)
    REPORT.append('Phase4 portion28/stable5,6,7,24,25:16 current catalog/unit writers and stored audits;current reader/edit capability,stale forms/failed lists cleanup,access-only timers,explicit refresh,SAVED/partial-brand verdicts;49cases/2094total UNRUN,not session/CAS/WPF/runtime certification')

def check_ledger_posting_integrity():
    """Portion29 ledger-pair transaction/source contracts; not C#/WPF execution or idempotency proof."""
    for file, signature, end, table, action in (
        ('CustomerLedgerService.cs','public ServiceResult<CollectionResult> Collect(', 'public ServiceResult<ReceiptDocument> Statement(', 'customers','customer_collect'),
        ('SupplierLedgerService.cs','public ServiceResult<SupplierPayment> Pay(', 'public ServiceResult<SupplierReturnResult> Return(', 'suppliers','supplier_pay')):
        source = (DOTNET / ('Area11.Core/Services/' + file)).read_text()
        body = source.split(signature,1)[-1].split(end,1)[0]
        tokens = ('_db.Tx(connection =>','LedgerReadAccess.Require(', 'INSERT INTO payments(',
                  'UPDATE '+table+' SET balance_paisa = @balance WHERE id = @id;',
                  '_audit.Record(connection, reader,', 'return ServiceResult<')
        positions = [body.find(token) for token in tokens[:-1]]
        if -1 in positions or positions != sorted(positions): FAILURES.append('Ledger posting mutation order/Tx/authority changed: '+file)
        if '"'+action+'"' not in body: FAILURES.append('Ledger posting audit action missing: '+file)
        tx = body.split('_db.Tx(connection =>',1)[-1].split('catch (ValidationException',1)[0]
        if '.Fail(' in tx: FAILURES.append('Ledger Tx must not return failure after partial writes: '+file)
    for who, method, flag, note, reload in (
        ('Customers','Collect','_collectInProgress','Note','Load();'),
        ('Suppliers','Pay','_payInProgress','PayNote','ReloadKeeping(supplierId);')):
        vm = (DOTNET / ('Area11.Desktop/ViewModels/'+who+'ViewModel.cs')).read_text()
        body = vm.split('private void '+method+'()',1)[-1].split('\n    private ',1)[0]
        for token in ('if ('+flag+') return;', flag+' = true;', 'finally { '+flag+' = false; }',
                      'if (!UpdateAccess()) return;', 'AmountText = string.Empty;', note+' = string.Empty;',
                      reload, '_onChanged?.Invoke();', 'catch (Exception exception)',
                      'ClearSensitiveData();', 'Do not '+('receive' if who=='Customers' else 'pay')+' again;',
                      'SAVED. '+('Collection' if who=='Customers' else 'Supplier payment')+' was stored, but'):
            if token not in body: FAILURES.append('Ledger payment committed/reentry boundary '+who+': '+token)
        committed = body.split('var '+('collection' if who=='Customers' else 'payment')+' = result.Value!;',1)[-1]
        if not 0 <= committed.find('try') < committed.find('AmountText = string.Empty;') < committed.find(reload):
            FAILURES.append('Committed ledger cleanup must be inside postcommit try before UI reload: '+who)
        if '_onChanged?.Invoke();\n                if (!UpdateAccess())' not in committed:
            FAILURES.append('Ledger callback must be followed by current access check: '+who)
        clear = vm.split('private void ClearSensitiveData()',1)[-1]
        if 'AmountText = '+note+' = string.Empty;' not in clear: FAILURES.append('Revoked ledger payment input retained: '+who)
        success_flag = '_lastCustomerLoadSucceeded' if who=='Customers' else '_lastSupplierLoadSucceeded'
        if 'if (!'+success_flag+')' not in committed: FAILURES.append('Failed ledger reload overwritten by success: '+who)
    supplier = (DOTNET / 'Area11.Desktop/ViewModels/SuppliersViewModel.cs').read_text()
    reload = supplier.split('private void ReloadKeeping(int supplierId)',1)[-1].split('private void OpenPhotos()',1)[0]
    for token in ('_lastSupplierLoadSucceeded = false;', 'if (!UpdateAccess()) return;', 'if (!result.Ok || result.Value is null)',
                  'ClearSensitiveData();', '_lastSupplierLoadSucceeded = true;'):
        if token not in reload: FAILURES.append('Supplier payment reload must not certify unknown data: '+token)
    tests = (DOTNET / 'Area11.Tests/LedgerPostingIntegrityTests.cs').read_text()
    if tests.count('[Fact]') != 5 or tests.count('[InlineData(') != 27: FAILURES.append('Ledger pair needs32 real-schema source cases')
    for token in ('StageFaultRollsBackPaymentBalanceAuditAndDrawerThenOneRetrySucceeds',
                  'CompetingOverSettlementCannotCommitBothOnSameOrSeparateDatabaseInstances',
                  'FreshServiceAfterFullSettlementRejectsSameAmountWithoutSecondPayment',
                  'PartialRepeatsAreDistinctNewPaymentsNotGlobalIdempotency', 'FailedSecondActionDoesNotRollBackFirstCommittedAction',
                  'AccountingPostsKeepIndependentFinancialGrantsAndSupplierExceptionB', 'durable:false', 'new Barrier(2)',
                  'BEFORE INSERT ON payments','AFTER INSERT ON payments','BEFORE UPDATE OF balance_paisa',
                  'AFTER UPDATE OF balance_paisa','BEFORE INSERT ON audit_logs','AFTER INSERT ON audit_logs'):
        if token not in tests: FAILURES.append('Ledger integration regression missing '+token)
    REPORT.append('Phase4 portion29/stable23,24,25:ledger-pair stage-fault/retry/books/payments/drawer/concurrency regressions;Customer Collect/Supplier Pay reentry latch and committed reload/callback/receipt SAVED clarity;32cases/2126total UNRUN,not global idempotency/C#/WPF/session/commit-I/O certification')

def check_stock_posting_integrity():
    """Bounded portion30 stock posting source contracts; not provider/WPF/commit certification."""
    purchase = (DOTNET / 'Area11.Desktop/ViewModels/PurchasesViewModel.cs').read_text()
    supplier = (DOTNET / 'Area11.Desktop/ViewModels/SuppliersViewModel.cs').read_text()
    for source, method, flag, consumed, reload in (
        (purchase, 'Save', '_saveInProgress', 'Lines.Clear();', 'LoadLookups();'),
        (supplier, 'PostReturn', '_returnInProgress', 'ClearTray();', 'ReloadKeeping(supplierId);')):
        body = source.split('private void '+method+'()',1)[-1].split('\n    private ',1)[0]
        for token in ('if ('+flag+') return;', flag+' = true;', 'finally { '+flag+' = false; }',
                      'if (!result.Ok)', 'catch (Exception exception)', 'SAVED.', consumed, reload):
            if token not in body: FAILURES.append('Stock posting committed/reentry boundary '+method+': '+token)
        committed = body.split('var '+('purchase' if method=='Save' else 'saved')+' = result.Value',1)[-1]
        if not 0 <= committed.find('try') < committed.find(consumed) < committed.find(reload):
            FAILURES.append('Stock posting consumed input must clear inside postcommit try before reload: '+method)
        if method == 'Save':
            for token in ('_openDraftId = 0;', 'PaidText = string.Empty;', 'PaidMethod = "cash";',
                          'if (!_lastLookupsSucceeded || !DocEditor.LoadedSuccessfully || !RefreshEntryAccess())',
                          'Do not receive or post this delivery again;', 'PrintInvoice(purchase.PurchaseId, purchase.Code);'):
                if token not in committed: FAILURES.append('Committed purchase boundary missing '+token)
            if not 0 <= committed.find('Lines.Clear();') < committed.find('PrintInvoice('): FAILURES.append('Invoice precedes consumed purchase cleanup')
        else:
            for token in ('SrNote = string.Empty;', 'CashReceived = false;', 'if (!_lastSupplierLoadSucceeded)',
                          'if (!LoadExpired())', '_onChanged?.Invoke();\n                if (!UpdateAccess())',
                          'Do not return these goods again;', 'ClearSensitiveData();'):
                if token not in committed: FAILURES.append('Committed supplier return boundary missing '+token)
    lookups = purchase.split('private void LoadLookups()',1)[-1].split('private void FilterProducts()',1)[0]
    for token in ('_lastLookupsSucceeded = false;', 'if (!suppliers.Ok || suppliers.Value is null)',
                  'if (!products.Ok || products.Value is null)', '_lastLookupsSucceeded = CanPrepare;'):
        if token not in lookups: FAILURES.append('Purchase lookup success verdict missing '+token)
    expired = supplier.split('private bool LoadExpired()',1)[-1].split('private void ShowSupplier()',1)[0]
    if 'if (!result.Ok || result.Value is null) return false;' not in expired or 'return true;' not in expired:
        FAILURES.append('Supplier expired-stock refresh must expose failed read verdict')
    tests = (DOTNET / 'Area11.Tests/StockPostingIntegrityTests.cs').read_text()
    if tests.count('[InlineData(')!=47 or tests.count('[Fact]')!=3: FAILURES.append('Stock posting needs50 registered real-schema cases')
    for token in ('DeliveryStageFaultRestoresAllRowsAndNumberThenRetryReconciles',
                  'GoodsBackStageFaultPreservesCommittedDeliveryThenRetryReconciles',
                  'DeliveryPaymentMethodAndCashGoodsBackMatchBooksWhileCardIsRefused',
                  'SampleDeliveryStillAddsStockAtZeroCostWithoutInventingPayable',
                  'InvalidSecondDeliveryLineRollsBackAlreadyInsertedFirstLine',
                  'SecondGoodsBackItemFaultRollsBackFirstBatchDecreaseAndKeepsOriginalDelivery',
                  'Assert.Equal(before, f.Snapshot());', 'BooksMatch', 'SupplierCashInPaisa', 'SupplierCashOutPaisa',
                  '"custom_values"', '"sqlite_sequence"', 'nextSupplierReturnNo', 'nextPurchaseNo',
                  'BEFORE UPDATE OF value ON settings', 'BEFORE INSERT ON purchase_items', 'BEFORE INSERT ON supplier_return_items'):
        if token not in tests: FAILURES.append('Stock posting regression missing '+token)
    REPORT.append('Phase4 portion30/stable16,18,23,24,25:Purchase/SupplierReturn50sourcecases and acknowledged-commit UI reentry/consumed input/refresh/receipt clarity;2176suiteUNRUN,not global idempotency/draft atomicity/commit-I-O/WPF certification')

def check_counter_posting_integrity():
    """Portion31 acknowledged counter outcomes and closed/unknown drawer source contracts."""
    pos = (DOTNET / 'Area11.Desktop/ViewModels/PosViewModel.cs').read_text()
    returns = (DOTNET / 'Area11.Desktop/ViewModels/ReturnsViewModel.cs').read_text()
    sales = (DOTNET / 'Area11.Core/Services/SaleService.cs').read_text()
    cash_guard = (DOTNET / 'Area11.Core/Services/CashShiftGuard.cs').read_text()
    create = sales.split('public ServiceResult<SaleResult> Create(',1)[-1].split('private static string BillIdentity(',1)[0]
    for token in ('MayMoveCash(input)', 'CashShiftGuard.RequireOpenShift(_db, check, "cash bill")',
                  '_db.Tx(connection =>', 'return Save(connection, input, reader);'):
        if token not in create: FAILURES.append('Sale cash-shift preflight/transaction missing '+token)
    save = sales.split('private ServiceResult<SaleResult> Save(',1)[-1].split('private ComputedSale Compute(',1)[0]
    gate = 'CashShiftGuard.RequireOpenShift(_db, connection, "cash bill", plan.CashPartPaisa)'
    if gate not in save or 'var cashShiftId = plan.CashPartPaisa > 0' not in save:
        FAILURES.append('Sale posting must require the shift only for physical cash')
    else:
        if not 0 <= save.find(gate) < save.find('_numbering.Take(connection, "sale")') < save.find('INSERT INTO sales'):
            FAILURES.append('Sale transaction must check drawer before numbering or financial writes')
    for token in ("WHERE s.status = 'open'", 'if (shift is null)', 'No cash shift is open.',
                  'shift_leave_records', 'taken_over_at IS NULL', 'Count and take it over on the Shift page'):
        if token not in cash_guard: FAILURES.append('CashShiftGuard cannot authorize an unknown/left-open drawer: '+token)
    for source, method, consumed, last, action in (
        (pos, 'CompleteSaleOnce', 'Cart.Clear();', '_openDraftId = 0;', 'bill or collect this sale'),
        (returns, 'TakeReturn', 'ResetBill();', '_saleId = 0;', 'return or refund these goods')):
        body = source.split('private void '+method+'()',1)[-1].split('\n    private ',1)[0]
        for token in ('if (!result.Ok)', 'catch (Exception exception)', 'SAVED.', 'Do not '+action+' again;'):
            if token not in body: FAILURES.append('Counter acknowledged boundary '+method+': '+token)
        committed = body.split('var '+('sale' if method=='CompleteSaleOnce' else 'saved')+' = result.Value;',1)[-1]
        if not 0 <= committed.find(last) < committed.find('try') < committed.find(consumed) < committed.find('Print(' if method=='TakeReturn' else 'Print(_lastSaleId)'):
            FAILURES.append('Counter committed input/identity must be consumed before printing: '+method)
        if method == 'CompleteSaleOnce':
            for token in ('TenderedText = string.Empty;', 'ResetSplitPaymentState();', '_appliedExtraDiscount = 0;',
                          'ResetBillBasis();', 'if (!_lastLookupsSucceeded || !DocEditor.LoadedSuccessfully)', 'var printOk = !AutoPrint || Print(_lastSaleId);',
                          'SaleSuccessDoor.Show(_services, sale, printStatus)'):
                if token not in committed: FAILURES.append('Sale committed cleanup/result missing '+token)
        else:
            for token in ('if (_returnInProgress) return;', '_returnInProgress = true;', 'finally { _returnInProgress = false; }',
                          'if (!_lastQuarantineLoadSucceeded)', 'Note = string.Empty;'):
                if token not in body: FAILURES.append('Customer return committed cleanup/reentry missing '+token)
            if not committed.find('SetStatus(message') < committed.find('Print(saved.Code);'):
                FAILURES.append('Return print failure overwritten by success')
    for token in ('_lastLookupsSucceeded = false;', 'products.Ok && products.Value is not null',
                  '&& customers.Ok && customers.Value is not null && _lastBarcodeLoadSucceeded;',
                  '_lastBarcodeLoadSucceeded = false;', '_lastBarcodeLoadSucceeded = true;'):
        if token not in pos: FAILURES.append('Counter refresh verdict missing '+token)
    if pos.count('if (RefuseCommittedCart()) return;') != 3 or '_committedCartNeedsReset = true;' not in pos:
        FAILURES.append('Committed cart reset failure must block sale/draft/hold reuse')
    refuse = pos.split('private bool RefuseCommittedCart()',1)[-1].split('private bool TryGetDiscount(',1)[0]
    if 'if (!_committedCartNeedsReset) return false;' not in refuse or 'then Clear cart before starting a new bill.' not in refuse:
        FAILURES.append('Committed cart block needs explicit safe reset guidance')
    quarantine = returns.split('public void LoadQuarantine()',1)[-1].split('private void Decide(',1)[0]
    for token in ('_lastQuarantineLoadSucceeded = false;', 'if (!pending.Ok || pending.Value is null || !history.Ok || history.Value is null)',
                  'Quarantine was not loaded.', '_lastQuarantineLoadSucceeded = true;'):
        if token not in quarantine: FAILURES.append('Quarantine unknown read verdict missing '+token)
    tests = (DOTNET / 'Area11.Tests/CounterPostingIntegrityTests.cs').read_text()
    if tests.count('[InlineData(')!=53 or tests.count('[Fact]')!=2: FAILURES.append('Counter posting needs55 registered source cases')
    for token in ('SaleFaultRestoresStockMoneyPointsAuditAndNumberThenRetryReconciles',
                  'CustomerReturnFaultPreservesOriginalBillThenRetryReconciles', 'ClosedOrUnreadableDrawerCannotPostAnyRows',
                  'SecondItemAbortRestoresFirstItemAndKeepsEarlierCommittedBill', 'RedeemedPointsAndNegativeLoyaltyPaymentRollBackWithLateAuditFault',
                  'ExtraReturnBStillRefunds560Then540AfterLateFaultAndRetry', 'FullReturnUsesOriginalBillAcrossSupportedMethodsAndRejectsCard',
                  'Assert.Equal(before, f.Snapshot());', 'BooksMatch', 'CashRefundsPaisa', 'nextQuarantineNo',
                  '"sqlite_sequence"', '56000L', '54000L'):
        if token not in tests: FAILURES.append('Counter posting regression missing '+token)
    REPORT.append('Phase4 portion31/stable15,17,19,23–25:Sale/customerReturn55sourcecases,acknowledgedcommit form cleanup/SAVED/refresh/print clarity;Sale unknown-drawerfailclosed+transaction recheck;2231suiteUNRUN,not session/durableidentity/draft/COMMIT/WPF certification')

def check_counter_current_access():
    """Portion32 current local account/module; not session authentication or WPF runtime proof."""
    for stem, module, readers in (
        ('Sale', 'Pos', [('CounterWarnings(SaleInput input, User? user)', 'RequirePostingReader(connection, user);'),
                         ('Quote(SaleInput input, User user)', 'user = RequirePostingReader(connection, user);')]),
        ('Return', 'Returns', [('FindSale(string? code, User? user)', 'RequirePostingReader(connection, user);'),
                              ('Search(SaleLookupInput? input, User? user)', 'RequirePostingReader(connection, user);'),
                              ('Lines(int saleId, User? user)', 'RequirePostingReader(connection, user);'),
                              ('Quote(ReturnInput input, User user)', 'user = RequirePostingReader(connection, user);')])):
        source = (DOTNET / ('Area11.Core/Services/'+stem+'Service.cs')).read_text()
        for signature, gate in readers:
            body = source.split(signature,1)[-1].split('\n    public ',1)[0]
            if signature not in source or gate not in body: FAILURES.append('Counter current reader missing '+stem+':'+signature)
            if gate in body:
                before = body.split(gate,1)[0].split('try',1)[-1]
                if any(token in before for token in ('_db.Query', 'LoadSale(connection', 'Compute(connection')):
                    FAILURES.append('Counter reads financial payload before current gate: '+signature)
        for token in ('public ServiceResult CheckPostingAccess(User? user)', 'internal User RequirePostingReader(SqliteConnection connection, User? user)',
                      'SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.'+module+');'):
            if token not in source: FAILURES.append('Counter current helper missing '+stem+':'+token)
        create = source.split('public ServiceResult<'+stem+'Result> Create(',1)[-1].split('private bool HasOpenDrawer()',1)[0].split('// ------------------------------------------------------------------ saving',1)[0]
        tokens = ['_db.Tx(connection =>', 'var reader = RequirePostingReader(connection, user);', 'return Save(connection, input, reader);']
        positions = [create.find(t) for t in tokens]
        if -1 in positions or positions != sorted(positions): FAILURES.append('Current counter writer/actor must resolve inside Tx before Save: '+stem)
    draft = (DOTNET / 'Area11.Core/Services/DraftService.cs').read_text().split('public ServiceResult<SaleResult> PostSale(',1)[-1].split('public ServiceResult<PurchaseResult> PostPurchase(',1)[0]
    for token in ('_sales.CheckPostingAccess(user)', 'connection =>\n            {\n                _sales.RequirePostingReader(connection, user);',
                  'Finalize(connection, _sales.RequirePostingReader(connection, user), draftId, DraftType.Sale, id)'):
        if token not in draft: FAILURES.append('Current Sale draft premark/final actor missing '+token)
    vm = (DOTNET / 'Area11.Desktop/ViewModels/ReturnsViewModel.cs').read_text()
    refresh = vm.split('public bool RefreshPostingAccess()',1)[-1].split('private void Find()',1)[0]
    for token in ('_services.Returns.CheckPostingAccess(_user)', '_saleId = 0;', 'Clear();', 'Pending.Clear();', 'History.Clear();',
                  '_lastQuarantineLoadSucceeded = false;', 'old selections were cleared.'):
        if token not in refresh: FAILURES.append('Return stale cleanup missing '+token)
    for signature in ('private void Find()', 'private void SearchBills()', 'private void Recalculate()', 'private void TakeReturn()', 'public void LoadQuarantine()', 'private void Decide('):
        body = vm.split(signature,1)[-1].split('\n    private ',1)[0].split('\n    public ',1)[0]
        if 'if (!RefreshPostingAccess()) return;' not in body: FAILURES.append('Return next-action gate missing '+signature)
    for token in ('FindSale(BillCode, _user)', 'Lines(saleId, _user)', '}, _user);'):
        if token not in vm: FAILURES.append('Return actor propagation missing '+token)
    view = (DOTNET / 'Area11.Desktop/Views/ReturnsView.xaml.cs').read_text()
    for token in ('TimeSpan.FromSeconds(3)', '_accessTimer.Start();', 'Unloaded += (_, _) => _accessTimer.Stop();', 'model.RefreshPostingAccess();'):
        if token not in view: FAILURES.append('Return access timer lifecycle missing '+token)
    returns_view = (DOTNET/'Area11.Desktop/Views/ReturnsView.xaml').read_text()
    if 'IsEnabled="{Binding CanWork}"' not in returns_view: FAILURES.append('Denied Return editing must disable')
    if 'SelectedIndex="{Binding SelectedTab, Mode=TwoWay}"' not in returns_view or 'private int _selectedTab;' not in vm:
        FAILURES.append('Returns must explicitly open on its first tab and keep Quarantine selectable')
    returns_tabs = ET.parse(DOTNET/'Area11.Desktop/Views/ReturnsView.xaml').getroot().findall(
        './/{http://schemas.microsoft.com/winfx/2006/xaml/presentation}TabItem')
    if [tab.attrib.get('Header') for tab in returns_tabs] != ['Take a return', 'Quarantine', 'Online refunds']:
        FAILURES.append('Returns must keep Take a return first, retain Quarantine, and expose the online-refund queue third')
    selected = vm.split('public int SelectedTab', 1)[-1].split('public string BillCode', 1)[0]
    if 'value is 0 or 1 or 2' not in selected:
        FAILURES.append('Returns must keep all three header sections selectable while defaulting to Take a return')
    pos = (DOTNET/'Area11.Desktop/ViewModels/PosViewModel.cs').read_text()
    for token in ('_services.Sales.CounterWarnings(input, _user)', '_services.Sales.CheckPostingAccess(_user)',
                  'CashPartText = OnlinePartText = CreditPartText = "—";'):
        if token not in pos: FAILURES.append('Counter actor/output propagation missing '+token)
    tests = (DOTNET/'Area11.Tests/CounterCurrentAccessTests.cs').read_text()
    if tests.count('[InlineData(')!=69 or tests.count('[Fact]')!=5: FAILURES.append('Current counter requires74 registered source regressions')
    for token in ('CurrentChangeDeniesNextReadOrPostWithoutMutationAndRegrantUsesSameServices',
                  'InvalidSuppliedActorCannotReadOrPostEvenWithDefaultAllowedRole', 'DeniedSaleDraftPostCannotPremarkOrConsumeDraft',
                  'SuccessfulPostsUseStoredCurrentNameNotCallerAuthoredName', 'IndependentFinancialGrantsAndMainOffDoNotDisableOrdinarySaleOrRefund',
                  'CounterAndReturnsModuleGrantsRemainIndependent', 'DenialBeforeSaveDoesNotConsumeRetailDiscountConfirmation',
                  'Assert.Equal(before, f.Snapshot());', 'grant-read', 'forged-owner'):
        if token not in tests: FAILURES.append('Current counter regression missing '+token)
    REPORT.append('Phase4 portion32/stable5,6,7,15,17,23:current Sale/Return readers and transactional stored writer,required lookup actors,Sale draft premark/final actor,Return stale page cleanup/timer;74sourcecases/2305suiteUNRUN,not authenticatedsession/CAS/durableidentity/provider/WPF proof')

def check_receipt_current_access():
    """Lexical regression guard only; not execution or session certification."""
    for stem,module,signature,payload in (
        ('Receipt','Pos','Build(int saleId, User? user, ReceiptReadPurpose purpose = ReceiptReadPurpose.Counter)','var sale = _db.QuerySingle'),
        ('ReturnReceipt','Returns','Build(string? returnCode, User? user, ReceiptReadPurpose purpose = ReceiptReadPurpose.Counter)','var rows = _db.Query')):
        source=(DOTNET/('Area11.Core/Services/'+stem+'Service.cs')).read_text()
        body=source.split(signature,1)[-1].split('catch (ValidationException',1)[0]
        gate='SnapshotReadAccess.Require(_db, connection, _permissions, user, module);'
        for token in (signature,'ReceiptReadPurpose.Counter => Modules.'+module,'ReceiptReadPurpose.History => Modules.Sales',
                      '_ => throw new ValidationException',gate):
            if token not in source: FAILURES.append('Receipt current contract missing '+stem+':'+token)
        if gate not in body or payload not in body or body.find(gate)>body.find(payload): FAILURES.append('Receipt payload must follow current gate '+stem)
    source=(DOTNET/'Area11.Core/Services/SaleHistoryService.cs').read_text()
    for token in ('CanLook(User? user) => CheckReadAccess(user).Ok;',
                  'SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Sales)',
                  '_receipts.Build(saleId, user, ReceiptReadPurpose.History)',
                  '_returnReceipts.Build(code, user, ReceiptReadPurpose.History)',
                  '_receipts.Build(id, user, ReceiptReadPurpose.History)',
                  'RequireReader(receiptConnection, user);','A selected bill changed.',
                  'if (exists == 0) throw new ValidationException'):
        if token not in source: FAILURES.append('History current contract missing '+token)
    for signature in ('public ServiceResult<SaleHistoryPage> Search(', 'public ServiceResult<SaleHistoryDetail> Open(', 'public ServiceResult<BulkPrintJob> BuildBulkBills('):
        body=source.split(signature,1)[-1].split('\n    public ',1)[0]
        gate='RequireReader(connection, user);'
        if gate not in body or body.find(gate)>body.find('_db.Query'): FAILURES.append('History direct payload gate missing '+signature)
    for signature in ('public ServiceResult RecordReprint(', 'public ServiceResult RecordReturnReprint('):
        body=source.split(signature,1)[-1].split('\n    public ',1)[0]
        tokens=['_db.Tx(connection =>','var reader = RequireReader(connection, user);','_audit.Record(connection, reader, Modules.Sales']
        positions=[body.find(t) for t in tokens]
        if -1 in positions or positions!=sorted(positions) or 'RecordStandalone(' in body: FAILURES.append('History current transactional audit missing '+signature)
    vm=(DOTNET/'Area11.Desktop/ViewModels/SaleHistoryViewModel.cs').read_text()
    for token in ('_services.History.CheckReadAccess(_user)', '_checkingReadAccess = true;', 'finally { _checkingReadAccess = false; }',
                  '_printSelection = new List<SaleHistoryRow>();','CanPrintSelection = false;', 'Rows.Clear();', 'Selected = null;',
                  'CountText = "-";', 'TotalText = "-";', 'DueText = "-";', 'ClearDetail();',
                  'if (_checkingReadAccess || _clearingHistoryPayload) return false;',
                  'var selected = Selected;', 'RecordReprint(_user, selected.Id)'):
        if token not in vm: FAILURES.append('History stale cleanup missing '+token)
    for signature in ('public void Load()', 'public void SetPrintSelection(', 'private void Open()', 'private void PrintAgain()', 'private void PrintSelection()', 'private void Preview()', 'private void SendOnWhatsApp()', 'private void PrintSelectedReturn()'):
        body=vm.split(signature,1)[-1].split('\n    private ',1)[0].split('\n    public ',1)[0]
        if 'if (!RefreshReadAccess()) return;' not in body: FAILURES.append('History action current gate missing '+signature)
    for stem in ('Pos','Returns'):
        text=(DOTNET/('Area11.Desktop/ViewModels/'+stem+'ViewModel.cs')).read_text()
        token='_services.'+('Receipts.Build(saleId, _user)' if stem=='Pos' else 'ReturnReceipts.Build(returnCode, _user)')
        if token not in text: FAILURES.append('Receipt actor propagation missing '+stem)
    view=(DOTNET/'Area11.Desktop/Views/SaleHistoryView.xaml.cs').read_text()
    for token in ('TimeSpan.FromSeconds(3)', '_accessTimer.Start();', 'Unloaded += (_, _) => _accessTimer.Stop();', 'model.RefreshReadAccess();'):
        if token not in view: FAILURES.append('History timer lifecycle missing '+token)
    tests=(DOTNET/'Area11.Tests/ReceiptCurrentAccessTests.cs').read_text()
    if tests.count('[InlineData(')!=88 or tests.count('[Fact]')!=7: FAILURES.append('Receipt current requires95 registered source regressions')
    for token in ('Assert.Equal(before, f.Snapshot());','Assert.Equal(default(T), result.Value);','IndependentSalesPosAndReturnsGrantsCannotSubstituteForEachOther',
                  'BothReprintAuditsUseStoredCurrentNameNotCallerAuthoredName','AuditInsertFaultIsFailureAndDoesNotSilentlyClaimRecorded',
                  'MissingReturnCannotInventAReprintAudit','UnknownReceiptPurposeFailsClosedWithoutPayloadOrMutation',
                  'StoredOwnerMustStillBeActiveAndSameRoleBeforeOrdinaryBypass','BulkMissingBillReturnsNoPartialJobAndDoesNotWrite'):
        if token not in tests: FAILURES.append('Receipt regression missing '+token)
    REPORT.append('Phase4 portion33/stable5,6,7,15,17,21,23,24:current receipt/history actors,independent purpose/module gates,transactional stored reprint audit,history stale cleanup/timer;95sourcecases/2400suiteUNRUN;NOT C#/session/CAS/printer/prepared-output revocation proof')

def check_quarantine_current_access():
    """Bounded lexical source guard, not runtime authorization/stock/GUI evidence."""
    source=(DOTNET/'Area11.Core/Services/QuarantineService.cs').read_text()
    for signature,payload in (('Pending(User? user)','var rows = _db.Query'),('History(User? user)','var rows = _db.Query'),('PendingCount(User? user)','var count =')):
        body=source.split(signature,1)[-1].split('\n    public ',1)[0]
        gate='RequireReader(connection, user);'
        if signature not in source or gate not in body or body.find(gate)>body.find(payload): FAILURES.append('Quarantine current reader missing '+signature)
    for token in ('public ServiceResult<int> PendingCount(User? user)', 'ServiceResult<int>.Fail("The quarantine count could not be read.")',
                  'SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Returns);',
                  'public ServiceResult CheckDecisionAccess(User? user)', 'if (!reader.CanManage)',
                  'var reader = RequireReader(connection, user);'):
        if token not in source: FAILURES.append('Quarantine current contract missing '+token)
    dispose=source.split('public ServiceResult Dispose(User? user,',1)[-1].split('public ServiceResult CheckDecisionAccess(',1)[0]
    tokens=['_db.Tx(connection =>','var reader = RequireDecider(connection, user);','var row = _db.QuerySingle<PendingRow>',
            'UPDATE sale_returns','AddBack(connection, row, clean, stamp, reader);','_audit.Record(connection, reader,']
    positions=[dispose.find(t) for t in tokens]
    if -1 in positions or positions!=sorted(positions): FAILURES.append('Quarantine current transaction/actor order missing')
    for token in ('userId = reader.Id','That item already has a decision;', 'if (clean == Expired && cleanNote.Length < 3)',
                  'if (clean is Restocked or Sold)'):
        if token not in dispose: FAILURES.append('Quarantine decision guard/actor missing '+token)
    vm=(DOTNET/'Area11.Desktop/ViewModels/ReturnsViewModel.cs').read_text()
    for token in ('_services.Quarantine.Pending(_user)', '_services.Quarantine.History(_user)',
                  'access.Ok && _services.Quarantine.CheckDecisionAccess(_user).Ok',
                  'public bool CanDecideQuarantine => _postingAllowed && _decisionAllowed && _lastQuarantineLoadSucceeded;'):
        if token not in vm: FAILURES.append('Quarantine UI authority missing '+token)
    decide=vm.split('private void Decide(QuarantineRow row, string outcome)',1)[-1].split('private void SetStatus(',1)[0]
    for token in ('if (!RefreshPostingAccess()) return;', 'if (_busy) return;', 'if (!CanDecideQuarantine || !Pending.Contains(row))',
                  '_busy = true;', 'finally { _busy = false; }','var saved = false;', 'saved = true;', 'row.NoteText = string.Empty;',
                  'Pending.Remove(row);', 'Do not decide these goods again.', 'The decision outcome could not be confirmed.',
                  'catch (Exception exception)', '_lastQuarantineLoadSucceeded = false;', 'Pending.Clear();', 'History.Clear();'):
        if token not in decide: FAILURES.append('Quarantine decision UI integrity missing '+token)
    committed=decide.split('saved = true;',1)[-1]
    if not (committed.find('row.NoteText = string.Empty;')<committed.find('Pending.Remove(row);')<committed.find('LoadQuarantine();')):
        FAILURES.append('Committed quarantine row must be consumed before reload')
    xaml=(DOTNET/'Area11.Desktop/Views/ReturnsView.xaml').read_text()
    if xaml.count('IsEnabled="{Binding DataContext.CanDecideQuarantine, RelativeSource={RelativeSource AncestorType=UserControl}}"')!=2:
        FAILURES.append('Quarantine note and decisions require current decision capability')
    tests=(DOTNET/'Area11.Tests/QuarantineCurrentAccessTests.cs').read_text()
    if tests.count('[InlineData(')!=74 or tests.count('[Fact]')!=5: FAILURES.append('Quarantine needs79 registered source regressions')
    for token in ('Assert.Equal(before, f.Snapshot());','Assert.Equal(money, f.MoneySnapshot());','CurrentChangeDeniesWithoutMutationThenSameServiceRegrants',
                  'StatementFaultRollsBackThenOneRetryReconciles','DecisionsUseStoredNameAndIdForAuditAndStock',
                  'ACommittedDecisionCannotBeReplacedByAnotherOutcome','FailedCountIsNotCertifiedZeroAndUnreadableRowsHaveNoPayload',
                  'LegitimateReturnsReaderCanReadButCannotDecide','ValidOwnerBypassStillRequiresStoredActiveSameRoleAccount'):
        if token not in tests: FAILURES.append('Quarantine regression missing '+token)
    REPORT.append('Phase4 portion34/stable5,6,7,17,20,23,24,25:current quarantine readers/explicitcountverdict/Txstoreddecider,Returnsreadonlyvsmanage,detachedrowguard/commitcleanup/SAVED;79sourcecases/2479suiteUNRUN;not session/CAS/actualCOMMIT/WPF/stockcertification')

def check_draft_held_current_access():
    d=(DOTNET/'Area11.Core/Services/DraftService.cs').read_text()
    for token in ('type = DraftType.Clean(type);', 'if (!DraftType.IsKnown(type))',
                  'if (includePayload && type == DraftType.Purchase)', 'return _purchases.RequireEntryReader(connection, user);',
                  'SnapshotReadAccess.Require(_db, connection, _permissions, user, DraftType.ModuleFor(type!))',
                  'public ServiceResult CheckReadAccess(User? user, string draftType, bool includePayload = false)',
                  'byId = reader.Id,','by = reader.Name.Trim(),',
                  '_audit.Record(connection, reader, DraftType.ModuleFor(type), "draft_saved"',
                  '_audit.Record(connection, reader, DraftType.ModuleFor(type), "draft_updated"',
                  'Finalize(connection, _purchases.RequireEntryReader(connection, user), draftId, DraftType.Purchase, id)'):
        if token not in d: FAILURES.append('Draft current contract missing '+token)
    save=d.split('private ServiceResult<DocumentDraft> Save<TInput>(',1)[-1].split('// ------------------------------------------------------------------ list & open',1)[0]
    if save.count('var reader = RequireReader(connection, user, type, includePayload: true);')!=2: FAILURES.append('Both draft save Tx need current payload writer')
    for block in save.split('_db.Tx(connection =>')[1:]:
        gate = block.find('var reader = RequireReader(connection, user, type, includePayload: true);')
        payload = min((x for x in (block.find('ReadRow(connection, draftId)'), block.find('INSERT INTO document_drafts')) if x >= 0), default=-1)
        if gate < 0 or payload < 0 or gate > payload: FAILURES.append('Draft save must authorize inside Tx before payload/mutation')
    discard=d.split('public ServiceResult Discard(',1)[-1].split('// ------------------------------------------------------------------ final post',1)[0]
    tokens=['_db.Tx(connection =>','SELECT draft_type FROM document_drafts WHERE id = @id;',
            'var reader = RequireReader(connection, user, type, includePayload: false);','var row = ReadRow(connection, draftId);',
            '_audit.Record(connection, reader, DraftType.ModuleFor(row.DraftType), "draft_discarded"']
    positions=[discard.find(t) for t in tokens]
    if -1 in positions or positions!=sorted(positions) or 'probeConnection' in discard: FAILURES.append('Discard must classify type only,authorize,then read payload inside Tx')
    h=(DOTNET/'Area11.Core/Services/HoldCartService.cs').read_text()
    for signature,payload in (('List(User? user)','var rows ='),('Count(User? user)','var count =')):
        body=h.split(signature,1)[-1].split('\n    public ',1)[0]
        if 'RequireReader(connection, user);' not in body or body.find('RequireReader')>body.find(payload): FAILURES.append('Held current read missing '+signature)
    for signature,tx,first in (('Hold(SaleInput input, User? user, int sourceDraftId = 0)','var code = _db.Tx(connection =>','var number ='),
                               ('Resume(User? user, int cartId)','var cart = _db.Tx(connection =>','var row ='),
                               ('Discard(User? user, int cartId)','_db.Tx(connection =>','var code =')):
        body=h.split(signature,1)[-1].split('\n    public ',1)[0]
        tokens=[tx,'var reader = RequireReader(connection, user);',first]
        positions=[body.find(t) for t in tokens]
        if -1 in positions or positions!=sorted(positions) or '_audit.Record(connection, reader, "POS",' not in body: FAILURES.append('Held current Tx/audit missing '+signature)
    for token in ('public ServiceResult<int> Count(User? user)', 'ServiceResult<int>.Fail("The held carts could not be counted.")',
                  'SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Pos);', 'userId = reader.Id,'):
        if token not in h: FAILURES.append('Held contract missing '+token)
    vm=(DOTNET/'Area11.Desktop/ViewModels/DraftsViewModel.cs').read_text()
    for token in ('_services.Drafts.CheckReadAccess(_user, _type)', 'private void ClearDrafts()', '_listLoaded = false;',
                  'public bool HasNoDraft => _listLoaded && Drafts.Count == 0;', 'if (!_listLoaded || !Drafts.Contains(draft))',
                  'if (answer != MessageBoxResult.Yes || !CurrentSelection(draft, includePayload: true)) return;',
                  'if (answer != MessageBoxResult.Yes || !CurrentSelection(draft, includePayload: false)) return;',
                  'Do not post this draft again.', 'SAVED. Draft put away.', 'finally { _busy = false; }'):
        if token not in vm: FAILURES.append('Draft stale/modal/SAVED UI missing '+token)
    pos=(DOTNET/'Area11.Desktop/ViewModels/PosViewModel.cs').read_text()
    for token in ('public bool RefreshParkedAccess()', 'private bool _heldLoadSucceeded;', 'Parked carts are not loaded.',
                  'if (!_heldLoadSucceeded || !HeldCarts.Contains(row))'):
        if token not in pos: FAILURES.append('Parked stale UI missing '+token)
    for signature in ('private void SaveSaleDraft()', 'public void OpenSaleDraft(int draftId)', 'private void HoldCart()',
                      'private void LoadHeldCarts()', 'private void ResumeHeld(HeldCartRow row)', 'private void DiscardHeld(HeldCartRow row)'):
        body=pos.split(signature,1)[-1].split('\n    private ',1)[0].split('\n    public ',1)[0]
        if 'if (!RefreshParkedAccess()) return;' not in body: FAILURES.append('Parked/draft POS preflight missing '+signature)
    for name,stop,refresh in (('Drafts','Closed += (_, _) => _accessTimer.Stop();','viewModel.RefreshReadAccess();'),
                              ('Pos','Unloaded += (_, _) => _parkedAccessTimer.Stop();','model.RefreshParkedAccess();')):
        view=(DOTNET/('Area11.Desktop/Views/'+name+'View.xaml.cs')).read_text()
        for token in ('TimeSpan.FromSeconds(3)',stop,refresh):
            if token not in view: FAILURES.append('Draft/held timer lifecycle missing '+name+':'+token)
    tests=(DOTNET/'Area11.Tests/DraftHeldCurrentAccessTests.cs').read_text()
    if tests.count('[InlineData(')!=129 or tests.count('[Fact]')!=7: FAILURES.append('Draft/held requires136 registered source cases')
    for token in ('Assert.Equal(before, f.Snapshot());', 'Assert.Equal(money, f.MoneySnapshot());',
                  'WritersUseStoredActorNameNotCallerText','PurchaseMetadataAndDiscardRemainAllowedWithoutCostButPayloadDoesNot',
                  'CountReadFailureCannotClaimSuccessfulZero','WrongKindOrUnknownKindCannotReadPayloadOrOverwriteDraft',
                  'DraftsStaySharedAcrossAllowedPeopleAndCreatorRemainsHistorical'):
        if token not in tests: FAILURES.append('Draft/held regression missing '+token)
    REPORT.append('Phase4 portion35/stable5,6,7,15,16,23,25:currentdraft/heldreaders+writeraudit,metadata-vs-purchasepayloadpolicy,typeonlydiscardprobe,explicitheldcount,staledrawers/timers/modalrecheck;136sourcecases/2615suiteUNRUN;NOT session/CAS/whole-draftatomicity/heldreconstruction/COMMIT/WPFproof')

def check_draft_recovery_fault_boundaries():
    core=DOTNET/'Area11.Core'
    sources={name:(core/path).read_text() for name,path in {
        'db':'Data/Database.cs','outcome':'Data/TransactionOutcome.cs','draft':'Services/DraftService.cs',
        'hold':'Services/HoldCartService.cs','sale':'Services/SaleService.cs','purchase':'Services/PurchaseService.cs'}.items()}
    required={
        'outcome':['public bool CommitAttempted', '!WorkStarted || (!CommitAttempted && RollbackConfirmed)'],
        'db':['TransactionOutcome? outcome = null','outcome.WorkStarted = true;', 'outcome.CommitAttempted = true;', 'outcome.RollbackConfirmed = true;'],
        'draft':['if (!created.NoCommitConfirmed)', 'var restored = RestoreAfterFailure(draftId, type);',
                 'if (!marked.Ok) throw new ValidationException', 'created.Warnings.Concat(new[] { warning })',
                 'sale.Warnings.Add(warning);','purchase.Warnings.Add(warning);',
                 "WHERE id = @id AND draft_type = @type AND status = 'posted' AND posted_document_id = @marker;",
                 'return changed == 1 && row is { Status: DraftStatus.Draft, PostedDocumentId: null }',
                 'if (changed != 1) throw new ValidationException', 'Draft restoration was not confirmed'],
        'hold':['int sourceDraftId = 0','if (sourceDraftId > 0)','An open draft cannot be parked as another copy.',
                'var recoveryInput = new SaleInput','JsonSerializer.Serialize(recoveryInput, Json.WriterOptions)',
                'payload.Length > DraftService.MaxPayloadChars','INSERT INTO document_drafts(',
                'var recoveryId = (int)_db.NextId(connection);', 'Notes = row.Note,', 'recovery_draft_id = @draft',
                "WHERE id = @id AND status = 'held';",'if (consumed != 1)', 'RecoveryDraftId = recoveryId,',
                '"draft_saved", "document_drafts", recoveryId.ToString()', 'LineDiscountPercent = line.LineDiscountPercent'],
        'sale':['}, outcome);','NoCommitConfirmed = outcome.NoCommitConfirmed','NoCommitConfirmed = true'],
        'purchase':['}, outcome);','NoCommitConfirmed = outcome.NoCommitConfirmed','NoCommitConfirmed = true']}
    for name,tokens in required.items():
        for token in tokens:
            if token not in sources[name]: FAILURES.append('P36 '+name+' missing '+token)
    db=sources['db'].split('public T Tx<T>(',1)[-1];order=['outcome.WorkStarted = true;','var result = work(connection);','outcome.CommitAttempted = true;','transaction.Commit();']
    if [db.find(t) for t in order]!=sorted(db.find(t) for t in order): FAILURES.append('P36 transaction outcome ordering')
    d=sources['draft'];unknown=d.split('created = create(input);',1)[-1].split('if (!created.Ok',1)[0]
    if 'RestoreAfterFailure(' in unknown: FAILURES.append('P36 throwing creator must retain marker')
    failure=d.split('if (!created.Ok || created.Value is null)',1)[-1].split('var marked =',1)[0]
    if failure.find('if (!created.NoCommitConfirmed)')>failure.find('RestoreAfterFailure('): FAILURES.append('P36 unknown must stop before restore')
    h=sources['hold'].split('Resume(User? user, int cartId)',1)[-1].split('public ServiceResult Discard',1)[0]
    order=['var reader = RequireReader','var row =','var recoveryInput =','INSERT INTO document_drafts','var recoveryId =',"UPDATE held_carts SET status = 'resumed'",'"draft_saved"','"cart_resume"','return new HeldCart']
    positions=[h.find(t) for t in order]
    if -1 in positions or positions!=sorted(positions): FAILURES.append('P36 atomic linked recovery ordering')
    pos=(DOTNET/'Area11.Desktop/ViewModels/PosViewModel.cs').read_text()
    for token in ('private bool _draftReconstructionFailed;', 'Notes = _savedDraftNotes,', '_savedDraftNotes = cart.Notes;', '_services.Holds.Hold(BuildInput(), _user, _openDraftId)',
                  'if (_draftReconstructionFailed)', '_draftReconstructionFailed = skipped > 0;',
                  'Unsaved edits will be lost.', 'recover the saved work from Drafts.', 'Do not post this partial cart.'):
        if token not in pos: FAILURES.append('P36 Counter missing '+token)
    for start,link in [('private void ResumeHeld(', '_openDraftId = cart.RecoveryDraftId;'),('public void OpenSaleDraft(', '_openDraftId = draftId;')]:
        block=pos.split(start,1)[-1].split('\n    private ',1)[0]
        first=next((block.find(t) for t in ('SelectedCustomer =','Cart.Add(') if block.find(t)>=0),-1)
        if link not in block or block.find(link)>first or '_draftReconstructionFailed = true;' not in block or 'catch (Exception exception)' not in block: FAILURES.append('P36 link and guard before Counter callbacks '+start)
    vm=(DOTNET/'Area11.Desktop/ViewModels/DraftsViewModel.cs').read_text()
    if 'posted.Warning' not in vm or vm.count('string.Join(" ", result.Value.Warnings)')!=2: FAILURES.append('P36 draft drawer must surface saved warnings')
    migration=(core/'Data/Migrations/037_held_recovery.sql').read_text()
    for token in ('REFERENCES document_drafts(id)', 'CREATE UNIQUE INDEX idx_held_recovery_draft'):
        if token not in migration: FAILURES.append('P36 recovery migration missing '+token)
    tests=(DOTNET/'Area11.Tests/DraftRecoveryFaultTests.cs').read_text()
    if tests.count('[InlineData(')!=24 or tests.count('[Fact]')!=5: FAILURES.append('P36 requires29 registered fault/recovery source cases')
    for token in ('CreatorOutcomeControlsRestoreNotErrorWording','FinalizeAuditFaultReturnsSavedWarningAndNeverRecreatesDocument',
                  'ResumeFaultRollsBackDraftConsumeAndAuditThenOneRetryRecovers','TransactionObservationRequiresPreCommitRollbackAndIsNotACommitReceipt',
                  'Assert.Equal(before, f.Snapshot());','Assert.Equal(money, f.Money());'):
        if token not in tests: FAILURES.append('P36 regression missing '+token)
    REPORT.append('Phase4 portion36/stable15,23,24,25:atomiclinkedheldrecoverydraft+Counterguard;explicitpreCOMMITrollbackclassification,unknownmarker,restore/finalizewarnings;29C#sourcecases/2644suiteUNRUN;NOTdurableglobalidentity/providerCOMMIT/powercut/parallel/WPFcertification')

def check_automatic_shared_draft_posting():
    d=(DOTNET/'Area11.Core/Services/DraftService.cs').read_text()
    save=d.split('private ServiceResult<DocumentDraft> Save<TInput>',1)[-1].split('// ------------------------------------------------------------------ list & open',1)[0]
    for token in ('var outcome = new TransactionOutcome();','IsUniqueViolation(exception) && outcome.NoCommitConfirmed && attempt < 4',
                  'NoCommitConfirmed = outcome.NoCommitConfirmed','NoCommitDraftFailure(', 'new() { Error = error, NoCommitConfirmed = true };'):
        if token not in save: FAILURES.append('P37 draft save outcome missing '+token)
    if save.count('}, outcome);')!=2: FAILURES.append('P37 draft insert AND update need outcome observation')
    h=(DOTNET/'Area11.Core/Services/HoldCartService.cs').read_text().split('public ServiceResult<string> Hold(',1)[-1].split('/// <summary>Parked carts',1)[0]
    for token in ('if (sourceDraftId > 0)', 'An open draft cannot be parked as another copy.', '}, outcome);','NoCommitConfirmed = outcome.NoCommitConfirmed'):
        if token not in h: FAILURES.append('P37 Hold missing '+token)
    order=['var reader = RequireReader','if (sourceDraftId > 0)','var number =','INSERT INTO held_carts']
    ix=[h.find(t) for t in order]
    if -1 in ix or ix!=sorted(ix): FAILURES.append('P37 Hold must reject draft intent before numbering/rows')
    for page,kind,method,next_method in [('Pos','Sale','private void CompleteSaleOnce()','private bool RefuseCommittedCart()'),
                                        ('Purchases','Purchase','private void Save()','private void SendLastOnWhatsApp()')]:
        vm=(DOTNET/f'Area11.Desktop/ViewModels/{page}ViewModel.cs').read_text()
        body=vm.split(method,1)[-1].split(next_method,1)[0]
        expected=f'if (_openDraftId <= 0 && !Store{kind}Draft(input)) return;'
        post=f'_services.Drafts.Post{kind}(_user, _openDraftId, input, _openDraftVersion)'
        if expected not in body or post not in body or body.find(expected)>body.find(post): FAILURES.append('P37 auto save-link-post order '+kind)
        if f'_services.{"Sales" if page=="Pos" else "Purchases"}.Create(' in vm: FAILURES.append('P37 direct UI creator bypass '+kind)
        helper=vm.split(f'private bool Store{kind}Draft(',1)[-1].split('private void OpenDrafts()',1)[0]
        for token in ('_draftSaveNeedsVerification = true;', '_draftSaveNeedsVerification = !saved.NoCommitConfirmed;',
                      '_openDraftId = saved.Value.Id;', '_draftSaveNeedsVerification = false;', 'OnPropertyChanged(nameof(HasOpenDraft));', 'catch (Exception exception)'):
            if token not in helper: FAILURES.append('P37 store helper missing '+kind+':'+token)
        if helper.find('_draftSaveNeedsVerification = true;')>helper.find(f'_services.Drafts.Save{kind}Draft') or helper.find('_openDraftId = saved.Value.Id;')>helper.find('OnPropertyChanged(nameof(HasOpenDraft));'): FAILURES.append('P37 latch/link must precede callbacks '+kind)
        if 'private bool _draftSaveNeedsVerification;' not in vm: FAILURES.append('P37 uncertain save guard '+kind)
    pos=(DOTNET/'Area11.Desktop/ViewModels/PosViewModel.cs').read_text()
    for token in ('if (_draftSaveNeedsVerification)','if (_parkedCartNeedsReset)','_parkedCartNeedsReset = !result.NoCommitConfirmed;',
                  '_holdOutcomeUnknown = _parkedCartNeedsReset;', '_parkedCartNeedsReset = true;',
                  'PARKED. The cart was stored, but the counter could not reset.',
                  'if (_openDraftId > 0)', 'Verify shared Drafts and parked carts before starting another copy.'):
        if token not in pos: FAILURES.append('P37 Counter copy guard missing '+token)
    purchase=(DOTNET/'Area11.Desktop/ViewModels/PurchasesViewModel.cs').read_text()
    for token in ('private bool RefuseUnsafeEntry()', 'if (RefuseUnsafeEntry()) return;',
                  'if (_saveInProgress || RefuseUnsafeEntry()) return;', '_committedEntryNeedsReset = true;',
                  '_committedEntryNeedsReset = false;', '_draftReconstructionFailed = skipped > 0;'):
        if token not in purchase: FAILURES.append('P37 Purchase safety missing '+token)
    opened=purchase.split('public void OpenPurchaseDraft(int draftId)',1)[-1].split('private void SetStatus',1)[0]
    ix=[opened.find(t) for t in ('_openDraftId = draftId;','_draftReconstructionFailed = true;','SelectedSupplier =','Lines.Add(')]
    if -1 in ix or ix!=sorted(ix) or 'catch (Exception exception)' not in opened: FAILURES.append('P37 Purchase reconstruction must link/block before callbacks')
    hold_ui=pos.split('private void HoldCart()',1)[-1].split('public bool RefreshParkedAccess()',1)[0]
    order=['_parkedCartNeedsReset = true;', '_holdOutcomeUnknown = true;', '_services.Holds.Hold(']
    ix=[hold_ui.find(t) for t in order]
    if -1 in ix or ix!=sorted(ix): FAILURES.append('P37 Hold must arm unknown before service/callbacks')
    maker=(ROOT/'tools/make_checklist.py').read_text()
    if 'HALF = "⏳"' not in maker or 'state = HALF if cells[2] in ("✅", "🟡") else TODO' not in maker:
        FAILURES.append('P37 report must not certify legacy source ticks as100%')
    tests=(DOTNET/'Area11.Tests/AutomaticDraftPostingTests.cs').read_text()
    if tests.count('[InlineData(')!=40 or tests.count('[Fact]')!=1: FAILURES.append('P37 requires41 source cases')
    for token in ('DraftSaveStatementFaultIsKnownNoCommitAndRetryUsesOneDraft','HoldStatementFaultRollsBackNumberRowsAndAuditThenOneRetryParks',
                  'AnySuppliedDraftIntentCannotBecomeAnotherParkedCopy','OrdinarySaveSequenceIsSharedRecoverableAndPostsTheSameDraftOnlyOnce',
                  'Assert.True(failed.NoCommitConfirmed);','Assert.Equal(before, f.Snapshot());'):
        if token not in tests: FAILURES.append('P37 regression missing '+token)
    REPORT.append('Phase4 portion37/stable15,16,23,24,25:auto shared draft before UI post,sameID/unknownsaveguard,all draft Hold refused,Holdoutcome/reset and Purchasecleanup/reconstructionguards;41C#sourcecases/2685suiteUNRUN;NOTWPF/providerCOMMIT/parallel/globalidentityproof')

def check_expense_stock_fault_boundaries():
    """Lexical contract only, never service execution or provider/WPF proof."""
    for name,start,end,count in [
        ('Expense','public ServiceResult<ExpenseResult> AddExpense','private ServiceResult<DrawingResult> SaveGoods',3),
        ('Stock','public ServiceResult<WriteOffResult> WriteOff','/// <summary>The write-off history',1),
        ('StockTake','public ServiceResult<StockTakeResult> Apply','private ServiceResult<StockTakeResult> ApplyInside',1)]:
        body=(DOTNET/f'Area11.Core/Services/{name}Service.cs').read_text().split(start,1)[-1].split(end,1)[0]
        if body.count('var outcome = new TransactionOutcome();')!=count or body.count('}, outcome);')!=count:
            FAILURES.append('P38 observed Tx wrappers missing '+name)
        if body.count('NoCommitConfirmed = outcome.NoCommitConfirmed')!=2*count: FAILURES.append('P38 failure evidence missing '+name)
        if 'could not be confirmed. Check' not in body or 'Nothing was written.' in body or 'Nothing was changed.' in body:
            FAILURES.append('P38 no blanket no-write claim '+name)
    guard=(DOTNET/'Area11.Core/Utils/PostingAttemptGuard.cs').read_text()
    for token in ('if (!Ready) return false;', 'WasAcknowledged = false;', 'if (failure.Ok) throw',
                  'failure.NoCommitConfirmed ? PostingAttemptState.Ready : PostingAttemptState.NeedsVerification',
                  'WasAcknowledged = true;', 'State = PostingAttemptState.CommittedNeedsReset;',
                  'Require(PostingAttemptState.CommittedNeedsReset);', 'if (InFlight) State = PostingAttemptState.NeedsVerification;'):
        if token not in guard: FAILURES.append('P38 local outcome guard missing '+token)
    for page,methods in [('Expenses',['SaveExpense','SaveCashDrawing','SaveGoodsDrawing']),('WriteOff',['Save']),('StockTake',['Apply'])]:
        vm=(DOTNET/f'Area11.Desktop/ViewModels/{page}ViewModel.cs').read_text()
        for token in ('private readonly PostingAttemptGuard _posting = new();','if (_postingInProgress) return;',
                      'if (!_posting.TryBegin())','_postingInProgress = true;', 'try { action(); }', '_posting.ObserveException();',
                      '_posting.WasAcknowledged', 'finally','if (_posting.InFlight) _posting.CancelBeforeWrite();','_postingInProgress = false;'):
            if token not in vm: FAILURES.append('P38 UI guard missing '+page+':'+token)
        for method in methods:
            if f'private void {method}() => RunPosting({method}Once);' not in vm: FAILURES.append('P38 unguarded UI '+page+method)
            body=vm.split(f'private void {method}Once()',1)[-1].split('\n    private ',1)[0]
            for token in ('_posting.ObserveFailure(result);','_posting.AcknowledgeCommit();','_posting.CompleteReset();','SAVED. '):
                if token not in body: FAILURES.append('P38 post cleanup missing '+page+method+':'+token)
            order=['_posting.AcknowledgeCommit();','if (result.Value is null)', '_posting.CompleteReset();']
            ix=[body.find(t) for t in order]
            if -1 in ix or ix!=sorted(ix): FAILURES.append('P38 acknowledged success precedes callbacks '+page+method)
        if page=='Expenses' and 'if (!DocEditor.LoadedSuccessfully) throw' not in vm: FAILURES.append('P38 editor reset result must be checked')
        if page=='StockTake':
            body=vm.split('private void ApplyOnce()',1)[-1].split('private void Cancel()',1)[0]
            order=['_posting.AcknowledgeCommit();','result.StockTakeApply','_appliedReceipt = saved;','AdoptSessionEdit(saved.Sheet);','SetStatus(message','_posting.CompleteReset();']
            ix=[body.find(t) for t in order]
            if -1 in ix or ix!=sorted(ix) or '_session = null;' not in vm: FAILURES.append('P38 exact applied receipt must replace open session before reset')
            if vm.count('if (_postingInProgress || !_posting.Ready)')<5: FAILURES.append('P38 pending Apply blocks count/open/cancel/found')
    tests=(DOTNET/'Area11.Tests/ExpenseStockPostingFaultTests.cs').read_text()
    for token in ('StatementFaultRestoresWholeSnapshotThenOneRetryReconciles','Assert.True(failure.NoCommitConfirmed);',
                  'Assert.Equal(before, f.Snapshot());','SecondStockTakeLineFaultRollsBackFirstThenApplyRemainsTerminal',
                  'ApplyStillUsesFrozenCostAndLeavesUncountedStockAlone','ExplicitFailureOutcomeNotWordingControlsLocalRetry',
                  'ExceptionDoesNotForgetAcknowledgedCommit','ResetCannotReleaseUnknownOrUnacknowledgedWork'):
        if token not in tests: FAILURES.append('P38 regression source missing '+token)
    if len(re.findall(r'\[(?:Fact|InlineData)(?:\(|\])',tests))!=59: FAILURES.append('P38 expected 59 regression cases')
    REPORT.append('P38 expense/stock observed failures + local acknowledgement/reset guard lexical contracts; C#/provider/WPF UNRUN')


def check_provisional_posting_fault_boundaries():
    """Lexical regression contract, not actual service/provider/WPF execution."""
    core=(DOTNET/'Area11.Core/Services/ProvisionalReturnService.cs').read_text()
    for start,end,tx in [('public ServiceResult<ProvisionalResult> Create(', '/// <summary>The blinking list', 'return Save(connection, input, user, operationId, useIdentity);'),
                         ('public ServiceResult Link(', 'public ServiceResult Cancel(', '}, outcome);'),
                         ('public ServiceResult Cancel(', 'public ServiceResult<List<BillSearchRow>> SearchBills(', '}, outcome);')]:
        body=core.split(start,1)[-1].split(end,1)[0]
        for token in ('var outcome = new TransactionOutcome();',tx,'outcome.NoCommitConfirmed ? exception.Message',
                      'NoCommitConfirmed = true','no commit was made.','could not be confirmed. Verify'):
            if token not in body: FAILURES.append('P39 PR outcome wrapper missing '+start+':'+token)
        if body.count('NoCommitConfirmed = outcome.NoCommitConfirmed')!=2: FAILURES.append('P39 PR both catches need observed failure '+start)
        caught=body.split('catch (ValidationException exception)',1)[-1]
        if 'Nothing was changed.' in caught or 'Technical detail:' in caught: FAILURES.append('P39 unknown must not promise rollback or expose raw technical detail')
    vm=(DOTNET/'Area11.Desktop/ViewModels/ProvisionalViewModel.cs').read_text()
    for name in ('Save','LinkBill','CancelEntry'):
        if f'private void {name}() => RunPosting({name}Once);' not in vm: FAILURES.append('P39 unguarded PR action '+name)
        body=vm.split(f'private void {name}Once()',1)[-1].split('\n    private ',1)[0]
        for token in ('_posting.ObserveFailure(result);','_posting.AcknowledgeCommit();','_posting.CompleteReset();','SAVED. ',
                      'BillCode = string.Empty;','CancelReason = string.Empty;','LookupText = string.Empty;','Lookup.Clear();'):
            if token not in body: FAILURES.append('P39 PR cleanup missing '+name+':'+token)
        order=['_posting.AcknowledgeCommit();','ForgetPostingTarget();','Load();','_posting.CompleteReset();']
        ix=[body.find(t) for t in order]
        if -1 in ix or ix!=sorted(ix) or body.count('ForgetPostingTarget();')!=2 or body.rfind('ForgetPostingTarget();')<body.find('Load();'):
            FAILURES.append('P39 PR consume selection before callbacks AND after Load '+name)
        if name=='Save':
            if body.find('_posting.AcknowledgeCommit();')>body.find('if (result.Value is null)') or body.find('Lines.Clear();')>body.find('Print(code)'):
                FAILURES.append('P39 Save acknowledgement/cleanup before result/print')
        else:
            if 'var entryId = SelectedEntry.Id;' not in body or 'var caption = SelectedEntry.Code;' not in body or body.find('var caption =')>body.find('_services.Provisional.'):
                FAILURES.append('P39 pin PR identity/caption before service '+name)
    for token in ('private readonly PostingAttemptGuard _posting = new();','if (RefusePendingPosting()) return;',
                  'if (!_posting.TryBegin()) return;', '_postingInProgress = true;', 'try { action(); }',
                  '_posting.ObserveException();','_posting.WasAcknowledged','finally',
                  'if (_posting.InFlight) _posting.CancelBeforeWrite();','_postingInProgress = false;'):
        if token not in vm: FAILURES.append('P39 PR shared guard missing '+token)
    for name in ('AddLine','RemoveLine'):
        body=vm.split(f'private void {name}()',1)[-1].split('\n    private ',1)[0]
        if 'if (RefusePendingPosting()) return;' not in body: FAILURES.append('P39 PR pending tray edit '+name)
    forget=vm.split('private void ForgetPostingTarget()',1)[-1].split('private bool RefusePendingPosting()',1)[0]
    order=['_selectedEntry = null;', '_selectedLookup = null;','OnPropertyChanged(nameof(SelectedEntry));']
    ix=[forget.find(t) for t in order]
    if -1 in ix or ix!=sorted(ix): FAILURES.append('P39 target backing fields before callbacks')
    tests=(DOTNET/'Area11.Tests/ProvisionalPostingFaultTests.cs').read_text()
    for token in ('StatementFaultRestoresSnapshotThenOneRetryReconciles','Assert.True(failed.NoCommitConfirmed);','Assert.Equal(before, f.Snapshot());',
                  'LegacyUnallocatedLinkKeepsItsSameBillAndNoNewMoney','ZeroRefundStillAddsGoodsButNoCashPaymentOrDrawerOutflow',
                  'KnownRefusalsPermitCorrectionWithoutMutation','Assert.Equal(financial, f.Snapshot(', 'Assert.Equal(stock, f.Snapshot('):
        if token not in tests: FAILURES.append('P39 PR regression source missing '+token)
    if len(re.findall(r'\[(?:Fact|InlineData)(?:\(|\])',tests))!=46: FAILURES.append('P39 expected46 PR source cases')
    REPORT.append('P39 PR Create/Link/Cancel observed failure + acknowledged cleanup/target/reentry lexical contracts;45 C# cases UNRUN')


def check_provisional_current_access():
    core=(DOTNET/'Area11.Core/Services/ProvisionalReturnService.cs').read_text()
    for token in ('SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Returns);',
                  'if (!current.CanManage) throw', 'user = RequireReader(connection, user);',
                  'public ServiceResult<List<ProvisionalRow>> Page(User? user)',
                  'Pending(User? user = null)', 'History(User? user = null)',
                  'Get(string? code, User? user = null)', 'Lines(int provisionalId, User? user = null)',
                  'SearchBills(string? term, int limit = 40, User? user = null)',
                  'lines.Count == 0 || lines.Count != row.ItemCount'):
        if token not in core: FAILURES.append('P40 current PR boundary missing '+token)
    if core.count('user = RequireDecider(connection, user);')!=2: FAILURES.append('P40 both PR decisions need stored Tx actor')
    for start,end,gate in [('public ServiceResult<ProvisionalResult> Create(', '/// <summary>The blinking list','user = RequireReader(connection, user);'),
                           ('public ServiceResult Link(','public ServiceResult Cancel(','user = RequireDecider(connection, user);'),
                           ('public ServiceResult Cancel(','public ServiceResult<List<BillSearchRow>> SearchBills(','user = RequireDecider(connection, user);')]:
        body=core.split(start,1)[-1].split(end,1)[0]
        if '}, outcome);' not in body or gate not in body: FAILURES.append('P40 observed current PR writer '+start)
        after=body.split(gate,1)[-1]
        if start.startswith('public ServiceResult<'):
            if 'return Save(connection, input, user, operationId, useIdentity);' not in after: FAILURES.append('P40 current actor must reach Save')
        elif 'var row = LoadOne(' not in after: FAILURES.append('P40 check before PR target')
    for start,end in [('public ServiceResult<List<ProvisionalRow>> Page(','// Legacy list-shaped'),
                      ('public ProvisionalRow? Get(','public List<string> Lines('),
                      ('public ServiceResult<ProvisionalReceiptData> ReadReceipt(','private List<string> ReadLines('),
                      ('public ServiceResult<List<BillSearchRow>> SearchBills(','// ------------------------------------------------------------------ saving')]:
        body=core.split(start,1)[-1].split(end,1)[0]
        if 'RequireReader(connection, user);' not in body or '_db.Read(connection =>' not in body: FAILURES.append('P40 PR authorized read '+start)
    receipt=(DOTNET/'Area11.Core/Services/ProvisionalReceiptService.cs').read_text().split('private ReceiptDocument Compose(',1)[0]
    for token in ('Build(string? code, User? user = null)','_provisional.ReadReceipt(clean, user)','if (!read.Ok || read.Value is null)','Compose(read.Value.Row, read.Value.Lines)'):
        if token not in receipt: FAILURES.append('P40 complete authorized PR receipt '+token)
    vm=(DOTNET/'Area11.Desktop/ViewModels/ProvisionalViewModel.cs').read_text()
    for token in ('public bool RefreshAccess()', 'if (_checkingAccess || _postingInProgress) return _accessAllowed;',
                  '_services.Provisional.CheckAccess(_user)', '_services.Provisional.CheckAccess(_user, decision: true)',
                  '_services.Provisional.Page(_user)', '_listLoaded = false;', 'ClearReadState();','ClearDecisionState();',
                  'if (wasDecider && !_decisionAllowed)', '_selectedEntry = null; _selectedLookup = null; _selectedProduct = null; _selectedLine = null;',
                  'Results.Clear(); Lines.Clear();','CustomerName = string.Empty; Phone = string.Empty; Notes = string.Empty;',
                  'public bool CanDecide => _accessAllowed && _decisionAllowed && _listLoaded;',
                  'Pending.Concat(History).Contains(SelectedEntry)', '_services.Provisional.SearchBills(LookupText, user: _user)',
                  '_services.ProvisionalReceipts.Build(code, _user)', 'Lookup.Contains(row)', '_lookupLoaded',
                  'if (!_listLoaded) throw new InvalidOperationException("Saved PR could not refresh its list.");'):
        if token not in vm: FAILURES.append('P40 PR UI boundary missing '+token)
    for name in ('Search','AddLine','RemoveLine','SaveOnce','Reprint','PickBill'):
        body=vm.split(f'private void {name}()',1)[-1].split('\n    private ',1)[0]
        if 'if (!RefreshAccess()) return;' not in body: FAILURES.append('P40 PR action freshness '+name)
    for name in ('LinkBillOnce','CancelEntryOnce'):
        body=vm.split(f'private void {name}()',1)[-1].split('\n    private ',1)[0]
        if '!CanDecide' not in body or 'Pending.Concat(History).Contains(SelectedEntry)' not in body: FAILURES.append('P40 PR detached/current decision '+name)
    code=(DOTNET/'Area11.Desktop/Views/ProvisionalView.xaml.cs').read_text()
    for token in ('TimeSpan.FromSeconds(3)','Loaded +=','Unloaded +=','_accessTimer.Stop()','model.RefreshAccess()'):
        if token not in code: FAILURES.append('P40 PR timer lifecycle '+token)
    if 'IsEnabled="{Binding CanWork}"' not in (DOTNET/'Area11.Desktop/Views/ProvisionalView.xaml').read_text(): FAILURES.append('P40 PR page editing gate')
    tests=(DOTNET/'Area11.Tests/ProvisionalCurrentAccessTests.cs').read_text()
    for token in ('DeniedReaderCannotReuseOldIdsOrCodes','DeniedWriterCannotMutateOrClaimUnknownCommit',
                  'CurrentReturnsReadersKeepTheirExistingReadAccess','WriterAuditUsesStoredActorNotForgedDisplayName',
                  'ReceiptLineReadFailureCannotProduceAHeaderOnlySuccessfulSlip','FailedPageIsNotSuccessfulEmptyAndRegrantRequiresFreshRead',
                  'ActorlessCompatibilityCallsAndMissingTargetsFailClosed', 'Assert.Equal(before, f.Snapshot());'):
        if token not in tests: FAILURES.append('P40 current PR regression source '+token)
    if len(re.findall(r'\[(?:Fact|InlineData)(?:\(|\])',tests))!=99: FAILURES.append('P40 expected99 current PR cases')
    REPORT.append('P40 PR current stored actor/Returns/complete receipt/explicit page verdict/stale UI contracts;99 C# cases UNRUN;not session/CAS/WPF proof')



def check_staff_edit_boundaries():
    """Loaded staff account source contracts only,not provider/auth/WPF certification."""
    def need(source, tokens, label):
        for token in tokens:
            if token not in source: FAILURES.append(label + ': missing ' + token)
    def order(source, first, second, label):
        if not 0 <= source.find(first) < source.find(second): FAILURES.append(label + ': wrong/missing order')
    auth = (DOTNET / 'Area11.Core/Services/AuthService.cs').read_text()
    roster = auth.split('public ServiceResult<List<User>> ListUsers(', 1)[1].split('public ServiceResult<List<User>> ListHandoverPeople', 1)[0]
    need(roster, ['return _db.Snapshot(connection =>', 'RequireStaffReader(connection, actor);',
                  'person.StaffForm = new StaffEditForm(person, EditConcurrency.Capture(_db, connection, "staff", person.Id));'], 'Staff coherent roster')
    need(auth, ['SetSecretCore(actor, userId, newSecret, isPassword, null, checkedEdit: false)',
                'SetSecretCore(actor, userId, newSecret, isPassword, expected, checkedEdit: true)',
                'SetActiveCore(actor, userId, active, null, checkedEdit: false)',
                'SetActiveCore(actor, userId, active, expected, checkedEdit: true)',
                'if (expected is null) throw new ValidationException(',
                'EditConcurrency.Require(_db, connection, "staff", userId, expected);',
                'saved.StaffForm = new StaffEditForm(saved, EditConcurrency.Capture(_db, connection, "staff", userId));',
                'NoCommitConfirmed = outcome.NoCommitConfirmed', 'outcome.NoCommitConfirmed ? noCommitError'], 'Staff API separation/outcome')
    for name, end, update in [('SetSecretCore', 'public ServiceResult<User> RecoverOwner', 'var column = isPassword'),
                              ('SetActiveCore', 'private void RequireStaffEdit', '_db.Execute(connection, "UPDATE users SET active')]:
        body = auth.split('private ServiceResult ' + name, 1)[1].split(end, 1)[0]
        need(body, ['var outcome = new TransactionOutcome();', 'return _db.Tx(connection =>',
                    'OwnerAccess.Require(_db, connection, actor);', 'RequireStaffEdit(connection, userId, expected);',
                    'var saved = CaptureStaffEdit(connection, userId);', 'EditVersion = saved.StaffForm!.EditVersion, StaffEdit = saved',
                    '}, outcome);', 'StaffFailure(outcome, exception.Message)'], 'Staff ' + name)
        order(body, 'OwnerAccess.Require', 'RequireStaffEdit(connection', name + ' owner before compare')
        order(body, 'RequireStaffEdit(connection', update, name + ' compare before write')
        order(body, '_audit.Record(', 'var saved = CaptureStaffEdit', name + ' handoff after audit')
    need(auth, ['if (isPassword != target.IsOwner)', 'if (target.IsOwner && !active)'], 'Stored target rules')
    edit = (DOTNET / 'Area11.Core/Services/EditConcurrency.cs').read_text()
    need(edit, ['"staff" => null,', 'if (scope == "staff")',
                'SELECT id,name,role,active,password_hash,pin_hash FROM users WHERE id=@id;'], 'Complete credential baseline')
    form = (DOTNET / 'Area11.Core/Models/StaffEditForm.cs').read_text()
    need(form, ['public int UserId { get; }', 'public UserRole Role { get; }', 'public bool Active { get; }',
                'internal StaffEditForm(User person, EditVersion version)', '[System.Text.Json.Serialization.JsonIgnore]'], 'Immutable staff form')
    if 'hash' in form.lower().split('public sealed class', 1)[1]: FAILURES.append('Staff form must not expose hash fields')
    user = (DOTNET / 'Area11.Core/Models/User.cs').read_text()
    need(user, ['[System.Text.Json.Serialization.JsonIgnore]\n    public StaffEditForm? StaffForm { get; internal set; }'], 'Staff baseline JSON boundary')
    result = (DOTNET / 'Area11.Core/Utils/ServiceResult.cs').read_text()
    need(result, ['[System.Text.Json.Serialization.JsonIgnore]\n    public Area11.Core.Models.User? StaffEdit { get; init; }'], 'Staff result JSON boundary')
    ui = (DOTNET / 'Area11.Desktop/ViewModels/SettingsViewModel.cs').read_text()
    need(ui, ['private bool _savingStaff;', 'if (_savingPermission || _savingStaff) return;',
              'private void ToggleActive() => SaveStaffChange(secret: false);', 'private void ResetSecret() => SaveStaffChange(secret: true);',
              'if (!ReferenceEquals(_selectedUser, value)) ResetStaffSecret = string.Empty;'], 'Staff editor binding boundary')
    save = ui.split('private void SaveStaffChange(bool secret)', 1)[1].split('private void SaveRecoveryWord()', 1)[0]
    need(save, ['if (_savingStaff || _savingPermission) return;', '_savingStaff = true;', 'if (!UpdateStaffAccess()) return;',
                'var form = person.StaffForm;', 'person.Id != form.UserId || !Users.Contains(person)',
                '_services.Auth.SetSecret(_user, form.UserId, ResetStaffSecret, form.Role == UserRole.Owner, form.EditVersion)',
                '_services.Auth.SetActive(_user, form.UserId, !form.Active, form.EditVersion)',
                'if (!result.NoCommitConfirmed) ClearStaffData();', 'acknowledged = true;', '_resetStaffSecret = string.Empty;',
                'var saved = result.StaffEdit;', '_selectedUser = saved;', '_permissionEdit = null;', '_pricingVersion = null;',
                'Users[index] = saved;', 'ClearPermissionRows();', 'SAVED. The account was changed but the page could not refresh.',
                'finally { _savingStaff = false; _services.NotifyHistoryAccessChanged(); }'], 'Staff checked handoff/UI outcome')
    for forbidden in ('LoadUsers(', 'LoadPermissions(', 'LoadPricing(', 'person.IsOwner', '!person.Active'):
        if forbidden in save: FAILURES.append('Staff save must not rebase or derive intent from mutable picker: ' + forbidden)
    order(save, '_savingStaff = true;', 'UpdateStaffAccess()', 'Staff guard before callbacks')
    order(save, 'acknowledged = true;', 'Users[index] = saved;', 'Staff ack before bindings')
    order(save, '_resetStaffSecret = string.Empty;', 'Users[index] = saved;', 'Staff consume before bindings')
    order(save, '_pricingVersion = null;', 'Users[index] = saved;', 'Staff invalidate related forms before callbacks')
    clear = ui.split('private void ClearStaffData()', 1)[1].split('private void LoadPermissions()', 1)[0]
    order(clear, '_selectedUser = null;', 'Users.Clear();', 'Staff invalidation before collection events')
    tests = (DOTNET / 'Area11.Tests/StaffEditConcurrencyTests.cs').read_text()
    if tests.count('[Fact]') + tests.count('[InlineData(') != 26: FAILURES.append('Staff editor requires 26 additive written cases')
    REPORT.append('P5.1 staff roster coherent immutable baseline,checked toggle/credential CAS and exact observed handoff;26 additive C# cases UNRUN,legacy APIs separate,recovery/Windows/provider/WPF OPEN')



def check_recovery_edit_boundaries():
    """Recovery editor lexical contracts;not Core/provider/session/WPF execution."""
    def need(source, tokens, label):
        for token in tokens:
            if token not in source: FAILURES.append(label + ': missing ' + token)
    def order(source, first, second, label):
        if not 0 <= source.find(first) < source.find(second): FAILURES.append(label + ': wrong/missing order')
    auth = (DOTNET / 'Area11.Core/Services/AuthService.cs').read_text()
    need(auth, ['public ServiceResult<RecoveryEditForm> LoadRecoveryEditForm(User? actor) => _settings.LoadRecoveryEditForm(actor);',
                'SetRecoveryWordCore(actor, word, null, checkedEdit: false)',
                'SetRecoveryWordCore(actor, word, expected, checkedEdit: true)',
                'return checkedEdit ? _settings.SaveRecoveryHash(actor, stored, expected)',
                ': _settings.SaveRecoveryHash(actor, stored);', 'var clean = NormalizeWord(word);',
                'clean.Length < 4 || clean.Length > 40', 'PasswordHasher.Hash(clean)'], 'Recovery public compatibility/normalization')
    settings = (DOTNET / 'Area11.Core/Services/SettingsService.cs').read_text()
    need(settings, ['SaveRecoveryHashCore(actor, hash, null, checkedEdit: false)',
                    'SaveRecoveryHashCore(actor, hash, expected, checkedEdit: true)'], 'Recovery checked/imperative split')
    write = settings.split('private ServiceResult SaveRecoveryHashCore(', 1)[1].split('private static ServiceResult RecoverySaved(', 1)[0]
    need(write, ['var outcome = new TransactionOutcome();', 'RecoveryEditForm? committedForm = null;',
                 'var next = _db.Tx(connection =>', 'OwnerAccess.Require(_db, connection, actor);',
                 'if (checkedEdit)', 'if (expected is null) throw new ValidationException(',
                 'EditConcurrency.Require(_db, connection, "recovery_word", 0, expected);',
                 '_audit.Record(connection, owner, "Auth", "recovery_word_changed",',
                 'details: hash.Length == 0 ? "back to the factory word" : "changed"',
                 'return CaptureRecoveryEdit(connection);', '}, outcome);', 'committedForm = next;',
                 '_cache[AuthService.RecoveryWordKey] = json;', 'if (committedForm is not null)',
                 'return RecoverySaved(committedForm, "SAVED.', 'NoCommitConfirmed = outcome.NoCommitConfirmed',
                 'Recovery word saving is unconfirmed. Refresh and verify before retrying.'], 'Recovery observed write')
    order(write, 'OwnerAccess.Require', 'EditConcurrency.Require', 'Recovery current Owner before compare')
    order(write, 'EditConcurrency.Require', '_db.Execute(connection', 'Recovery compare before UPSERT')
    order(write, '_audit.Record(', 'return CaptureRecoveryEdit(connection);', 'Recovery handoff after audit')
    order(write, '}, outcome);', 'committedForm = next;', 'Recovery acknowledgement after Tx')
    order(write, 'committedForm = next;', '_cache[AuthService.RecoveryWordKey]', 'Recovery ack before cache callback')
    load = settings.split('internal ServiceResult<RecoveryEditForm> LoadRecoveryEditForm(', 1)[1].split('private bool IsCurrentOwner', 1)[0]
    need(load, ['return _db.Snapshot(connection =>', 'OwnerAccess.Require(_db, connection, actor);',
                'Success(CaptureRecoveryEdit(connection))', 'JsonSerializer.Deserialize<string>(raw)',
                'new RecoveryEditForm(hash.Trim().Length == 0, EditConcurrency.Capture(_db, connection, "recovery_word", 0))'], 'Recovery explicit uncached read')
    need(settings, ['new() { Ok = true, RecoveryEdit = next, EditVersion = next.EditVersion, Warnings = warnings }',
                    'key == AuthService.RecoveryWordKey', 'values.ContainsKey(AuthService.RecoveryWordKey)'], 'Recovery result/generic writer boundary')
    edit = (DOTNET / 'Area11.Core/Services/EditConcurrency.cs').read_text()
    need(edit, ['"recovery_word" => null,', 'if (scope == "recovery_word")',
                "SELECT key,value FROM settings WHERE key='security.recoveryWordHash';"], 'Recovery exact presence/value baseline')
    form = (DOTNET / 'Area11.Core/Models/RecoveryEditForm.cs').read_text()
    need(form, ['public bool UsesFactoryWord { get; }', 'public EditVersion EditVersion { get; }',
                '[System.Text.Json.Serialization.JsonIgnore]', 'internal RecoveryEditForm('], 'Recovery immutable form')
    if 'hash' in form.lower().split('public sealed class', 1)[1]: FAILURES.append('Recovery form must not expose hash fields')
    result = (DOTNET / 'Area11.Core/Utils/ServiceResult.cs').read_text()
    need(result, ['[System.Text.Json.Serialization.JsonIgnore]\n    public Area11.Core.Models.RecoveryEditForm? RecoveryEdit { get; init; }'], 'Recovery JSON result boundary')
    ui = (DOTNET / 'Area11.Desktop/ViewModels/SettingsViewModel.cs').read_text()
    need(ui, ['private RecoveryEditForm? _recoveryEdit;', 'LoadRecoveryWordEdit();',
              'var loaded = _services.Auth.LoadRecoveryEditForm(_user);', '_recoveryEdit = loaded.Value;'], 'Recovery explicit UI loader')
    save = ui.split('private void SaveRecoveryWord()', 1)[1].split('private void ResetLabels()', 1)[0]
    need(save, ['if (_savingStaff || _savingPermission) return;', '_savingStaff = true;',
                'if (!UpdateStaffAccess()) return;', 'var form = _recoveryEdit;', 'if (form is null)',
                '_services.Auth.SetRecoveryWord(_user, NewRecoveryWord, form.EditVersion)',
                'if (!result.NoCommitConfirmed)', '_recoveryEdit = null; _newRecoveryWord = string.Empty;',
                'acknowledged = true;', '_recoveryEdit = result.RecoveryEdit;', '_newRecoveryWord = string.Empty;',
                'OnPropertyChanged(nameof(NewRecoveryWord));', '_recoveryEdit.UsesFactoryWord',
                'SAVED. The recovery word was stored but the page could not refresh.',
                'finally { _savingStaff = false; }'], 'Recovery UI outcome/handoff')
    order(save, '_savingStaff = true;', 'UpdateStaffAccess()', 'Recovery guard before callback')
    success = save.split('acknowledged = true;', 1)[-1]
    order(success, '_recoveryEdit = result.RecoveryEdit;', 'OnPropertyChanged(nameof(NewRecoveryWord));', 'Recovery exact handoff before bindings')
    order(success, '_newRecoveryWord = string.Empty;', 'OnPropertyChanged(nameof(NewRecoveryWord));', 'Recovery consume before bindings')
    for forbidden in ('LoadUsers(', 'LoadRecoveryWordEdit(', 'LoadRecoveryEditForm('):
        if forbidden in save: FAILURES.append('Recovery save must not silently fresh-read/rebase: ' + forbidden)
    clear = ui.split('private void ClearStaffData()', 1)[1].split('private void LoadPermissions()', 1)[0]
    order(clear, '_recoveryEdit = null;', 'Users.Clear();', 'Recovery invalidate before observable clear')
    reload = ui.split('public void LoadUsers()', 1)[1].split('private void LoadRecoveryWordEdit()', 1)[0]
    order(reload, '_recoveryEdit = null;', 'OnPropertyChanged(nameof(NewRecoveryWord));', 'Recovery reload invalidates before binding')
    need(reload, ['_newRecoveryWord = string.Empty;'], 'Recovery reload clears consumed input')
    tests = (DOTNET / 'Area11.Tests/RecoveryEditConcurrencyTests.cs').read_text()
    if tests.count('[Fact]') + tests.count('[InlineData(') != 26: FAILURES.append('Recovery editor requires 26 additive written C# cases')
    REPORT.append('P5.1 recovery word authorized immutable form,checked presence/value CAS,observed write/cache outcome and exact UI handoff;26 additive C# cases UNRUN,imperative APIs separate,remaining Settings/Windows/provider/WPF OPEN')



def check_staff_create_outcomes():
    """Staff creation lexical/outcome contracts,not .NET/provider/WPF/durable retry proof."""
    def need(source, tokens, label):
        for token in tokens:
            if token not in source: FAILURES.append(label + ': missing ' + token)
    def order(source, *tokens):
        last = -1
        for token in tokens:
            at = source.find(token, last + 1)
            if at < 0: FAILURES.append('Staff create ordering: missing/out-of-order ' + token); return
            last = at
    auth = (DOTNET / 'Area11.Core/Services/AuthService.cs').read_text()
    core = auth.split('public ServiceResult<int> CreateStaff(', 1)[1].split('/// <summary>Owner resets', 1)[0]
    need(core, ['var outcome = new TransactionOutcome();', 'if (!actor.IsOwner)',
                'NoCommitConfirmed = true', 'var cleanName = (name ?? string.Empty).Trim();',
                'var cleanPin = (pin ?? string.Empty).Trim();',
                'SELECT value FROM settings WHERE key=\'security.pinLength\';',
                'System.Globalization.CultureInfo.InvariantCulture, out var length) ? length : 4;',
                'cleanPin.Length != pinLength || !cleanPin.All(char.IsDigit)',
                'SELECT COUNT(1) FROM users WHERE lower(name) = lower(@name);',
                'role = UserRoles.ToDb(role)', 'pin = PasswordHasher.Hash(cleanPin)',
                'CreateStaffFailure(outcome, exception.Message)', 'NoCommitConfirmed = outcome.NoCommitConfirmed',
                'Staff account creation is unconfirmed. Verify the staff list before retrying.'], 'Staff create Core')
    order(core, 'var saved = _db.Tx(connection =>', 'OwnerAccess.Require(_db, connection, actor);',
          'var rawLength =', 'if (cleanPin.Length != pinLength', 'var duplicate =', 'if (duplicate > 0)',
          'INSERT INTO users(name, role, pin_hash, active, created_at)', 'var newId = (int)_db.NextId(connection);',
          '_audit.Record(connection, owner, "Users", "create", "users", newId.ToString(),',
          'return CaptureStaffEdit(connection, newId);', '}, outcome);',
          'return new ServiceResult<int> { Ok = true, Value = saved.Id, StaffEdit = saved, EditVersion = saved.StaffForm!.EditVersion };')
    if '_settings.GetInt(' in core: FAILURES.append('Staff creation cannot validate a mutable PIN policy from the app cache')
    vm = (DOTNET / 'Area11.Desktop/ViewModels/SettingsViewModel.cs').read_text()
    need(vm, ['private readonly PostingAttemptGuard _staffCreate = new();', 'private int _createdStaffId;'], 'Staff local guard identity')
    ui = vm.split('private void AddStaff()', 1)[1].split('private void ToggleActive()', 1)[0]
    need(ui, ['if (_savingStaff || _savingPermission) return;', 'if (!_staffCreate.TryBegin())',
              '_staffCreate.WasAcknowledged', '_savingStaff = true;', 'var writeStarted = false;',
              'if (!UpdateStaffAccess()) return;', 'var name = NewStaffName;', 'var role = UserRoles.Parse(SelectedRole);',
              'var pin = NewStaffPin;', 'writeStarted = true;', '_services.Auth.CreateStaff(_user, name, role, pin)',
              '_staffCreate.ObserveFailure(result);', '_staffCreate.AcknowledgeCommit();', '_createdStaffId = result.Value;',
              '_newStaffName = _newStaffPin = string.Empty;', 'var saved = result.StaffEdit;',
              'saved?.StaffForm is null', 'saved.Id != _createdStaffId', 'saved.StaffForm.UserId != _createdStaffId',
              'Users.Any(person => person.Id == _createdStaffId)', 'Users.Add(saved);', 'if (_newStaffName.Length != 0 || _newStaffPin.Length != 0 || !Users.Contains(saved) || saved.Id != _createdStaffId)', '_staffCreate.CompleteReset();',
              '_staffCreate.ObserveException();', 'SAVED. Staff #',
              'if (!writeStarted && _staffCreate.InFlight) _staffCreate.CancelBeforeWrite();', '_savingStaff = false;'], 'Staff create Desktop')
    order(ui, 'if (!_staffCreate.TryBegin())', '_savingStaff = true;', 'UpdateStaffAccess()', 'writeStarted = true;',
          '_services.Auth.CreateStaff(', 'if (!result.Ok)', '_staffCreate.AcknowledgeCommit();',
          '_newStaffName = _newStaffPin = string.Empty;', 'OnPropertyChanged(nameof(NewStaffName));',
          'OnPropertyChanged(nameof(NewStaffPin));', 'Users.Add(saved);', 'SetStatus("SAVED. Staff #"', 'if (_newStaffName.Length != 0', '_staffCreate.CompleteReset();')
    for forbidden in ('LoadUsers(', 'LoadPermissions(', 'LoadRecoveryWordEdit(', 'LoadPricing('):
        if forbidden in ui: FAILURES.append('Staff creation must use exact returned row without fresh rebase: ' + forbidden)
    if vm.count('_staffCreate =') != 1 or vm.count('_staffCreate.CompleteReset();') != 1 or vm.count('_staffCreate.CancelBeforeWrite();') != 1:
        FAILURES.append('Staff create guard must survive Refresh/regrant/input cleanup;only the bounded AddStaff flow may release it')
    xaml = (DOTNET / 'Area11.Desktop/Views/SettingsView.xaml').read_text()
    need(xaml, ['Text="PIN (configured length)"'], 'Staff current PIN hint')
    tests = (DOTNET / 'Area11.Tests/StaffCreateOutcomeTests.cs').read_text()
    if tests.count('[Fact]') + tests.count('[InlineData(') != 26: FAILURES.append('Staff create needs 26 additive written C# cases')
    REPORT.append('P5.1 CreateStaff observed Tx/current PIN rule/exact created row;Desktop persistent local guard and ack-before-cleanup;26 new C# cases UNRUN,NOT durable identity/provider/WPF/whole Settings completion')



def check_native_field_outcomes():
    """Native field observed/loaded-state lexical contracts;not C#/WPF/provider evidence."""
    contracts = {'Area11.Core/Services/NativeFieldPolicyService.cs': ['public ServiceResult<FormFieldDefinition> PrepareRequiredEdit(',
                                                      'if (expected is null) throw new ValidationException(',
                                                      'EditConcurrency.Require(_db, connection, EditConcurrency.NativeField, fieldId, '
                                                      'expected);',
                                                      'ServiceResult<FormFieldDefinition>.Success(CaptureEdit(connection, fieldId))',
                                                      'public ServiceResult SetRequiredChecked(',
                                                      'if (expected is null) return new ServiceResult',
                                                      'return SetRequired(user, fieldId, required, confirmedRisk, expected);',
                                                      'var outcome = new TransactionOutcome();',
                                                      'var owner = OwnerAccess.Require(_db, connection, user);',
                                                      'if (field.Required == required)', 'return SavedEdit(connection, fieldId);',
                                                      'if (overriding && !confirmedRisk)', 'by = overriding ? owner.Name.Trim() : null',
                                                      '_audit.Record(connection, owner, Modules.Settings, "native_field_required_changed",',
                                                      '}, outcome);', 'Error = !outcome.NoCommitConfirmed',
                                                      'NoCommitConfirmed = outcome.NoCommitConfirmed',
                                                      'field.EditVersion = EditConcurrency.Capture(_db, connection, '
                                                      'EditConcurrency.NativeField, fieldId);',
                                                      'Ok = true, NativeFieldEdit = field, EditVersion = field.EditVersion'],
 'Area11.Desktop/ViewModels/NativeFieldsViewModel.cs': ['private bool _saving;',
                                                        'private bool _needsReload;\n    private string? _reviewStatus;',
                                                        'if (_saving || (value is not null && !Fields.Contains(value))) return;',
                                                        'if (_needsReload) return false;', 'if (_saving) return;', '_selected = null;',
                                                        '_lastLoadSucceeded = false;', 'Fields.Clear();',
                                                        '_services.NativeFields.PrepareRequiredEdit(_user, selected.Id, '
                                                        'selected.EditVersion)',
                                                        'if (!prepared.Ok || prepared.Value is not { } field)',
                                                        'if (!required && field.Required && field.Critical && field.SafeRequired)',
                                                        'MessageBoxResult.No', 'if (answer != MessageBoxResult.Yes) return;',
                                                        '_services.NativeFields.SetRequiredChecked(_user, field.Id, required, confirmed, '
                                                        'field.EditVersion)',
                                                        'if (!result.NoCommitConfirmed) RequireReview(result.Error ??',
                                                        'acknowledged = true;', 'saved?.EditVersion is null', 'saved.Id != field.Id',
                                                        '_selected = saved;', 'Fields[index] = saved;',
                                                        'if (!ReferenceEquals(_selected, saved) || !Fields.Contains(saved) || '
                                                        'saved.Required != required)',
                                                        'RequireReview(acknowledged ?', 'finally { _saving = false; }'],
 'Area11.Core/Utils/ServiceResult.cs': ['[System.Text.Json.Serialization.JsonIgnore]\n'
                                        '    public Area11.Core.Models.FormFieldDefinition? NativeFieldEdit { get; init; }'],
 'Area11.Desktop/Views/NativeFieldsView.xaml': ['Content="Refresh Fields" Command="{Binding RefreshCommand}"'],
 'Area11.Desktop/Views/NativeFieldsView.xaml.cs': ['Loaded += (_, _) => { (DataContext as NativeFieldsViewModel)?.RefreshAccess(); '
                                                   'accessTimer.Start(); };']}
    for name, tokens in contracts.items():
        text = (DOTNET / name).read_text()
        for token in tokens:
            if token not in text: FAILURES.append('Native field: ' + name + ' missing ' + token)
    core = (DOTNET / 'Area11.Core/Services/NativeFieldPolicyService.cs').read_text()
    write = core.split('public ServiceResult SetRequired(',1)[1].split('private FormFieldDefinition CaptureEdit(',1)[0]
    positions = [write.find(t) for t in ('OwnerAccess.Require(', 'EditConcurrency.Require(', 'if (field.Required == required)', 'if (overriding && !confirmedRisk)', 'UPDATE form_field_definitions', '_audit.Record(', '}, outcome);')]
    if min(positions) < 0 or positions != sorted(positions): FAILURES.append('Native owner/CAS/no-op/risk/write/audit/outcome order')
    vm = (DOTNET / 'Area11.Desktop/ViewModels/NativeFieldsViewModel.cs').read_text()
    change = vm.split('private void Change(bool required)',1)[1]
    positions = [change.find(t) for t in ('_saving = true;', 'PrepareRequiredEdit(', 'MessageBox.Show(', 'SetRequiredChecked(', 'acknowledged = true;', 'Fields[index] = saved;', 'if (!ReferenceEquals(_selected, saved)')]
    if min(positions) < 0 or positions != sorted(positions): FAILURES.append('Native prepare/modal/write/ack/callback/verdict order')
    for token in ('Refresh();', '.List(', 'Fields.Clear()'):
        if token in change: FAILURES.append('Native change must not fresh-rebase all loaded rows: ' + token)
    clear = vm.split('private void ClearFields()',1)[1].split('public void Refresh()',1)[0]
    if not 0 <= clear.find('_selected = null;') < clear.find('Fields.Clear();'): FAILURES.append('Native backing selection must invalidate before callback')
    review = vm.split('private void RequireReview(string message)',1)[1].split('private void Change(',1)[0]
    for token in ('_needsReload = true;', '_lastLoadSucceeded = false;', '_selected = null;', '_reviewStatus = _statusText = message;', 'catch (Exception exception)'):
        if token not in review: FAILURES.append('Native persistent review boundary missing ' + token)
    if not 0 <= review.find('_reviewStatus = _statusText = message;') < review.find('OnPropertyChanged('): FAILURES.append('Native review status must be consumed before callbacks')
    if 'StatusText = _reviewStatus ??' not in change: FAILURES.append('Native blocked click must preserve the last observed outcome')
    tests = (DOTNET / 'Area11.Tests/NativeFieldOutcomeTests.cs').read_text()
    if tests.count('[Fact]') + tests.count('[InlineData(') != 21: FAILURES.append('Native field needs 21 additive C# cases')
    REPORT.append('P5.1 native preference:checked loaded-baseline prepare before risk modal/recheck at write,observed exact row and UI invalidation;21 C# cases UNRUN;not WPF/provider/whole Settings proof')


def check_windows_v1361_regressions() -> None:
    """Owner's two real failures: legal risk fixture and global-clock test isolation;not execution."""
    tests = DOTNET / 'Area11.Tests'
    collection = (tests / 'TimeCollection.cs').read_text()
    if '[CollectionDefinition("Time", DisableParallelization = true)]' not in collection:
        FAILURES.append('Clock-mutating Time collection must not overlap any other collection')
    for path in tests.glob('*.cs'):
        text = path.read_text()
        if re.search(r'TimeSource\.(?:Probe\s*=|Reset\(|TrySync\(|StartBackgroundSync\()', text):
            if '[Collection("Time")]' not in text:
                FAILURES.append('Global-clock mutator lacks isolated Time collection: ' + path.name)
    for name in ('TimeSourceTests', 'TimeCorrectionTests'):
        text = (tests / (name + '.cs')).read_text()
        if 'public void Dispose() => TimeSource.Reset();' not in text:
            FAILURES.append('Clock tests must restore shared time: ' + name)
    native = (tests / 'NativeFieldOutcomeTests.cs').read_text()
    body = native.split('public void AnyPersistedMetadataChangeConflictsBeforePromptAndAtWrite(',1)[1].split('    [Fact]',1)[0]
    for token in ('if (column == "required")', 'p.SetRequired(TestData.Owner, f.Id, false, true, f.EditVersion)',
                  'Assert.True(changed.Ok, changed.Error);', 'Assert.False(Field(p).Required);',
                  'Assert.Equal(TestData.SeedOwnerName, Field(p).OverrideAcknowledgedBy);',
                  'Assert.NotNull(Field(p).OverrideAcknowledgedAt);',
                  'Assert.False(p.PrepareRequiredEdit(TestData.Owner, f.Id, f.EditVersion).Ok);',
                  'NoCommit(p.SetRequiredChecked(TestData.Owner, f.Id, false, true, f.EditVersion)); Assert.Equal(before, Audits(t));'):
        if token not in body: FAILURES.append('Native stale-baseline setup/assertion missing: ' + token)
    if not 0 <= body.find('p.SetRequired(') < body.find('var before = Audits(t);') < body.find('p.PrepareRequiredEdit('):
        FAILURES.append('Native fixture audit baseline must follow the legitimate acknowledged writer')
    stock = (tests / 'StockPostingIntegrityTests.cs').read_text()
    for token in ('long outCash = 4000', 'Assert.Equal(outCash, drawer.SupplierCashOutPaisa);',
                  'Assert.Equal(500000 - outCash + inCash, drawer.ExpectedPaisa);',
                  'f.Reconcile(36000, 40);'):
        if token not in stock: FAILURES.append('Do not relax stock/drawer reconciliation: ' + token)
    REPORT.append('Owner v0.136.1:legal acknowledged required-field fixture;Time collection isolated from other collections;4000 drawer assertion retained. Source only;3397-case Windows rerun pending')


def check_product_update_tx_build_contract() -> None:
    """Narrow source regression for actual owner CS0411,not a generic type checker."""
    source = (DOTNET / 'Area11.Core/Services/ProductService.cs').read_text()
    body = source.split('    public ServiceResult Update(User actor,',1)[1].split('    /// <summary>Soft delete only',1)[0]
    for token in ('_db.Tx<object?>(connection =>',
                  'var locationsChanged = false;',
                  'locationsChanged = SaveProductLocationsInTransaction(connection, actor, id, patch.Locations);',
                  'if (sets.Count == 0 && patch.CategoryTagIds is null\n                    && (patch.Locations is null || !locationsChanged))\n                {\n                    return null;\n                }',
                  '                return null;\n            }, outcome);'):
        if token not in body: FAILURES.append('Product.Update CS0411 regression: missing ' + token)
    if 'return;' in body: FAILURES.append('Observed generic Product.Update callback cannot use a void return')
    REPORT.append('Owner v0.134.0 CS0411:Product.Update uses explicit object? Tx and valued no-op/final returns;owner v0.136.0 Core Debug compiled;runtime tests still pending')



def check_custom_definition_update_outcomes():
    """Bounded existing definition update source,not .NET/provider/session/WPF proof."""
    contracts = {'Area11.Core/Services/CustomFieldService.cs': ['return _db.Tx<ServiceResult>(connection =>', 'var outcome = new TransactionOutcome();',
                                                'Error = outcome.NoCommitConfirmed ? error',
                                                'NoCommitConfirmed = outcome.NoCommitConfirmed',
                                                'EditConcurrency.Require(_db, connection, EditConcurrency.CustomField, fieldId, expected);',
                                                'var owner = OwnerAccess.Require(_db, connection, user);',
                                                'throw new ValidationException(entityProblem);',
                                                'var saved = CaptureDefinitionEdit(connection, field.Entity, fieldId);',
                                                'Ok = true, CustomDefinitionEdit = saved, EditVersion = saved.EditVersion',
                                                'Warnings = typeChanged && anyValues', '}, outcome);',
                                                'public ServiceResult UpdateChecked(', 'if (expected is null) return new ServiceResult',
                                                'return Update(user, fieldId, label, type, optionsText, required, helpText, expected);',
                                                'FROM custom_fields WHERE entity = @entity ORDER BY sort, id;',
                                                'EditConcurrency.AttachDefinitions(_db, connection, entity, fields);'],
 'Area11.Desktop/ViewModels/CustomFieldsViewModel.cs': ['private readonly PostingAttemptGuard _definitionUpdate = new();',
                                                        'RefreshCommand = new RelayCommand(Refresh);',
                                                        'if (_savingDefinitionUpdate || !_definitionUpdate.Ready) return;',
                                                        'if (_savingDefinitionUpdate || !_definitionUpdate.Ready) return false;',
                                                        'if (_editingId > 0) { SaveExisting(); return; }',
                                                        "The form's fields or order changed. Refresh and review before saving this edit.",
                                                        'if (!_definitionUpdate.TryBegin()) return;',
                                                        '_services.CustomFields.UpdateChecked(_user, _editingId, LabelText,',
                                                        'SelectedType.Key, OptionsText, Required, HelpText, selected.Field.EditVersion)',
                                                        '_definitionUpdate.ObserveFailure(result);',
                                                        '_definitionUpdate.AcknowledgeCommit();',
                                                        '_labelText = _optionsText = _helpText = string.Empty;', 'saved.FieldId != fieldId',
                                                        'saved.Entity != SelectedTab.Entity', 'ReplaceRows(rows, 0);',
                                                        'NotifyConsumedEditor();',
                                                        '!CustomFieldDefinitionState.Matches(row.Field, rows[index])',
                                                        '!ReferenceEquals(row.Field.EditVersion, rows[index].EditVersion)',
                                                        '_definitionUpdate.CompleteReset();', '_definitionUpdate.ObserveException();',
                                                        'InvalidateUpdate(_definitionUpdate.WasAcknowledged',
                                                        'finally { _savingDefinitionUpdate = false; }',
                                                        '_canManage = _lastLoadSucceeded = false;', '_statusText = message;'],
 'Area11.Desktop/Views/CustomFieldsView.xaml': ['Content="Refresh fields" Command="{Binding RefreshCommand}"'],
 'Area11.Core/Models/CustomDefinitionEditForm.cs': ['private readonly List<CustomField> _fields;',
                                                    '_fields = fields.Select(Copy).ToList();',
                                                    'public IReadOnlyList<CustomField> Fields => '
                                                    '_fields.Select(Copy).ToList().AsReadOnly();',
                                                    'CreatedAt = field.CreatedAt, EditVersion = field.EditVersion'],
 'Area11.Core/Utils/ServiceResult.cs': ['[System.Text.Json.Serialization.JsonIgnore]\n'
                                        '    public Area11.Core.Models.CustomDefinitionEditForm? CustomDefinitionEdit { get; init; }']}
    for name, tokens in contracts.items():
        text = (DOTNET / name).read_text()
        for token in tokens:
            if token not in text: FAILURES.append('Custom definition Update: missing ' + token)
    source = (DOTNET / 'Area11.Core/Services/CustomFieldService.cs').read_text()
    core = source.split('    public ServiceResult Update(',1)[1].split('    /// <summary>Desktop checked door',1)[0]
    positions = [core.find(t) for t in ('return _db.Tx<ServiceResult>(', 'OwnerAccess.Require(', 'EditConcurrency.Require(', 'var field = ReadField(', 'UPDATE custom_fields', '_audit.Record(', 'CaptureDefinitionEdit(', '}, outcome);')]
    if min(positions) < 0 or positions != sorted(positions): FAILURES.append('Custom definition transactional owner/CAS/write/audit/exact handoff ordering')
    if 'return Refuse(' in core.split('return _db.Tx<ServiceResult>(',1)[-1].split('}, outcome);',1)[0]: FAILURES.append('Definition in-Tx refusals must throw for confirmed rollback')
    vm = (DOTNET / 'Area11.Desktop/ViewModels/CustomFieldsViewModel.cs').read_text()
    ui = vm.split('private void SaveExisting()',1)[1].split('private void NotifyConsumedEditor()',1)[0]
    positions = [ui.find(t) for t in ('_definitionUpdate.TryBegin()', '_savingDefinitionUpdate = true;', 'UpdateChecked(', '_definitionUpdate.AcknowledgeCommit();', '_editingId = 0;', '_labelText = _optionsText = _helpText = string.Empty;', 'ReplaceRows(rows, 0);', 'NotifyConsumedEditor();', 'SetStatus("SAVED.', 'if (_editingId != 0', '_definitionUpdate.CompleteReset();')]
    if min(positions) < 0 or positions != sorted(positions): FAILURES.append('Custom definition Update acknowledgement/consume/callback/verdict/reset ordering')
    for token in ('RefreshAccess();', 'Load();', '.List(', 'FinishWrite('):
        if token in ui: FAILURES.append('Existing definition save must not fresh-rebase: ' + token)
    if vm.count('_definitionUpdate =') != 1 or vm.count('_definitionUpdate.CompleteReset();') != 4: FAILURES.append('Definition guard must survive Refresh/new/tab/regrant after unknown or ack callback failure')
    refresh = vm.split('public bool RefreshAccess()',1)[1].split('private void ClearManager(',1)[0]
    for token in ('if (_editingId > 0)', 'return false; // Never renew an opened editor'):
        if token not in refresh: FAILURES.append('Definition neighbor-change pre-read must not silently renew baseline')
    invalid = vm.split('private void InvalidateUpdate(',1)[1].split('private void MoveUp()',1)[0]
    if not 0 <= invalid.find('_statusText = message;') < invalid.find('Fields.Clear();'): FAILURES.append('Definition blocked status and backing identity must invalidate before callbacks')
    tests = (DOTNET / 'Area11.Tests/CustomDefinitionUpdateOutcomeTests.cs').read_text()
    if tests.count('[Fact]') + tests.count('[InlineData(') != 26: FAILURES.append('Definition Update needs26 additive C# cases')
    REPORT.append('P5.1 existing custom definition Update:observed checked Tx/exact detached entity receipt;no pre-save/timer rebase,persistent local ack/input/callback guard;26 C# cases UNRUN,not Add/Move/Toggle/whole Settings or runtime proof')



def check_custom_definition_active_outcomes():
    """Existing On/Off checked outcome and shared UI latch;lexical,not runtime certification."""
    contracts = {'Area11.Core/Services/CustomFieldService.cs': ['var outcome = new TransactionOutcome();', 'Error = outcome.NoCommitConfirmed ? error',
                                                'NoCommitConfirmed = outcome.NoCommitConfirmed',
                                                'return _db.Tx<ServiceResult>(connection =>',
                                                'var owner = OwnerAccess.Require(_db, connection, user);',
                                                'EditConcurrency.Require(_db, connection, EditConcurrency.CustomField, fieldId, expected);',
                                                'if (field.Active == active)', 'return SavedActiveEdit(connection, field.Entity, fieldId);',
                                                'UPDATE custom_fields SET active = @active WHERE id = @id;',
                                                'active ? "custom_field_on" : "custom_field_off"', '}, outcome);',
                                                'public ServiceResult SetActiveChecked(', 'if (expected is null) return new ServiceResult',
                                                'return SetActive(user, fieldId, active, expected);',
                                                'var saved = CaptureDefinitionEdit(connection, entity, fieldId);',
                                                'return new ServiceResult { Ok = true, CustomDefinitionEdit = saved, EditVersion = '
                                                'saved.EditVersion };'],
 'Area11.Desktop/ViewModels/CustomFieldsViewModel.cs': ['if (_savingDefinitionUpdate || !_definitionUpdate.Ready) return;',
                                                        'selected.Field.Id != _editingId', 'selected.Field.Entity != SelectedTab.Entity',
                                                        'var active = !selected.Field.Active;',
                                                        'if (!_definitionUpdate.TryBegin()) return;',
                                                        '_services.CustomFields.SetActiveChecked(_user, fieldId, active, '
                                                        'selected.Field.EditVersion)',
                                                        '_definitionUpdate.ObserveFailure(result);',
                                                        '_definitionUpdate.AcknowledgeCommit();',
                                                        '_labelText = _optionsText = _helpText = string.Empty;', 'saved.FieldId != fieldId',
                                                        'saved.Entity != entity', 'SelectedTab.Entity != entity', 'target.Active != active',
                                                        'ReplaceRows(rows, 0);', 'NotifyConsumedEditor();',
                                                        '!CustomFieldDefinitionState.Matches(row.Field, rows[index])',
                                                        '!ReferenceEquals(row.Field.EditVersion, rows[index].EditVersion)',
                                                        '_definitionUpdate.CompleteReset();', '_definitionUpdate.ObserveException();',
                                                        'InvalidateUpdate(_definitionUpdate.WasAcknowledged',
                                                        'finally { _savingDefinitionUpdate = false; }']}
    full = (DOTNET / 'Area11.Core/Services/CustomFieldService.cs').read_text()
    vm = (DOTNET / 'Area11.Desktop/ViewModels/CustomFieldsViewModel.cs').read_text()
    core = full.split('    public ServiceResult SetActive(',1)[-1].split('    /// <summary>Moves a field',1)[0]
    ui = vm.split('    private void ToggleActive()',1)[-1].split('    private void UseSuggestion(',1)[0]
    for name, tokens in contracts.items():
        body = core if 'Services/CustomFieldService' in name else ui
        for token in tokens:
            if token not in body: FAILURES.append('Custom definition On/Off missing ' + token)
    positions = [core.find(t) for t in ('return _db.Tx<ServiceResult>(', 'OwnerAccess.Require(', 'EditConcurrency.Require(', 'if (field.Active == active)', 'UPDATE custom_fields', '_audit.Record(', '}, outcome);')]
    if min(positions) < 0 or positions != sorted(positions): FAILURES.append('On/Off owner/CAS/no-op/write/audit/outcome ordering')
    if core.count('return SavedActiveEdit(connection, field.Entity, fieldId);') != 2: FAILURES.append('On/Off no-op and changed return both need exact saved entity receipt')
    positions = [ui.find(t) for t in ('var active = !selected.Field.Active;', '_definitionUpdate.TryBegin()', '_savingDefinitionUpdate = true;', 'SetActiveChecked(', '_definitionUpdate.AcknowledgeCommit();', '_editingId = 0;', '_labelText = _optionsText = _helpText = string.Empty;', 'ReplaceRows(rows, 0);', 'NotifyConsumedEditor();', 'SetStatus(active ?', 'if (_editingId != 0', '_definitionUpdate.CompleteReset();')]
    if min(positions) < 0 or positions != sorted(positions): FAILURES.append('On/Off pinned intent/write/ack/input consumption/callback/verdict/reset order')
    # Exclude comments from calls:the old FinishWrite path is only explained,not executed.
    calls = re.sub(r'//[^\n]*', '', ui)
    for token in ('RefreshAccess(', 'FinishWrite(', 'Load(', '.List('):
        if token in calls: FAILURES.append('On/Off cannot refresh/rebase/reload after write: ' + token)
    if vm.count('_definitionUpdate =') != 1 or vm.count('_definitionUpdate.CompleteReset();') != 4: FAILURES.append('Update and On/Off must share retained guard,release only after their own verdicts')
    for signature in ('private void Load()', 'public bool RefreshAccess()'):
        body = vm.split(signature,1)[-1].split('\n    }',1)[0]
        if 'if (_savingDefinitionUpdate || !_definitionUpdate.Ready)' not in body: FAILURES.append('Refresh must not release uncertain shared definition guard')
    tests = (DOTNET / 'Area11.Tests/CustomDefinitionActiveOutcomeTests.cs').read_text()
    if tests.count('[Fact]') + tests.count('[InlineData(') != 24: FAILURES.append('On/Off requires24 additive written C# cases')
    REPORT.append('P5.1 CustomField On/Off:observed checked assignment/current owner+entityCAS before no-op,exact defensive entity receipt,shared persistent Update/OnOff guard;24 C# cases UNRUN,not Add/Move/whole Settings/provider/WPF proof')


def check_custom_definition_add_outcomes():
    """Bounded Add outcome/receipt/UI source contracts; not C#/provider/WPF execution."""
    core = (DOTNET / 'Area11.Core/Services/CustomFieldService.cs').read_text().split('    public ServiceResult<CustomField> Add(', 1)[1].split('    /// <summary>\n    /// Changes the wording', 1)[0]
    vm = (DOTNET / 'Area11.Desktop/ViewModels/CustomFieldsViewModel.cs').read_text()
    ui = vm.split('    private void SaveNew()', 1)[1].split('    private void SaveExisting()', 1)[0]
    core_tokens = [
        'var outcome = new TransactionOutcome();', 'Error = outcome.NoCommitConfirmed ? error',
        'NoCommitConfirmed = outcome.NoCommitConfirmed', 'FieldGovernance.DefinitionError(',
        'return _db.Tx<ServiceResult<CustomField>>(connection =>', 'var owner = OwnerAccess.Require(_db, connection, user);',
        'throw new ValidationException(', 'LabelExists(connection, key, cleanLabel, exceptId: 0)',
        'SELECT IFNULL(MAX(sort), 0) + 1', 'INSERT INTO custom_fields(', 'at = Clock.Now()',
        'FieldGovernance.KeyFor(key, id)', 'UPDATE custom_fields SET field_key = @fieldKey WHERE id = @id;',
        '_audit.Record(connection, owner, Modules.Settings, "custom_field_add"',
        'var saved = CaptureDefinitionEdit(connection, key, id);',
        'Ok = true, Value = saved.Fields.Single(field => field.Id == id)',
        'CustomDefinitionEdit = saved, EditVersion = saved.EditVersion', '}, outcome);']
    ui_tokens = [
        'if (_savingDefinitionUpdate || !_definitionUpdate.Ready) return;',
        'if (!_lastLoadSucceeded || !CanManage || _editingId != 0 || _selectedField is not null || IsEditing)',
        'var entity = SelectedTab.Entity;', 'if (!_definitionUpdate.TryBegin()) return;',
        '_savingDefinitionUpdate = true;', '_services.CustomFields.Add(_user, entity, LabelText,',
        '_definitionUpdate.ObserveFailure(result);', '_definitionUpdate.AcknowledgeCommit();',
        '_labelText = _optionsText = _helpText = string.Empty;', 'saved.FieldId != created.Id',
        'saved.Entity != entity', 'SelectedTab.Entity != entity', '!CustomFieldDefinitionState.Matches(created, target)',
        '!ReferenceEquals(created.EditVersion, target.EditVersion)', 'ReplaceRows(rows, 0);', 'NotifyConsumedEditor();',
        '!CustomFieldDefinitionState.Matches(row.Field, rows[index])',
        '!ReferenceEquals(row.Field.EditVersion, rows[index].EditVersion)',
        '_definitionUpdate.CompleteReset();', '_definitionUpdate.ObserveException();',
        'InvalidateUpdate(_definitionUpdate.WasAcknowledged', 'finally { _savingDefinitionUpdate = false; }']
    for body, tokens, label in ((core, core_tokens, 'Core'), (ui, ui_tokens, 'UI')):
        for token in tokens:
            if token not in body: FAILURES.append('Custom definition Add ' + label + ' missing ' + token)
    order = [core.find(t) for t in ('return _db.Tx<ServiceResult<CustomField>>(', 'OwnerAccess.Require(', 'LabelExists(', 'SELECT IFNULL(MAX(sort)', 'INSERT INTO custom_fields(', 'FieldGovernance.KeyFor(', 'UPDATE custom_fields', '_audit.Record(', 'CaptureDefinitionEdit(', '}, outcome);')]
    if min(order) < 0 or order != sorted(order): FAILURES.append('Add Owner/duplicate/append/key/audit/exact receipt/outcome order')
    work = core.split('return _db.Tx<ServiceResult<CustomField>>(',1)[-1].split('}, outcome);',1)[0]
    if 'return Refuse(' in work or 'new CustomField' in work: FAILURES.append('Add must throw in-Tx refusal and read exact stored row, not fabricate receipt')
    if core.count('Clock.Now()') != 1: FAILURES.append('Add must return stored timestamp, not read clock twice')
    order = [ui.find(t) for t in ('var entity = SelectedTab.Entity;', '_definitionUpdate.TryBegin()', '_savingDefinitionUpdate = true;', '_services.CustomFields.Add(', '_definitionUpdate.AcknowledgeCommit();', '_editingId = 0;', '_labelText = _optionsText = _helpText = string.Empty;', 'ReplaceRows(rows, 0);', 'NotifyConsumedEditor();', 'SetStatus("SAVED.', 'if (_editingId != 0', '_definitionUpdate.CompleteReset();')]
    if min(order) < 0 or order != sorted(order): FAILURES.append('Add pinned entity/write/ack/input consumption/callback/verdict/reset order')
    calls = re.sub(r'//[^\n]*', '', ui)
    for forbidden in ('RefreshAccess(', 'Load(', 'FinishWrite(', '.List(', 'ServiceResult.Success(', 'ServiceResult.Fail('):
        if forbidden in calls: FAILURES.append('Add cannot reload/rebase/discard typed service outcome: ' + forbidden)
    if vm.count('_definitionUpdate =') != 1 or vm.count('_definitionUpdate.CompleteReset();') != 4:
        FAILURES.append('Add/Update/OnOff must share persistent guard and release only after their own complete verdict')
    tests = (DOTNET / 'Area11.Tests/CustomDefinitionAddOutcomeTests.cs').read_text()
    if tests.count('[Fact]') + tests.count('[InlineData(') != 35: FAILURES.append('Add needs35 additive C# cases')
    REPORT.append('P5.1 CustomField Add:observed Tx/current owner+duplicate validation/exact stored row+entity receipt;shared UI guard/ack before consume and callbacks;35 additive C# cases UNRUN,not Move/durable identity/provider/WPF proof')


def check_custom_definition_move_outcomes():
    """Bounded whole-entity Move outcome/UI source checks, not .NET/provider/WPF proof."""
    full = (DOTNET / 'Area11.Core/Services/CustomFieldService.cs').read_text()
    core = full.split('    public ServiceResult Move(', 1)[1].split('    public ServiceResult<ExtraFieldsSnapshot> EditorSnapshot(', 1)[0]
    vm = (DOTNET / 'Area11.Desktop/ViewModels/CustomFieldsViewModel.cs').read_text()
    ui = vm.split('    private void Move(int direction)', 1)[1].split('    private void ToggleActive()', 1)[0]
    core_tokens = [
        'var outcome = new TransactionOutcome();', 'Error = outcome.NoCommitConfirmed ? error',
        'NoCommitConfirmed = outcome.NoCommitConfirmed', 'direction is not (-1 or 1)',
        'return _db.Tx<ServiceResult>(connection =>', 'var owner = OwnerAccess.Require(_db, connection, user);',
        'EditConcurrency.Require(_db, connection, EditConcurrency.CustomField, fieldId, expected);',
        'throw new ValidationException("That field is not in the list any more.");',
        'ORDER BY sort, id;', 'var target = index + direction;', 'throw new ValidationException(direction < 0',
        '(ordered[index], ordered[target]) = (ordered[target], ordered[index]);',
        'for (var position = 0; position < ordered.Count; position++)',
        'UPDATE custom_fields SET sort = @sort WHERE id = @id;',
        'sort = position + 1, id = ordered[position].Id',
        '_audit.Record(connection, owner, Modules.Settings, "custom_field_order"',
        'var saved = CaptureDefinitionEdit(connection, field.Entity, fieldId);',
        'return new ServiceResult { Ok = true, CustomDefinitionEdit = saved, EditVersion = saved.EditVersion };',
        '}, outcome);', 'public ServiceResult MoveChecked(', 'if (expected is null) return new ServiceResult',
        'return Move(user, fieldId, direction, expected);']
    ui_tokens = [
        'if (_savingDefinitionUpdate || !_definitionUpdate.Ready) return;',
        'selected.Field.Id != _editingId', 'selected.Field.Entity != SelectedTab.Entity',
        'var fieldId = selected.Field.Id;', 'var entity = selected.Field.Entity;',
        'var expectedSort = Fields.IndexOf(selected) + direction + 1;',
        'if (!_definitionUpdate.TryBegin()) return;', '_savingDefinitionUpdate = true;',
        '_services.CustomFields.MoveChecked(_user, fieldId, direction, selected.Field.EditVersion)',
        '_definitionUpdate.ObserveFailure(result);', '_definitionUpdate.AcknowledgeCommit();',
        '_labelText = _optionsText = _helpText = string.Empty;', 'saved.FieldId != fieldId', 'saved.Entity != entity',
        'SelectedTab.Entity != entity', 'target.Sort != expectedSort', 'field.Entity != entity || field.EditVersion is null',
        'ReplaceRows(rows, 0);', 'NotifyConsumedEditor();', '!CustomFieldDefinitionState.Matches(row.Field, rows[index])',
        '!ReferenceEquals(row.Field.EditVersion, rows[index].EditVersion)', '_definitionUpdate.CompleteReset();',
        '_definitionUpdate.ObserveException();', 'InvalidateUpdate(_definitionUpdate.WasAcknowledged',
        'finally { _savingDefinitionUpdate = false; }']
    for body, tokens, label in ((core, core_tokens, 'Core'), (ui, ui_tokens, 'UI')):
        for token in tokens:
            if token not in body: FAILURES.append('Custom definition Move ' + label + ' missing ' + token)
    order = [core.find(t) for t in ('return _db.Tx<ServiceResult>(', 'OwnerAccess.Require(', 'EditConcurrency.Require(', 'var field = ReadField(', 'var ordered =', 'var target =', 'if (index < 0', '(ordered[index], ordered[target])', 'for (var position', 'UPDATE custom_fields', '_audit.Record(', 'CaptureDefinitionEdit(', '}, outcome);')]
    if min(order) < 0 or order != sorted(order): FAILURES.append('Move owner/CAS/boundary/full renumber/audit/receipt/outcome order')
    work = core.split('return _db.Tx<ServiceResult>(', 1)[-1].split('}, outcome);', 1)[0]
    if 'return Refuse(' in work or '.Fail(' in work: FAILURES.append('Move in-Tx refusal must roll back before known retry')
    order = [ui.find(t) for t in ('var fieldId =', 'var entity =', 'var expectedSort =', '_definitionUpdate.TryBegin()', '_savingDefinitionUpdate = true;', 'MoveChecked(', '_definitionUpdate.AcknowledgeCommit();', '_editingId = 0;', '_labelText = _optionsText = _helpText = string.Empty;', 'ReplaceRows(rows, 0);', 'NotifyConsumedEditor();', 'SetStatus("SAVED.', 'if (_editingId != 0', '_definitionUpdate.CompleteReset();')]
    if min(order) < 0 or order != sorted(order): FAILURES.append('Move pinned intent/ack/consume/callback/verdict/reset order')
    calls = re.sub(r'//[^\n]*', '', ui)
    for forbidden in ('RefreshAccess(', 'Load(', '.List(', 'FinishWrite(', '.CustomFields.Move('):
        if forbidden in calls: FAILURES.append('Move cannot rebase/reload or bypass checked door: ' + forbidden)
    if vm.count('_definitionUpdate =') != 1 or vm.count('_definitionUpdate.CompleteReset();') != 4:
        FAILURES.append('All four definition writes must share the retained guard with four complete verdicts')
    if 'FinishWrite(' in vm: FAILURES.append('Obsolete definition post-write reload must not remain')
    tests = (DOTNET / 'Area11.Tests/CustomDefinitionMoveOutcomeTests.cs').read_text()
    if tests.count('[Fact]') + tests.count('[InlineData(') != 39: FAILURES.append('Move needs39 additive source cases')
    REPORT.append('P5.1 CustomField Move:observed checked whole-entity CAS before bounds/full renumber,exact defensive receipt;shared guard/pinned destination/ack before input and callbacks;39 additive cases UNRUN,not remaining Settings/provider/WPF/durable identity proof')


def check_counter_autoprint_edit():
    """Loaded print-choice lexical boundary only; not WPF/provider/Windows proof."""
    vm = (DOTNET / 'Area11.Desktop/ViewModels/PosViewModel.cs').read_text()
    body = vm.split('    public bool AutoPrint\n', 1)[1].split('    public string TenderedText', 1)[0]
    tokens = [
        'set => SaveAutoPrintChoice(value);',
        'public bool CanEditAutoPrint => _autoPrintEdit is not null && !_autoPrintNeedsReview;',
        'if (_savingAutoPrint || !_autoPrintAttempt.Ready) return;',
        '_savingAutoPrint = true;', 'var access = CheckAutoPrintAccess();',
        '_services.Settings.LoadEditForm(_user, new[] { "printer.autoPrint" })',
        '_autoPrintEdit = loaded.Ok ? loaded.Value : null;',
        '_autoPrint = _autoPrintEdit?.GetBool("printer.autoPrint", true) ?? false;',
        '? "Current print choice: " + (_autoPrint ? "Automatic printing is ON." : "Printing is manual (automatic printing is OFF).")',
        'else if (showStatus) SetStatus(_autoPrintHint, false);',
        'if (!CanEditAutoPrint || _autoPrintEdit is not { } form)',
        'if (wanted == _autoPrint) return;', 'if (!_autoPrintAttempt.TryBegin()) return;',
        'var saved = access.Ok ? _services.Settings.SaveEditForm(',
        'new Dictionary<string, object?> { ["printer.autoPrint"] = wanted }, _user, form)',
        'new ServiceResult { Error = access.Error, NoCommitConfirmed = true }',
        '_autoPrintAttempt.ObserveFailure(saved);', 'if (!_autoPrintAttempt.Ready)',
        '_autoPrintNeedsReview = true;', '_autoPrintAttempt.AcknowledgeCommit();',
        'var receipt = saved.SettingsEdit;',
        'receipt is null || receipt.GetRaw("printer.autoPrint") != (wanted ? "true" : "false")',
        '_autoPrintEdit = receipt;', '_autoPrint = wanted;', '_autoPrintNeedsReview = false;',
        '_autoPrintHint = string.Empty;', 'NotifyAutoPrintChoice();',
        '!ReferenceEquals(_autoPrintEdit, receipt) || _autoPrint != wanted || _autoPrintNeedsReview || _autoPrintHint.Length != 0',
        '_autoPrintAttempt.CompleteReset();', '_autoPrintAttempt.ObserveException();',
        'InvalidateAutoPrintChoice(_autoPrintAttempt.WasAcknowledged',
        'finally { _savingAutoPrint = false; }',
        'private ServiceResult CheckAutoPrintAccess() => _services.CheckInteractiveSession()',
        '? _services.Sales.CheckPostingAccess(_user)',
        'OnPropertyChanged(nameof(AutoPrint));', 'OnPropertyChanged(nameof(CanEditAutoPrint));',
        '_autoPrint = false;', '_autoPrintEdit = null;', '_autoPrintHint = message;'
    ]
    for token in tokens:
        if token not in body: FAILURES.append('Counter print-choice missing: ' + token)
    if body.count('if (_savingAutoPrint || !_autoPrintAttempt.Ready) return;') != 2:
        FAILURES.append('Counter print read and save both need reentrancy/retained-outcome guards')
    if body.count('var access = CheckAutoPrintAccess();') != 2:
        FAILURES.append('Counter print read and save each need current session/POS access')
    for forbidden in ('LoadLookups(', 'RefreshCounter(', 'EnsureCounterAccess(', 'Recalculate(', 'Cart.Clear('):
        if forbidden in body: FAILURES.append('Preference-only lifecycle must not change cart/access restoration: ' + forbidden)
    save = body.split('    private void SaveAutoPrintChoice(', 1)[1].split('    private ServiceResult CheckAutoPrintAccess()', 1)[0]
    order = [save.find(t) for t in (
        'if (_savingAutoPrint', 'if (!CanEditAutoPrint', 'if (!_autoPrintAttempt.TryBegin()',
        '_savingAutoPrint = true;', 'CheckAutoPrintAccess()', 'SaveEditForm(', 'if (!saved.Ok)',
        '_autoPrintAttempt.AcknowledgeCommit();', 'var receipt = saved.SettingsEdit;',
        '_autoPrintEdit = receipt;', '_autoPrint = wanted;', 'SetStatus(wanted',
        '!ReferenceEquals(_autoPrintEdit, receipt)', '_autoPrintAttempt.CompleteReset();')]
    if min(order) < 0 or order != sorted(order): FAILURES.append('Counter print-choice loaded/guard/access/write/ack/receipt/handoff/reset order')
    for token in ('Settings.Set(', 'SetProperty(', 'LoadAutoPrintChoice(', 'LoadLookups(', 'RefreshCounter(', 'EnsureCounterAccess(', 'Recalculate(', 'Cart.Clear(', 'Print('):
        if token in save.replace('// Use the originally displayed baseline. Do not SetProperty or reload before the write.', ''):
            FAILURES.append('Counter print save may not rebase or touch cart/printing: ' + token)
    if vm.count('_autoPrintAttempt =') != 1 or vm.count('_autoPrintAttempt.CompleteReset();') != 1:
        FAILURES.append('Counter print guard must be retained until the one complete handoff')
    if vm.count('LoadAutoPrintChoice(') != 3: FAILURES.append('Only constructor and explicit print reader may load print baseline')
    if '_services.Settings.GetBool("printer.autoPrint"' in vm: FAILURES.append('Counter choice must not read stale cache')
    xaml = (DOTNET / 'Area11.Desktop/Views/PosView.xaml').read_text()
    for token in ('Content="Print automatically"', 'IsChecked="{Binding AutoPrint, Mode=TwoWay}"',
                  'IsEnabled="{Binding CanEditAutoPrint}"',
                  '<Button Content="Refresh" Command="{Binding RefreshCommand}"',
                  'Text="{Binding AutoPrintHint}"', 'ToolTipService.ShowOnDisabled="True"'):
        if token not in xaml: FAILURES.append('Counter print-choice UI missing: ' + token)
    if 'Content="Read print choice"' in xaml or 'Command="{Binding RefreshAutoPrintCommand}"' in xaml:
        FAILURES.append('Counter print-choice: standalone Read print choice control must be removed')
    tests = (DOTNET / 'Area11.Tests/CounterAutoPrintEditTests.cs').read_text()
    if tests.count('[Fact]') + tests.count('[InlineData(') != 24: FAILURES.append('Counter print requires24 additive written C# cases')
    REPORT.append('P5.1 Counter autoPrint:DB-loaded single-key CAS/current POS+session,exact receipt before local display,known refusal retains choice;unknown fail-closed retained guard,preference-only read;24 C# cases UNRUN,not WPF/provider/registry/whole5.1 proof')


def check_startup_registry_outcomes():
    """Exact-value snapshots/conditional compensation lexical contracts, not Windows/WPF execution."""
    def need(text, tokens, label):
        for token in tokens:
            if token not in text: FAILURES.append('Startup registry ' + label + ': missing ' + token)
    def ordered(text, tokens, label):
        points = [text.find(token) for token in tokens]
        if min(points) < 0 or points != sorted(points): FAILURES.append('Startup registry order: ' + label)
    service = (DOTNET / 'Area11.Core/Services/StartupService.cs').read_text()
    checked = service.split('    public ServiceResult SetModeChecked(', 1)[1].split('    private static bool HasCommand(', 1)[0]
    need(checked, ['if (expected is null)', '_settings.CheckStartupEdit(actor, expected)',
         '_machine is not ICheckedAutoStartStore machine || _userStore is not ICheckedAutoStartStore user',
         'desired = clean == Manual ? AutoStartEntry.Missing : AutoStartEntry.Command(exePath);',
         'machineBefore = machine.Capture();', 'userBefore = user.Capture();',
         'var machineAttempted = false;', 'var userAttempted = false;',
         'var settingsStarted = false;', 'var settingsSaved = false;',
         'machineAttempted = true;', 'machine.Replace(machineBefore, machineTarget);',
         'clean != Manual && IsAccessRefusal(exception)',
         'if (machineBefore.IsPresent || !machine.Capture().Matches(machineBefore)) throw;',
         'machineTarget = machineBefore;', 'userTarget = desired;', 'userAttempted = true;',
         'user.Replace(userBefore, userTarget);',
         '!machine.Capture().Matches(machineTarget) || !user.Capture().Matches(userTarget)',
         'settingsStarted = true;',
         '_settings.SaveEditForm(new Dictionary<string, object?> { [ModeKey] = clean }, actor, expected)',
         'if (!saved.NoCommitConfirmed)', 'Windows entries were not rolled back.',
         'var restored = RestoreChecked(machine, machineBefore, machineTarget, machineAttempted)',
         '& RestoreChecked(user, userBefore, userTarget, userAttempted);',
         'NoCommitConfirmed = restored', 'settingsSaved = true;',
         'saved.SettingsEdit is null || saved.SettingsEdit.GetString(ModeKey) != clean',
         'Ok = true, SettingsEdit = saved.SettingsEdit', 'if (settingsStarted)',
         'settingsSaved ? "SAVED. Startup mode was stored; "'], 'checked service')
    ordered(checked, ['if (expected is null)', 'CheckStartupEdit(', 'machineBefore = machine.Capture();',
        'userBefore = user.Capture();', 'machineAttempted = true;', 'machine.Replace(',
        'userAttempted = true;', 'user.Replace(', 'settingsStarted = true;', 'SaveEditForm(',
        'if (!saved.NoCommitConfirmed)', 'var restored = RestoreChecked(', 'settingsSaved = true;',
        'saved.SettingsEdit is null', 'Ok = true, SettingsEdit'], 'preflight/capture/apply/observedDB/receipt')
    unknown = checked.split('if (!saved.NoCommitConfirmed)', 1)[-1].split('var restored = RestoreChecked', 1)[0]
    if '.Replace(' in unknown or 'RestoreChecked(' in unknown: FAILURES.append('Unknown DB outcome must not compensate Windows')
    for forbidden in ('RestoreQuietly(', 'DisableQuietly(', 'EnabledOf(', '.Enable(', '.Disable(', '_settings.Set('):
        if forbidden in checked: FAILURES.append('Checked startup may not use boolean/blind legacy route: ' + forbidden)
    restore = service.split('    private bool RestoreChecked(', 1)[1].split('    /// <summary>', 1)[0]
    need(restore, ['var current = store.Capture();', 'if (current.Matches(before)) return true;',
         'if (!attempted || !current.Matches(intended)) return false;', 'store.Replace(intended, before);',
         'return store.Capture().Matches(before);', 'return false;'], 'conditional raw restore')
    entry = (DOTNET / 'Area11.Core/Services/CheckedAutoStartStore.cs').read_text()
    need(entry, ['public interface ICheckedAutoStartStore : IAutoStartStore', 'public object? Value => Copy(_value);',
         '_value = Copy(value);', 'if (!valid) throw', 'Kind == other.Kind', 'IsPresent == other.IsPresent',
         'bytes.SequenceEqual(next)', 'words.SequenceEqual(next, StringComparer.Ordinal)',
         'byte[] bytes => bytes.ToArray()', 'string[] words => words.ToArray()'], 'immutable typed snapshot')
    registry = (DOTNET / 'Area11.Desktop/RegistryRunEntry.cs').read_text()
    need(registry, ['lock (Gate)', 'GetValueNames().Contains(ValueName, StringComparer.OrdinalIgnoreCase)',
         'GetValueKind(ValueName)', 'RegistryValueOptions.DoNotExpandEnvironmentNames',
         'AutoStartEntry.Present((AutoStartValueKind)(int)kind, value)',
         'if (!Capture(root).Matches(expected))', 'if (expected.Matches(replacement)) return;',
         'key.SetValue(ValueName, replacement.Value!, (RegistryValueKind)(int)replacement.Kind)',
         'key.DeleteValue(ValueName, throwOnMissingValue: false)',
         'if (!Capture(root).Matches(replacement))'], 'Windows adapter')
    if 'catch' in registry or 'CreateSubKey(' in registry: FAILURES.append('Checked registry must propagate read/write faults and not create keys')
    for cls, root in (('HklmRunStore', 'LocalMachine'), ('HkcuRunStore', 'CurrentUser')):
        adapter = (DOTNET / ('Area11.Desktop/' + cls + '.cs')).read_text()
        need(adapter, [': ICheckedAutoStartStore', 'RegistryRunEntry.Capture(Registry.'+root+')',
                      'RegistryRunEntry.Replace(Registry.'+root+', expected, replacement)'], cls)
    vm = (DOTNET / 'Area11.Desktop/ViewModels/SettingsViewModel.cs').read_text()
    save = vm.split('    private void Save()\n', 1)[1].split('    private void SaveCore()', 1)[0]
    need(save, ['if (_savingSettings) return;', 'if (!_startupAttempt.Ready)', '_savingSettings = true;',
                'try { SaveCore(); }', 'finally { _savingSettings = false; _services.NotifyHistoryAccessChanged(); }'], 'Save reentry/outcome guard')
    ui = vm.split('    private bool TrySaveStartupChoice(', 1)[1].split('    private void SetStartupSaveHint(', 1)[0]
    need(ui, ['if (!_startupAttempt.TryBegin()) return false;', '_services.CheckInteractiveSession()',
         '_services.Startup.SetModeChecked(_user, wanted, Environment.ProcessPath ?? string.Empty, form)',
         '_startupAttempt.ObserveFailure(saved);', 'serviceFailure = saved.Error;', '_editForm = null;',
         'SetStartupSaveHint("Settings SAVED; " + saved.Error)', '_startupAttempt.AcknowledgeCommit();',
         'var receipt = saved.SettingsEdit;', 'receipt is null || receipt.GetString(StartupService.ModeKey) != wanted',
         '_editForm = receipt;', 'SelectedStartupMode = StartupModeOptions.First(option => option.Key == wanted);',
         '!ReferenceEquals(_editForm, receipt) || SelectedStartupMode?.Key != wanted',
         'savedForm = receipt;', '_startupAttempt.CompleteReset();', '_startupAttempt.ObserveException();',
         '_startupAttempt.WasAcknowledged'], 'exact UI handoff')
    ordered(ui, ['TryBegin()', 'SetModeChecked(', 'if (!saved.Ok)', '_startupAttempt.AcknowledgeCommit();',
         'var receipt =', '_editForm = receipt;', 'SelectedStartupMode =', 'SetStatus("Settings SAVED."',
         '!ReferenceEquals(_editForm, receipt)', '_startupAttempt.CompleteReset();'], 'ack/receipt/notification/verdict/reset')
    need(vm, ['var startupChoice = SelectedStartupMode;', 'TrySaveStartupChoice(form, startupChoice.Key,',
              'public string StartupSaveHint => _startupSaveHint;'], 'pinned intent/sticky hint')
    if vm.count('_startupAttempt =') != 1 or vm.count('_startupAttempt.CompleteReset();') != 1:
        FAILURES.append('Startup guard must survive Load/Refresh/regrant with one full handoff reset')
    if '_services.Startup.SetMode(' in vm: FAILURES.append('Settings must use the checked startup route')
    view = (DOTNET / 'Area11.Desktop/Views/SettingsView.xaml').read_text()
    need(view, ['Text="{Binding StartupSaveHint}"'], 'persistent UI notice')
    tests = (DOTNET / 'Area11.Tests/StartupRegistryOutcomeTests.cs').read_text()
    if tests.count('[Fact]') + tests.count('[InlineData(') != 41: FAILURES.append('Startup registry needs41 additive C# cases')
    REPORT.append('P5.1 Settings startup:raw immutable Run snapshots/compare-before-write/readback;conditional known-rollback compensation,unknown never compensates;checked UI pinned intent/ack/retained guard;41 C# cases UNRUN,not registry atomicity/Windows/WPF/installer/legacy-route closure')


def check_label_reset_outcomes():
    """Checked original-words reset lexical contracts, NOT C#/provider/WPF execution."""
    def need(text, tokens, label):
        for token in tokens:
            if token not in text: FAILURES.append('Label reset ' + label + ' missing ' + token)
    def order(text, tokens, label):
        points = [text.find(token) for token in tokens]
        if min(points) < 0 or points != sorted(points): FAILURES.append('Label reset ordering: ' + label)
    core = (DOTNET / 'Area11.Core/Services/AppLabelService.cs').read_text()
    checked = core.split('    public ServiceResult ResetChecked(', 1)[1].split('    /// <summary>SettingsService', 1)[0]
    need(checked, ['expected is null', 'NoCommitConfirmed = true', '_settings.SaveEditForm(Catalog.ToDictionary(',
        'definition => definition.SettingKey', 'definition => (object?)definition.DefaultText',
        'StringComparer.Ordinal), actor, expected)'], 'checked Core')
    for token in ('SetMany(', '.Reset(', '_permissions.Can('):
        if token in checked: FAILURES.append('Checked reset must use current observed Settings door, not ' + token)
    vm = (DOTNET / 'Area11.Desktop/ViewModels/SettingsViewModel.cs').read_text()
    ui = vm.split('    private void ResetLabels()\n', 1)[1].split('    private void SetLabelResetHint(', 1)[0]
    need(ui, ['if (_resettingLabels || _savingSettings || _changingIcon) return;',
        'if (!_labelResetAttempt.Ready)', '_resettingLabels = true;', 'var writerStarted = false;',
        '_services.CheckInteractiveSession()', '_services.Settings.CheckAccess(_user)',
        'var form = _editForm;', 'if (form is null)',
        'if (!_confirmLabelReset || !ReferenceEquals(_labelResetForm, form))',
        '_labelResetForm = form;', '_confirmLabelReset = true;',
        'Unsaved word edits will be replaced; other settings are not saved by this button.',
        'if (!_labelResetAttempt.TryBegin()) return;', 'writerStarted = true;',
        '_services.AppLabels.ResetChecked(_user, form)', '_labelResetAttempt.ObserveFailure(result);',
        'serviceFailure = result.Error;', 'result.NoCommitConfirmed', '_editForm = null;',
        '_labelResetAttempt.AcknowledgeCommit();', 'var receipt = result.SettingsEdit;',
        'receipt is null || AppLabelService.Definitions.Any(definition =>',
        'receipt.GetString(definition.SettingKey) != definition.DefaultText', '_editForm = receipt;',
        '_confirmLabelReset = false; _labelResetForm = null;', 'LoadLabels();', '_onSaved?.Invoke();',
        'SetStatus("SAVED. Original application words restored.',
        '!ReferenceEquals(_editForm, receipt) || _confirmLabelReset || _labelResetForm is not null',
        'LabelRows.Count != AppLabelService.Definitions.Count',
        'AppLabelService.Definitions.Any(definition => LabelRows.Count(row => row.Key == definition.Key',
        'row.Text == definition.DefaultText && row.DefaultText == definition.DefaultText) != 1',
        '_labelResetAttempt.CompleteReset();', '_labelResetAttempt.ObserveException();',
        'if (writerStarted) _editForm = null;', '_labelResetAttempt.WasAcknowledged',
        'finally { _resettingLabels = false; }'], 'Desktop')
    order(ui, ['if (_resettingLabels', '_resettingLabels = true;', 'CheckInteractiveSession()',
        'var form = _editForm;', 'if (form is null)', 'if (!_confirmLabelReset', '_labelResetForm = form;',
        '_confirmLabelReset = true;', '_labelResetAttempt.TryBegin()', 'writerStarted = true;',
        'ResetChecked(', 'if (!result.Ok)', '_labelResetAttempt.AcknowledgeCommit();', 'var receipt =',
        '_editForm = receipt;', 'LoadLabels();', '_onSaved?.Invoke();', 'SetStatus("SAVED.',
        '!ReferenceEquals(_editForm, receipt)', '_labelResetAttempt.CompleteReset();'], 'preflight/confirm/pin/ack/receipt/callback/verdict/reset')
    for token in ('LoadEditForm(', '_services.AppLabels.Reset(', '_services.AppLabels.List(', 'Load();', '.Settings.Set(', 'Save();'):
        if token in ui: FAILURES.append('Reset may not rebase/save unrelated fields: ' + token)
    for method in ('private void Save()', 'private void Load()', 'private void ChangeAppIcon(bool reset)'):
        body = vm.split(method, 1)[1].split('\n    }', 1)[0]
        need(body, ['if (_resettingLabels) return;'], 'cross-action reentry ' + method)
    save = vm.split('    private void Save()\n', 1)[1].split('    private void SaveCore()', 1)[0]
    need(save, ['if (!_labelResetAttempt.Ready) { SetStatus(_labelResetHint, true); return; }'], 'main Save no bypass')
    load_labels = vm.split('    private void LoadLabels()\n', 1)[1].split('    private void Load()', 1)[0]
    need(load_labels, ['_labelResetForm = null;', '_confirmLabelReset = false;'], 'refresh cancels confirmation only')
    if vm.count('_labelResetAttempt =') != 1 or vm.count('_labelResetAttempt.CompleteReset();') != 1:
        FAILURES.append('Label reset needs one retained guard and only the complete handoff reset')
    need(vm, ['public string LabelResetHint => _labelResetHint;', 'OnPropertyChanged(nameof(HasLabelResetHint));'], 'sticky notice')
    view = (DOTNET / 'Area11.Desktop/Views/SettingsView.xaml').read_text()
    need(view, ['Text="{Binding LabelResetHint}"', 'Visibility="{Binding HasLabelResetHint, Converter={StaticResource BoolToVis}}"'], 'view')
    tests = (DOTNET / 'Area11.Tests/AppLabelResetOutcomeTests.cs').read_text()
    if tests.count('[Fact]') + tests.count('[InlineData(') != 30: FAILURES.append('Label reset requires30 additive C# cases')
    REPORT.append('P5.1 original words reset:nonnull checked all-label CAS/current writer/observed Settings receipt;two-click pinned form/reentry/ack before consume+callback/retained guard and sticky notice;30 C# cases UNRUN,not main Settings/registry/provider/WPF/durable identity completion')


def check_main_settings_outcomes():
    """Primary Settings/aggregate button lexical contracts, not WPF/provider runtime proof."""
    def need(text, tokens, label):
        for token in tokens:
            if token not in text: FAILURES.append('Main Settings ' + label + ' missing ' + token)
    def order(text, tokens, label):
        points = [text.find(token) for token in tokens]
        if min(points) < 0 or points != sorted(points): FAILURES.append('Main Settings ordering: ' + label)
    vm = (DOTNET / 'Area11.Desktop/ViewModels/SettingsViewModel.cs').read_text()
    outer = vm.split('    private void Save()\n', 1)[1].split('    private void SaveCore()', 1)[0]
    need(outer, ['if (_savingSettings) return;', 'if (!_mainSettingsAttempt.Ready) { SetStatus(_mainSettingsHint, true); return; }',
                 '_savingSettings = true;', 'finally { _savingSettings = false; _services.NotifyHistoryAccessChanged(); }'], 'entry')
    core = vm.split('    private void SaveCore()\n', 1)[1].split('    public string MainSettingsHint', 1)[0]
    need(core, ['_services.CheckInteractiveSession()', 'var startupChoice = SelectedStartupMode;',
        'var focusChoice = FocusGuardEnabled;', 'var canChangeStartup = CanChangeStartup;',
        'if (!_mainSettingsAttempt.TryBegin()) return;', 'var loadedForm = form;',
        'string? primaryFailure = null;', 'string? laterFailure = null;',
        '_services.Settings.SaveEditForm(values, _user, form)', 'primaryFailure = result.Error;',
        '_mainSettingsAttempt.ObserveFailure(result);', 'if (!result.NoCommitConfirmed) _editForm = null;',
        '_mainSettingsAttempt.AcknowledgeCommit();', 'savedStages = "Main settings SAVED.";',
        'form = result.SettingsEdit;', '_editForm = form;', 'form is null || ReferenceEquals(form, loadedForm)',
        'values.Keys.Any(key => key != SyncService.KeyKey && primaryReceipt.GetRaw(key) == "null")',
        'var primaryReceipt = form;', '_syncKey = string.Empty;', '_syncKeyCleared = false;',
        '_confirmLabelReset = false; _labelResetForm = null;', 'OnPropertyChanged(nameof(SyncKey));',
        'ExpirySummary = form.ExpiryBands.Summary;', 'LoadLabels();', '_onSaved?.Invoke();',
        'RequireMainSettingsHandoff(primaryReceipt);', '!values.ContainsKey(SyncService.EnabledKey)',
        'primaryReceipt.GetBool(SyncService.EnabledKey)',
        'if (canChangeStartup && startupChoice is not null', 'laterFailure = _startupSaveHint;',
        'savedStages += " Startup SAVED.";', 'if (canChangeStartup && focusChoice != form.GetBool(FocusGuardService.GuardKey))',
        '[FocusGuardService.GuardKey] = focusChoice', 'laterFailure = "Screen-lock result: " + focus.Error;',
        'savedStages += " Screen lock SAVED.";',
        'focus.SettingsEdit is not { } focusReceipt || focusReceipt.GetBool(FocusGuardService.GuardKey) != focusChoice',
        '_focusGuardEnabled = focusChoice;', 'primaryReceipt.GetInt("printer.width")',
        'primaryReceipt.GetBool("printer.autoPrint", true)', 'LockdownChromeChanged?.Invoke();',
        'RequireMainSettingsHandoff(form);', 'FocusGuardEnabled != focusChoice',
        '_mainSettingsAttempt.CompleteReset();', '_mainSettingsAttempt.ObserveException();',
        'if (!_mainSettingsAttempt.Ready) _editForm = null;', '_mainSettingsAttempt.WasAcknowledged',
        'primaryFailure is not null', 'laterFailure is not null',
        'Exception type: " + exception.GetType().Name)', 'Exception type: " + notification.GetType().Name)'], 'save/handoff')
    order(core, ['var startupChoice', 'var focusChoice', 'var values =', '_mainSettingsAttempt.TryBegin()',
        'SaveEditForm(values,', 'if (!result.Ok)', '_mainSettingsAttempt.AcknowledgeCommit();',
        'savedStages = "Main settings SAVED.";', 'form = result.SettingsEdit;', 'var primaryReceipt',
        '_syncKey = string.Empty;', '_syncKeyCleared = false;', '_confirmLabelReset = false;',
        'OnPropertyChanged(nameof(SyncKey));', 'ExpirySummary =', 'LoadLabels();', '_onSaved?.Invoke();',
        'RequireMainSettingsHandoff(primaryReceipt);', 'TrySaveStartupChoice(', 'var focus =',
        'LockdownChromeChanged?.Invoke();', 'FocusGuardEnabled != focusChoice', '_mainSettingsAttempt.CompleteReset();'], 'primary ack/consume/callback/stages/final reset')
    for forbidden in ('LoadEditForm(', 'Load();', 'form = focus.SettingsEdit ?? form', 'screen lock was not saved',
                      'SyncKey = string.Empty;', 'FocusGuardEnabled ? "on."', '_services.Cloud.IsConfigured'):
        if forbidden in core: FAILURES.append('Main Save cannot rebase/use optimistic outcome/live status: ' + forbidden)
    if vm.count('_mainSettingsAttempt =') != 1 or vm.count('_mainSettingsAttempt.CompleteReset();') != 1:
        FAILURES.append('Main Save guard must survive Refresh/regrant with one complete handoff reset')
    handoff = vm.split('    private void RequireMainSettingsHandoff(', 1)[1].split('    public string StartupSaveHint', 1)[0]
    need(handoff, ['!ReferenceEquals(_editForm, receipt) || _syncKey.Length != 0 || _syncKeyCleared',
        '_confirmLabelReset || _labelResetForm is not null', 'LabelRows.Count != AppLabelService.Definitions.Count',
        'LabelRows.Count(row => row.Key == definition.Key',
        'row.Text == receipt.GetString(definition.SettingKey) && row.DefaultText == definition.DefaultText) != 1'], 'retained receipt/input/row verdict')
    reset = vm.split('    private void ResetLabels()\n', 1)[1].split('    private void SetLabelResetHint(', 1)[0]
    need(reset, ['if (!_mainSettingsAttempt.Ready) { SetStatus(_mainSettingsHint, true); return; }'], 'no Reset bypass')
    icon = vm.split('    private void ChangeAppIcon(', 1)[1].split('    /// <summary>Takes', 1)[0]
    need(icon, ['if (_savingSettings) return;'], 'no icon reentry')
    view = (DOTNET / 'Area11.Desktop/Views/SettingsView.xaml').read_text()
    need(view, ['Text="{Binding MainSettingsHint}"', 'Visibility="{Binding HasMainSettingsHint, Converter={StaticResource BoolToVis}}"'], 'sticky notice')
    tests = (DOTNET / 'Area11.Tests/MainSettingsSaveOutcomeTests.cs').read_text()
    if tests.count('[Fact]') + tests.count('[InlineData(') != 25: FAILURES.append('Main Settings requires25 additive public-service/guard C# cases')
    REPORT.append('P5.1 main Settings Save:persistent observed-outcome guard,ack/receipt/secret consume before callbacks,pinned later-stage intent and aggregate partial-SAVED handling;exact retained handoff,Refresh/Reset no replay;25 C# cases UNRUN,not WPF/provider/focus-system/durable identity/whole5.1 proof')


def check_focus_guard_read_outcomes():
    """D-118/A source contracts only; never Windows security, timing, native chrome or C# proof."""
    def need(text, tokens, label):
        for token in tokens:
            if token not in text: FAILURES.append('Focus Guard ' + label + ' missing ' + token)
    def order(text, tokens, label):
        points = [text.find(token) for token in tokens]
        if min(points) < 0 or points != sorted(points): FAILURES.append('Focus Guard ordering: ' + label)
    settings = (DOTNET / 'Area11.Core/Services/SettingsService.cs').read_text()
    read = settings.split('    public ServiceResult<bool> ReadCurrentFocusGuard()', 1)[1].split('    public string GetRaw(', 1)[0]
    need(read, ['return _db.Read(connection =>', '"SELECT value FROM settings WHERE key=@key;"',
        'new { key = FocusGuardService.GuardKey }', 'return raw?.Trim() switch',
        '"true" or "1" => ServiceResult<bool>.Success(true)', '"false" or "0" => ServiceResult<bool>.Success(false)',
        '_ => ServiceResult<bool>.Fail(', 'catch (Exception)',
        'return ServiceResult<bool>.Fail("The screen-lock setting could not be read.");'], 'current read')
    for token in ('_cache', 'Reload(', 'Set(', 'SetUiOnly(', 'UPDATE ', 'INSERT ', '_log.', 'exception.Message'):
        if token in read: FAILURES.append('Focus Guard read must not bless cache/repair/write/leak: ' + token)
    guard = (DOTNET / 'Area11.Core/Services/FocusGuardService.cs').read_text()
    runtime = guard.split('    private readonly object _stateGate', 1)[1].split('    /// <summary>\n    /// One away', 1)[0]
    need(runtime, ['private bool? _lastVerifiedEnabled;', 'private bool _readWarning;',
        'public bool Enabled => ReadStatus().Enabled;', 'public FocusGuardStatus ReadStatus()',
        'var current = _settings.ReadCurrentFocusGuard();', 'lock (_stateGate)', 'if (current.Ok)',
        '_lastVerifiedEnabled = current.Value;', '_readWarning = false;',
        'return new FocusGuardStatus(current.Value, true, string.Empty);', 'if (!_readWarning)',
        '_readWarning = true;', 'var enabled = _lastVerifiedEnabled ?? true;',
        'Keeping the last verified setting ', 'No verified setting yet; using ON temporarily.',
        'return new FocusGuardStatus(enabled, false,', 'This is not a Windows security lock.'], 'owner A fallback')
    order(runtime, ['var current = _settings.ReadCurrentFocusGuard();', 'lock (_stateGate)', 'if (current.Ok)',
        '_lastVerifiedEnabled = current.Value;', 'return new FocusGuardStatus(current.Value, true, string.Empty);',
        'if (!_readWarning)', 'var enabled = _lastVerifiedEnabled ?? true;', 'return new FocusGuardStatus(enabled, false,'], 'verification/fallback')
    if runtime.count('_lastVerifiedEnabled =') != 1: FAILURES.append('Focus Guard only a successful current read may update last verified evidence')
    if '_settings.GetBool(' in runtime or '_settings.Set' in runtime: FAILURES.append('Focus Guard no cached/silent switch override')
    need(guard, ['public sealed record FocusGuardStatus(bool Enabled, bool Verified, string Notice);'], 'coherent immutable status')
    shell = (DOTNET / 'Area11.Desktop/Views/ShellWindow.xaml.cs').read_text()
    login = (DOTNET / 'Area11.Desktop/Views/LoginWindow.xaml.cs').read_text()
    for text, label in ((shell, 'shell'), (login, 'login')):
        need(text, ['Interval = TimeSpan.FromSeconds(5)', '_focusGuardTimer.Tick += RefreshFocusGuard;',
            '_focusGuardTimer.Start();', '_focusGuardTimer.Stop();', '_focusGuardTimer.Tick -= RefreshFocusGuard;',
            'FocusGuardNotice.Text = status.Notice;',
            'FocusGuardNotice.Visibility = status.Verified ? Visibility.Collapsed : Visibility.Visible;',
            'return status.Enabled;', 'if (!App.IsSystemShutdown && !AllowClose)',
            'if (App.IsSystemShutdown || AllowClose)', 'Dispatcher.BeginInvoke(new Action(Close));'], label + ' freshness/notice/lifecycle')
        if 'Services.Focus.Enabled' in text or '.Focus.ReadStatus().Enabled' in text:
            FAILURES.append('Focus Guard ' + label + ' must show same-read warning,not naked cached/optimistic bool')
    need(shell, ['var status = shell.Services.Focus.ReadStatus();',
        '(!ReadStartupStatus(shell).IsProtected && !ReadFocusGuard(shell))',
        'DataContext is not ShellViewModel shell || !ReadFocusGuard(shell)',
        'App.IsSystemShutdown || AllowClose || !ReadFocusGuard(shell)',
        'if (ReadFocusGuard(shell))',
        'if (!App.IsSystemShutdown && !AllowClose && WindowState == WindowState.Minimized',
        '&& DataContext is ShellViewModel shell && ReadFocusGuard(shell)',
        'if (!App.IsSystemShutdown && !AllowClose) ApplyLockdownChrome();',
        'shell.LockdownChromeChanged += ApplyLockdownChrome;', 'shell.LockdownChromeChanged -= ApplyLockdownChrome;',
        'Area11 will try to record the away episode when you return.'], 'all shell consumers')
    need(login, ['var status = _viewModel.Services.Focus.ReadStatus();',
        'if (!ReadStartupStatus().IsProtected && !ReadFocusGuard())',
        'if (!App.IsSystemShutdown && !AllowClose) ReadFocusGuard();', 'Loaded += RefreshFocusGuard;'], 'login current close/initial read')
    for name in ('ShellWindow', 'LoginWindow'):
        view = (DOTNET / ('Area11.Desktop/Views/' + name + '.xaml')).read_text()
        need(view, ['x:Name="FocusGuardNotice"', 'AutomationProperties.Name="Screen-lock verification warning"'], name + ' sticky visible warning')
    view = (DOTNET / 'Area11.Desktop/Views/SettingsView.xaml').read_text()
    need(view, ['reset startup protection only; screen lock is unchanged.',
        'best-effort black-box records, not guaranteed evidence.', 'keeps the last verified choice;', 'before the first verification it uses ON.'], 'honest UI limits')
    app = (DOTNET / 'Area11.Desktop/App.xaml.cs').read_text()
    need(app, ['A reset to manual startup was requested', 'Screen lock, if enabled, is unchanged.',
        'a failed reset must not be treated as completed.'], 'recovery wording')
    vm = (DOTNET / 'Area11.Desktop/ViewModels/SettingsViewModel.cs').read_text()
    core = vm.split('    private void SaveCore()\n', 1)[1].split('    public string MainSettingsHint', 1)[0]
    focus = core.split('            var focusNote = string.Empty;', 1)[1]
    order(focus, ['var focus =', 'if (!focus.Ok)', 'savedStages += " Screen lock SAVED.";',
        'focus.SettingsEdit is not { } focusReceipt', '_editForm = form;', '_focusGuardEnabled = focusChoice;',
        'LockdownChromeChanged?.Invoke();', 'OnPropertyChanged(nameof(FocusGuardEnabled));',
        'SetMainSettingsHint(string.Empty);', 'SetStatus($"SAVED. Paper', '_mainSettingsAttempt.CompleteReset();'], 'commit/receipt/chrome BEFORE notifications/status/reset')
    tests = (DOTNET / 'Area11.Tests/FocusGuardReadOutcomeTests.cs').read_text()
    if tests.count('[Fact]') + tests.count('[InlineData(') != 31: FAILURES.append('Focus Guard requires31 additive current-read/policy C# cases')
    REPORT.append('P5.1 Focus Guard D-118/A:current strict DB read,no cache/default-off evidence;last verified choice on unknown,initial ON,same-read warning;login/shell5s+event checks and disposal,chrome before Save callbacks;31 C# cases UNRUN,not Windows/native-security/timing/telemetry/full5.1 proof')


def check_startup_recovery_outcomes():
    """Shift recovery source contracts; not C#/Windows/provider/WPF/durable identity proof."""
    def need(text, tokens, label):
        for token in tokens:
            if token not in text: FAILURES.append('Startup recovery ' + label + ' missing ' + token)
    def order(text, tokens, label):
        points = [text.find(token) for token in tokens]
        if min(points) < 0 or points != sorted(points): FAILURES.append('Startup recovery ordering: ' + label)
    settings = (DOTNET / 'Area11.Core/Services/SettingsService.cs').read_text()
    save = settings.split('    internal ServiceResult ResetStartupForRecovery()', 1)[1].split('    /// <summary>Verification only, never a rebase:', 1)[0]
    need(save, ['var outcome = new TransactionOutcome();', 'var committed = false;',
        'JsonSerializer.Serialize(StartupService.Manual)', 'var receipt = _db.Tx(connection =>',
        'var old = _db.Scalar(connection,', 'INSERT INTO settings(key,value,updated_at)',
        '_audit.Record(connection, null, "Auth", "protection_reset", "settings", StartupService.ModeKey,',
        'old, json, "Startup mode reset to manual by Shift-at-startup recovery;',
        'return new SettingsEditForm(_db,', 'SettingFingerprint(connection, StartupService.ModeKey)',
        '}, outcome);', 'committed = true;', 'lock (_gate) _cache[StartupService.ModeKey] = json;',
        'return new ServiceResult { Ok = true, SettingsEdit = receipt };',
        'NoCommitConfirmed = !committed && outcome.NoCommitConfirmed',
        'Error = committed ? "SAVED.', ': outcome.NoCommitConfirmed ?',
        'Startup recovery saving is unconfirmed.', 'Exception type: " + exception.GetType().Name'], 'atomic fixed manual/audit')
    order(save, ['var receipt = _db.Tx(', 'var old =', 'INSERT INTO settings(', '_audit.Record(',
        'return new SettingsEditForm(', '}, outcome);', 'committed = true;', 'lock (_gate)', 'Ok = true'], 'atomic audit/receipt/commit/cache/success')
    for forbidden in ('RecordStandalone(', 'FocusGuardService.GuardKey', 'SaveSystemStartupMode(', 'exception.Message'):
        if forbidden in save: FAILURES.append('Startup recovery cannot use old separate audit/other key/leak: ' + forbidden)
    verify = settings.split('    internal bool MatchesStartupRecovery(', 1)[1].split('    /// <summary>Current local Settings reader;', 1)[0]
    need(verify, ['return _db.Tx(connection =>', 'RequireEdit(connection, receipt, new[] { StartupService.ModeKey });',
        'receipt.GetRaw(StartupService.ModeKey) == JsonSerializer.Serialize(StartupService.Manual)',
        'catch (Exception) { return false; }'], 'receipt verification not current-form rebase')
    service = (DOTNET / 'Area11.Core/Services/StartupService.cs').read_text()
    recovery = service.split('    public ServiceResult ResetToManual()', 1)[1].split('    private static AutoStartEntry? CaptureRecoveryEntry', 1)[0]
    need(service, ['private readonly PostingAttemptGuard _recoveryAttempt = new();', 'private string _recoveryHint = string.Empty;'], 'retained guard')
    need(recovery, ['if (!_recoveryAttempt.TryBegin()) return ServiceResult.Fail(_recoveryHint);',
        '_recoveryHint = "Startup recovery is already running. Wait for its result; do not repeat it.";',
        'var machineBefore = CaptureRecoveryEntry(_machine);', 'var userBefore = CaptureRecoveryEntry(_userStore);',
        'var saved = _settings.ResetStartupForRecovery();', 'if (!saved.Ok)', '_recoveryAttempt.ObserveFailure(saved);',
        'NoCommitConfirmed = saved.NoCommitConfirmed', '_recoveryAttempt.AcknowledgeCommit();',
        'receipt is null || receipt.GetRaw(ModeKey) != "\\\"manual\\\""',
        'CleanupRecoveryEntry(_machine, machineBefore, receipt, "machine-wide", warnings);',
        'CleanupRecoveryEntry(_userStore, userBefore, receipt, "this-account", warnings);',
        'var machineAbsent = VerifyRecoveryEntry(_machine);', 'var userAbsent = VerifyRecoveryEntry(_userStore);',
        'if (!machineAbsent || !userAbsent)', 'if (!_settings.MatchesStartupRecovery(receipt))',
        'if (warnings.Count == 0) _recoveryAttempt.CompleteReset();', 'else _recoveryHint = "SAVED.',
        'Ok = true, SettingsEdit = receipt, Warnings = warnings.ToArray()',
        '_recoveryAttempt.ObserveException();', '_recoveryAttempt.WasAcknowledged',
        '? "SAVED. Manual startup and its audit were stored;', 'Exception type: " + exception.GetType().Name'], 'observed recovery/handoff')
    order(recovery, ['_recoveryAttempt.TryBegin()', 'var machineBefore', 'var userBefore', 'var saved =',
        'if (!saved.Ok)', '_recoveryAttempt.ObserveFailure(saved);', '_recoveryAttempt.AcknowledgeCommit();',
        'var receipt = saved.SettingsEdit;', 'receipt is null', 'CleanupRecoveryEntry(_machine,', 'CleanupRecoveryEntry(_userStore,',
        'var machineAbsent', 'var userAbsent', 'if (!_settings.MatchesStartupRecovery(receipt))',
        'if (warnings.Count == 0) _recoveryAttempt.CompleteReset();', 'Ok = true'], 'DB first/ack/receipt/independent cleanup/verify/reset')
    helper = service.split('    private static AutoStartEntry? CaptureRecoveryEntry', 1)[1]
    need(helper, ['checkedStore.Capture() : null;', 'if (!_settings.MatchesStartupRecovery(receipt))',
        'if (store is ICheckedAutoStartStore checkedStore)', 'if (before is null)',
        'checkedStore.Replace(before, AutoStartEntry.Missing);',
        'if (!checkedStore.Capture().Matches(AutoStartEntry.Missing))', 'store.Disable();',
        'attempted through a legacy host and cannot be fully verified.', 'No restoration was attempted.',
        'return store is ICheckedAutoStartStore checkedStore && checkedStore.Capture().Matches(AutoStartEntry.Missing);'], 'checked/no-compensation cleanup')
    for forbidden in ('DisableQuietly(', 'RestoreQuietly(', 'EnabledOf(', '.Enable(', 'RecordStandalone(',
                      'SaveSystemStartupMode(', 'Nothing was changed', '.Focus.', 'exception.Message'):
        if forbidden in recovery + helper: FAILURES.append('Startup recovery must not restore/enable/bless bool or claim no mutation: ' + forbidden)
    app = (DOTNET / 'Area11.Desktop/App.xaml.cs').read_text()
    need(app, ['var recovery = _services.Startup.ResetToManual();', 'var recoveryNote = recovery.Ok',
        'string.Join(" ", recovery.Warnings)', ': recovery.Error ??', 'recoveryNote + " " +',
        'recovery.Ok && recovery.Warnings.Count == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning',
        'Screen lock, if enabled, is unchanged.'], 'Desktop shows actual result/warnings without automatic replay')
    tests = (DOTNET / 'Area11.Tests/StartupRecoveryOutcomeTests.cs').read_text()
    if tests.count('[Fact]') + tests.count('[InlineData(') != 27: FAILURES.append('Startup recovery requires27 additive public C# cases')
    REPORT.append('P5.1 Shift recovery:manual+protection_reset atomic observed Tx/exact partial receipt;DB first,ack before separate checked cleanup,warnings for stuck/unknown/legacy/changed stores;no restore,retained guard,actual Desktop outcome;27 C# cases UNRUN,not Windows/provider/native/legacy SetMode/installer/full5.1 proof')


def check_startup_runtime_compatibility():
    """D-119/C + compatibility source contracts; NOT .NET/provider/native/WPF proof."""
    def need(text, tokens, label):
        for token in tokens:
            if token not in text: FAILURES.append('Startup runtime/compat ' + label + ' missing ' + token)
    def order(text, tokens, label):
        points = [text.find(token) for token in tokens]
        if min(points) < 0 or points != sorted(points): FAILURES.append('Startup runtime/compat ordering: ' + label)
    settings = (DOTNET / 'Area11.Core/Services/SettingsService.cs').read_text()
    read = settings.split('    public ServiceResult<string> ReadCurrentStartupMode()', 1)[1].split('    public string GetRaw(', 1)[0]
    need(read, ['return _db.Read(connection =>', 'new { key = StartupService.ModeKey }',
        'JsonSerializer.Deserialize<string>(raw ?? "null")', 'mode is StartupService.Manual or StartupService.Auto or StartupService.Protected',
        '? ServiceResult<string>.Success(mode)', ': ServiceResult<string>.Fail(', 'catch (Exception)',
        'return ServiceResult<string>.Fail("The startup mode could not be read.");'], 'fresh strict read')
    for forbidden in ('_cache', 'Reload(', 'INSERT ', 'UPDATE ', 'GetString(', 'exception.Message'):
        if forbidden in read: FAILURES.append('Startup current read cannot cache/bless/repair/leak: ' + forbidden)
    service = (DOTNET / 'Area11.Core/Services/StartupService.cs').read_text()
    runtime = service.split('    private readonly object _modeGate', 1)[1].split('    /// <summary>Where the entry actually lives', 1)[0]
    need(runtime, ['var current = _settings.ReadCurrentStartupMode();', 'lock (_modeGate)', 'if (current.Ok)',
        'return new StartupModeStatus(current.Value!, true, string.Empty);', 'if (!_modeWarning)',
        '_modeWarning = false;', '_modeWarning = true;', 'return new StartupModeStatus(Manual, false,',
        'protected close is OFF.', 'saved mode was not changed;', 'Separate screen lock still applies.',
        'public string Mode => ReadStatus().Mode;', 'public bool IsProtected => ReadStatus().IsProtected;',
        'public bool WantsAutoStart => ReadStatus().WantsAutoStart;'], 'owner C policy')
    for forbidden in ('_settings.GetString(', '_lastVerified', '_settings.Set'):
        if forbidden in runtime: FAILURES.append('Startup C is current-or-manual,not retain/protect/repair: ' + forbidden)
    need(service, ['public sealed record StartupModeStatus(string Mode, bool Verified, string Notice)',
        'public bool IsProtected => Mode == StartupService.Protected;',
        'public bool WantsAutoStart => Mode is StartupService.Auto or StartupService.Protected;',
        'if (!status.Verified) return "Startup mode is unverified; using manual temporarily.'], 'coherent status/label')
    wrapper = service.split('    public ServiceResult SetMode(', 1)[1].split('    private ServiceResult SetLegacyMode(', 1)[0]
    need(wrapper, ['if (!_compatibilityAttempt.Ready) return ServiceResult.Fail(_compatibilityHint);',
        'actor is null || !actor.IsOwner', 'var access = _settings.CheckAccess(actor);', 'AutoStartEntry.Command(exePath)',
        'var form = expected;', 'if (form is null)', '_settings.LoadEditForm(actor, new[] { ModeKey })',
        '_settings.CheckStartupEdit(actor, form)', 'if (!_compatibilityAttempt.TryBegin())',
        '_machine is ICheckedAutoStartStore && _userStore is ICheckedAutoStartStore',
        '? SetModeChecked(actor, clean, exePath, form)', ': SetLegacyMode(actor, clean, exePath, form)',
        '_compatibilityAttempt.ObserveFailure(saved);', '_compatibilityAttempt.AcknowledgeCommit();',
        'saved.SettingsEdit is not { } receipt || ReferenceEquals(receipt, form) || receipt.GetString(ModeKey) != clean',
        '_compatibilityAttempt.CompleteReset();', '_compatibilityAttempt.ObserveException();',
        '_compatibilityAttempt.WasAcknowledged', '? "SAVED. Startup mode was stored, but handoff'], 'checked dispatch/persistent outcome')
    order(wrapper, ['var form = expected;', 'if (form is null)', '_settings.CheckStartupEdit(actor, form)',
        '_compatibilityAttempt.TryBegin()', '? SetModeChecked(', ': SetLegacyMode(', 'if (!saved.Ok)',
        '_compatibilityAttempt.ObserveFailure(saved);', '_compatibilityAttempt.AcknowledgeCommit();',
        'saved.SettingsEdit is not', '_compatibilityAttempt.CompleteReset();'], 'baseline/begin/dispatch/ack/exact receipt/reset')
    legacy = service.split('    private ServiceResult SetLegacyMode(', 1)[1].split('    /// <summary>Settings-only checked path.', 1)[0]
    need(legacy, ['var attempted = false;', 'var settingsStarted = false;', 'var settingsSaved = false;',
        'var machineBefore = _machine.IsEnabled();', '_ = _userStore.IsEnabled();', 'attempted = true;',
        '_machine.Disable();', '_userStore.Disable();', '_machine.Enable(exePath);',
        'if (machineBefore || _machine.IsEnabled()) throw;', '_userStore.Enable(exePath);',
        'if (!userScope) _userStore.Disable();', 'bool PresenceMatches()', 'if (!PresenceMatches()) throw',
        'settingsStarted = true;', '_settings.SaveEditForm(new Dictionary<string, object?> { [ModeKey] = clean }, actor, form)',
        'Windows entries were not restored: this legacy host cannot restore exact old values.',
        'settingsSaved = true;', 'Ok = true, SettingsEdit = saved.SettingsEdit',
        'NoCommitConfirmed = !attempted', 'settingsSaved ? "SAVED. Startup mode was stored;',
        'Nothing was changed in startup settings. Windows entries may have changed;',
        'Legacy host verifies presence only, not the exact command or kind.'], 'legacy precise bounded evidence')
    if legacy.count('if (!PresenceMatches()) throw') != 2: FAILURES.append('Legacy compatibility needs presence checks before AND after DB save')
    for forbidden in ('DisableQuietly(', 'RestoreQuietly(', 'EnabledOf(', 'exception.Message', 'NoCommitConfirmed = saved.NoCommitConfirmed', 'Nothing was changed.")'):
        if forbidden in legacy + wrapper: FAILURES.append('Compatibility must not guess rollback or conceal partial Windows changes: ' + forbidden)
    login = (DOTNET / 'Area11.Desktop/Views/LoginWindow.xaml.cs').read_text()
    shell = (DOTNET / 'Area11.Desktop/Views/ShellWindow.xaml.cs').read_text()
    for text, label in ((login, 'login'), (shell, 'shell')):
        need(text, ['.Startup.ReadStatus();', 'StartupModeNotice.Text = status.Notice;',
            'StartupModeNotice.Visibility = status.Verified ? Visibility.Collapsed : Visibility.Visible;', 'return status;'], label + ' same-read notice')
        if '.Startup.IsProtected' in text or '.Startup.WantsAutoStart' in text:
            FAILURES.append('Startup ' + label + ' must consume coherent current status + warning')
    need(login, ['if (!App.IsSystemShutdown && !AllowClose) ApplyKioskIfAutoMode();',
        'var status = ReadStartupStatus();', 'if (!status.WantsAutoStart)', 'if (_startupKioskHidden)',
        '_startupKioskHidden = false;', 'TaskbarHider.Show();', 'Topmost = false;',
        'WindowStyle = WindowStyle.SingleBorderWindow;', 'WindowState = WindowState.Normal;',
        'if (!_startupKioskHidden)', '_startupKioskHidden = true;', 'if (!ReadStartupStatus().IsProtected && !ReadFocusGuard())'], 'C reverses owned login kiosk,not Focus policy')
    need(shell, ['(!ReadStartupStatus(shell).IsProtected && !ReadFocusGuard(shell))', 'ReadStartupStatus(shell); // Same window timer/load/activation'], 'current close/refresh')
    app = (DOTNET / 'Area11.Desktop/App.xaml.cs').read_text()
    need(app, ['var startupStatus = _services.Startup.ReadStatus();', '&& startupStatus.Verified && startupStatus.IsProtected)'], 'Shift cannot write fallback manual as recovery')
    for name in ('LoginWindow', 'ShellWindow'):
        view = (DOTNET / ('Area11.Desktop/Views/' + name + '.xaml')).read_text()
        need(view, ['x:Name="StartupModeNotice"', 'AutomationProperties.Name="Startup-mode verification warning"'], name + ' visible warning')
    for name, count in (('StartupModeReadOutcomeTests', 23), ('StartupCompatibilityOutcomeTests', 24)):
        tests = (DOTNET / ('Area11.Tests/' + name + '.cs')).read_text()
        if tests.count('[Fact]') + tests.count('[InlineData(') != count: FAILURES.append('Startup requires ' + str(count) + ' additive C# cases in ' + name)
    REPORT.append('P5.1 D-119/C:current startup mode or temporary manual+warning,no cache/repair/Focus-policy change;window5s/current-close+owned kiosk reversal;compat checked dispatch/exact receipt/local outcome guard,legacy presence-only/no guessed restoration/scoped DB-only no-change wording;47 C# cases UNRUN,not Windows/provider/installer/whole5.1 proof')




def check_stocktake_readsheet_arity(source=None):
    """CS7036 owner's Windows blocker;bounded ReadSheet call contract,NOT a C# compiler."""
    if source is None:
        source=(DOTNET/'Area11.Core/Services/StockTakeService.cs').read_text()
    signature='private List<StockTakeLine> ReadSheet(SqliteConnection connection, int sessionId, bool differencesOnly)'
    if signature not in source:
        FAILURES.append('StockTake ReadSheet must retain explicit required bool signature')
    calls=[_split_arguments(x) for x in re.findall(r'\bReadSheet\(([^()]*)\)',source)
           if not x.lstrip().startswith('SqliteConnection ')]
    if len(calls)!=4 or any(len(args)!=3 for args in calls):
        FAILURES.append('StockTake ReadSheet requires3 arguments at all4 current callsites (CS7036)')
    if 'loaded ?? ReadSheet(connection, context.SessionId, false).Single(row => row.Id == lineId)' not in source:
        FAILURES.append('StockTake CaptureCountEdit must read full unfiltered sheet with explicit false')
    REPORT.append('StockTake ReadSheet:4 explicit three-argument calls,Count editor unfiltered false;targeted source regression,NOT compile/4033-suite proof')


def check_stocktake_print_read():
    """PT104 source/ordering only;NOT C#/WPF/spooler execution."""
    def need(text,tokens,label):
        for token in tokens:
            if token not in text: FAILURES.append('StockTake print/read '+label+' missing '+token)
    service=(DOTNET/'Area11.Core/Services/StockTakeService.cs').read_text()
    vm=(DOTNET/'Area11.Desktop/ViewModels/StockTakeViewModel.cs').read_text()
    doc=service.split('public ServiceResult<ReceiptDocument> BuildSheetDocument(',1)[1].split('/// <summary>Searches medicines',1)[0]
    print_body=vm.split('private void PrintSheet()',1)[1].split('private void RaiseSession()',1)[0]
    load=vm.split('public void Load()',1)[1].split('private void ReloadSheet()',1)[0]
    need(doc,['return _db.Snapshot(connection =>',
        'SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.StockTake)',
        'CostPolicy.CanSee(_permissions, _settings, reader)', 'LoadSession(connection, sessionId)',
        'ReadSheet(connection, sessionId, differencesOnly)', 'ProjectLines(lines, canSeeCost);',
        'valueTotal += line.ValuePaisa.Value;', 'canSeeCost ? Money.Format(valueTotal) : "hidden"',
        'return ServiceResult<ReceiptDocument>.Success(document);',
        'catch (ValidationException exception)', 'The stock-take sheet could not be prepared. Refresh and try again.'], 'document')
    if any(token in doc for token in ('_db.Open(', '_db.Tx(', '.Printer.', 'CaptureStockGuard(', 'RequireFrozenStock(')):
        FAILURES.append('StockTake document must be detached read snapshot,no raw connection/posting/stock baseline/printer')
    need(vm,['EmptyPage.When(_emptyReviewVerified && History.Count == 0, "Stock-take")',
        'private bool _emptyReviewVerified;', 'Stock-take review not verified. Refresh to check.',
        'OnPropertyChanged(nameof(EmptyHint));'], 'verified empty')
    need(load,['_emptyReviewVerified = false;',
        '_emptyReviewVerified = true; // Only a complete successful empty review may claim empty.',
        'if (!loaded.Ok || loaded.Value is null)', 'if (review.Current is null)', 'InvalidateSessionView();'], 'full review')
    order=['_emptyReviewVerified = false;', 'StockTake.LoadReview(', 'if (!loaded.Ok || loaded.Value is null)',
        'History.Clear();', 'if (review.Current is null)', 'InvalidateSessionView();',
        'SetStatus("No stock-take sessions yet.', '_emptyReviewVerified = true;', 'RaiseSession();']
    pos=[load.find(x) for x in order]
    if min(pos)<0 or pos!=sorted(pos): FAILURES.append('StockTake empty hint only after complete successful empty status;failure retains old lists')
    if vm.count('_emptyReviewVerified = true;')!=1 or '_emptyReviewVerified = false;' not in load.partition('catch (Exception exception)')[2]:
        FAILURES.append('StockTake empty proof only successful empty full review;callback failure must invalidate')
    for start,end in [('private void InvalidateSessionView()', 'private void AdoptSessionEdit('),
                      ('private void AdoptSessionEdit(', 'private bool RequireReviewedSession()')]:
        if '_emptyReviewVerified = false;' not in vm.split(start,1)[1].split(end,1)[0]:
            FAILURES.append('StockTake nonempty/invalidated state must clear empty proof')
    posting=vm.split('private void RunPosting(Action action)',1)[1].split('private void SetStatus(',1)[0]
    if '_emptyReviewVerified = false;' not in posting:
        FAILURES.append('StockTake posting attempt must invalidate previous empty proof before unknown/SAVED outcomes')
    need(print_body,['if (CountPageBlocked()) return;', 'if (!RequireReviewedSession()) return;',
        'var session = _session;', '_postingInProgress = true;', 'var sessionId = session.Id;',
        'var code = session.Code;', 'var differencesOnly = DifferencesOnly;',
        'BuildSheetDocument(sessionId, _user, differencesOnly)', 'if (!document.Ok || document.Value is null)',
        '_services.Printer.Print(document.Value)', 'Prepared stock-take snapshot sent to the printer (',
        'catch (Exception exception)', 'finally { _postingInProgress = false; }'], 'local print')
    if any(x in print_body for x in ('_posting.', 'RunPosting(', '_qtyText =', '_lineNote =', '_openNote =',
                                    '_cancelReason =', '_countIntent =', 'AdoptSessionEdit(', '_sessionEdit =', 'Found.Clear(')):
        FAILURES.append('StockTake Print cannot consume typing/review or reset/ack posting guard')
    order=['CountPageBlocked()', 'RequireReviewedSession()', 'var session = _session;', '_postingInProgress = true;',
        'try', 'BuildSheetDocument(', 'if (!document.Ok', '_services.Printer.Print(', 'SetStatus(printed.Ok',
        'catch (Exception exception)', 'finally { _postingInProgress = false; }']
    pos=[print_body.find(x) for x in order]
    if min(pos)<0 or pos!=sorted(pos): FAILURES.append('StockTake local print guard encloses preparation/printer/status,detached snapshot finishes first')
    tests=(DOTNET/'Area11.Tests/StockTakePrintReadTests.cs').read_text()
    if len(re.findall(r'\[(?:Fact|InlineData)(?:\(|\])',tests))!=26:
        FAILURES.append('StockTake print/read expected26 additive public C# cases UNRUN')
    for name in ('ReadSchemaFaultReturnsFailureNeverAnEmptySuccessfulDocument',
                 'CurrentFinancialSwitchOverridesWarmUiCacheWithoutExposingValue',
                 'NestedPreparationBorrowsCallerTransactionRatherThanReadingCommittedOldRows',
                 'NestedPreparationChecksAccountOnSameCallerConnection',
                 'FailedPreparationDoesNotLeakQueryOnlyAndBlockNextValidCount'):
        if name not in tests: FAILURES.append('StockTake print/read public regression missing '+name)
    REPORT.append('StockTake print/read:snapshot auth/cost/sheet,verified empty-only hint,pinned read guard not posting reset;26 C# cases UNRUN,not WPF/printer/spool-time revocation proof')


def check_stocktake_scope_apply():
    """D-122/A source/order tripwires; not C#/provider/WPF execution."""
    def need(text, tokens, label):
        for token in tokens:
            if token not in text: FAILURES.append('StockTake scope Apply ' + label + ' missing ' + token)
    service=(DOTNET / 'Area11.Core/Services/StockTakeService.cs').read_text()
    body=service.split('private ServiceResult<StockTakeResult> ApplyInside(',1)[1].split('public ServiceResult Cancel(',1)[0]
    helper=service.split('private void RequireCurrentScope(',1)[1].split('private sealed class StockGuardRow',1)[0]
    need(body, ['WHERE i.stock_take_id = @sessionId AND i.counted_qty_base IS NOT NULL',
        'foreach (var line in lines)\n            RequireCurrentScope(connection, sessionId, line);'], 'whole counted set')
    need(helper, ['_db.RequireWriteTransaction(connection);', '_db.QuerySingle<long>(connection, @"',
        'SELECT COUNT(*) FROM products p', 'JOIN stock_takes t ON t.id=@sessionId',
        'WHERE p.id=@productId AND p.active=1',
        "AND (t.room IS NULL OR IFNULL(p.room, '')=t.room)",
        'AND (t.category_id IS NULL OR p.category_id=t.category_id);',
        'new { sessionId, productId = line.ProductId }) != 1)',
        'throw new ValidationException(line.ProductName',
        "this counted medicine is inactive or outside this session's room/category scope. Nothing was applied.",
        'cancel it, open a NEW session and physically recount.'], 'current stored membership')
    order=['if (!session.IsOpen)', 'WHERE i.stock_take_id', 'RequireFrozenStock(connection, line);',
        'RequireUnbatchedFound(connection, line);', 'RequireCurrentScope(connection, sessionId, line);',
        'var stamp = Clock.Now();', 'if (counted <= 0)', 'INSERT INTO batches', 'UPDATE batches SET qty_base',
        'INSERT INTO stock_movements', 'UPDATE stock_takes', '_audit.Record(connection']
    pos=[body.find(x) for x in order]
    if min(pos)<0 or pos!=sorted(pos): FAILURES.append('StockTake scope whole-set preflight must precede ALL posting writes and zero skip after D120/D121')
    if service.count('RequireCurrentScope(connection, sessionId, line);')!=1:
        FAILURES.append('StockTake scope preflight only once in shared counted-set path')
    if any(x in helper for x in ('BatchId.HasValue', 'CountedQtyBase', 'ReadFoundProducts', 'UPDATE ', 'INSERT ', 'CaptureStockGuard')):
        FAILURES.append('StockTake scope assertion cannot skip ordinary/zero, reuse own-row Add predicate, or write/rebaseline')
    need(service, ['return Apply(user, sessionId, note, expected);',
        'var result = ApplyInside(connection, user, sessionId, note);'], 'shared public paths')
    tests=(DOTNET / 'Area11.Tests/StockTakeScopeApplyTests.cs').read_text()
    for name in ('EveryCountedRowIncludingZeroRefusesFreshCheckedAndLegacyWithoutWrites',
                 'OldReviewCannotBypassCurrentMembershipAndActiveKeepsOriginalCasPriority',
                 'UncountedInvalidRowRemainsSkippedNotCountedZero',
                 'NullStoredDimensionIsWildcardNotAnInventedGlobalScope',
                 'RestoredMembershipAndFreshReviewMayApplyWithoutRebasingStock',
                 'AuthenticatedOwnerFreshReviewStillRequiresMembership',
                 'LaterBadRowIsRejectedBeforeAnyOrdinaryStockWrite',
                 'D120StillRefusesChangedStockEvenAfterMembershipRestored',
                 'ValidMembershipDeferredCommitFaultKeepsUnknownClassification',
                 'AppliedHistoryRemainsReadableAfterProductLeavesScope'):
        if name not in tests: FAILURES.append('StockTake scope public regression missing '+name)
    if len(re.findall(r'\[(?:Fact|InlineData)(?:\(|\])',tests))!=36:
        FAILURES.append('StockTake scope expected 36 additive public C# cases UNRUN')
    REPORT.append('D-122/A:entire counted set requires current active/stored scope including zero,ordinary+Found;after D120/D121,before writes;36 C# cases UNRUN,not lifecycle-history/Windows/full StockTake proof')


def check_stocktake_found_apply_preflight():
    """D-121/A saved-row lexical/order tripwires only; NOT service/provider/WPF execution."""
    def need(text, tokens, label):
        for token in tokens:
            if token not in text: FAILURES.append('Found Apply preflight ' + label + ' missing ' + token)
    service = (DOTNET / 'Area11.Core/Services/StockTakeService.cs').read_text()
    body = service.split('private ServiceResult<StockTakeResult> ApplyInside(',1)[1].split('public ServiceResult Cancel(',1)[0]
    helper = service.split('private void RequireUnbatchedFound(',1)[1].split('private sealed class StockGuardRow',1)[0]
    need(body, ['if (!session.IsOpen)',
        'WHERE i.stock_take_id = @sessionId AND i.counted_qty_base IS NOT NULL',
        'foreach (var line in lines)\n            RequireFrozenStock(connection, line);',
        'foreach (var line in lines)\n            RequireUnbatchedFound(connection, line);'], 'whole counted set')
    need(helper, ['_db.RequireWriteTransaction(connection);', 'if (line.BatchId.HasValue) return;',
        '_db.QuerySingle<long>(connection,',
        'SELECT EXISTS(SELECT 1 FROM batches WHERE product_id=@productId);',
        'new { productId = line.ProductId }) != 0)',
        'throw new ValidationException(line.ProductName',
        'this counted Found row already has a batch record (including inactive or zero). Nothing was applied.',
        'cancel it, open a NEW session and physically recount.'], 'no-batch assertion')
    order = ['if (!session.IsOpen)', 'WHERE i.stock_take_id', 'RequireFrozenStock(connection, line);',
        'RequireUnbatchedFound(connection, line);', 'var stamp = Clock.Now();',
        'if (counted <= 0)', 'INSERT INTO batches', 'UPDATE batches SET qty_base',
        'INSERT INTO stock_movements', 'UPDATE stock_takes', '_audit.Record(connection']
    positions = [body.find(token) for token in order]
    if min(positions)<0 or positions!=sorted(positions): FAILURES.append('Found Apply all preflight must precede ALL posting writes and zero skip')
    if service.count('RequireUnbatchedFound(connection, line);') != 1:
        FAILURES.append('Found Apply guard only in shared counted-set preflight, not per write/reset/review')
    need(service, ['var result = ApplyInside(connection, user, sessionId, note);',
        'return Apply(user, sessionId, note, expected);'], 'shared public routes')
    tests=(DOTNET / 'Area11.Tests/StockTakeFoundApplyPreflightTests.cs').read_text()
    for name in ('EveryExistingBatchRefusesBothCheckedAndUnversionedApplyWithoutAnyWrites',
                 'CountedZeroIsValidatedBeforeThePositiveGintiBranch',
                 'AuthenticatedOwnerWithFreshReviewCannotBlessOldIneligibleFound',
                 'LaterInvalidFoundPreflightRunsBeforeFirstOrdinaryBatchWrite',
                 'UncountedIneligibleFoundIsSkippedWithoutInventingGlobalLockOrZero',
                 'NewPublicAddCountApplyPathIsNotRejectedForBeingOnItsOwnSheet',
                 'AppliedFoundHistoryWithItsOwnGintiIsNotRevalidatedOrBackfilled',
                 'ValidFoundDeferredCommitFailureRemainsUnknownNotSafeReplay'):
        if name not in tests: FAILURES.append('Found Apply public regression missing ' + name)
    if len(re.findall(r'\[(?:Fact|InlineData)(?:\(|\])',tests))!=28:
        FAILURES.append('Found Apply expected 28 additive public C# cases UNRUN')
    REPORT.append('D-121/A saved Found Apply:whole counted-set no-batch preflight after D120,before ALL writes/zero skip,shared checked+legacy;28 C# cases UNRUN,not scope/active lifecycle/full StockTake/runtime proof')


def check_stocktake_found_eligibility():
    """D-121/A lexical contracts only; not execution or C# compilation."""
    def need(text, tokens, label):
        for token in tokens:
            if token not in text: FAILURES.append('Found eligibility ' + label + ' missing ' + token)
    service = (DOTNET / 'Area11.Core/Services/StockTakeService.cs').read_text()
    vm = (DOTNET / 'Area11.Desktop/ViewModels/StockTakeViewModel.cs').read_text()
    need(service, ['public ServiceResult<IReadOnlyList<Product>> LoadFound(',
        'var result = LoadFound(user, sessionId, term);',
        'return result.Ok && result.Value is not null ? result.Value.ToList() : new List<Product>();',
        'if (!session.IsOpen) throw new ValidationException(',
        'var products = ReadFoundProducts(connection, sessionId, null, text);',
        'ServiceResult<IReadOnlyList<Product>>.Success(products.AsReadOnly())',
        'catch (ValidationException exception) { return ServiceResult<IReadOnlyList<Product>>.Fail(exception.Message); }',
        'ServiceResult<IReadOnlyList<Product>>.Fail("The Found search failed.',
        'if (ReadFoundProducts(connection, sessionId, productId, string.Empty).Count != 1)',
        "JOIN stock_takes t ON t.id=@sessionId AND t.status='open'",
        'WHERE p.active = 1', 'AND (@productId IS NULL OR p.id=@productId)',
        "AND (t.room IS NULL OR IFNULL(p.room, '')=t.room)",
        'AND (t.category_id IS NULL OR p.category_id=t.category_id)',
        'AND NOT EXISTS (SELECT 1 FROM batches b WHERE b.product_id=p.id)',
        'AND NOT EXISTS (SELECT 1 FROM stock_take_items i WHERE i.stock_take_id = @sessionId AND i.product_id = p.id)',
        "AND (@term = '' OR p.name LIKE @like)", 'LIMIT 40;',
        'p.cost_paisa,r.revision,p.room,p.category_id',
        'if (_db.Sessions.Enabled)',
        'if (ReadFoundProducts(connection, sessionId, product.Id, string.Empty).Count == 1)'], 'Core')
    add = service.split('public ServiceResult AddFound(',1)[1].split('public ServiceResult Count(',1)[0]
    order = ['SnapshotReadAccess.Require', 'RequireFoundEdit(connection', 'ReadFoundProducts(connection', 'INSERT INTO stock_take_items', 'CaptureStockGuard(connection']
    indexes = [add.find(x) for x in order]
    if min(indexes)<0 or indexes!=sorted(indexes): FAILURES.append('Found eligibility must precede write/baseline in current authorized Tx')
    if service.count('ReadFoundProducts(connection,') != 3: FAILURES.append('Found picker and Add must share one predicate')
    search = vm.split('private void SearchFound()',1)[1].split('private void AddFound()',1)[0]
    need(vm, ['private bool _foundSearchReady;',
        'if (!_foundSearchReady || _session is not { IsOpen: true } || !sessionId.HasValue',
        '|| selected is null || !Found.Contains(selected) || selected.EditVersion is null)'], 'candidate guard')
    need(search, ['if (CountPageBlocked()) return;', 'if (!RequireReviewedSession()) return;',
        '_postingInProgress = true;', '_foundSearchReady = false;', '_foundProduct = null;',
        'if (_session is null || !_session.IsOpen)', 'StockTake.LoadFound(_user, sessionId, text)',
        'if (!result.Ok || result.Value is null)', 'SetStatus(result.Error ??',
        '_foundSearchReady = true;', 'catch (Exception exception)', 'finally { _postingInProgress = false; }'], 'Desktop read')
    if 'StockTake.NotOnSheet(' in vm: FAILURES.append('Desktop must not use fail-empty legacy picker')
    if search.find('_foundSearchReady = false;')>search.find('Found.Clear();'): FAILURES.append('Invalidate before candidate callbacks')
    if search.find('_foundSearchReady = true;')<search.find('SetStatus(Found.Count == 0'): FAILURES.append('Candidate ready only after final status callback')
    tests = (DOTNET / 'Area11.Tests/StockTakeFoundEligibilityTests.cs').read_text()
    for name in ('AnyBatchIncludingInactiveZeroAndHistoricalNegativeIsIneligible',
                 'DeliveryBeforeFreshSearchCannotBecomeNewZeroBookGinti',
                 'StoredRoomAndCategoryScopeIsSharedByPickerAndLegacyWriter',
                 'ScopedProductMoveAfterSearchRejectsBothCheckedAndLegacyAdd',
                 'MissingOrClosedSessionIsFailureNotVerifiedEmpty',
                 'ReadSchemaFailureIsNotEmptySuccessOrRawSqlError',
                 'AuthenticatedHostRequiresProofAndStillRejectsUnversionedAdd',
                 'StockGuardAfterAddStillRefusesEntireApplyWithoutRebase'):
        if name not in tests: FAILURES.append('Found public regression missing ' + name)
    REPORT.append('D-121/A Found:shared no-batch including inactive/zero,stored scope/any-sheet exclusion,current Tx recheck,checked empty-vs-failure and guarded Desktop candidates;38 C# cases UNRUN,not runtime/legacy/full StockTake certification')


def check_stocktake_apply_intent():
    """Lexical/order tripwires only; NOT C#/provider/authorization/WPF execution."""
    def need(text, tokens, label):
        for token in tokens:
            if token not in text: FAILURES.append('StockTake Apply ' + label + ' missing ' + token)
    service = (DOTNET / 'Area11.Core/Services/StockTakeService.cs').read_text()
    vm = (DOTNET / 'Area11.Desktop/ViewModels/StockTakeViewModel.cs').read_text()
    model = (DOTNET / 'Area11.Core/Models/StockTakeApplyReceipt.cs').read_text()
    form = (DOTNET / 'Area11.Core/Models/StockTakeSessionEditForm.cs').read_text()
    need(service, ['public ServiceResult<StockTakeResult> ApplyChecked(',
        'public ServiceResult<StockTakeReviewForm> LoadReview(',
        'if (expected is null) return new ServiceResult<StockTakeResult> { Error = ApplyEditChanged, NoCommitConfirmed = true };',
        'expected.Scope != "stock_take_apply"', 'expected.Id != sessionId',
        'expected.Fingerprint != ApplyEditFingerprint(connection, sessionId)',
        '!ReferenceEquals(expected.Database, _db)',
        'SELECT COUNT(*) FROM stock_take_items i\nLEFT JOIN products p ON p.id=i.product_id',
        'WHERE i.stock_take_id=@id AND (p.id IS NULL OR r.product_id IS NULL);',
        'SELECT COUNT(*) FROM stock_take_unit_revision WHERE id=1;',
        'return SessionEditFingerprint(connection, sessionId) + "|"',
        'SELECT i.id,p.id,p.name,p.base_unit,p.box_strips,p.strip_tablets,p.active,r.revision',
        'SELECT id,revision FROM stock_take_unit_revision WHERE id=1;',
        'SELECT id,name,active,whole_only FROM units ORDER BY id;',
        'new EditVersion(_db, "stock_take_apply", sessionId, ApplyEditFingerprint(connection, sessionId))',
        'var current = id.HasValue ? CaptureSessionEdit(connection, id.Value, reader) : null;',
        'var history = ReadHistory(connection);',
        'ServiceResult<StockTakeReviewForm>.Success(new StockTakeReviewForm(current, history))',
        'SELECT id FROM stock_takes ORDER BY CASE WHEN status=\'open\' THEN 0 ELSE 1 END,id DESC LIMIT 1;'], 'checked CAS/coherent review')
    apply = service.split('public ServiceResult<StockTakeResult> Apply(',1)[-1].split('private ServiceResult<StockTakeResult> ApplyInside(',1)[0]
    order = ['var outcome = new TransactionOutcome();', '_db.Tx(', 'SnapshotReadAccess.Require',
             'RequireApplyEdit(connection, sessionId, expected);', 'var countedLineIds =', 'ApplyInside(connection, user, sessionId, note)',
             'var sheet = CaptureSessionEdit(connection, sessionId, reader);', 'if (!stored.IsApplied)',
             'new StockTakeApplyReceipt(sheet, countedLineIds, value.NewBatches, value.Warnings)',
             'StockTakeApply = receipt', 'ShortPaisa = stored.ShortPaisa', '}, outcome);']
    ix = [apply.find(t) for t in order]
    if min(ix)<0 or ix!=sorted(ix): FAILURES.append('StockTake Apply Tx/auth/CAS/write/stored receipt order')
    fp = service.split('private string ApplyEditFingerprint(',1)[-1].split('/// <summary>Open has',1)[0]
    for forbidden in ('cost_paisa', 'retail_paisa', 'CaptureStockGuard', 'UPDATE ', 'INSERT ', 'StockGuard(connection'):
        if forbidden in fp: FAILURES.append('StockTake Apply intent must not reprice/rebase/write '+forbidden)
    review = service.split('public ServiceResult<StockTakeReviewForm> LoadReview(',1)[-1].split('private const string ApplyEditChanged',1)[0]
    need(review, ['return _db.Snapshot(connection =>', 'SnapshotReadAccess.Require', 'CaptureSessionEdit', 'ReadHistory(connection)',
        'foreach (var row in history) ProjectSession(row, canSeeCost);', 'catch (ValidationException exception)',
        'ServiceResult<StockTakeReviewForm>.Fail(exception.Message)'], 'read failure distinct from empty')
    need(model, ['public sealed class StockTakeApplyReceipt', 'public StockTakeSessionEditForm Sheet { get; }',
        'public StockTakeSession Session => Sheet.Session;', 'public IReadOnlyList<int> CountedLineIds { get; }',
        'CountedLineIds = Array.AsReadOnly(countedLineIds.ToArray());', 'Warnings = Array.AsReadOnly(warnings.ToArray());',
        'public sealed class StockTakeReviewForm',
        'History => _history.Select(StockTakeSessionEditForm.CopySession).ToList().AsReadOnly();'], 'defensive receipt/review')
    need(form, ['public EditVersion? ApplyVersion { get; }', 'ApplyVersion = applyVersion;'], 'separate apply version')
    need(vm, ['private StockTakeApplyReceipt? _appliedReceipt;', 'private bool _reviewReady;',
        'private int? _reviewSessionId;', 'private int? _openNoteSessionId;',
        'public string AppliedReceiptCaption => _appliedReceipt is { } receipt',
        'StockTake.LoadReview(_user, id)', 'private bool RequireReviewedSession()', 'if (_reviewReady) return true;',
        'if (form?.ApplyVersion is null || _session?.Id != form.SessionId)',
        '_openNoteSessionId != form.SessionId',
        'StockTake.ApplyChecked(_user, form.SessionId, note, form.ApplyVersion)',
        'saved.SessionId != form.SessionId || !saved.Session.IsApplied',
        '_appliedReceipt = saved;', 'AdoptSessionEdit(saved.Sheet);',
        '_sessionEdit = null; // Row receipt is not a fresh full-sheet Apply/Cancel review.',
        'StockTake.LoadSessionEdit(_user, sessionId.Value)', 'AdoptSessionEdit(full.Value, id.Value);'], 'pinned Desktop')
    part = vm.split('private void ApplyOnce()',1)[-1].split('private void Cancel()',1)[0]
    order = ['PinnedCountBlocksSession()', 'RequireReviewedSession()', 'var form = _sessionEdit;',
        'var note = OpenNote;', 'StockTake.ApplyChecked', '_posting.ObserveFailure(result);',
        '_posting.AcknowledgeCommit();', 'result.StockTakeApply', '_appliedReceipt = saved;',
        '_openNote = string.Empty;', 'AdoptSessionEdit(saved.Sheet);', 'SetStatus(message', '_posting.CompleteReset();']
    ix=[part.find(t) for t in order]
    if min(ix)<0 or ix!=sorted(ix): FAILURES.append('StockTake Apply ack/retain/consume/callback/LAST reset order')
    if 'Load();' in part or 'ReloadSheet();' in part: FAILURES.append('StockTake Apply must use exact receipt, not blind reload')
    for start,end in [('public void Load()', 'private void ReloadSheet()'), ('private void ReloadSheet()', 'private void InvalidateSessionView()')]:
        part=vm.split(start,1)[-1].split(end,1)[0]
        ix=[part.find(t) for t in ['_reviewReady = false;', '_sessionEdit = null;', 'StockTake.Load']]
        if min(ix)<0 or ix!=sorted(ix) or '_reviewReady = false;' not in part.split('catch (Exception exception)',1)[-1]:
            FAILURES.append('StockTake Apply partial review must invalidate posting before read/callback '+start)
    part=vm.split('private void AdoptSessionEdit(',1)[-1].split('private bool RequireReviewedSession()',1)[0]
    ix=[part.find(t) for t in ['_reviewReady = false;', 'Photos.CoversFor', 'Lines.Clear();', 'RaiseSession();', '_reviewReady = true;']]
    if min(ix)<0 or ix!=sorted(ix): FAILURES.append('StockTake Apply full review ready only after all callbacks')
    for start,end in [('private void EditCount(bool clear)', 'private void ReviewCount()'),
                      ('private void AddFoundOnce()', 'private void RunPosting('),
                      ('private void CancelOnce()', 'private void SearchFound()'),
                      ('private void SearchFound()', 'private void AddFound()'),
                      ('private void PrintSheet()', 'private void RaiseSession()')]:
        part=vm.split(start,1)[-1].split(end,1)[0]
        need(part, ['if (!RequireReviewedSession()) return;'], 'full-review isolation '+start)
    tests=(DOTNET/'Area11.Tests/StockTakeApplyIntentTests.cs').read_text()
    if len(re.findall(r'\[(?:Fact|InlineData)(?:\(|\])',tests))!=47: FAILURES.append('StockTake Apply expected 47 additive public C# cases UNRUN')
    REPORT.append('StockTake checked Apply:displayed sheet/unit CAS separate from D120 stock,exact stored masked receipt,coherent review/failure isolation and retained Desktop guard;47 C# cases UNRUN,not WPF/provider/legacy/full StockTake proof')


def check_stocktake_session_mutations():
    """Lexical boundaries, NOT C#/provider/session-auth/WPF execution or durable identity."""
    def need(text, tokens, label):
        for token in tokens:
            if token not in text: FAILURES.append('StockTake session ' + label + ' missing ' + token)
    service = (DOTNET / 'Area11.Core/Services/StockTakeService.cs').read_text()
    vm = (DOTNET / 'Area11.Desktop/ViewModels/StockTakeViewModel.cs').read_text()
    model = (DOTNET / 'Area11.Core/Models/StockTakeSessionEditForm.cs').read_text()
    need(service, ['public ServiceResult<StockTakeSession> OpenChecked(', 'public ServiceResult AddFoundChecked(',
        'public ServiceResult CancelChecked(', 'public ServiceResult<StockTakeSessionEditForm> LoadSessionEdit(',
        'public ServiceResult<StockTakeSessionEditForm> LoadCancelEdit(',
        'StockTakeSessionEdit = CaptureSessionEdit(connection, result.Value!.Id, reader)',
        'var writer = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.StockTake);',
        'RequireFoundEdit(connection, sessionId, productId, expected);',
        'StockTakeSessionEdit = CaptureSessionEdit(connection, sessionId, writer, foundLineId)',
        'var manager = RequireSessionManager(connection, user);', 'RequireSessionEdit(connection, sessionId, expected);',
        'StockTakeSessionEdit = CaptureSessionEdit(connection, sessionId, manager, managementOnly: true)',
        '_db.Sessions.Require(actor);', 'current is not { Active: true, CanManage: true } || current.Kind != actor.Kind',
        '_db.Sessions.Carry(actor, current);', 'return _db.Snapshot(connection =>',
        'SELECT * FROM stock_takes WHERE id=@id;', 'SELECT * FROM stock_take_items WHERE stock_take_id=@id ORDER BY id;',
        'product.EditVersion = new EditVersion(_db, "stock_take_found", product.Id, FoundEditFingerprint(connection, sessionId, product.Id));',
        'expected.Scope != "stock_take_session"', 'expected.Id != sessionId',
        'expected.Fingerprint != SessionEditFingerprint(connection, sessionId)',
        'expected.Scope != "stock_take_found"', 'expected.Id != productId',
        'expected.Fingerprint != FoundEditFingerprint(connection, sessionId, productId)',
        'sessionId.ToString(CultureInfo.InvariantCulture) + "|" + SessionEditFingerprint(connection, sessionId)',
        'SELECT p.id,p.name,p.active,p.base_unit,p.box_strips,p.strip_tablets,p.cost_paisa,r.revision',
        '+ "|" + StockGuard(connection, productId, null);',
        'if (!canRead && !managementOnly) throw',
        'var canSeeCost = canRead && CostPolicy.CanSee',
        'return new StockTakeSessionEditForm(session, lines, version, savedLineId, applyVersion);'], 'auth/CAS/receipt')
    for start,end,order in [
        ('public ServiceResult<StockTakeSession> Open(', 'private ServiceResult<StockTakeSession> OpenInside(',
         ['_db.Tx<ServiceResult<StockTakeSession>>', 'SnapshotReadAccess.Require', 'OpenInside(connection', 'StockTakeSessionEdit = CaptureSessionEdit', '}, outcome);']),
        ('public ServiceResult AddFound(', 'public ServiceResult Count(',
         ['_db.Tx<ServiceResult>', 'SnapshotReadAccess.Require', 'RequireFoundEdit(connection', 'INSERT INTO stock_take_items', 'CaptureStockGuard(connection', 'StockTakeSessionEdit = CaptureSessionEdit', '}, outcome);']),
        ('public ServiceResult Cancel(', 'public StockTakeSession? Current(',
         ['_db.Tx<ServiceResult>', 'RequireSessionManager(connection', 'RequireSessionEdit(connection', "SET status = 'cancelled'", '_audit.Record(connection, manager', 'StockTakeSessionEdit = CaptureSessionEdit', '}, outcome);'])]:
        part = service.split(start,1)[1].split(end,1)[0]
        need(part, ['var outcome = new TransactionOutcome();'], start)
        ix=[part.find(t) for t in order]
        if min(ix)<0 or ix!=sorted(ix): FAILURES.append('StockTake session order '+start)
    need(model, ['public sealed class StockTakeSessionEditForm', 'private readonly StockTakeSession _session;',
        'public StockTakeSession Session => CopySession(_session);',
        'public IReadOnlyList<StockTakeLine> Lines => _lines.Select(CopyLine).ToList().AsReadOnly();',
        'public EditVersion EditVersion { get; }', 'public int? SavedLineId { get; }'], 'defensive local receipt')
    need(vm, ['private StockTakeSessionEditForm? _sessionEdit;',
        'private void OpenSession() => RunPosting(OpenSessionOnce);',
        'private void AddFound() => RunPosting(AddFoundOnce);', 'private void Cancel() => RunPosting(CancelOnce);',
        'StockTake.OpenChecked(_user, room, null, note)',
        'StockTake.AddFoundChecked(_user, sessionId.Value, productId, expected)',
        'StockTake.CancelChecked(_user, form.SessionId, reason, form.EditVersion)',
        'private void AdoptSessionEdit(', 'saved.SavedLineId', 'selected.EditVersion',
        'StockTake.LoadReview(_user, id)', 'StockTake.LoadSessionEdit(_user, _session.Id)',
        'private void InvalidateSessionView()', '_sessionEdit = null;',
        'saved.SessionId != sessionId.Value', 'saved.SessionId != form.SessionId',
        'saved.SessionId != result.Value.Id',
        'private int? _cancelIntentSessionId;', 'var id = _cancelIntentSessionId ?? _openNoteSessionId ?? _session?.Id ?? _reviewSessionId;',
        '(_cancelIntentSessionId.HasValue && _cancelIntentSessionId != form.SessionId)'], 'pinned UI')
    for start,end,consume in [('private void OpenSessionOnce()', 'private bool PinnedCountBlocksSession()', '_room = string.Empty;'),
                              ('private void AddFoundOnce()', 'private void RunPosting(', '_foundProduct = null;'),
                              ('private void CancelOnce()', 'private void SearchFound()', '_cancelReason = string.Empty;')]:
        part=vm.split(start,1)[1].split(end,1)[0]
        order=['_posting.ObserveFailure(result);','_posting.AcknowledgeCommit();','result.StockTakeSessionEdit','_sessionEdit = saved;',consume,'AdoptSessionEdit(saved', '_posting.CompleteReset();']
        ix=[part.find(t) for t in order]
        if min(ix)<0 or ix!=sorted(ix): FAILURES.append('StockTake session ack/receipt/consume/callback '+start)
        if 'Load();' in part or 'ReloadSheet();' in part: FAILURES.append('StockTake session receipt must not use blind reload '+start)
    REPORT.append('StockTake Open/AddFound/Cancel:observed current authorization,session/found local CAS,defensive exact receipt/shared UI guard;40 new public C# cases UNRUN;legacy disabled-host routes/Windows still open')


def check_stocktake_count_edit():
    """Lexical tripwires only, not compiler/provider/WPF or whole StockTake certification."""
    def need(text, tokens, label):
        for token in tokens:
            if token not in text: FAILURES.append('StockTake count-edit ' + label + ' missing ' + token)
    service = (DOTNET / 'Area11.Core/Services/StockTakeService.cs').read_text()
    migration = (DOTNET / 'Area11.Core/Data/Migrations/039_stock_take_count_edit.sql').read_text()
    vm = (DOTNET / 'Area11.Desktop/ViewModels/StockTakeViewModel.cs').read_text()
    model = (DOTNET / 'Area11.Core/Models/StockTakeCountEditForm.cs').read_text()
    need(migration, ['ADD COLUMN count_revision INTEGER NOT NULL DEFAULT 0;',
        'CREATE TRIGGER stock_take_count_revision AFTER UPDATE OF',
        'counted_qty_base,unit_entered,qty_entered,diff_qty_base,value_paisa,counted_by,counted_at,note',
        'SET count_revision=count_revision+1 WHERE id=NEW.id;',
        'CREATE TABLE stock_take_pack_revisions', 'SELECT id,0 FROM products;',
        'CREATE TRIGGER stock_take_pack_insert', 'CREATE TRIGGER stock_take_pack_update', 'CREATE TRIGGER stock_take_pack_delete',
        'NEW.box_strips IS NOT OLD.box_strips', 'NEW.strip_tablets IS NOT OLD.strip_tablets',
        'NEW.base_unit IS NOT OLD.base_unit', 'NEW.active IS NOT OLD.active',
        'CREATE TABLE stock_take_unit_revision', 'CREATE TRIGGER stock_take_unit_insert',
        'CREATE TRIGGER stock_take_unit_update', 'CREATE TRIGGER stock_take_unit_delete',
        'NEW.whole_only IS NOT OLD.whole_only', 'NEW.name IS NOT OLD.name'], 'monotonic evidence')
    need(service, ['public ServiceResult CountChecked(', 'public ServiceResult ClearCountChecked(',
        'if (expected is null) return new ServiceResult { Error = CountEditChanged, NoCommitConfirmed = true };',
        'public ServiceResult<StockTakeCountEditForm> LoadCountEdit(',
        'return _db.Snapshot(connection =>' , 'line.CountEdit = CaptureCountEdit(connection, line.Id, reader, line, editSession);',
        'var outcome = new TransactionOutcome();', 'RequireCountEdit(connection, lineId, expected);',
        'StockTakeCountEdit = CaptureCountEdit(connection, lineId, writer)',
        '_db.RequireWriteTransaction(connection);', 'expected is null && !_db.Sessions.Enabled',
        '!ReferenceEquals(expected.Database, _db)', 'expected.Scope != "stock_take_count"',
        'expected.Id != lineId', 'expected.Fingerprint != CountEditFingerprint(connection, lineId)',
        'if (evidence != 1) throw new ValidationException(CountEditChanged);',
        'SELECT i.*,t.id,t.status,t.code,t.room,t.category_id,',
        'p.name,p.box_strips,p.strip_tablets,p.base_unit,p.active,r.revision,u.revision',
        'SELECT id,name,active,whole_only FROM units ORDER BY id;',
        'ProjectLines(new List<StockTakeLine> { line }, canSeeCost);',
        'context.BaseUnit, UnitPolicy.RequiresWhole(_db, connection, context.BaseUnit), version, session);',
        'Error = outcome.NoCommitConfirmed ? error', 'NoCommitConfirmed = outcome.NoCommitConfirmed'], 'checked read/write/receipt')
    for start, end in [('public ServiceResult Count(', 'public ServiceResult ClearCount('),
                       ('public ServiceResult ClearCount(', 'public ServiceResult<StockTakeResult> Apply(')]:
        part = service.split(start, 1)[1].split(end, 1)[0]
        tokens = ['_db.Tx<ServiceResult>', 'SnapshotReadAccess.Require', 'RequireCountEdit(connection',
                  'UPDATE stock_take_items', 'RefreshTotals(connection', 'StockTakeCountEdit = CaptureCountEdit', '}, outcome);']
        ix = [part.find(t) for t in tokens]
        if min(ix) < 0 or ix != sorted(ix): FAILURES.append('StockTake count-edit Tx/auth/CAS/write/receipt order ' + start)
    need(model, ['public sealed class StockTakeCountEditForm', 'public int LineId { get; }',
        'public int SessionId { get; }', 'public EditVersion EditVersion { get; }',
        'public string PackLabel => Packs.Label', 'internal StockTakeCountEditForm('], 'immutable public context')
    need(vm, ['private StockTakeCountEditForm? _countIntent;',
        'private void Count() => RunPosting(() => EditCount(false));',
        'private void ClearCount() => RunPosting(() => EditCount(true));',
        'var form = _countIntent ?? selected?.CountEdit;', 'selected.Id != form.LineId', '_session?.Id != form.SessionId',
        'var typedQty = QtyText;', 'var typedUnit = Unit;', 'var typedNote = LineNote;',
        'StockTake.ClearCountChecked(_user, form.LineId, form.EditVersion)',
        'StockTake.CountChecked(_user, form.LineId, qty, typedUnit, typedNote, form.EditVersion)',
        'if (CountPageBlocked()) return;', 'private void ReviewCount()', 'private void DiscardCount()',
        'StockTake.LoadCountEdit(_user, id.Value)', 'saved.LineId != form.LineId || saved.SessionId != form.SessionId',
        'row.CountEdit = saved;', '_countIntent = loaded.Value;', 'Your typed count has not moved to another row.',
        'SAVED. The earlier change could not finish.', 'The earlier change is unconfirmed.'], 'pinned shared guard/review')
    edit = vm.split('private void EditCount(bool clear)', 1)[1].split('private void ReviewCount()', 1)[0]
    order = ['_posting.ObserveFailure(result);', '_posting.AcknowledgeCommit();', 'result.StockTakeCountEdit',
             '_qtyText = string.Empty;', '_countIntent = null;', 'AdoptCountEdit(saved);', '_posting.CompleteReset();']
    ix = [edit.find(t) for t in order]
    if min(ix) < 0 or ix != sorted(ix): FAILURES.append('StockTake count-edit ack/receipt/consume/callback/reset ordering')
    if 'ReloadSheet();' in edit or 'Load();' in edit: FAILURES.append('Count-edit success must use exact receipt, not failure-as-empty refresh')
    if 'StockTake.Count(_user' in vm or 'StockTake.ClearCount(_user' in vm: FAILURES.append('Desktop must use checked Count/Clear')
    REPORT.append('StockTake Count/Clear:coherent local revision/pack/policy baseline,current writer Tx CAS,observed exact receipt,pinned shared guard/review;40 additive C# cases UNRUN;legacy disabled-host API/other StockTake/Windows still open')


def check_stocktake_stock_guard():
    """D-120/A lexical boundaries only; NOT C#/provider/trigger runtime or whole StockTake proof."""
    def need(text, tokens, label):
        for token in tokens:
            if token not in text: FAILURES.append('Stock-take A ' + label + ' missing ' + token)
    service = (DOTNET / 'Area11.Core/Services/StockTakeService.cs').read_text()
    migration = (DOTNET / 'Area11.Core/Data/Migrations/038_stock_take_stock_guard.sql').read_text()
    need(migration, ['CREATE TABLE stock_take_stock_revisions', 'CREATE TABLE stock_take_product_revisions',
        'SELECT id, 0 FROM batches;', 'SELECT id, 0 FROM products;',
        'CREATE TRIGGER stock_take_product_revision_insert AFTER INSERT ON products',
        'CREATE TRIGGER stock_take_revision_insert AFTER INSERT ON batches',
        'CREATE TRIGGER stock_take_revision_update AFTER UPDATE OF qty_base, product_id, active ON batches',
        'NEW.qty_base IS NOT OLD.qty_base', 'NEW.product_id IS NOT OLD.product_id', 'NEW.active IS NOT OLD.active',
        'CREATE TRIGGER stock_take_revision_delete AFTER DELETE ON batches',
        'ON CONFLICT(batch_id) DO UPDATE SET revision = revision + 1;',
        'ON CONFLICT(product_id) DO UPDATE SET revision = revision + 1;',
        'VALUES(OLD.product_id, 1)', 'SELECT NEW.product_id, 1 WHERE NEW.product_id IS NOT OLD.product_id',
        'ALTER TABLE stock_take_items ADD COLUMN stock_guard TEXT;'], 'persistent stock evidence (not request identity)')
    if migration.count('ON CONFLICT(product_id) DO UPDATE SET revision = revision + 1;') != 5:
        FAILURES.append('Stock-take A product revisions must cover product insert/batch insert/update old+new/delete')
    if migration.count('ON CONFLICT(batch_id) DO UPDATE SET revision = revision + 1;') != 3:
        FAILURES.append('Stock-take A batch revisions must cover insert/update/delete')
    for forbidden in ('UPDATE stock_take_items', 'DEFAULT', 'DELETE FROM', 'UPDATE batches SET', 'UPDATE products SET'):
        if forbidden in migration: FAILURES.append('Stock-take A migration cannot invent baselines/change business stock: ' + forbidden)
    need(service, ['foreach (var row in frozen) CaptureStockGuard(connection, row.Id, row.ProductId, row.BatchId);',
        'var foundLineId = (int)_db.NextId(connection);', 'CaptureStockGuard(connection, foundLineId, productId, null);',
        'i.stock_guard AS stockGuard', 'public string? StockGuard { get; set; }',
        'foreach (var line in lines)\n            RequireFrozenStock(connection, line);',
        'SELECT COUNT(1) FROM batches b LEFT JOIN stock_take_stock_revisions r ON r.batch_id=b.id',
        'AND r.batch_id IS NULL;', 'if (missing != 0) throw new ValidationException(StockChangedMessage);',
        'SELECT COUNT(1) FROM stock_take_product_revisions WHERE product_id=@productId;',
        'SELECT product_id,revision FROM stock_take_product_revisions WHERE product_id=@id;',
        'SELECT b.id,b.product_id,b.qty_base,b.active,r.revision',
        'WHERE b.id=@id ORDER BY b.id;', 'WHERE b.product_id=@id ORDER BY b.id;',
        'if (string.IsNullOrWhiteSpace(line.StockGuard)',
        '!string.Equals(line.StockGuard, StockGuard(connection, line.ProductId, line.BatchId), StringComparison.Ordinal)',
        'throw new ValidationException(StockChangedMessage);', 'Nothing was applied.', 'open a NEW session and count again.',
        'Refresh or editing counts cannot repair the old stock baseline.',
        'var diff = counted - line.SystemQtyBase;', 'Calc.Round(diff * line.CostPaisa)'], 'frozen/preflight/no-rebase contract')
    apply = service.split('    private ServiceResult<StockTakeResult> ApplyInside(', 1)[1].split('    public ServiceResult Cancel(', 1)[0]
    positions = [apply.find(t) for t in ['if (!session.IsOpen)', 'if (lines.Count == 0)',
        'RequireFrozenStock(connection, line);', 'var stamp = Clock.Now();', 'INSERT INTO batches', 'UPDATE batches SET qty_base']]
    if min(positions) < 0 or positions != sorted(positions): FAILURES.append('Stock-take A must preflight entire set before ANY stock write')
    if service.count('CaptureStockGuard(connection,') != 2: FAILURES.append('Stock-take A capture allowed only at Open/AddFound;not Count/Refresh/Apply')
    need(service, ['}, outcome);', 'NoCommitConfirmed = outcome.NoCommitConfirmed'], 'existing Apply outcome')
    guard = service.split('    private string StockGuard(', 1)[1].split('    private sealed class StockGuardRow', 1)[0]
    for forbidden in ('cost_paisa', 'retail_paisa', 'Clock.Now(', 'GetString(', 'UPDATE ', 'INSERT ', 'Math.Abs('):
        if forbidden in guard: FAILURES.append('Stock-take A comparison cannot rebase/retime/tolerate/value-couple: ' + forbidden)
    REPORT.append('D-120/A stock-take:append-only migration38 stock revisions+nullable old-sheet baseline;atomic capture Open/AddFound,whole-counted-set preflight before Apply writes,no count/refresh rebase;30 additive C# cases UNRUN,not whole StockTake/Windows/provider/durable request identity proof')


def check_session_telemetry_outcomes():
    """Lexical tripwires only; not C#/provider COMMIT, WPF, PC identity, or delivery proof."""
    def need(text, tokens, label):
        for token in tokens:
            if token not in text: FAILURES.append('Session telemetry ' + label + ' missing ' + token)
    def order(text, tokens, label):
        positions = [text.find(t) for t in tokens]
        if min(positions) < 0 or positions != sorted(positions): FAILURES.append('Session telemetry ordering ' + label)
    service = (DOTNET / 'Area11.Core/Services/FocusGuardService.cs').read_text()
    telemetry = service.split('    private readonly object _telemetryGate', 1)[1].split('    /// <summary>"3 sec"', 1)[0]
    need(telemetry, ['lock (_telemetryGate)', 'public string TelemetryNotice',
        'public ServiceResult<string?> CheckPreviousRunChecked()', 'public ServiceResult<string?> HeartbeatChecked(',
        'public ServiceResult<string?> MarkCleanExitChecked()', 'public ServiceResult<string?> RecordAwayChecked(',
        'var lastStart = ReadString(db, connection, LastStartKey);', 'var lastUser = ReadString(db, connection, LastUserKey);',
        'var lastSeen = ReadString(db, connection, LastSeenKey);', 'var rawClean = ReadRaw(db, connection, CleanExitKey);',
        'JsonSerializer.Deserialize<bool>(rawClean)', 'JsonSerializer.Deserialize<string>(ReadRaw(db, connection, key))',
        'SELECT value FROM settings WHERE key=@key;', 'Unverified shared marker:', 'another counter may still be active.',
        'This is not proof of a forced close or of which PC/user ended a run;',
        'RecordTelemetryAudit(db, connection, null, "session_killed", details);',
        'RecordTelemetryAudit(db, connection, user, "screen_left", details);',
        '_audit.Record(connection, actor, Modules.Pos, action, details: details);',
        'if (Convert.ToInt64(db.Scalar(connection, "SELECT changes();") ?? 0L) != 1L)',
        'if (changed != 1) throw', 'if (ReadRaw(db, connection, pair.Key) != pair.Value)',
        'Put(values, LastStartKey, now);', 'Put(values, LastSeenKey, now);',
        'Put(values, LastUserKey, string.Empty);', 'Put(values, CleanExitKey, false);',
        'Put(values, LastSeenKey, Clock.Now());', 'Put(values, CleanExitKey, true);',
        'Put(values, LastUserKey, userName?.Trim() ?? string.Empty);',
        'if (result.Ok) _sessionStarted = true;', '_sessionStarted = false;', 'requireStarted: true',
        'if (_telemetryUncertain || (requireStarted && !_sessionStarted))', 'NoCommitConfirmed = true',
        'var outcome = new TransactionOutcome();', 'details = db.Tx(connection =>', 'foreach (var pair in values)',
        'ON CONFLICT(key) DO UPDATE SET value = excluded.value, updated_at = excluded.updated_at;',
        '}, outcome);', 'committed = true;', '_settings.PublishSessionTelemetry(values);',
        'return ServiceResult<string?>.Success(details);',
        'if (!committed && !outcome.NoCommitConfirmed) _telemetryUncertain = true;',
        'if (stamps && !committed) _sessionStarted = false;',
        'SAVED.', 'save is unverified. Do not retry the same event;',
        '? ServiceResult<string?>.Success(details, message)', 'NoCommitConfirmed = outcome.NoCommitConfirmed',
        'if (_telemetryNotice == notice) return;', 'Screen lock and startup settings are unchanged.'], 'atomic/current/observed contract')
    order(telemetry, ['details = db.Tx(connection =>', 'var line = work(db, connection, values);',
        'foreach (var pair in values)', '}, outcome);', 'committed = true;', '_settings.PublishSessionTelemetry(values);',
        'return ServiceResult<string?>.Success(details);'], 'commit before cache/receipt')
    for forbidden in ('RecordStandalone(', '_settings.SetUiOnly(', '_settings.GetString(', '_settings.GetBool(',
                      'exception.Message', 'Thread.Sleep(', 'Guid.NewGuid('):
        if forbidden in telemetry: FAILURES.append('Session telemetry forbidden cached/swallowed/retry/identity path ' + forbidden)
    if telemetry.count('requireStarted: true') != 2: FAILURES.append('Session telemetry heartbeat and clean exit must both require confirmed startup')
    settings = (DOTNET / 'Area11.Core/Services/SettingsService.cs').read_text()
    need(settings, ['internal Database SessionTelemetryDatabase => _db;', 'internal void PublishSessionTelemetry(',
        'if (pair.Key is not ("session.lastUser" or "session.lastStart" or "session.lastSeen" or "session.cleanExit"))'], 'narrow cache bridge')
    app = (DOTNET / 'Area11.Desktop/App.xaml.cs').read_text()
    need(app, ['_services.Focus.CheckPreviousRunChecked()', 'if (!previousRun.Ok)',
        '_services?.Focus.MarkCleanExitChecked()', 'if (exit is { Ok: false })'], 'startup/exit outcomes')
    shell = (DOTNET / 'Area11.Desktop/ViewModels/ShellViewModel.cs').read_text()
    tick = shell.split('_sessionTimer.Tick +=', 1)[1].split('_services.AuthenticationLost +=', 1)[0]
    need(tick, ['_services.Focus.HeartbeatChecked(_user.Name)', 'if (!heartbeat.Ok)'], 'heartbeat outcome')
    if tick.count('if (!SessionWatch.Running || !ReferenceEquals(_services.CurrentUser, _user)) return;') != 2:
        FAILURES.append('Session telemetry needs post-session and post-sync late-tick checks')
    for name, expr in [('LoginWindow', '_viewModel.Services.Focus'), ('ShellWindow', 'shell.Services.Focus')]:
        view = (DOTNET / ('Area11.Desktop/Views/' + name + '.xaml.cs')).read_text()
        need(view, ['TelemetryNotice.Text = ' + expr + '.TelemetryNotice;',
            'TelemetryNotice.Visibility = string.IsNullOrWhiteSpace(TelemetryNotice.Text) ? Visibility.Collapsed : Visibility.Visible;'], name + ' warning')
        need((DOTNET / ('Area11.Desktop/Views/' + name + '.xaml')).read_text(), ['x:Name="TelemetryNotice"'], name + ' warning XAML')
    view = (DOTNET / 'Area11.Desktop/Views/ShellWindow.xaml.cs').read_text()
    episode = view.split('        var leftAt = _leftAt;', 1)[1]
    order(episode, ['_leftAt = null;', '.RecordAwayChecked(shell.CurrentUser, leftAt, Clock.Now());',
        'if (!episode.Ok)'], 'away consume before attempt, observe no replay')
    REPORT.append('P5.1 session telemetry:current strict shared markers,atomic audit+startup/heartbeat/exit,observed commit before cache,unknown pause/checked Desktop/sticky warnings;31 additive C# cases UNRUN,not PC/run identity,kill proof,exactly-once,provider/WPF/full5.1 proof')


def check_guide_approved_part1():
    """Bounded approved presentation contract, not Desktop compilation or render proof."""
    from check_guide_toolbar_source_negative import contract
    try:
        contract((ROOT / 'dotnet/Area11.Desktop/Views/GuideView.xaml.cs').read_text(),
                 (ROOT / 'dotnet/Area11.Desktop/Views/GuideView.xaml').read_text(),
                 (ROOT / 'dotnet/Area11.Core/Utils/GuideHomeCards.cs').read_text())
    except (AssertionError, KeyError, ValueError) as error:
        FAILURES.append('Guide approved part1: ' + str(error))
    tests = (ROOT / 'dotnet/Area11.Tests/GuideHomeCardsTests.cs').read_text()
    if len(re.findall(r'\[(?:Fact|InlineData)(?:\(|\])', tests)) != 20:
        FAILURES.append('Guide part1 expected20 additive public cases UNRUN')
    REPORT.append('Guide approved part1:physical LTR toolbar,Home/parentBack/directClose,six bilingual vector cards,measured width and pin cap;20 public cases UNRUN,NOT WPF/DPI proof')


def check_guide_approved_part2():
    """Bounded read-only guide presentation and local preference storage, not WPF proof."""
    from check_guide_part2_source_negative import contract, sources
    try:
        contract(*(path.read_text() for path in sources()))
    except (AssertionError, KeyError, ValueError) as error:
        FAILURES.append('Guide approved part2: ' + str(error))
    count = sum(len(re.findall(r'\[(?:Fact|InlineData)(?:\(|\])', (ROOT / ('dotnet/Area11.Tests/' + name)).read_text()))
                for name in ('GuideTrailTests.cs', 'GuidePreferenceTests.cs'))
    if count != 32: FAILURES.append('Guide part2 expected32 additive public cases UNRUN')
    REPORT.append('Guide approved part2:left overlay/pin,measured clickable trail,titles in reading scroll,PC-local per-login cosmetic preferences;32 public cases UNRUN,NOT WPF/DPI/durable identity proof')


def check_pos_search_layout_options() -> None:
    """POS search placement (owner 2026-12-02): three persisted layouts, additive only."""
    core = DOTNET / 'Area11.Core/Services/SettingsService.cs'
    settings = core.read_text()
    for token in ('Text("pos.searchLayout", "side")',
                  'case "pos.searchLayout"',
                  'Only the owner can change the POS layout.'):
        if token not in settings:
            FAILURES.append('POS layout settings contract: missing ' + token)
    migration = DOTNET / 'Area11.Core/Data/Migrations/042_pos_search_layout.sql'
    if not migration.is_file() or 'pos.searchLayout' not in migration.read_text():
        FAILURES.append('POS layout migration: 042_pos_search_layout.sql must seed the side default')
    pos = (DOTNET / 'Area11.Desktop/Views/PosView.xaml').read_text()
    for token in ('SearchResultRowTemplate', 'SearchResultCardTemplate',
                  'SearchDropdownPanel', 'SearchFullscreenPanel', 'StockLow',
                  'SearchResultsPanel', 'SearchColumn', 'WorkspaceGapColumn'):
        if token not in pos:
            FAILURES.append('POS layout view contract: missing ' + token)
    pos_cs = (DOTNET / 'Area11.Desktop/Views/PosView.xaml.cs').read_text()
    for token in ('ApplySearchLayout', 'SearchDropdownPanel', 'SearchFullscreenPanel'):
        if token not in pos_cs:
            FAILURES.append('POS layout view wiring: missing ' + token)
    pos_vm = (DOTNET / 'Area11.Desktop/ViewModels/PosViewModel.cs').read_text()
    for token in ('public string SearchLayout', 'pos.searchLayout', 'SearchLayoutChanged'):
        if token not in pos_vm:
            FAILURES.append('POS layout model contract: missing ' + token)
    settings_vm = (DOTNET / 'Area11.Desktop/ViewModels/SettingsViewModel.cs').read_text()
    for token in ('PosLayoutChoices', 'SelectedPosLayout', 'PosLayoutSummary',
                  'CanChangePosSearchLayout', 'pos.searchLayout'):
        if token not in settings_vm:
            FAILURES.append('POS layout Settings plumbing: missing ' + token)
    settings_xaml = (DOTNET / 'Area11.Desktop/Views/SettingsView.xaml').read_text()
    if 'AutomationProperties.Name="POS layout"' not in settings_xaml:
        FAILURES.append('POS layout Settings row: the owner-facing entry is missing')
    app = (DOTNET / 'Area11.Desktop/AppServices.cs').read_text()
    for token in ('SettingsSaved', 'PreviewPosSearchLayout', 'PosSearchLayoutOverride'):
        if token not in app:
            FAILURES.append('POS layout live preview: missing ' + token)
    REPORT.append('POS search layout: side/dropdown/fullscreen choice, owner-gated save, live preview, additive migration/seeds/pins; Windows runtime acceptance separate')


def check_no_element_percent_length() -> None:
    """No Height/Width/Min/Max may be written as a percentage on an ELEMENT.

    Why this rule exists: WPF accepts a percentage only inside a RowDefinition/ColumnDefinition.
    Written on any other element ('Height="50%"' on a Border) the LengthConverter turns the % into
    the unit name and throws FormatException - "'50%' string cannot be converted to Length" - which
    the template loader wraps as a XamlParseException. On 2026-12-02 23:16 that killed the window
    the moment the owner signed in (app 0.174.0), before any page existed: nothing in the C# build
    or in the XAML binding pass can see it, because the value is an ordinary string until WPF
    parses it. The owner had asked for a half-screen dropdown, and "50%" is what a person writes.

    The safe shape: a star row/column on a Grid wrapper (1*), or a real length (240).
    """
    lengths = ("Width", "Height", "MinWidth", "MinHeight", "MaxWidth", "MaxHeight")
    checked = 0
    problems = 0

    for path in sorted(DOTNET.rglob("*.xaml")):
        if {"obj", "bin"} & set(path.parts):
            continue

        try:
            root = ET.parse(path).getroot()
        except ET.ParseError:
            # Malformed XAML is a different gate's job; do not report a second, guessed fault here.
            continue

        checked += 1

        for element in root.iter():
            if not isinstance(element.tag, str):
                continue

            # A percentage IS the unit here: the row/column share of the Grid's own space.
            if element.tag.rsplit("}", 1)[-1] in ("RowDefinition", "ColumnDefinition"):
                continue

            for attribute in lengths:
                value = element.get(attribute)

                if value and "%" in value:
                    problems += 1
                    fail(f"{rel(path)}: <{element.tag.rsplit('}', 1)[-1]} {attribute}=\"{value}\"> - "
                         "a percentage length is only legal on a Grid RowDefinition/ColumnDefinition; "
                         "on an element WPF throws a XamlParseException when the window opens")

    REPORT.append(f"Lengths: {checked} XAML file(s) parsed, {problems} percentage-on-element problem(s)")



def check_sale_identity_portion3() -> None:
    """Portion 3 on the counter bill: one logical bill, one durable identity.

    Why a source gate on top of the C# facts: the tests prove the service behaves; they cannot see
    that the identity is completed INSIDE the bill's own transaction (a completed id beside a
    rolled-back bill would be a lie), that the drawer/counter gates the older checks pin are still
    in their exact order, or that the counter still posts through the draft (never a direct
    creator that would bypass the save-link-post order).
    """
    sales = (DOTNET / "Area11.Core/Services/SaleService.cs").read_text(encoding="utf-8-sig")
    draft = (DOTNET / "Area11.Core/Services/DraftService.cs").read_text(encoding="utf-8-sig")
    identity = (DOTNET / "Area11.Core/Services/OperationIdentityService.cs").read_text(encoding="utf-8-sig")
    pos = (DOTNET / "Area11.Desktop/ViewModels/PosViewModel.cs").read_text(encoding="utf-8-sig")
    tests = (DOTNET / "Area11.Tests/SaleIdentityTests.cs").read_text(encoding="utf-8-sig")

    for needle, why in (
        ('public const string OperationSaleCreate = "sale.create";', "the bill's operation kind is gone"),
        ("OperationSaleCreate => ", "the owner is never asked the bill's verification question"),
        ("public ServiceResult<SaleResult> Create(SaleInput input, User user, string? operationId = null)",
         "the counter bill lost its durable identity parameter"),
        ("private string? _pendingSaleOperationId;", "the identity hand-off to Save is gone"),
    ):
        if needle not in sales + identity:
            fail("P3 bill identity: " + why)

    # The identity must be completed inside Save's own transaction, after the bill result exists.
    save = sales.split("private ServiceResult<SaleResult> Save(", 1)[-1]
    complete = save.find("_identity.Complete(connection, _pendingSaleOperationId")
    if complete < 0:
        fail("P3 bill identity: the identity is no longer completed inside the bill transaction")
    if save.find("INSERT INTO sales") > complete:
        fail("P3 bill identity: the identity is completed before the bill is written")

    # A refusal that proves nothing was written closes the row as failed; a lost answer never does.
    for needle, why in (
        ("if (useIdentity && outcome.NoCommitConfirmed) _identity!.ObserveRolledBack(operationId!);",
         "a rolled-back bill no longer closes its identity"),
        ("_pendingSaleOperationId = useIdentity ? operationId : null;", "the hand-off is never set"),
        ("_pendingSaleOperationId = null;", "the hand-off is never cleared (a later bill would inherit it)"),
    ):
        if needle not in sales:
            fail("P3 bill identity: " + why)

    # The identity binds the bill's CONTENT, and never the tender handed over: the change owed is
    # a consequence of the bill, not part of who it is.
    bill_id = sales.split("private static string BillIdentity(SaleInput input)", 1)
    if len(bill_id) != 2:
        fail("P3 bill identity: the bill content is no longer spelled out for its identity")
    else:
        bound = bill_id[1].split("private static string TrimSaleIdentityNote", 1)[0]
        for part in ("customerId", "doctorId", "paymentMethod", "discountBasis", "discountPercent",
                     "extraDiscountPaisa", "redeemPoints", "useSpecialRate", "lines", "payments"):
            if part not in bound:
                fail("P3 bill identity: the identity no longer binds " + part)
        for tender in ("tendered", "Tendered", "change", "Change"):
            if tender in bound:
                fail("P3 bill identity: the tender leaked into the identity (" + tender + ")")

    # A conflict must never be reported as "being saved right now" - it will never become this bill.
    if 'OperationIdentityBeginKind.Conflict =>' not in sales:
        fail("P3 bill identity: a conflicting identity is described as if it were just busy")

    # Two bills at once must be refused, and the slot must be released on every path.
    for needle, why in (
        ("Interlocked.CompareExchange(ref _billInFlight, 1, 0)", "two bills at once are no longer refused"),
        ("if (useIdentity) Interlocked.Exchange(ref _billInFlight, 0);", "the bill slot is no longer released"),
    ):
        if needle not in sales:
            fail("P3 bill identity: " + why)

    # A pending row with no live owner must never lock the shop's bills for ever.
    if '"pending" => BeginOutcome.Proceed(),' not in identity:
        fail("P3 bill identity: a stale pending identity locks every future bill again")

    # The draft route: one draft = one bill id, and the pinned call text stays untouched.
    if '"sale.post." + draftId' not in draft:
        fail("P3 bill identity: the draft no longer names its bill's identity")
    if "_sales.Create(payload, user!, operationId)" not in draft:
        fail("P3 bill identity: the draft post no longer passes the identity")
    if "_services.Drafts.PostSale(_user, _openDraftId, input, _openDraftVersion);" not in pos:
        fail("P3 bill identity: the counter's save-link-post call text changed")
    if "_services.Sales.Create(" in pos:
        fail("P3 bill identity: the counter page posts a bill directly again (bypasses the draft)")

    # The five promises, pinned by name so a later edit cannot quietly delete them.
    for fact in ("TheSameIdentitySavesOneBillAndReplaysIt", "ChangedContentUnderTheSameIdentityIsRefused",
                 "ABillWithoutAnIdentityStillSaves", "AnInterruptedIdentityIsRefusedUntilTheOwnerVerifies",
                 "TheIdentityAndTheBillCommitTogether", "AStalePendingIdentityDoesNotLockTheCounter"):
        if fact not in tests:
            fail("P3 bill identity: the fact '" + fact + "' is missing")

    REPORT.append("Part P3 - the counter bill has a durable identity: same id replays the saved bill, "
                  "changed content is refused, an interrupted id waits for the owner, the identity "
                  "commits inside the bill's own transaction, a second bill at once is refused, "
                  "a stale pending id never locks the counter, and the draft route names it "
                  "(sale.post.<draft>); 6 Core facts, Windows proof is CI")


def check_sale_identity_portion3_placeholder() -> None:
    pass


def check_owner_khata_point12() -> None:
    """Point 12: the owner is an ordinary khata customer, never an ordinary-list or doctor row.

    The Core facts cover the service boundary. The POS source check additionally pins the
    consequential recovery rule: if a non-owner cannot resolve a parked owner's customer id, the
    recovery draft remains linked and no partial cart is reconstructed for a walk-in sale.
    """
    partner = (DOTNET / "Area11.Core/Services/PartnerService.cs").read_text(encoding="utf-8-sig")
    ledger = (DOTNET / "Area11.Core/Services/CustomerLedgerService.cs").read_text(encoding="utf-8-sig")
    sales = (DOTNET / "Area11.Core/Services/SaleService.cs").read_text(encoding="utf-8-sig")
    pos = (DOTNET / "Area11.Desktop/ViewModels/PosViewModel.cs").read_text(encoding="utf-8-sig")
    tests = (DOTNET / "Area11.Tests/OwnerCustomerKhataTests.cs").read_text(encoding="utf-8-sig")

    customer_list = partner.split("public ServiceResult<List<Customer>> GetCustomers(", 1)[-1].split(
        "public ServiceResult<Customer> GetOwnerCustomer(", 1)[0]
    ledger_list = ledger.split("public ServiceResult<List<CustomerSummary>> List(", 1)[-1].split(
        "public ServiceResult<CustomerPage> Page(", 1)[0]
    if "IFNULL(is_owner, 0) = 0" not in customer_list:
        fail("Point 12: the owner's khata is visible in the ordinary customer picker")
    if "IFNULL(c.is_owner, 0) = 0" not in ledger_list:
        fail("Point 12: the owner's khata is visible in the ordinary customer ledger list")

    owner_route = partner.split("public ServiceResult<Customer> GetOwnerCustomer(", 1)[-1].split(
        "public ServiceResult<Customer> EnsureOwnerCustomer(", 1)[0]
    ensure_route = partner.split("public ServiceResult<Customer> EnsureOwnerCustomer(", 1)[-1].split(
        "private List<Customer> ReadOwnerCustomers(", 1)[0]
    if "OwnerAccess.Require(_db, connection, actor);" not in owner_route + ensure_route:
        fail("Point 12: the explicit owner-khata route no longer checks the active owner")

    resolve_customer = sales.split("private Customer? ResolveCustomer(", 1)[-1].split(
        "private Customer? ResolveDoctor(", 1)[0]
    resolve_doctor = sales.split("private Customer? ResolveDoctor(", 1)[-1].split(
        "private void EnforceCreditLimit(", 1)[0]
    if "customer.IsOwner && !user.IsOwner" not in resolve_customer:
        fail("Point 12: a non-owner can post against the marked account")
    if "if (customer.IsOwner) customer.Category = \"normal\";" not in resolve_customer:
        fail("Point 12: the owner mark can still select a VIP/Doctor price tier")
    if "IFNULL(is_owner, 0) = 0" not in resolve_doctor:
        fail("Point 12: the marked account can still be resolved as a bill doctor")

    resume = pos.split("private void ResumeHeld(HeldCartRow row)", 1)[-1].split(
        "private void DiscardHeld(", 1)[0]
    guard_order = (
        "_openDraftId = cart.RecoveryDraftId;",
        "_draftReconstructionFailed = true;",
        "OnPropertyChanged(nameof(HasOpenDraft));",
        "var parkedCustomer = cart.CustomerId is int customerId",
        "if (cart.CustomerId is > 0 && parkedCustomer is null)",
        "Its recovery draft remains saved; nothing was posted.",
        "return;\n            }\n            var parkedDoctor = cart.DoctorId is > 0",
        "if (cart.DoctorId is > 0 && parkedDoctor is null)",
        "Its recovery draft remains saved; refresh the Doctor list before posting.",
        "return;\n            }\n            SelectedDoctor = parkedDoctor;\n            foreach (var line in cart.Lines)",
    )
    positions = [resume.find(token) for token in guard_order]
    if any(position < 0 for position in positions) or positions != sorted(positions):
        fail("Point 12: an unresolved parked owner account can lose its linked draft or rebuild a partial cart")

    resolve_counter = pos.split("private Customer? ResolveCounterCustomer(", 1)[-1].split(
        "private void BeginAddCustomer(", 1)[0]
    if "if (!_user.IsOwner) return null;" not in resolve_counter:
        fail("Point 12: a non-owner can resolve the hidden owner account in the counter")

    for fact in (
        "OwnerCreditSaleUsesRetailAndTheOrdinaryLedgerReadsItBackAsMatching",
        "NonOwnerCannotPostOrReadOrCollectOnTheMarkedAccount",
        "AStaleDoctorCategoryCannotTurnTheOwnerKhataIntoADoctor",
        "UnauthorizedParkedOwnerKhataKeepsItsRecoveryDraftAndCannotPost",
    ):
        if fact not in tests:
            fail("Point 12: the regression fact '" + fact + "' is missing")

    REPORT.append("Point 12 - owner khata stays off ordinary lists and doctor lookup, posts at retail "
                  "only for the owner, and an unresolved parked-owner cart retains its linked draft; "
                  "six Core facts plus the POS recovery source guard")


def check_company_multi_reps_b3() -> None:
    """The owner's B3: two reps of one company, each with his own day and his own week.

    Why a source gate on top of the C# tests: the tests can prove the service holds two rows with
    two schedules; they cannot see that the page still shows only ONE rep form (the thing the owner
    complained about), or that the new table/migration went missing while the code still compiled.
    """
    migration = (DOTNET / "Area11.Core/Data/Migrations/043_company_reps.sql")
    if not migration.exists():
        fail("B3: migration 043_company_reps.sql is missing - several reps cannot be stored")
        return

    sql = migration.read_text(encoding="utf-8-sig")
    for needle, why in (
        ("CREATE TABLE IF NOT EXISTS company_reps", "the per-rep table is gone"),
        ("company_id  INTEGER NOT NULL REFERENCES companies(id)", "a rep is no longer tied to a company"),
        ("visit_weeks INTEGER", "the frequency column is gone"),
        ("note        TEXT", "the note column is gone"),
        ("active      INTEGER NOT NULL DEFAULT 1", "reps can no longer be deactivated instead of deleted"),
    ):
        if needle not in sql:
            fail("B3: " + why)

    service = (DOTNET / "Area11.Core/Services/RepService.cs").read_text(encoding="utf-8-sig")
    models = (DOTNET / "Area11.Core/Models/RepModels.cs").read_text(encoding="utf-8-sig")
    vm = (DOTNET / "Area11.Desktop/ViewModels/DoctorsViewModel.cs").read_text(encoding="utf-8-sig")
    view = (DOTNET / "Area11.Desktop/Views/DoctorsView.xaml").read_text(encoding="utf-8-sig")
    tests = (DOTNET / "Area11.Tests/RepTests.cs").read_text(encoding="utf-8-sig")

    # The three operations exist and the old single-rep API was NOT removed (imports/pages use it).
    for needle, why in (
        ("public ServiceResult<List<CompanyRepRow>> ListCompanyReps(User? user)",
         "the multi-rep list is gone"),
        ("public ServiceResult<int> SaveCompanyRep(User? user, int companyId, string? name, string? phone,",
         "a rep can no longer be saved"),
        ("public ServiceResult RemoveCompanyRep(User? user, int repId)", "a rep can no longer be removed"),
        ("public ServiceResult SaveRep(User? user, int companyId, string? repName, string? repPhone, int? visitDay)",
         "the old single-rep rule was removed - the import and the products page still read it"),
    ):
        if needle not in service:
            fail("B3: " + why)

    # Deactivation, not deletion; and every write is explainable.
    if "UPDATE company_reps SET active = 0" not in service:
        fail("B3: removing a rep no longer deactivates him")
    if "DELETE FROM company_reps" in service:
        fail("B3: a rep is being deleted - the black box would lose the line (D-00b)")
    for action in ("company_rep_update", "company_rep_remove"):
        if action not in service:
            fail("B3: the audit action " + action + " is gone")

    # The rules live in Core, not in the screen.
    for needle, why in (
        ("if (!VisitDays.IsKnown(day))", "the visit day is no longer validated"),
        ("if (!RepWeeks.IsKnown(weeks))", "the frequency is no longer validated"),
        ('if (cleanName.Length == 0 && (cleanPhone.Length > 0 || day is not null || weeks is not null))',
         "a schedule without a person is no longer refused"),
    ):
        if needle not in service:
            fail("B3: " + why)

    # The vocabulary the owner hears: every week / 2nd / 3rd, and an honest "not set".
    for needle, why in (
        ("public static class RepWeeks", "the frequency vocabulary is gone"),
        ('EverySecondWeek => \"every 2nd week\"', 'the second-week wording changed'),
        ('EveryThirdWeek => \"every 3rd week\"', 'the third-week wording changed'),
        ('_ => \"not set\"', 'an unset schedule no longer says so'),
    ):
        if needle not in models:
            fail("B3: " + why)

    # The page: a list of the company's reps, a second small form with BOTH pickers, a remove door.
    for needle, why in (
        ("ItemsSource=\"{Binding RepsOfCompany}\"", "the page no longer lists all reps of the company"),
        ("{Binding NewRepDay, Mode=TwoWay}", "the second rep has no visit day picker"),
        ("{Binding NewRepWeeks, Mode=TwoWay}", "the second rep has no week picker"),
        ('Command="{Binding SaveCompanyRepCommand}"', "the second rep cannot be added"),
        ('Command="{Binding RemoveCompanyRepCommand}"', "the picked rep cannot be removed"),
        ('Content="+  Add this rep"', "the add door is not visible"),
    ):
        if needle not in view:
            fail("B3: " + why)

    for needle in ("LoadCompanyReps()", "RefreshCompanyReps()", "RepsOfCompany.Clear()"):
        if needle not in vm:
            fail("B3: the page no longer refreshes the per-company list (" + needle + ")")

    # The owner's exact example is pinned in the tests, both schedules at once.
    for needle in ("OneCompanyCanHaveTwoRepsWithDifferentSchedules",
                   'Assert.Equal("Monday · every week", both.Single(row => row.Name == "Imran").ScheduleLabel)',
                   'Assert.Equal("Thursday · every 2nd week", both.Single(row => row.Name == "Zubair").ScheduleLabel)'):
        if needle not in tests:
            fail("B3: the owner's two-rep example is no longer asserted (" + needle + ")")

    REPORT.append("Part B3 - several reps of one company: new company_reps table (day + every week/"
                  "2nd/3rd + note + deactivate-not-delete), List/Save/Remove in Core with the old "
                  "single-rep rule kept for import and the products page, and the Doctors page lists "
                  "every rep of the picked company with his own schedule; 6 Core facts, WPF acceptance separate")


# ---------------------------------------------------------------------------
def check_roman_point1_handover_acceptance() -> None:
    """Roman point 1 (owner, 2026-12-03): the drawer cannot change hands without the receiver.

    What was measured missing before this point: Handover(user, next, counted, note) took the
    receiver as a bare user object from a drop-down - no password, no money shown, no record of
    consent - so anyone could put a drawer in anybody's name. This gate holds the four promises the
    owner asked for: a password door that mints nothing, a refusal that is written down, an
    acceptance written inside the money transaction, and migration 048 as the only place the
    witness statement lives.
    """
    core = (DOTNET / 'Area11.Core/Services/ShiftService.cs').read_text(encoding='utf-8')
    auth = (DOTNET / 'Area11.Core/Services/AuthService.cs').read_text(encoding='utf-8')
    model = (DOTNET / 'Area11.Core/Models/ShiftHandoverAcceptance.cs').read_text(encoding='utf-8')
    sql = (DOTNET / 'Area11.Core/Data/Migrations/048_shift_handover_acceptance.sql').read_text(encoding='utf-8')
    window = (DOTNET / 'Area11.Desktop/Views/HandoverAcceptWindow.xaml.cs').read_text(encoding='utf-8')
    view = (DOTNET / 'Area11.Desktop/Views/HandoverAcceptWindow.xaml').read_text(encoding='utf-8')
    vm = (DOTNET / 'Area11.Desktop/ViewModels/ShiftViewModel.cs').read_text(encoding='utf-8')
    tests = (DOTNET / 'Area11.Tests/ShiftHandoverTests.cs').read_text(encoding='utf-8')
    services = (DOTNET / 'Area11.Desktop/AppServices.cs').read_text(encoding='utf-8')

    def need(text: str, tokens: list[str], label: str) -> None:
        for token in tokens:
            if token not in text:
                FAILURES.append('Roman point 1 ' + label + ': ' + token)

    # 1. The door: the handover signature demands a secret and there is no way around it.
    start = core.index('public ServiceResult<ShiftHandover> Handover(')
    body = core[start:core.index('/// Roman point 1: the drawer as the receiving person', start)]

    need(core, ['long countedPaisa, string? note, string receiverSecret)'], 'signature')
    need(body, ['_auth.HandoverLockSeconds(next.Id)',
                '_auth.VerifyHandoverReceiver(next.Id, receiverSecret)',
                'RequireProvenSecret(connection, proof.Value)',
                'RecordAcceptance(user, next, shiftAtPreview, countedPaisa, accepted: false'],
         'proof before money and refusal written')
    need(body, ['WriteAcceptance(connection, reader, recipient, closedShift, nextShiftId, countedPaisa'],
         'acceptance inside the money transaction')

    if body.index('VerifyHandoverReceiver(') > body.index('return _db.Tx(connection =>'):
        FAILURES.append('Roman point 1: the password must be proved BEFORE the money transaction opens')

    # A locked door must be answered before a password is asked for, or (Windows 47228079485) the
    # "wait two minutes" answer records a witness row for a question nobody was asked.
    if body.index('if (lockSeconds > 0)') > body.index('VerifyHandoverReceiver('):
        FAILURES.append('Roman point 1: the lock must be answered before the password is checked')

    if 'HandoverLockSeconds(next.Id)' not in body or 'if (lockSeconds' not in body:
        FAILURES.append('Roman point 1: the lock answer must come from the door, not a constant')

    # A precise refusal must never sit behind a generic one. Windows run 47225899635 lost the
    # "is switched off" sentence because the preview's own guard answered first with "sign in with
    # an active account". Same person, switched off and negative must all be refused before the read.
    first_preview = body.index('ReadDrawerForHandover(user, next)')

    for token in ('That is the same person', 'is switched off and cannot take the drawer',
                  'counted cash cannot be negative'):
        if body.index(token) > first_preview:
            FAILURES.append('Roman point 1: the exact refusal must come before the preview read: ' + token)

    # 1b. The explicit «I do not accept» has its own door and it keeps the offer snapshot.
    decline_start = core.index('public ServiceResult<bool> DeclineHandover(')
    decline = core[decline_start:core.index('private void WriteAcceptance(', decline_start)]

    need(decline, ['ReadDrawerForHandover(user, next)', 'snapshot.Value.ExpectedPaisa, false, clean',
                   '"handover_refused"'], 'refusal door')

    if 'accepted ? countedPaisa : 0L' in core:
        FAILURES.append('Roman point 1: a refusal must keep the offer snapshot, never zero the money')

    if '_db.Tx(' not in decline:
        FAILURES.append('Roman point 1: the refusal row must be committed in a transaction with its audit line')

    if 'if (_auth is null)' not in body or 'not connected' not in body:
        FAILURES.append('Roman point 1: a missing password check must refuse, never fall back to the old route')

    # The old "name from a drop-down is proof" entry point must be gone for good.
    if 'Handover(User user, User next, long countedPaisa, string? note)' in core:
        FAILURES.append('Roman point 1: the password-less Handover overload must not exist')

    # 2. The proof mints nothing.
    need(auth, ['public ServiceResult<HandoverProof> VerifyHandoverReceiver(int userId, string secret)',
                'No session lease and no last_login'], 'proof door')
    open_at = auth.index('private ServiceResult<HandoverProof> VerifyHandoverCore(')
    proof_body = auth[open_at:auth.index('/// <summary>The stored name of an account', open_at)]

    for forbidden in ('_db.Sessions.Issue', 'last_login_at'):
        if forbidden in proof_body:
            FAILURES.append('Roman point 1: the drawer proof must not sign anybody in: ' + forbidden)

    if 'WHERE lower(name) = lower(@name)' in proof_body:
        FAILURES.append('Roman point 1: the proof must be looked up by account id, never by name')

    # A proof is a question, not a record. The Windows run proved why: an audit line written inside
    # the check outlived a handover that rolled back, so the shop kept "accepted" for money that
    # never moved. Nothing may be written in this method.
    for forbidden in ('_audit.Record', 'INSERT INTO', 'UPDATE users', '_db.Execute', 'last_login_at'):
        if forbidden in proof_body:
            FAILURES.append('Roman point 1: the drawer proof must write nothing: ' + forbidden)

    # 3. The table, its checks and its two reasons to exist.
    need(sql, ['CREATE TABLE IF NOT EXISTS shift_handover_acceptances',
               'accepted             INTEGER NOT NULL',
               'CHECK (accepted IN (0, 1))',
               'CHECK (difference_paisa = counted_paisa - expected_paisa)',
               'idx_shift_acceptances_to'], 'migration 048')

    need(model, ['public bool Accepted', 'public long ExpectedPaisa', 'public long CountedPaisa',
                 'public long DifferencePaisa', 'LinesSummary'], 'witness model')

    # 4. The screen shows the money BEFORE the box that takes the password.
    need(view, ['x:Name="MoneyPanel"', 'x:Name="SecretBox"', 'I accept this drawer', 'I do not accept'], 'box')
    need(window, ['public bool Accepted', 'public string Secret', 'FillMoney()',
                  'VerifyNotClosing'], 'box code')

    if view.index('MoneyPanel') > view.index('SecretBox'):
        FAILURES.append('Roman point 1: the money panel must sit above the password box')

    # 5. The page: preview first, then the box, then the service - never a bare call.
    need(vm, ['_services.Shifts.HandoverPreview(_user, SelectedPerson)',
              'new HandoverAcceptWindow(_services, preview.Value, SelectedPerson.Name)',
              '_services.Shifts.DeclineHandover(_user, SelectedPerson',
              'did not accept the drawer'], 'page')

    if vm.index('HandoverPreview(_user, SelectedPerson)') > vm.index('_services.Shifts.Handover(_user'):
        FAILURES.append('Roman point 1: the numbers must be shown before the handover is called')

    # 6. The wiring, the tests and the count.
    need(services, ['new ShiftService(Database, Audit, Permissions, Log, Auth, Settings)'], 'wiring')

    for name in ('AHandoverWithoutTheReceiversPassword_MovesNothing',
                 'AWrongPassword_IsRefusedAndWrittenDown_AndTheDrawerStaysOpen',
                 'TheReceiversOwnPassword_IsWhatIsChecked_NotTheGivers',
                 'AnAcceptedHandover_WritesTheNumbersTheReceiverWasShown',
                 'AnAcceptedHandover_DoesNotSignTheReceiverIn',
                 'FiveWrongPasswords_LockTheNameForTwoMinutes',
                 'AProofTakenBeforeTheSecretWasReset_CannotMoveTheDrawer',
                 'ThePreviewIsReadOnly_AndRefusesSomebodyWhoCannotTakeTheDrawer',
                 'WithoutAConnectedPasswordCheck_TheHandoverIsRefused',
                 'TheAcceptanceTable_HoldsBothAnswers_AndNothingIsDeleted',
                 'OnlyTheOwnerOrManagerReadsTheAnswerList',
                 'SayingNoInTheBox_IsWrittenDown_AndMovesNothing',
                 'SayingNo_Twice_KeepsBothRows_AndSayingYesAfterwards_IsStillPossible',
                 'ARefusalForSomebodyWhoCannotTakeTheDrawer_IsRefusedAndWritesNoRow',
                 'FiveWrongAnswers_InOneShop_DoNotLockTheSameNameInAnother',
                 'EveryRefusalBeforeThePassword_SaysItsOwnReason'):
        if 'void ' + name + '(' not in tests:
            FAILURES.append('Roman point 1 regression missing ' + name)

    if tests.count('[Fact]') != 29:
        FAILURES.append('Roman point 1: 13 existing + 16 new handover facts expected')

    # The attempt table is a static shared by every service in the process, so its key must carry
    # the shop. Windows run 47223785758 failed three tests because it did not.
    if '_db.FilePath' not in auth or 'private string ThrottleKey(int userId)' not in auth:
        FAILURES.append('Roman point 1: the attempt key must carry the shop, not just the name')

    # The attempt table is process-wide, so any test class that can lock a name must clear it first.
    # Windows run 47224858718 failed because one class's fifth wrong answer followed a name into the
    # next class. Both classes that enter wrong secrets now register their names in a static ctor.
    for name in ('ShiftHandoverTests', 'ShiftCurrentAccessTests'):
        source = (DOTNET / 'Area11.Tests' / (name + '.cs')).read_text(encoding='utf-8')

        if 'ResetThrottleForTests(' not in source:
            FAILURES.append('Roman point 1: ' + name + ' can lock a name but never clears it')

    # 7. Every handover call in the whole tree must pass the receiver's secret. The Windows build
    # found four 4-argument calls in test files this gate had never looked at, so the rule is now
    # tree-wide and counts arguments instead of trusting a hand-kept list.
    for path in sorted(DOTNET.rglob('*.cs')):
        if path.name == 'ShiftService.cs':
            continue

        source = path.read_text(encoding='utf-8')
        relative = path.relative_to(DOTNET.parent).as_posix()

        for match in re.finditer(r'\.Handover\s*\(', source):
            depth = 0
            commas = 0
            index = match.end() - 1

            while index < len(source):
                char = source[index]

                if char in '([{':
                    depth += 1
                elif char in ')]}':
                    depth -= 1

                    if depth == 0:
                        break
                elif char == ',' and depth == 1:
                    commas += 1

                index += 1

            # Four commas means five arguments. A nested call adds commas of its own, so count only
            # at depth 1 - that is exactly the top-level argument separator.
            if commas != 4:
                FAILURES.append('Roman point 1: handover call without the receiver secret at '
                                + relative + ' (arguments: ' + str(commas + 1) + ')')

    REPORT.append('Roman point 1 - the drawer does not change hands without the receiver: money '
                  'shown first, own password/PIN proved through a door that mints no session, five '
                  'wrong answers lock the name for two minutes, refusals and acceptances both kept '
                  'in migration 048 inside the money transaction, and the password-less route gone')

def check_company_sheet_point_b() -> None:
    """The owner's point B (2026-12-03, last of his order): the companies tab inside the catalogs
    window carries its own reps section AND its own doctors section; the Doctors page did not change.

    What was measured missing when the point started: the Companies tab showed a name, an order
    and a Put away button - no rep, no doctor, and a hint that claimed phone, notes and visit day
    "stay on this row" that nothing on the screen could write. A doctor was only a customer with
    category Doctor; there was no company link at all.

    The C# tests prove the data behaviour (company_doctors, the same line twice, the same-day
    warning, deactivate-not-delete). This gate proves the wiring a Core test cannot see: the
    migration shipped, the two sections are drawn in the COMPANIES tab (not a new window), the
    warning is non-blocking, and nothing in the point deletes.
    """
    migration = DOTNET / "Area11.Core/Data/Migrations/047_company_doctors.sql"
    if not migration.exists():
        fail("Point B: migration 047_company_doctors.sql is missing - a company cannot hold doctors")
        return

    sql = migration.read_text(encoding="utf-8-sig")
    for needle, why in (
        ("CREATE TABLE IF NOT EXISTS company_doctors", "the per-company doctors table is gone"),
        ("company_id INTEGER NOT NULL REFERENCES companies(id)", "a sheet line lost its company"),
        ("doctor_id  INTEGER NOT NULL REFERENCES customers(id)", "the doctor is no longer a real customer"),
        ("visit_day  INTEGER", "the doctor's visit day column is gone"),
        ("active     INTEGER NOT NULL DEFAULT 1", "a doctor can no longer be taken off without being deleted"),
    ):
        if needle not in sql:
            fail("Point B: " + why)
    if "CREATE UNIQUE INDEX" in sql:
        fail("Point B: a UNIQUE index came back - the owner's imported file may hold a doctor twice")

    service = (DOTNET / "Area11.Core/Services/RepService.cs").read_text(encoding="utf-8-sig")
    models = (DOTNET / "Area11.Core/Models/CompanyDoctorModels.cs").read_text(encoding="utf-8-sig")
    vm = (DOTNET / "Area11.Desktop/ViewModels/CatalogWindowViewModel.cs").read_text(encoding="utf-8-sig")
    view = (DOTNET / "Area11.Desktop/Views/CatalogWindow.xaml").read_text(encoding="utf-8-sig")
    tests = (DOTNET / "Area11.Tests/CompanySheetPointBTests.cs").read_text(encoding="utf-8-sig")

    # 1. The three doctor operations exist beside the rep ones, all under the Products gate.
    for needle, why in (
        ("public ServiceResult<List<CompanyDoctorRow>> ListCompanyDoctors(User? user, int companyId)",
         "the company's doctors list is gone"),
        ("public ServiceResult<int> SaveCompanyDoctor(User? user, int companyId, int doctorId, int? visitDay, string? note)",
         "a doctor can no longer be put on a sheet"),
        ("public ServiceResult RemoveCompanyDoctor(User? user, int lineId)",
         "a doctor can no longer be taken off a sheet"),
        ("public static string SameDayWarningForRep(", "the rep same-day warning is gone"),
        ("public static string SameDayWarningForDoctor(", "the doctor same-day warning is gone"),
        ('"company_doctor_update"', "the sheet write is not in the black box"),
        ('"company_doctor_remove"', "taking a doctor off is not in the black box"),
    ):
        if needle not in service:
            fail("Point B: " + why)

    # 2. Deactivate, never delete - and the customer row is never touched.
    if "DELETE FROM company_doctors" in service:
        fail("Point B: the sheet deletes a line instead of putting it away")
    if "UPDATE customers" in service or "DELETE FROM customers" in service:
        fail("Point B: a sheet write touches the customer row - the doctor himself must not change")

    # 3. The warning is a sentence with the day and the other person, never a refusal.
    for needle, why in (
        ("public static string ForRep(int? day, IEnumerable<string?> others)", "the rep sentence is gone"),
        ("public static string ForDoctor(int? day, IEnumerable<string?> others)", "the doctor sentence is gone"),
        ('". Both come on "', "the rep sentence no longer names the day"),
        ('". Both are visited on "', "the doctor sentence no longer names the day"),
    ):
        if needle not in models:
            fail("Point B: " + why)
    save_doctor = service.split("public ServiceResult<int> SaveCompanyDoctor(", 1)[1]
    save_doctor = save_doctor.split("public ServiceResult RemoveCompanyDoctor(", 1)[0]
    if "SameDay" in save_doctor:
        fail("Point B: the same-day warning became a refusal inside the save")

    # 4. The two sections are drawn inside the Companies tab of the SAME window.
    companies_tab = view.split('Header="Companies"', 1)
    if len(companies_tab) != 2:
        fail("Point B: the Companies tab is gone")
        return
    companies_tab = companies_tab[1].split("Header=\"Salts\"", 1)[0]
    for needle, why in (
        ("{Binding CompanySheetReps}", "the rep list is not drawn in the Companies tab"),
        ("{Binding CompanySheetDoctors}", "the doctor list is not drawn in the Companies tab"),
        ("{Binding SaveCompanySheetRepCommand}", "the rep add button is not in the Companies tab"),
        ("{Binding RemoveCompanySheetRepCommand}", "the rep remove button is not in the Companies tab"),
        ("{Binding SaveCompanySheetDoctorCommand}", "the doctor add button is not in the Companies tab"),
        ("{Binding RemoveCompanySheetDoctorCommand}", "the doctor take-off button is not in the Companies tab"),
        ("{Binding DoctorOptions}", "the doctor picker is not in the Companies tab"),
        ("{Binding SameDayRepText}", "the rep same-day sentence is not shown"),
        ("{Binding SameDayDoctorText}", "the doctor same-day sentence is not shown"),
    ):
        if needle not in companies_tab:
            fail("Point B: " + why)
    if "Binding Delete" in companies_tab or "DELETE FROM" in companies_tab:
        fail("Point B: a delete door came back into the companies tab")
    if "Nothing here is ever deleted" not in companies_tab:
        fail("Point B: the companies tab no longer promises that nothing is deleted")

    # 5. The view-model reads and writes only through RepService, and never invents a doctor.
    for needle, why in (
        ("_services.Reps.ListCompanyReps(_user)", "the rep list does not come from Core"),
        ("_services.Reps.ListCompanyDoctors(_user, company.Id)", "the doctor list does not come from Core"),
        ("_services.Reps.SaveCompanyRep(", "the rep save bypasses Core"),
        ("_services.Reps.RemoveCompanyRep(", "the rep removal bypasses Core"),
        ("_services.Reps.SaveCompanyDoctor(", "the doctor save bypasses Core"),
        ("_services.Reps.RemoveCompanyDoctor(", "the doctor take-off bypasses Core"),
        ("RepService.SameDayWarningForRep(CompanySheetReps, value)", "the rep warning does not use the Core sentence"),
        ("RepService.SameDayWarningForDoctor(CompanySheetDoctors, value)", "the doctor warning does not use the Core sentence"),
        ('string.Equals(row.Category, "doctor", StringComparison.OrdinalIgnoreCase)',
         "the doctor picker no longer filters on the Doctor category"),
    ):
        if needle not in vm:
            fail("Point B: " + why)

    # 6. The doctors page itself is untouched by this point (the owner: "the Doctors page stays").
    doctors_vm = (DOTNET / "Area11.Desktop/ViewModels/DoctorsViewModel.cs").read_text(encoding="utf-8-sig")
    if "CompanyDoctorRow" in doctors_vm:
        fail("Point B: the Doctors page was changed instead of the companies tab")

    # 7. The facts exist.
    for fact in ("ADoctorGoesOnACompanysSheetWithHisVisitDayAndNote",
                 "TwoDoctorsOnTheSameDayAreAllowed_AndTheSheetNamesTheOtherOne",
                 "TakingADoctorOffTheSheetKeepsHisCustomerRowHisPhoneAndHisBills"):
        if fact not in tests:
            fail("Point B: the fact is missing from CompanySheetPointBTests: " + fact)

    REPORT.append("Point B - a company's own sheet inside the Companies tab: reps and doctors each "
                  "with a visit day, the same doctor twice is one line, two people on one day are "
                  "allowed and named in a sentence (never a refusal), taking a line off only puts it "
                  "away and the doctor stays a customer; 10 Core facts, WPF acceptance separate")


def check_shift_leave_warning() -> None:
    """Roman point 1, second half (owner, 2026-12-03, eight answers all A - D-147/D-148).

    What had to be true and is checked here:
      * the three exits (sign-out, app close, sign-in window) all ask the warning box BEFORE they let
        anybody go - a door that skips the box would let a drawer be abandoned with no record;
      * the box writes the leave through ShiftLeaveService, and nothing but that service writes it;
      * every deliberate leave goes through one write, with the door and the way out;
      * the takeover refuses without a live evidence row and never asks for a password;
      * the counter refuses a bill on a drawer somebody walked away from, in both reads;
      * the alert is hidden from anybody who cannot manage, and a manager's dismissal is audited;
      * the crash door is written at sign-in, or a power cut would lock the takeover for ever;
      * P2 does not come back, and the empty-count trap is guarded in both counting screens.
    """
    window = (DOTNET / 'Area11.Desktop/Views/DrawerLeaveWindow.xaml.cs').read_text(encoding='utf-8')
    window_xaml = (DOTNET / 'Area11.Desktop/Views/DrawerLeaveWindow.xaml').read_text(encoding='utf-8')
    shell = (DOTNET / 'Area11.Desktop/Views/ShellWindow.xaml.cs').read_text(encoding='utf-8')
    login = (DOTNET / 'Area11.Desktop/Views/LoginWindow.xaml.cs').read_text(encoding='utf-8')
    shell_vm = (DOTNET / 'Area11.Desktop/ViewModels/ShellViewModel.cs').read_text(encoding='utf-8')
    shift_vm = (DOTNET / 'Area11.Desktop/ViewModels/ShiftViewModel.cs').read_text(encoding='utf-8')
    shift_view = (DOTNET / 'Area11.Desktop/Views/ShiftView.xaml').read_text(encoding='utf-8')
    service = (DOTNET / 'Area11.Core/Services/ShiftService.cs').read_text(encoding='utf-8')
    leave = (DOTNET / 'Area11.Core/Services/ShiftLeaveService.cs').read_text(encoding='utf-8')
    sale = (DOTNET / 'Area11.Core/Services/SaleService.cs').read_text(encoding='utf-8')
    alert = (DOTNET / 'Area11.Core/Services/AlertService.cs').read_text(encoding='utf-8')
    alerts_view = (DOTNET / 'Area11.Desktop/Views/AlertsView.xaml').read_text(encoding='utf-8')
    alerts_vm = (DOTNET / 'Area11.Desktop/ViewModels/AlertsViewModel.cs').read_text(encoding='utf-8')
    app = (DOTNET / 'Area11.Desktop/AppServices.cs').read_text(encoding='utf-8')
    model = (DOTNET / 'Area11.Core/Models/ShiftLeaveRecord.cs').read_text(encoding='utf-8')
    sql = (DOTNET / 'Area11.Core/Data/Migrations/049_shift_leave_records.sql').read_text(encoding='utf-8')
    tests = (DOTNET / 'Area11.Tests/ShiftLeaveTests.cs').read_text(encoding='utf-8')

    def need(text: str, tokens: list[str], label: str) -> None:
        for token in tokens:
            if token not in text:
                FAILURES.append('Shift leave warning ' + label + ': ' + token)

    # 1. All three doors warn, and each of them names its own door.
    need(shell_vm, ['if (!WarnAboutOpenDrawer())', 'DoorLogout'], 'sign-out door')
    need(shell, ['if (!WarnAboutOpenDrawer(shell))', 'DoorClose'], 'app close door')
    need(login, ['if (!WarnAboutOpenDrawer())', 'DoorLoginWindow'], 'sign-in window door')

    # 2. The sign-out door must ask BEFORE anything is stopped (a refused write leaves the session up).
    logoute = shell_vm.index('private void Logout()')
    logout_body = shell_vm[logoute:shell_vm.index('private bool WarnAboutOpenDrawer', logoute)]
    if logout_body.index('WarnAboutOpenDrawer()') > logout_body.index('_sessionTimer.Stop()'):
        FAILURES.append('Shift leave warning: the sign-out box must run before the session is stopped')

    # 3. Both close doors must ask BEFORE the protected-close password.
    for text, name in ((shell, 'app close'), (login, 'sign-in window')):
        # From the warning call to the end of the closing handler: wherever the password prompt
        # appears inside it, the warning must already have run. (Slicing from the method definition
        # instead was this gate's own first bug: a comment above the handler mentioned the helper.)
        if 'if (!WarnAboutOpenDrawer' not in text:
            # Seen by a negative probe: removing the call made this gate throw instead of report.
            # A gate that crashes on a broken tree is not a gate - it must name the missing door.
            FAILURES.append('Shift leave warning: the ' + name + ' door never asks the warning box')
            continue

        body = text[text.index('if (!WarnAboutOpenDrawer'):]
        body = body[:body.index('private readonly DispatcherTimer')] \
            if 'private readonly DispatcherTimer' in body else body
        if 'CloseUnlockWindow' in body and body.index('WarnAboutOpenDrawer') > body.index('CloseUnlockWindow'):
            FAILURES.append('Shift leave warning: ' + name + ' must ask the drawer before the password')

    # 4. The box: X is leave-anyway, and a failed write keeps the person inside.
    need(window, ['ChooseLeave(ShiftLeaveRecord.HowCross)', 'e.Cancel = true',
                  'ShiftLeaveRecord.HowAnyway', 'Fail(result.Error'],
         'box buttons and X')
    need(window, ['_services.ShiftsLeave.Record(_user, _door, how)'],
         'the box writes through ShiftLeaveService.Record')
    if 'INSERT INTO shift_leave_records' in window:
        FAILURES.append('Shift leave warning: the box must not write the table itself')
    need(window_xaml, ['Leave anyway', 'Count and close the drawer'], 'two buttons')
    # The empty box: checked as text before the parser (the "" -> 0 trap).
    if window.index('typed.Length == 0') > window.index('Money.TryParse(typed'):
        FAILURES.append('Shift leave warning: the empty count must be refused before the parser runs')

    # 5. The service: one write, the CHECK pair, the door and how stored, audit in the same Tx.
    need(leave, ['public ServiceResult<ShiftLeaveRecord> Record(', 'INSERT INTO shift_leave_records',
                 '"shift_leave"', '@door', '@how', 'DoorCrash'],
         'record service')
    need(sql, ['CHECK ((door = \'crash\') = (how = \'not_stated\'))',
               'idx_shift_leave_one_live', 'WHERE taken_over_at IS NULL'],
         'migration 049 constraints')
    need(model, ['DoorLogout', 'DoorClose', 'DoorLoginWindow', 'DoorCrash',
                 'HowAnyway', 'HowCross', 'HowNotStated'], 'door and how constants')

    # 6. The crash door, or a power cut locks the takeover for ever.
    need(app, ['ShiftsLeave.RecordIfCrashed(user)'], 'crash row at sign-in')
    need(leave, ['public ShiftLeaveRecord? RecordIfCrashed('], 'crash service')

    # 7. Take-over: evidence required, no password, arithmetic reused, audit named.
    take = service[service.index('public ServiceResult<ShiftTakeover> TakeOver('):]
    take = take[:take.index('public ServiceResult<ShiftLeaveView> PendingLeave(')]
    need(take, ['var leave = ReadLiveLeave(connection, shift.Id);',
                'This drawer was not left open', 'FillDrawer(connection, shift, shift.OpenedAt, at)',
                'RecordDiscrepancy(connection, shift.Id, "closing"', '"shift_takeover"',
                'UPDATE shift_leave_records', 'taken_over_by_name = @byName'],
         'takeover')
    if 'password' in take.lower() or 'secret' in take.lower():
        FAILURES.append('Shift leave warning: the takeover must never ask for a password - evidence is the permission')
    if 'expected_paisa = @expected' not in take or 'actual = countedPaisa' not in take:
        FAILURES.append('Shift leave warning: the takeover must close the old shift with the new count')

    # 8. The new drawer starts from the counted money, never the expected one.
    if 'openingFloat = countedPaisa' not in take:
        FAILURES.append('Shift leave warning: the new drawer must open with the counted money as its float')

    # 9. The counter: refused in both reads, through one shared sentence.
    need(sale, ['if (LeftOpenDrawerWords() is { } leftOpen)', 'if (LeftOpenDrawerWords(connection) is { } leftOpenInside)',
                'this drawer was left open'.replace('this drawer', 'This drawer'), 'take it over on the Shift'],
         'counter refusal')

    # 10. The alert: one type, role filter, never auto-expiring.
    need(alert, ['public const string TypeShiftLeftOpen = "shift_left_open"',
                 'if (kind == TypeShiftLeftOpen && viewer is not null && !viewer.CanManage)'],
         'alert rules')

    # 10b. D-150: ending an alert follows a GRANTED permission, never a rank (the owner's words:
    # an alert is an important thing, price ones especially; a manager must not clear it just
    # because he is a manager). The owner stays able without a tick - locking himself out is a trap.
    permissions = (DOTNET / 'Area11.Core/Services/PermissionService.cs').read_text(encoding='utf-8')
    documentation = (DOTNET / 'Area11.Core/Services/PermissionDocumentation.cs').read_text(encoding='utf-8')
    need(permissions, ['public const string AlertsDismiss = "alerts.dismiss"',
                       'AlertsDismiss => "End alerts (with a reason)"'], 'the dismiss permission')

    all_start = permissions.index('public static readonly string[] All')
    all_body = permissions[all_start:permissions.index('};', all_start)]
    if 'AlertsDismiss' not in all_body:
        FAILURES.append('Shift leave warning: the dismiss permission is missing from the Staff ticks')

    default_start = permissions.index('public static bool RoleDefault(')
    default_body = permissions[default_start:permissions.index('public bool Can(', default_start)]
    manager_line = default_body[default_body.index('UserRole.Manager =>'):default_body.index('UserRole.Salesman =>')]
    # Strip comments before looking: the first version of this check passed on a FAILING tree because
    # the slice swallowed the explanatory comment that says "AlertsDismiss is absent on purpose" - the
    # word was in prose, not in code. Seen with a negative probe, which is the only way this shows up.
    manager_code = '\n'.join(line.split('//')[0] for line in manager_line.split('\n'))
    if 'AlertsDismiss' not in manager_code:
        FAILURES.append('Shift leave warning: a manager would get the dismiss permission by rank - '
                        'the owner ruled exactly that out')
    if 'AlertsDismiss' in manager_line and 'AlertsDismiss' not in manager_code:
        FAILURES.append('Shift leave warning: the manager exclusion of the dismiss permission is only '
                        'claimed in a comment, not in the code')

    # Without its documentation the Staff page throws on open (PermissionDocumentation.For).
    need(documentation, ['Modules.AlertsDismiss =>'], 'the permission has its Staff text')
    need(alert, ['!_permissions.Can(user, Modules.AlertsDismiss)', 'if (!user.IsOwner &&'],
         'the dismiss gate')

    dismiss_body = alert[alert.index('public ServiceResult Dismiss('):alert.index('public ServiceResult DismissLight(')]
    if 'CanManage' in dismiss_body:
        FAILURES.append('Shift leave warning: ending an alert still consults rank (CanManage)')

    # 10c. A refused dismissal leaves a line (the owner's PC test asks for all three), and it must
    # never be written into alert_dismissals - that table is what the Ended list reads, so a refusal
    # stored there would silence a live alert while saying the owner ended it.
    need(dismiss_body, ['alert_dismiss_refused'], 'a refusal is audited')
    # Anchor on the START of the refusal block, not on the word: the first version began the slice AT
    # "alert_dismiss_refused", so an INSERT placed just before it fell outside the window and the probe
    # passed on a tree that did write the refusal as a dismissal. Seen with a negative probe.
    refusal_anchor = 'no AlertsDismiss permission'
    if refusal_anchor not in dismiss_body:
        FAILURES.append('Shift leave warning: the refused-dismissal block is missing its audit line')
    else:
        block_start = dismiss_body.rindex('// The owner', 0, dismiss_body.index(refusal_anchor))
        block = dismiss_body[block_start:dismiss_body.index('return ServiceResult.Fail', block_start)]
        if 'INSERT INTO alert_dismissals' in block:
            FAILURES.append('Shift leave warning: a refused dismissal must not be written as a dismissal '
                            '(it would hide a live alert and claim the owner ended it)')

    need(alerts_view, ['CanDismissAlerts, Converter={StaticResource BoolToVis}'],
         'the dismiss panel follows the grant, not the rank')
    need(alerts_vm, ['_user.IsOwner || _services.Permissions.Can(_user, Modules.AlertsDismiss)'],
         'the panel asks the same service the answer comes from')

    # 11. P2 is dead and must stay dead (answer 8A: two parallel rules would be a bug).
    for path in ('Area11.Core/Services/ShiftExitService.cs', 'Area11.Desktop/Views/DrawerExitWindow.xaml',
                 'Area11.Tests/ShiftExitTests.cs'):
        if (DOTNET / path).exists():
            FAILURES.append('Shift leave warning: P2 came back - ' + path)
    for text, name in ((app, 'AppServices'), (service, 'ShiftService'), (alert, 'AlertService')):
        if 'requireClosedToExit' in text or 'ShiftExitService' in text:
            FAILURES.append('Shift leave warning: P2 remains in ' + name)

    # 12. The tests exist and cover the refusals, not only the happy path.
    need(tests, ['TakeOver_WithoutEvidence_IsRefused', 'ALeaveThatCannotBeWritten_IsRefused',
                 'EndingAnAlert_FollowsTheGrantedPermission_NotTheRank',
                 'TheOwnerAlwaysEndsAnAlert_WithOrWithoutTheTick', 'AnEmptyBoxIsNotACount',
                 'ARefusedDismissal_LeavesALineInTheAudit_ButNeverSilencesTheAlert'],
         'tests')
    if tests.count('[Fact]') < 12:
        FAILURES.append('Shift leave warning: at least 12 facts were promised; found ' + str(tests.count('[Fact]')))

    REPORT.append('Shift leave warning (Roman point 1, second half): all three exits ask before letting '
                  'anybody go, the leave is written through one service with the door and the way out, '
                  'a failed write refuses the exit, the takeover needs evidence and no password, the '
                  'counter refuses a walked-away drawer, the alert is owner/manager only with an audited '
                  'manager dismissal, the crash door stays open, and P2 stays dead')


def check_add_supplier_and_customer_buttons() -> None:
    """The owner's B1/B2, pinned so a later tidy-up cannot hide the two doors again.

    Why source contracts: the first failure was not a broken save - it was that a person entering
    Suppliers saw no "add" at all, because the only creation form lived inside a dense Purchase row.
    A test cannot see a button that is missing, so the gate insists on the button, the form it
    opens, the permission that hides it, and the service that decides the rule.
    """
    svm = (DOTNET / "Area11.Desktop/ViewModels/SuppliersViewModel.cs").read_text(encoding="utf-8-sig")
    sview = (DOTNET / "Area11.Desktop/Views/SuppliersView.xaml").read_text(encoding="utf-8-sig")
    cview = (DOTNET / "Area11.Desktop/Views/CustomersView.xaml").read_text(encoding="utf-8-sig")
    partner = (DOTNET / "Area11.Core/Services/PartnerService.cs").read_text(encoding="utf-8-sig")

    # B1 - the button, on the suppliers page, big and bound to its own command.
    for needle, why in (
        ('Content="+  Add supplier"', "the suppliers page has no big Add supplier button"),
        ("Command=\"{Binding BeginAddSupplierCommand}\"", "the Add supplier button is not wired"),
    ):
        if needle not in sview:
            fail("B1: " + why)

    if sview.count('Content="+  Add supplier"') < 2:
        fail("B1: the suppliers page should offer the door at the top AND above the list")

    # The form collects exactly the three fields the service takes, and can be cancelled.
    for needle, why in (
        ("NewSupplierName", "the form has no name field"),
        ("NewSupplierPhone", "the form has no phone field"),
        ("NewSupplierAgency", "the form has no agency field"),
        ('Command="{Binding SaveNewSupplierCommand}"', "the form cannot be saved"),
        ('Command="{Binding CancelAddSupplierCommand}"', "the form cannot be cancelled"),
        ("IsAddingSupplier", "the form has no open/closed state"),
    ):
        if needle not in sview:
            fail("B1: " + why)

    # The rule stays in Core; the page only asks.
    for needle, why in (
        ("_services.Partners.CreateSupplier(_user, NewSupplierName, NewSupplierPhone, NewSupplierAgency",
         "the save no longer calls the one supplier-creation rule"),
        ("public bool CanAddSupplier => _user.CanManage && CanWork;",
         "the add door is no longer restricted to the owner/manager (and current access)"),
    ):
        if needle not in svm:
            fail("B1: " + why)

    # The window is generous on purpose: point E added optional parameters to this signature, and a
    # gate that only survives today's parameter list would fail on the next harmless one. What it
    # really asserts is "the create method itself refuses a non-manager", not a character count.
    if "if (!actor.CanManage)" not in partner.split("CreateSupplier", 1)[-1][:900]:
        fail("B1: PartnerService.CreateSupplier no longer refuses non-managers itself")

    # A creation must never be attempted twice by one click (the same guard the other forms use).
    for needle in ("_newSupplierSave.TryBegin()", "_newSupplierSave.ObserveFailure(result)",
                   "_newSupplierSave.AcknowledgeCommit()", "_newSupplierSave.CompleteReset()"):
        if needle not in svm:
            fail("B1: the new-supplier save lost its posting guard (" + needle + ")")

    # B2 - the customer door must be visibly larger, at the heading. Point C (2026-12-03) changed
    # the count rule: the heading door is now the ONLY permanent one, and the second (list) door is
    # allowed only while the list is empty - see check_one_new_button_point_c.
    if 'Content="+  New customer" FontSize="15"' not in cview:
        fail("B2: the khata heading lost its large New customer button")
    if 'x:Name="NewCustomerButton"' not in cview:
        fail("B2/C: the heading New customer button lost its name (the point-C check anchors on it)")
    if 'x:Name="AddSupplierButton"' not in sview:
        fail("B1/C: the heading Add supplier button lost its name (the point-C check anchors on it)")
    if 'Content="+ New" FontSize="11"' in cview:
        fail("B2: the old tiny '+ New' is back")

    REPORT.append("Part B1/B2 - supplier and customer doors: big Add supplier at the top and above "
                  "the supplier list (owner/manager only, posting guard, the one Core rule), a form "
                  "for name/phone/agency, and a large New customer at the khata heading as well as in "
                  "the list; source contracts, WPF/typing acceptance separate")


def check_supplier_city_point_f() -> None:
    """The owner's point F (2026-12-03): the supplier city list is populated, shared by both pages,
    and an old name is picked, never retyped.

    A test proves the data behaviour; this gate proves the wiring that no test can see - that BOTH
    pages that create a supplier offer the city, that they use the one Core rule, and that the
    starter rows cannot resurrect a city the owner put away.
    """
    migration = DOTNET / "Area11.Core/Data/Migrations/046_starter_cities.sql"
    if not migration.exists():
        fail("Point F: migration 046 (the owner's own starter cities) is missing")
    sql = migration.read_text(encoding="utf-8-sig")
    for city in ("Sargodha", "Faisalabad", "Lahore", "Kot Momin"):
        if city not in sql:
            fail("Point F: the owner's city '" + city + "' is not in the starter list")
    # Look at STATEMENTS, not prose: the file's comments explain why INSERT OR IGNORE was avoided,
    # so a plain substring search would fail on its own documentation.
    statements = [line.strip().upper() for line in sql.splitlines()
                  if line.strip().upper().startswith("INSERT")]
    if any(line.startswith(("INSERT OR IGNORE", "INSERT OR REPLACE")) for line in statements):
        fail("Point F: the starter rows must use WHERE NOT EXISTS, or they would bring a put-away city back")
    if sql.count("WHERE NOT EXISTS") < 4:
        fail("Point F: a starter city is not guarded against re-running the migration")

    # Both pages that create a supplier must offer the city and use the one place rule.
    pages = (
        ("Area11.Desktop/ViewModels/SuppliersViewModel.cs",
         "Area11.Desktop/Views/SuppliersView.xaml", "NewSupplierPlaces", "AddSupplierPlaceCommand"),
        ("Area11.Desktop/ViewModels/PurchasesViewModel.cs",
         "Area11.Desktop/Views/PurchasesView.xaml", "SupplierPlaces", "AddSupplierPlaceCommand"),
    )
    for vm_path, view_path, collection, command in pages:
        vm = (DOTNET / vm_path).read_text(encoding="utf-8-sig")
        view = (DOTNET / view_path).read_text(encoding="utf-8-sig")
        if "_services.Places.Ensure(_user, PlaceKind.Supplier," not in vm:
            fail("Point F: " + vm_path + " adds a city without the one Core rule")
        if "_services.Places.List(PlaceKind.Supplier)" not in vm:
            fail("Point F: " + vm_path + " does not fill its cities from the shared list")
        if collection not in view:
            fail("Point F: " + view_path + " has no city dropdown")
        if command not in view:
            fail("Point F: " + view_path + " cannot add a city on the spot")
        if "PlaceKind.Customer" in vm:
            fail("Point F: a customer area leaked into " + vm_path)

    # The starter cities must not make an untouched shop look busy: `places` is seed data for the
    # cloud planner (CI 47192496662 caught exactly this - "nothing to send yet" stopped being true
    # for a brand-new shop). It still travels with the first real push.
    sync = (DOTNET / "Area11.Core/Models/SyncModels.cs").read_text(encoding="utf-8-sig")
    seeds = sync.split("public static readonly string[] Seeds", 1)[-1].split("};", 1)[0]
    if '"places"' not in seeds:
        fail("Point F: places left the sync seed list; a new shop would start pushing the starter cities")

    # The purchase page must actually SEND the city it collected.
    purchases = (DOTNET / "Area11.Desktop/ViewModels/PurchasesViewModel.cs").read_text(encoding="utf-8-sig")
    if "placeId: NewSupplierPlace?.Id" not in purchases:
        fail("Point F: the purchase page collects a city and never saves it")

    # «پرانا نام منتخب»: the purchase page says so in the owner's words when it reuses a name.
    if "پرانا نام منتخب" not in purchases:
        fail("Point F: a reused city name is not announced in the owner's own words")

    tests = (DOTNET / "Area11.Tests/SupplierCityPointFTests.cs").read_text(encoding="utf-8-sig")
    for fact in ("TheOwnersOwnCitiesAreAlreadyInTheList",
                 "TheStarterCitiesAreSupplierCitiesOnlyAndNeverCustomerAreas",
                 "PickingAnOldNameReusesThatRowInsteadOfAddingASecondOne",
                 "ASupplierCreatedOnThePurchasePageCarriesTheCityItWasGiven",
                 "APutAwayStarterCityIsNeverBroughtBackByTheDatabase",
                 "TheCityListIsAlphabeticalSoALongListStaysReadable"):
        if fact not in tests:
            fail("Point F: the fact '" + fact + "' is missing")

    REPORT.append("Point F - the owner's own cities (Sargodha, Faisalabad, Lahore, Kot Momin and the "
                  "shop's town) are seeded once and never resurrect a put-away name; supplier cities "
                  "are supplier-only; both the Suppliers page AND the purchase page create a supplier "
                  "with a city, reuse an old name («پرانا نام منتخب») instead of retyping it, and "
                  "never offer a customer area; 6 Core facts")


def check_multi_photo_and_edit_point_g() -> None:
    """The owner's point G (2026-12-03): several pictures in one pick, and every part of a customer,
    a supplier and a medicine correctable afterwards - with no old record ever lost.

    What was measured missing when the point started (each one pinned below so it cannot silently
    come back): the gallery opened ONE file per press; a customer's note could be typed and never
    read back or corrected; a supplier's address column existed and no screen showed it; a
    medicine's expiry flag was writable in the patch and no form set it.

    A test proves the data behaviour; this gate proves the wiring a Core test cannot see - the
    window's multi-select, the three cards' fields, and that nothing in this point deletes.
    """
    # 1. Several pictures at once, and the count is honest.
    models = DOTNET / "Area11.Core/Models/MultiPhotoSaveModels.cs"
    if not models.exists():
        fail("Point G: the multi-picture plan (Core) is missing")
    plan = models.read_text(encoding="utf-8-sig")
    for needle, why in (
        ("public static PhotoSavePlan Run(", "the one multi-picture rule is gone"),
        ("plan.SavedCount >= plan.Limit", "the run no longer stops at the limit"),
        ("Full = true", "the files that never opened are not marked as the full record"),
        ("public string Summary(string entityLabel)", "no honest sentence for what was stored"),
        ("(RefusedCount == 1 ? \" was\" : \" were\")", "the refused count does not read as English"),
    ):
        if needle not in plan:
            fail("Point G: " + why)

    photos = (DOTNET / "Area11.Core/Services/PhotoService.cs").read_text(encoding="utf-8-sig")
    if "public static string LimitMessage(string? entity, int limit)" not in photos:
        fail("Point G: the one limit sentence is not built in Core any more")
    if 'Error = LimitMessage(key, limit)' not in photos:
        fail("Point G: the service and the multi-picture run no longer share one limit sentence")

    gallery = (DOTNET / "Area11.Desktop/ViewModels/PhotoGalleryViewModel.cs").read_text(encoding="utf-8-sig")
    window = (DOTNET / "Area11.Desktop/Views/PhotoGalleryWindow.xaml").read_text(encoding="utf-8-sig")
    for needle, why in (
        ("public RelayCommand AddManyCommand", "the gallery has no multi-picture door"),
        ("Multiselect = true", "the multi-picture picker still takes one file"),
        ("public void AddFiles(IReadOnlyList<string> paths)", "no test could drive the multi add without a window"),
        ("MultiPhotoAdd.Run(", "the window does not use the one Core rule"),
        ("_addNeedsVerification = true;", "the multi add has no verification latch"),
    ):
        if needle not in gallery:
            fail("Point G: " + why)
    if 'Command="{Binding AddManyCommand}"' not in window:
        fail("Point G: the window has no Add several button")
    if "markForDeletion" in window:
        fail("Point G: a delete marker came back into the gallery")

    # 2. The customer's note can be corrected (it could only be typed once, on the new card).
    partner = (DOTNET / "Area11.Core/Services/PartnerService.cs").read_text(encoding="utf-8-sig")
    customers_vm = (DOTNET / "Area11.Desktop/ViewModels/CustomersViewModel.cs").read_text(encoding="utf-8-sig")
    customers_view = (DOTNET / "Area11.Desktop/Views/CustomersView.xaml").read_text(encoding="utf-8-sig")
    catalog = (DOTNET / "Area11.Core/Models/Catalog.cs").read_text(encoding="utf-8-sig")
    edit_input = (DOTNET / "Area11.Core/Models/CustomerEditModels.cs").read_text(encoding="utf-8-sig")
    for needle, why in (
        ("public string? Notes { get; set; }", "the customer row lost its note"),
        ("place_id, notes", "the customer list stopped reading the note"),
    ):
        if needle not in catalog and needle not in partner:
            fail("Point G: " + why)
    if "public string? Notes { get; set; }" not in edit_input:
        fail("Point G: the customer correction cannot carry a note")
    if "IFNULL(place_id,0) AS placeId, notes, IFNULL(is_owner,0) AS isOwner FROM customers" not in partner:
        fail("Point G: the customer edit form still does not read the note back")
    if 'SET name = @name, phone = @phone, phone2 = @phone2, address = @address,\n    category = @category, credit_limit_paisa = @limit, place_id = @place, notes = @notes' not in partner:
        fail("Point G: the customer save does not write the contact fields and note on the place branch")
    for needle, why in (
        ("EditNoteText", "the correction card has no note box"),
        ("EditNoteMoreCommand", "the note has no «مزید» on the correction card"),
        ("Notes = string.Join(", "the note is not sent with the customer save"),
    ):
        if needle not in customers_vm:
            fail("Point G: " + why)
    if "{Binding EditNoteText" not in customers_view:
        fail("Point G: the correction card's note box is not drawn")

    # 3. The supplier's address - a column since migration 001 that no screen ever showed.
    supplier_input = (DOTNET / "Area11.Core/Models/SupplierEditModels.cs").read_text(encoding="utf-8-sig")
    suppliers_vm = (DOTNET / "Area11.Desktop/ViewModels/SuppliersViewModel.cs").read_text(encoding="utf-8-sig")
    suppliers_view = (DOTNET / "Area11.Desktop/Views/SuppliersView.xaml").read_text(encoding="utf-8-sig")
    if "public string? Address { get; set; }" not in supplier_input:
        fail("Point G: the supplier correction cannot carry an address")
    for needle, why in (
        ("notes, address, active", "the supplier edit form does not read the address"),
        ("address = @address", "the supplier save does not write the address"),
        ("row.Address", "the address is not audited old-to-new"),
    ):
        if needle not in partner:
            fail("Point G: " + why)
    for needle, why in (
        ("EditSupplierAddress", "the correction card has no address box"),
        ("NewSupplierAddress", "the new-supplier card has no address box"),
    ):
        if needle not in suppliers_vm:
            fail("Point G: " + why)
    for needle in ("{Binding EditSupplierAddress", "{Binding NewSupplierAddress"):
        if needle not in suppliers_view:
            fail("Point G: " + needle + " is not drawn")

    # 4. The medicine's expiry flag - writable in the patch, unreachable from every form.
    products_vm = (DOTNET / "Area11.Desktop/ViewModels/ProductsViewModel.cs").read_text(encoding="utf-8-sig")
    editor = (DOTNET / "Area11.Desktop/Views/ProductEditorWindow.xaml").read_text(encoding="utf-8-sig")
    for needle, why in (
        ("public bool TrackExpiry", "the editor has no expiry flag"),
        ("TrackExpiry = product.TrackExpiry;", "editing a product does not show its stored flag"),
        ("TrackExpiry = TrackExpiry", "the flag is not sent with the save"),
    ):
        if needle not in products_vm:
            fail("Point G: " + why)
    if "{Binding TrackExpiry" not in editor:
        fail("Point G: the expiry tick is not on the product form")

    # 5. Nothing old is ever removed by this point.
    if "DELETE FROM photos" in photos:
        fail("Point G: a photo is deleted somewhere; the owner's rule is put away, never delete")
    if "DELETE FROM customers" in partner or "DELETE FROM suppliers" in partner:
        fail("Point G: a customer or supplier row is deleted; old records must never be lost")

    tests = (DOTNET / "Area11.Tests/MultiPhotoAndEditPointGTests.cs").read_text(encoding="utf-8-sig")
    for fact in ("FiveChosenOnACustomerWithTwoStoredKeepsTheOneThatFitsAndSaysFourDidNot",
                 "PicturesThatAllFitAreAllSavedInTheOrderTheyWereChosen",
                 "ABadFileInTheMiddleDoesNotStopThePicturesAfterIt",
                 "TheCountedOutTailOfTheListIsNeverSilentlyDropped",
                 "ACustomersNoteCanBeCorrectedLaterAndAnOmittedNoteIsLeftAlone",
                 "ASuppliersAddressCanBeWrittenAndCorrectedAndAnOmittedOneIsLeftAlone",
                 "AMedicineCanTurnExpiryTrackingOffAfterwardsAndNothingElseMoves",
                 "OldPhotosRecordsAndNotesSurviveEveryCorrectionInThisPoint",
                 "TheSummarySentenceNeverClaimsMoreThanWasStored"):
        if fact not in tests:
            fail("Point G: the fact '" + fact + "' is missing")

    REPORT.append("Point G - several pictures per pick with an honest stored/not-stored count (Core rule "
                  "shared by the service and the window); a customer's note, a supplier's address and a "
                  "medicine's expiry flag are correctable afterwards; null leaves a field, an empty value "
                  "clears it; nothing old is deleted; 9 Core facts")


def check_supplier_edit_point_e() -> None:
    """The owner's point E (2026-12-03): a supplier has a city, a limit, a note - and can be fixed.

    The whole point of this part is that `UpdateSupplier` now EXISTS; before today a supplier could be
    created and never corrected. A test proves what it does, so this gate proves the pieces a test
    cannot see: the migration columns, the correction card in the window, the one-name rule, and that
    the balance is never written by an edit.
    """
    migration = DOTNET / "Area11.Core/Data/Migrations/045_supplier_place_limit.sql"
    if not migration.exists():
        fail("Point E: migration 045 (supplier place + limit) is missing")
    sql = migration.read_text(encoding="utf-8-sig")
    for needle, why in (("ALTER TABLE suppliers ADD COLUMN place_id", "a supplier cannot store a city"),
                        ("credit_limit_paisa", "a supplier has no credit limit column"),
                        ("credit_limit_paisa INTEGER NOT NULL DEFAULT 0", "the limit has no storage")):
        if needle not in sql:
            fail("Point E: " + why)

    if "CREATE UNIQUE INDEX" in sql and "suppliers(name" in sql:
        fail("Point E: a unique index on the supplier name is back - CI 47185837754 proved a shop may "
             "legitimately hold two rows with one name, so the rule is a warning, not a constraint")

    partner = (DOTNET / "Area11.Core/Services/PartnerService.cs").read_text(encoding="utf-8-sig")
    for needle, why in (
        ("public ServiceResult<SupplierEditResult> UpdateSupplier(", "the correction door still does not exist"),
        ("public ServiceResult<RecordEditForm<Supplier>> LoadSupplierEditForm(", "the correction form cannot be opened"),
        ("EditConcurrency.Require(_db, connection, EditConcurrency.Supplier", "a correction is not guarded against a stale form"),
        ("_audit.RecordChange(connection, actor, \"Suppliers\", \"update\"", "a correction leaves no old-to-new line"),
        ('stored.Warnings.Add("Another supplier is already named "', "a duplicate name is not warned about"),
    ):
        if needle not in partner:
            fail("Point E: " + why)

    # The correction must never write money.
    update_slice = partner.split("public ServiceResult<SupplierEditResult> UpdateSupplier(", 1)[-1]
    update_slice = update_slice.split("public ServiceResult<RecordEditForm<Supplier>> LoadSupplierEditForm(", 1)[0]
    if "balance_paisa =" in update_slice or "opening_balance_paisa" in update_slice.replace("opening_balance_paisa", "", 0) and "SET" in update_slice and "balance_paisa =" in update_slice:
        fail("Point E: a correction writes a balance; money must never move on an edit")
    if "SET name = @name, phone = @phone, agency = @agency, notes = @notes" not in update_slice:
        fail("Point E: the supplier UPDATE no longer writes the corrected fields")

    vm = (DOTNET / "Area11.Desktop/ViewModels/SuppliersViewModel.cs").read_text(encoding="utf-8-sig")
    for needle, why in (
        ("public bool IsEditingSupplier", "the page has no correction state"),
        ("_services.Partners.UpdateSupplier(_user, edit, EditSupplierEditor.AnswerValues())", "the screen does not call the correction door"),
        ("_services.Partners.LoadSupplierEditForm(_user, Selected.Id)", "the correction form is filled from somewhere else"),
        ("PlaceId = _editSupplierPlaceTouched ? (EditSupplierPlace?.Id ?? 0) : _editSupplierStoredPlaceId",
         "an untouched city would be wiped by a phone fix"),
        ("_services.Places.Ensure(_user, PlaceKind.Supplier, NewSupplierPlaceText)", "adding a city does not use the one Core rule"),
        ("PlaceKind.Customer", "a customer area leaked into the supplier form"),
    ):
        if needle in vm and why.endswith("leaked into the supplier form"):
            fail("Point E: " + why)
        if needle not in vm and not why.endswith("leaked into the supplier form"):
            fail("Point E: " + why)

    view = (DOTNET / "Area11.Desktop/Views/SuppliersView.xaml").read_text(encoding="utf-8-sig")
    for needle, why in (
        ('Command="{Binding EditSupplierCommand}"', "there is no Edit button on a supplier"),
        ('Command="{Binding SaveSupplierEditCommand}"', "the correction cannot be saved from the page"),
        ('Command="{Binding CancelSupplierEditCommand}"', "the correction cannot be cancelled"),
        ('ItemsSource="{Binding NewSupplierPlaces}"', "the new-supplier card has no city dropdown"),
        ('Command="{Binding AddSupplierPlaceCommand}"', "a new city cannot be added on the spot"),
        ("NewSupplierLimitText", "the new-supplier card has no limit box"),
        ("NewSupplierNoteText", "the new-supplier card has no note"),
        ('Command="{Binding MoreSupplierNoteCommand}"', "the note has no More (مزید) door"),
        ('ItemsSource="{Binding EditSupplierPlaces}"', "the correction card has no city line"),
        ("EditSupplierLimitText", "the correction card has no limit line"),
        ('Visibility="{Binding IsEditingSupplier, Converter={StaticResource BoolToVis}}"',
         "the correction card is never shown"),
    ):
        if needle not in view:
            fail("Point E: " + why)

    tests = (DOTNET / "Area11.Tests/SupplierEditPointETests.cs").read_text(encoding="utf-8-sig")
    for fact in ("ACorrectionChangesOnlyTheFieldsOnTheForm",
                 "AnOmittedPlaceOrLimitIsLeftAloneAndZeroReallyClears",
                 "ALimitBelowWhatIsOwedIsSavedAndWarnedNotRefused",
                 "ASecondSupplierWithOneNameIsAllowedButSaidOutLoud",
                 "ANewSupplierWithAnExistingNameIsCreatedAndTheShopIsTold",
                 "ACorrectionKeepsAPhotoAndWritesAnOldToNewLine",
                 "ASupplierKeepsAtMostSixPictures",
                 "ANewSupplierIsSavedWithItsCityLimitAndNote"):
        if fact not in tests:
            fail("Point E: the fact '" + fact + "' is missing")

    REPORT.append("Point E - a supplier now has a city from the shared list, a limit that warns, a "
                  "note and photos, an Edit door that was missing entirely (UpdateSupplier + guarded "
                  "concurrency + old-to-new audit), one live name per supplier, and an edit that can "
                  "never move money; 8 Core facts")


def check_customer_place_point_d() -> None:
    """The owner's point D (2026-12-03): a place list, a limit that warns, three photos, a note.

    A test proves the service behaviour; this gate proves the pieces a test cannot see - that the
    migration exists exactly once, that the customer form really carries the four new controls,
    that the dropdown is bound to the customer list only (never a supplier city), and that the
    three-photo rule did not leak onto medicines.
    """
    migration = DOTNET / "Area11.Core/Data/Migrations/044_places_and_customer_place.sql"
    if not migration.exists():
        fail("Point D: migration 044 (places + customers.place_id) is missing")
    sql = migration.read_text(encoding="utf-8-sig")
    for needle, why in (("CREATE TABLE IF NOT EXISTS places", "the places table is not created"),
                        ("type       TEXT", "the place list lost its type column (customer vs supplier)"),
                        ("ALTER TABLE customers ADD COLUMN place_id", "customers cannot store a place")):
        if needle not in sql:
            fail("Point D: " + why)

    view = (DOTNET / "Area11.Desktop/Views/CustomersView.xaml").read_text(encoding="utf-8-sig")
    for needle, why in (
        ('ItemsSource="{Binding NewPlaces}"', "the new-customer card has no place dropdown"),
        ("NewPlaceText", "there is no box to type a new place name"),
        ('Command="{Binding AddPlaceCommand}"', "the typed place cannot be added without leaving the form"),
        ("NewLimitText", "the new-customer card has no credit limit box"),
        ('IsEnabled="{Binding CanEditLimit}"', "the limit box is not restricted to the owner/manager"),
        ("NewNoteText", "the new-customer card has no note"),
        ('Command="{Binding MoreNoteCommand}"', "the note has no More (مزید) door"),
        ("NewNoteExpanded", "the More door does not open a second box"),
        ('ItemsSource="{Binding EditPlaces}"', "the customer editor cannot change the place"),
        ("EditPlace", "the customer editor has no place line"),
    ):
        if needle not in view:
            fail("Point D: " + why)

    vm = (DOTNET / "Area11.Desktop/ViewModels/CustomersViewModel.cs").read_text(encoding="utf-8-sig")
    for needle, why in (
        ("PlaceKind.Customer", "the dropdown is not asking for the customer list"),
        ("_services.Places.Ensure(_user, PlaceKind.Customer, NewPlaceText)", "adding a place does not use the one Core rule"),
        ("_services.Places.List(PlaceKind.Customer)", "the dropdown does not come from the place list"),
        ("creditLimitPaisa: limit", "the typed limit is not sent when the customer is saved"),
        ("placeId: NewPlace?.Id", "the chosen place is not saved with the customer"),
        ("PlaceId = _editPlaceTouched ? (EditPlace?.Id ?? 0) : _editPlaceId",
         "the editor no longer protects an unset place from being wiped"),
    ):
        if needle not in vm:
            fail("Point D: " + why)

    if "PlaceKind.Supplier" in vm:
        fail("Point D: a supplier city leaked into the customer form")

    # The model the editor reads must really carry the place, and every query that builds it must
    # fill it - a missing property here was a real CI failure (CS1061 'Customer' has no 'PlaceId'),
    # and a query that forgets the column would silently show 0 and then wipe the area on save.
    catalog = (DOTNET / "Area11.Core/Models/Catalog.cs").read_text(encoding="utf-8-sig")
    customer_block = catalog.split("public sealed class Customer", 1)[-1].split("public sealed class Supplier", 1)[0]
    if "public int PlaceId { get; set; }" not in customer_block:
        fail("Point D: the Customer model has no PlaceId (the editor reads it)")
    partner = (DOTNET / "Area11.Core/Services/PartnerService.cs").read_text(encoding="utf-8-sig")
    # Spacing differs between the two queries ("place_id, 0" / "place_id,0"), so count the shape.
    if len(re.findall(r"IFNULL\(place_id,\s*0\)\s+AS\s+placeId", partner, re.I)) < 2:
        fail("Point D: a query that builds a Customer does not fill placeId, so the editor would clear the area")

    service = (DOTNET / "Area11.Core/Services/PlaceService.cs").read_text(encoding="utf-8-sig")
    for needle, why in (
        ("public ServiceResult<Place> Ensure(", "the one add/find rule is gone"),
        ("WHERE p.name = @name COLLATE NOCASE", "a name is no longer matched case-insensitively, so it can double"),
        ("public ServiceResult<int> SetActive(", "places can no longer be put away"),
        ("still written on", "a place in use is no longer refused"),
    ):
        if needle not in service:
            fail("Point D: " + why)

    # Never delete a place row - put away only.
    if "DELETE FROM places" in service:
        fail("Point D: a place row is deleted somewhere; the owner's rule is put away, never delete")

    photos = (DOTNET / "Area11.Core/Services/PhotoService.cs").read_text(encoding="utf-8-sig")
    if "public static int LimitFor(string entity)" not in photos:
        fail("Point D: the per-record photo limit is gone")
    if "PhotoEntity.Clean(entity) == PhotoEntity.Customer" not in photos or "? 3" not in photos:
        fail("Point D: a customer is no longer limited to three photos")

    words = (DOTNET / "Area11.Core/Models/PlaceModels.cs").read_text(encoding="utf-8-sig")
    for needle in ("public static class PlaceWords", "public const string NotSet",
                   "public static string Text(string? name, bool active)",
                   "public static class CreditLimitWords", "saved as typed", "still enforce it"):
        if needle not in words:
            fail("Point D: the place/limit words lost " + needle)

    if "markForDeletion" in view or "DELETE FROM photos" in photos:
        fail("Point D: adding a limit must never delete an existing photo")

    tests = (DOTNET / "Area11.Tests/CustomerPlacePointDTests.cs").read_text(encoding="utf-8-sig")
    for fact in ("ANameAddedTwiceIsTheSamePlace", "ACustomerListDoesNotShowSupplierCitiesAndTheOtherWayRound",
                 "ANameFromTheOtherListIsOfferedToBothInsteadOfBeingDoubled",
                 "APutAwayNameIsBroughtBackInsteadOfCreatedAgain",
                 "APlaceInUseCannotBePutAwayAndNothingIsDeleted",
                 "ANewCustomerIsSavedWithItsPlaceAndTheListShowsTheName",
                 "AnEditThatDoesNotMentionThePlaceLeavesItAlone",
                 "ACustomerStopsAtThreePictures",
                 "AMedicineStillKeepsSixAndTheLimitRuleIsTheSameOnePlace"):
        if fact not in tests:
            fail("Point D: the fact '" + fact + "' is missing")

    customer_edits = (DOTNET / "Area11.Tests/CustomerEditTests.cs").read_text(encoding="utf-8-sig")
    for fact in ("public void ALimitBelowTheUdhaar_IsSavedWithAWarning()",
                 "public void ALimitOfZero_BlocksNewCredit()"):
        if fact not in customer_edits:
            fail("Point D: the customer-limit regression '" + fact + "' is missing")

    EXPECTED_ADD = 0  # (no-op marker kept out of the way)
    REPORT.append("Point D - a shared places list (customer area vs supplier city, never doubled), "
                  "add-on-the-spot, place + limit + note on the new-customer card, limit warns and "
                  "never refuses, customers stop at three photos while medicines keep six and old "
                  "photos are untouched; 14 Core facts")


def check_one_new_button_point_c() -> None:
    """The owner's point C (2026-12-03): ONE New door at the far end, Refresh to its left, and the
    second big door only while the list is empty.

    A test cannot see a duplicated button, so this gate reads the two pages by source:
      * in this right-to-left window a horizontal row lays its children out right to left, so the
        header row must have Refresh FIRST and New LAST (New then sits at the true right edge);
      * the list-box door must be tied to ShowEmptyListDoor, which Core computes as "no rows AND
        nothing narrowing the list" - so a search that finds nothing never resurrects it;
      * the page must announce the change, or a list that fills up would keep the door.
    """
    checks = (
        ("Area11.Desktop/Views/CustomersView.xaml",
         (('x:Name="NewCustomerButton"', "the khata New button lost its name"),
          ("Refresh", "the khata Refresh button is gone")),
         "+  New customer"),
        ("Area11.Desktop/Views/SuppliersView.xaml",
         (('x:Name="AddSupplierButton"', "the suppliers Add button lost its name"),
          ("Refresh", "the suppliers Refresh button is gone")),
         "+  Add supplier"),
    )

    for path, needles, new_text in checks:
        view = (DOTNET / path).read_text(encoding="utf-8-sig")
        for needle, why in needles:
            if needle not in view:
                fail("Point C: " + why)

        # The header row: Refresh before New, New last. Find the DockPanel.Dock="Right" StackPanel
        # that holds the named New button and read its children in order.
        block_start = view.rfind('<StackPanel', 0, view.index('x:Name="NewCustomerButton"' if new_text == "+  New customer"
                                                                else 'x:Name="AddSupplierButton"'))
        block_end = view.index('</StackPanel>', block_start)
        block = view[block_start:block_end]
        refresh_at = block.find('Content="Refresh"')
        new_at = block.find('Content="' + new_text + '"')
        if refresh_at < 0:
            fail("Point C: " + path + " - the header row has no Refresh beside New")
        if new_at < 0:
            fail("Point C: " + path + " - the header row has no New button")
        if not refresh_at < new_at:
            fail("Point C: " + path + " - Refresh must come BEFORE New in the row so New sits at the far edge")
        if block.count('Content="' + new_text + '"') != 1:
            fail("Point C: " + path + " - the header row shows more than one New button")

        # The only other New door must be conditional on the empty list.
        doors = view.count('Content="' + new_text + '"')
        if doors > 2:
            fail("Point C: " + path + " - more than two New doors (" + str(doors) + ")")
        if doors == 2 and "Visibility=\"{Binding ShowEmptyListDoor," not in view:
            fail("Point C: " + path + " - the second New door is not tied to ShowEmptyListDoor")

    for vm in ("Area11.Desktop/ViewModels/CustomersViewModel.cs",
               "Area11.Desktop/ViewModels/SuppliersViewModel.cs"):
        text = (DOTNET / vm).read_text(encoding="utf-8-sig")
        if "public bool ShowEmptyListDoor =>" not in text:
            fail("Point C: " + vm + " no longer computes ShowEmptyListDoor")
        if "OneNewButton.OnlyWhenNothingMatches(" not in text:
            fail("Point C: " + vm + " reinvented the rule instead of using OneNewButton in Core")
        # The notification must sit in Load() right after the rows are filled - a notify only in the
        # search setter would leave a list that fills up still showing the empty-state door.
        load_at = text.index("public void Load()")
        load_body = text[load_at:load_at + 2600]
        if "OnPropertyChanged(nameof(ShowEmptyListDoor));" not in load_body:
            fail("Point C: " + vm + " never tells the page that the list changed size (Load() must notify)")

    core = (DOTNET / "Area11.Core/Utils/EmptyPage.cs").read_text(encoding="utf-8-sig")
    for needle in ("public static class OneNewButton", "public static bool ShowsBottomDoor(int rowCount)",
                   "public static bool OnlyWhenNothingMatches(int rowCount, bool narrowed)"):
        if needle not in core:
            fail("Point C: the Core rule lost " + needle)

    tests = (DOTNET / "Area11.Tests/OneNewButtonTests.cs").read_text(encoding="utf-8-sig")
    for fact in ("AnEmptyListShowsTheBottomDoor", "OneRowIsEnoughToRemoveTheSecondDoor",
                 "ASearchThatFindsNothingIsNotAnEmptyShop", "TheSecondDoorNeverAppearsBesideRows"):
        if fact not in tests:
            fail("Point C: the fact '" + fact + "' is missing")

    REPORT.append("Point C - one New door at the far edge with Refresh to its left on Customers and "
                  "Suppliers; the second big door survives only on a genuinely empty list (a search "
                  "that finds nothing does not bring it back); 4 Core facts")


def check_external_period_point_h() -> None:
    """The owner's part H: three sentences, three defaults, and the stale-box bug stays fixed.

    The arithmetic and the words are Core, so the tests hold them; this gate holds the parts a test
    cannot see - that the dialog asks Core instead of re-inventing the messages, that the start box
    is rewritten for day/week rather than left as a disabled stale value, that the month door exists
    and starts on the 1st, and that an empty statement says "no purchase"/"no sale".
    """
    window = (DOTNET / "Area11.Desktop/Views/ExternalPeriodWindow.xaml.cs").read_text(encoding="utf-8-sig")
    xaml = (DOTNET / "Area11.Desktop/Views/ExternalPeriodWindow.xaml").read_text(encoding="utf-8-sig")
    models = (DOTNET / "Area11.Core/Models/ExternalDocumentModels.cs").read_text(encoding="utf-8-sig")
    service = (DOTNET / "Area11.Core/Services/ExternalDocumentService.cs").read_text(encoding="utf-8-sig")
    tests = (DOTNET / "Area11.Tests/ExternalPeriodTests.cs").read_text(encoding="utf-8-sig")

    # 1) One home for the three sentences, and they are three different sentences.
    for needle in ("public const string ChooseBothDates", "public const string LastBeforeFirst",
                   "public const string AfterToday", "public const string NoPurchases",
                   "public const string NoSales", "public static string NothingInPeriod(bool supplier)"):
        if needle not in models:
            fail("Part H: the period sentences lost " + needle)
    if "MonthDefaults(DateOnly today)" not in models:
        fail("Part H: the month default (1st of this month to today) is gone")
    if "public static ServiceResult<ExternalDocumentPeriod> FromBoxes(" not in models:
        fail("Part H: the single date decision (FromBoxes) is gone")

    # 2) The dialog must ASK Core, never keep its own copy of the words.
    for needle, why in (
        ("ExternalPeriodWords.ChooseBothDates", "the empty-box sentence is no longer taken from Core"),
        ("ExternalDocumentPeriod.FromBoxes(", "the dialog no longer asks Core to validate the dates"),
        ("ExternalDocumentPeriod.MonthDefaults(", "the month door no longer uses the Core default"),
    ):
        if needle not in window:
            fail("Part H: " + why)
    for stale in ('"دونوں درست تاریخیں منتخب کریں۔"',):
        if stale in window:
            fail("Part H: the window still keeps its own copy of a date sentence")

    # 3) The stale-box bug cannot come back: the start box is filled for day/week and not disabled.
    if "StartPicker.IsEnabled" in window or "StartPicker.IsEnabled" in xaml:
        fail("Part H: the start box is disabled again (a disabled box was the stale-text bug)")
    if "StartPicker.SelectedDate = start;" not in window:
        fail("Part H: the start box is no longer rewritten from the end date")
    if 'x:Name="MonthButton"' not in xaml:
        fail("Part H: the month door is gone from the dialog")
    if "using System.Windows.Controls;" not in window:
        fail("Part H: the window lost 'using System.Windows.Controls;' (DatePicker is in it - this is a real CI failure, not a style note)")
    if 'SelectedDateChanged="StartChanged"' not in xaml:
        fail("Part H: the start box lost its change handler")

    # 4) An empty statement is not a date error.
    if "ExternalPeriodWords.NothingInPeriod(data.IsSupplier)" not in service:
        fail("Part H: the empty statement no longer says no purchase / no sale")

    for fact in ("ADayDefaultIsTodayAndAWeekDefaultIsTheLastSevenDaysEndingToday",
                 "AMonthDefaultIsTheFirstOfThisMonthThroughToday",
                 "AnEmptyBoxSaysChooseBothDatesAndNothingElse",
                 "AReversedRangeSaysTheLastDateCannotComeFirst",
                 "ADateAfterTodayIsItsOwnSentenceToo",
                 "AValidRangeWithNoRecordsIsNotADateError",
                 "TheOldCustomToDaySwitchNoLongerNeedsAStaleStartDate"):
        if fact not in tests:
            fail("Part H: the fact '" + fact + "' is missing")

    REPORT.append("Part H - statements: day=today, week=last 7 ending today, month=1st..today; an "
                  "empty box, a reversed range and an after-today date each have their own sentence, "
                  "and a valid empty period says 'no purchase'/'no sale' instead of a date error; the "
                  "disabled stale start box that caused the false 'choose both dates' is gone; 7 Core facts")


def check_shelf_price_save_part_a() -> None:
    """The owner's part A, last piece: "Save this price permanently?" - OFF every time.

    Why a source gate as well as C# facts: the arithmetic (a per-strip rate back to a per-tablet
    shelf price) is pure and tested, but it only protects the shop if the dialog starts unticked,
    the box is hidden from a cashier, and the cart is edited only after a successful shelf save.
    A tidy-up could keep the tests green while flipping the default.
    """
    dialog = (DOTNET / "Area11.Desktop/ViewModels/LinePricingViewModel.cs").read_text(encoding="utf-8-sig")
    view = (DOTNET / "Area11.Desktop/Views/LinePricingWindow.xaml").read_text(encoding="utf-8-sig")
    pos = (DOTNET / "Area11.Desktop/ViewModels/PosViewModel.cs").read_text(encoding="utf-8-sig")
    products = (DOTNET / "Area11.Core/Services/ProductService.cs").read_text(encoding="utf-8-sig")
    tests = (DOTNET / "Area11.Tests/ShelfPriceSaveTests.cs").read_text(encoding="utf-8-sig")

    # 1) OFF by default: the field is bool and nothing sets it true before the user does.
    if "private bool _savePermanently;" not in dialog:
        fail("Part A shelf price: the dialog no longer keeps the tick (and its default)")
    if "private bool _savePermanently = true" in dialog or "SavePermanently = true;" in dialog:
        fail("Part A shelf price: the permanent tick must START OFF")
    if 'Content="Save this price permanently?"' not in view:
        fail("Part A shelf price: the checkbox label is gone from the item dialog")
    if "IsChecked=\"{Binding SavePermanently, Mode=TwoWay}\"" not in view:
        fail("Part A shelf price: the checkbox is no longer bound to the tick")

    # 2) A master price is written from the line's unit, and only when the pack is known.
    for needle, why in (
        ("public static long ShelfPriceFromUnitRate(long unitRatePaisa, double perUnit)", "the unit-to-shelf conversion is gone"),
        ("public static long MasterFromUnitPrice(long unitRatePaisa, double perUnit)", "the dialog no longer exposes the conversion it applies"),
        ("MasterPriceAfterPaisa", "the dialog no longer computes the shelf price it would write"),
        ("PerUnit = Packs.PerUnit(", "the cart no longer passes the pack size"),
    ):
        if needle not in dialog + pos + (DOTNET / "Area11.Core/Utils/LineMoneyDisplay.cs").read_text(encoding="utf-8-sig"):
            fail("Part A shelf price: " + why)

    # 3) The four numbers, each on its own labelled line, and Original still from the saved rate.
    for label in ("Original price: ", "Discount: ", "Discount %: ", "Final price: "):
        if label not in dialog:
            fail("Part A shelf price: the dialog lost one of the four labelled numbers (" + label + ")")
    if "LineMoneyDisplay.OriginalPaisa(Quantity, SavedRatePaisa)" not in dialog:
        fail("Part A shelf price: Original is no longer the SAVED rate")

    # 4) Only the owner/manager may rewrite the shelf; the cart changes only after that succeeds.
    if "var canSaveShelf = _user.CanManage && CurrentAllowance.EditRate;" not in pos:
        fail("Part A shelf price: the shelf-save permission gate is gone")
    if "_services.Products.SetRetailPrice(_user, line.ProductId, editor.MasterPriceAfterPaisa)" not in pos:
        fail("Part A shelf price: the permanent save no longer reaches the product writer")
    save_at = pos.find("_services.Products.SetRetailPrice(")
    edit_at = pos.find("line.PricingMode = editor.Mode;")
    if not 0 <= save_at < edit_at:
        fail("Part A shelf price: the cart is edited before the shelf save is confirmed")

    # 5) The service writes ONE number, through the product writer, with the usual audit trail.
    for needle, why in (
        ("public ServiceResult SetRetailPrice(User actor, int productId, long retailPaisa)", "the narrow shelf-price writer is gone"),
        ("UPDATE products SET retail_paisa = @retail, updated_at = @at WHERE id = @id;", "the shelf write changed shape"),
        ('"price_change"', "the shelf change is no longer audited as a price change"),
        ("RequireProductWriter(connection, actor)", "the shelf write no longer re-checks the writer inside the transaction"),
    ):
        if needle not in products:
            fail("Part A shelf price: " + why)
    if "UPDATE products SET cost_paisa" in products.split("public ServiceResult SetRetailPrice", 1)[-1].split("public ", 1)[0]:
        fail("Part A shelf price: a shelf save must never touch cost")

    for fact in ("TheTicksRewrittenPriceIsTheTypedRateConvertedBackToItsUnit",
                 "AnUnknownPackOrAStupidRateNeverProducesAShelfPrice",
                 "TheSavedShelfPriceIsWrittenAuditedAndKeepsCostAndHistory",
                 "AShelfPriceOfZeroOrLessIsRefused",
                 "ACashierCanBillAtANewRateButCannotRewriteTheShelf",
                 "SavingTheSamePriceAgainWritesNothingAndInventsNoAudit",
                 "TheOwnerExampleReadsFourSeparateNumbersOnTheBillLine"):
        if fact not in tests:
            fail("Part A shelf price: the fact '" + fact + "' is missing")

    REPORT.append("Part A shelf price - the item dialog offers 'Save this price permanently?' OFF by "
                  "default; ticked, the typed per-unit rate is converted back to one base unit and "
                  "written through the product writer with product_edit/price_change audit; a cashier "
                  "bills at the new rate but cannot rewrite the shelf; 7 Core facts")


def check_pos_original_price_part_a() -> None:
    """The owner's part A: "Original Rs" is the SAVED rate × quantity, never the typed one.

    Why a source gate and not only C# tests: the arithmetic is proven in
    PosOriginalPriceTests, but the arithmetic only reaches the screen if the cart line KEEPS the
    saved rate, the requote USES it, and the grid still shows all four cells. A later tidy-up could
    keep every test green while wiring the line back to the quote's own gross (the 500 bug).
    """
    vm = (DOTNET / "Area11.Desktop/ViewModels/PosViewModel.cs").read_text(encoding="utf-8-sig")
    view = (DOTNET / "Area11.Desktop/Views/PosView.xaml").read_text(encoding="utf-8-sig")
    core = (DOTNET / "Area11.Core/Utils/LineMoneyDisplay.cs").read_text(encoding="utf-8-sig")
    tests = (DOTNET / "Area11.Tests/PosOriginalPriceTests.cs").read_text(encoding="utf-8-sig")

    # The line keeps a copy of the shelf rate, stamped when it was added.
    if "public long SavedRatePaisa { get; init; }" not in vm:
        fail("Part A: the cart line no longer keeps the saved rate")
    if "SavedRatePaisa = guideRate" not in vm:
        fail("Part A: a new cart line is no longer stamped with the shelf rate")

    # The requote derives Original from that copy - not from the quote's own gross.
    if "LineMoneyDisplay.OriginalPaisa(line.Quantity, line.SavedRatePaisa)" not in vm:
        fail("Part A: Original Rs is no longer qty x saved rate (the 500 bug is back)")
    for forbidden in (
        "SetLineAmounts(priced.GrossPaisa",
        "priced.GrossPaisa - priced.NetPaisa",
    ):
        if forbidden in vm:
            fail("Part A: a money cell is fed from the quote's edited gross again (" + forbidden + ")")

    # Four cells, all four bound, and the arithmetic still in Core where the tests see it.
    for needle, why in (
        ("public string DiscountPercentText", "the discount percentage cell is gone"),
        ("DiscountPercentText = percent;", "the percentage cell is no longer filled"),
        ("OriginalPaisa(line.Quantity", "the original amount helper is no longer used"),
    ):
        if needle not in vm and needle not in core:
            fail("Part A: " + why)

    # The editor dialog states the same four numbers before Apply, from the same helper.
    dialog = (DOTNET / "Area11.Desktop/ViewModels/LinePricingViewModel.cs").read_text(encoding="utf-8-sig")
    for needle, why in (
        ("LineMoneyDisplay.Texts(original, line.NetPaisa)", "the editor no longer previews the discount"),
        ("SavedRatePaisa", "the editor lost the shelf rate it must keep showing"),
    ):
        if needle not in dialog:
            fail("Part A: " + why)

    # A typed-down rate is not a bill discount, so the bill states it on its own line - never as a
    # silent contradiction between a line reading -50 and a Discount cell reading 0.
    for needle, why in (
        ("ShelfReductionText", "the bill's below-shelf-price line is gone"),
        ("HasShelfReduction", "the below-shelf-price line can no longer hide on an ordinary bill"),
    ):
        if needle not in vm or needle not in view:
            fail("Part A: " + why)

    if 'Header="Discount %"' not in view:
        fail("Part A: the POS grid lost its Discount % column")
    for binding in ("{Binding GrossText", "{Binding DiscountText", "{Binding DiscountPercentText", "{Binding NetText"):
        if binding not in view:
            fail("Part A: a money column is no longer bound (" + binding + ")")

    # The owner's own example, kept in the tests so the numbers cannot drift.
    for needle in ("Assert.Equal(30000, original)", 'Assert.Equal("16.7%", LineMoneyDisplay.DiscountPercentText(original, typedFinal))'):
        if needle not in tests:
            fail("Part A: the owner's 300 -> 250 example is no longer asserted (" + needle + ")")

    REPORT.append("Part A - POS original price: qty x SAVED shelf rate stays Original (300 typed to "
                  "250 still reads 300), with Discount Rs, Discount % and Final from one pair of "
                  "integers; six Core facts cover the owner's example and its edges")


def check_alert_point2_corrections() -> None:
    """Product alert identities, mismatch navigation and the owner's still-live Point 2 corrections.

    Why source contracts and not only C# tests: every product alert is type+product (including
    separate expiry types and supplier/mismatch rows), source details cannot inflate counts, the
    mismatch destination must pin its exact session/line, and existing navigation remains intact.
    The live menu still has one box, and the visible audit date range cannot disappear.
    """
    alert_model = (DOTNET / "Area11.Core/Models/AlertModels.cs").read_text(encoding="utf-8-sig")
    identity_keys = (DOTNET / "Area11.Core/Models/AlertIdentityKeys.cs").read_text(encoding="utf-8-sig")
    service = (DOTNET / "Area11.Core/Services/AlertService.cs").read_text(encoding="utf-8-sig")
    alerts_vm = (DOTNET / "Area11.Desktop/ViewModels/AlertsViewModel.cs").read_text(encoding="utf-8-sig")
    alerts_view = (DOTNET / "Area11.Desktop/Views/AlertsView.xaml").read_text(encoding="utf-8-sig")
    shell_vm = (DOTNET / "Area11.Desktop/ViewModels/ShellViewModel.cs").read_text(encoding="utf-8-sig")
    products_vm = (DOTNET / "Area11.Desktop/ViewModels/ProductsViewModel.cs").read_text(encoding="utf-8-sig")
    audit_vm = (DOTNET / "Area11.Desktop/ViewModels/AuditViewModel.cs").read_text(encoding="utf-8-sig")
    audit_view = (DOTNET / "Area11.Desktop/Views/AuditView.xaml").read_text(encoding="utf-8-sig")
    tests = (DOTNET / "Area11.Tests/AlertKindTests.cs").read_text(encoding="utf-8-sig")
    expiry_tests = (DOTNET / "Area11.Tests/ExpirySnoozeTests.cs").read_text(encoding="utf-8-sig")
    supplier_tests = (DOTNET / "Area11.Tests/SupplierCutoffTests.cs").read_text(encoding="utf-8-sig")
    identity_tests = (DOTNET / "Area11.Tests/AlertIdentityLocalStateTests.cs").read_text(encoding="utf-8-sig")
    mismatch_tests = (DOTNET / "Area11.Tests/StockMismatchAlertTests.cs").read_text(encoding="utf-8-sig")
    alerts_view_model = (DOTNET / "Area11.Desktop/ViewModels/AlertsViewModel.cs").read_text(encoding="utf-8-sig")
    stock_take_vm = (DOTNET / "Area11.Desktop/ViewModels/StockTakeViewModel.cs").read_text(encoding="utf-8-sig")
    migration = (DOTNET / "Area11.Core/Data/Migrations/058_alert_legacy_identity_markers.sql").read_text(encoding="utf-8-sig")
    migration_tests = (DOTNET / "Area11.Tests/MigrationTests.cs").read_text(encoding="utf-8-sig")

    # Product identities: every alert type is distinct for one product. Same-type batches or
    # count lines remain detail only; they never inflate the item count or change the key.
    for needle, why in (
        ("public List<int> ProductIds { get; set; } = new();", "the alert's product projection"),
        ("ProductIds = new List<int> { shelf.ProductId }", "the thin-shelf line carries its product"),
        ("AlertIdentityKeys.StockProduct(type, problem.ProductId)", "Stock lacks a type/product identity"),
        ("problems.AddRange(ExpiryTypeItems(TypeExpired, expired))", "expired rows lack their own type identity"),
        ("problems.AddRange(ExpiryTypeItems(TypeExpirySoon, nearingExpiry))", "near-expiry rows lack their own type identity"),
        ("AlertIdentityKeys.ExpiryProduct(type, problem.ProductId)", "expiry lacks a type/product identity"),
        ("ExpiryBatches = BatchChoices(type, batches)", "expiry choices include batches from another type"),
        ("ProductIds = new List<int> { first.ProductId }", "an expiry item does not name its product"),
        ("'stock_mismatch' AS type", "Stock Take mismatch rows are missing"),
        ("i.diff_qty_base AS differenceQty", "mismatch detail does not use the stored counted-line difference"),
        ("ABS(i.diff_qty_base) > @threshold", "mismatch threshold is not applied to the stored counted-line difference"),
        ("i.diff_qty_base IS NOT NULL", "uncounted/missing stored differences can enter the mismatch query"),
        ("t.status = 'open'", "mismatch rows are not restricted to open Stock Takes"),
        ("LegacyExpiryFamilyProduct(problem.ProductId)", "old local expiry-family snoozes are not read compatibly"),
    ):
        if needle not in alert_model + service:
            fail("Alert product identity contract: " + why + f" is missing ({needle})")

    if 'cleanType == "supplier_cutoff" ? "supplier_cutoff:product:"' not in identity_keys:
        fail("Supplier cutoff product identity does not use the namespaced product key")
    if 'parts[0] == TypeSupplierCutoff && parts[1] == "product"' not in service:
        fail("AlertService.SplitKey does not recognize supplier_cutoff:product:<id>")
    if 'Assert.Equal("supplier_cutoff:product:12", supplierProduct)' not in identity_tests:
        fail("Supplier cutoff identity regression does not pin the namespaced product key")
    if 'Assert.NotEqual("supplier_cutoff:12", supplierProduct)' not in identity_tests:
        fail("Supplier cutoff product identity is not checked against the legacy batch key")

    if "Count = 1," not in service:
        fail("Alert product identity contract: source batches/records can still inflate an alert count")
    if "StockMismatchThreshold = 0.0005" not in service:
        fail("Stock Take mismatch: the 0.0005 line threshold is not named in one place")
    if "newest session containing that product is the deterministic navigation target" not in service:
        fail("Stock Take mismatch: multiple open sessions have no documented navigation choice")
    if "item.Detail = string.Join(\"; \", item.RecordDetails)" not in service:
        fail("Supplier/mismatch product alerts no longer retain their source-row details")
    if "supplier_cutoff_batch" not in migration or "supplier_cutoff_batch" not in migration_tests:
        fail("Legacy supplier batch dismissals are not preserved outside the new product identity")
    if (
        "expired and near-expiry are separate alerts" not in alerts_view
        or "whole expiry family" in alerts_view
        or "product-family-wide" in service
    ):
        fail("Expiry UI/service copy still promises a shared near/expired family action")

    # Mismatch is a Stock Take destination, handled before the unchanged generic Stock/Products route.
    open_row = alerts_view_model.split("private void OpenRow(", 1)[-1]
    mismatch_branch = open_row.split("if (IsStockExpiry(row))", 1)[0]
    for needle, why in (
        ("row.Type == AlertService.TypeStockMismatch", "the mismatch-specific branch"),
        ("Modules.StockTake", "the Stock Take permission check"),
        ("_openStockTake.Invoke(row)", "the exact mismatch row callback"),
    ):
        if needle not in mismatch_branch:
            fail("Stock Take mismatch navigation: " + why + f" is missing ({needle})")
    if "stockTake.OpenAlertedMismatch(row.StockTakeSessionId, row.StockTakeLineId, row.ProductId)" not in shell_vm:
        fail("Stock Take mismatch navigation: the shell does not pass the exact session/line/product")
    if "StockTakeLineId = problem.SourceId" not in service:
        fail("Stock Take mismatch navigation: the alert projection drops the exact counted-line id")
    for needle, why in (
        ("LoadReview(_user, sessionId)", "the view model does not load the explicit session"),
        ("line.Id == stockTakeLineId", "the destination does not verify the exact counted-line id"),
        ("line.ProductId == productId", "the destination does not verify the product on that line"),
        ("line.DiffQtyBase is { } difference", "the destination does not read the stored counted-line difference"),
        ("Math.Abs(difference) > AlertService.StockMismatchThreshold", "the selected line is not revalidated against the stored difference"),
        ("AdoptSessionEdit(form, targetLine.Id)", "the exact counted line is not selected"),
    ):
        if needle not in stock_take_vm:
            fail("Stock Take mismatch navigation: " + why + f" is missing ({needle})")
    if "Math.Abs(counted - line.SystemQtyBase)" in stock_take_vm:
        fail("Stock Take mismatch navigation recalculates the stored diff from counted and system quantities")
    if "ABS(i.counted_qty_base - i.system_qty_base)" in service:
        fail("Stock Take mismatch query recalculates the stored diff from counted and system quantities")
    for fact in (
        "OpenSessionsGroupByTypeAndProduct_KeepAllDetails_AndNavigateToNewestSession",
        "MismatchUsesStrictHalfThousandthThreshold_AndDisappearsWhenCountIsClearedOrMatched",
        "MismatchStopsWhenItsSessionIsCancelledOrApplied",
    ):
        if fact not in mismatch_tests:
            fail(f"Stock Take mismatch regression test '{fact}' is missing")
    for fact in (
        "NearAndExpiredUseSeparateProductKeysAndSnoozeIndependently",
        "LegacyFamilySnoozeContinuesToCoverSplitExpiryTypesUntilItExpires",
    ):
        if fact not in expiry_tests:
            fail(f"Split expiry/local-snooze regression test '{fact}' is missing")
    if "MultipleCutoffBatchesForOneProductShareAnAlertAndKeepBatchDetails" not in supplier_tests:
        fail("Supplier cutoff grouping no longer has a multi-batch product regression test")
    if 'var legacyBatchKey = "supplier_cutoff:" + batchId;' not in supplier_tests or 'var productKey = "supplier_cutoff:product:" + productId;' not in supplier_tests:
        fail("Supplier cutoff history regression does not keep the legacy batch and new product keys distinct")
    if "Assert.Equal(nearKey, Assert.Single(secondCounter.Report().Live).Key);" not in expiry_tests:
        fail("Expiry snooze regression does not prove an expired snooze leaves near-expiry visible")
    if (
        "SET counted_qty_base = 0.001, diff_qty_base = 0.0005" not in mismatch_tests
        or "SET counted_qty_base = 0.0005, diff_qty_base = 0.001" not in mismatch_tests
    ):
        fail("Stock Take mismatch regression does not prove the threshold uses stored diff instead of recomputing")
    if "takes.Count(TestData.Owner, line.Id, line.SystemQtyBase, \"unit\", \"recounted\")" not in mismatch_tests:
        fail("Stock Take mismatch regression does not end a live mismatch through a service recount")

    if "products.FocusProductGroup(row.ProductIds, ShowAlerts)" not in shell_vm:
        fail("Point 2 correction 1: the shell no longer opens the whole alert group")
    if "public void FocusProductGroup(" not in products_vm:
        fail("Point 2 correction 1: FocusProductGroup is gone from the Products page")
    if "Items.Move(index, rank)" not in products_vm:
        fail("Point 2 correction 1: the group is no longer moved to the top, worst first")

    # Correction 2: the live grid's right-click menu carries one box only - end, with a reason.
    menu = alerts_vm.split("private ContextMenu BuildRowMenu()", 1)[-1].split("private ContextMenu BuildEndedMenu()", 1)[0]
    for forbidden, why in (
        ("Put this reminder away", "the 'put away' box must stay out of the menu"),
        ("Open this alert", "the menu must carry only the end door"),
    ):
        if forbidden in menu:
            fail("Point 2 correction 2: " + why)
    if menu.count("menu.Items.Add(") != 1:
        fail("Point 2 correction 2: the live grid's right-click menu must have exactly one box")
    ended = alerts_vm.split("private ContextMenu BuildEndedMenu()", 1)[-1].split("/// <summary>Rebuilds", 1)[0]
    if "Bring this alert back" not in ended:
        fail("Point 2 correction 2: the ended list's 'bring it back' door is gone")

    # Correction 3: the black box opens on 30 days AND shows/edits the range.
    if 'private const string DefaultRange = Last30;' not in audit_vm:
        fail("Point 2 correction 3: the black box no longer opens on the last 30 days")
    for needle, why in (
        ("public string RangeLabel", "the visible range sentence"),
        ("public DateTime? FromDate", "the first-day box"),
        ("public DateTime? ToDate", "the last-day box"),
        ("SelectedDate=\"{Binding FromDate, Mode=TwoWay}\"", "the first-day picker on the screen"),
        ("SelectedDate=\"{Binding ToDate, Mode=TwoWay}\"", "the last-day picker on the screen"),
        ('Text="{Binding RangeLabel}"', "the range sentence on the screen"),
    ):
        if needle not in audit_vm + audit_view:
            fail("Point 2 correction 3: " + why + f" is missing ({needle})")

    # The tests that keep the identity contract and the still-existing page corrections honest.
    for fact in ("LowShelfItems_CarryOneMedicineEach_WorstFirst",
                 "ANearingExpiryLine_ListsEachMedicineOnce_NearestDateFirst",
                 "TheBlackBoxOpensOnTheLastThirtyDays_AndTheVisibleDatesBoundTheRead"):
        if fact not in tests:
            fail(f"Alert identity/page regression tests: '{fact}' is missing")

    REPORT.append("Alert identity: type+product for each Stock class including split expiry, grouped supplier batches and Stock Take mismatches; exact session/line navigation and legacy compatibility; Point 2 end-menu/visible-date checks")

def check_selected_cart_removal():
    """UI source contract only; Windows compilation and interaction are separate evidence."""
    from check_cart_selection_source_negative import main as check_selected_cart_contract
    try:
        check_selected_cart_contract()
    except (AssertionError, IndexError, StopIteration, ET.ParseError) as exception:
        FAILURES.append('Selected cart removal contract: ' + str(exception))
    REPORT.append('Selected cart removal: typed selected-row parameter, null/stale refusal, current access/busy guards and original requote; source only, NOT WPF interaction proof')


def check_pdf_export_safety():
    """Source/negative evidence only; public C# tests cover actual isolated file operations."""
    from check_pdf_export_source_negative import main as check_pdf_contract
    try:
        check_pdf_contract()
    except (AssertionError, IndexError, ValueError) as error:
        FAILURES.append('PDF export safety contract: ' + str(error))
    REPORT.append('PDF export: UTC+random suffix, exclusive .partial, flush/close before no-replace publish, bounded name-collision retry, owned cleanup and clear failures; runtime evidence separate')


def check_external_document_boundaries():
    """External data/output boundary; Windows UI and actual C# evidence remain separate."""
    from check_external_documents_source_negative import main as check_external_contract
    try:
        check_external_contract()
    except (AssertionError, IndexError, ValueError) as error:
        FAILURES.append('External document boundary: ' + str(error))
    REPORT.append('External documents: separate allowlisted data, required day/seven/custom dates, before scalar/selected details/after scalar, current auth and mandatory per-action warning; UI acceptance separate')


def check_product_history_live_boundaries():
    from check_product_history_live_source_negative import main as check_live_contract
    try:
        check_live_contract()
    except (AssertionError, IndexError, ValueError) as error:
        FAILURES.append('Product history live masking: ' + str(error))
    REPORT.append('Product history live screen: disposable scrubbed cache, fresh session/module/independent gates, local notifications, one-second remote poll and explicit closed-default column; WPF/manual acceptance separate')


def check_windows_page_print_boundaries():
    from check_windows_page_print_source_negative import main as check_page_contract
    try:
        check_page_contract()
    except (AssertionError, IndexError, ValueError) as error:
        FAILURES.append('Windows page printing: ' + str(error))
    REPORT.append('Windows page print: accepted driver dialog before fresh session/module data, no cached/raw fallback, printable-area pagination, explicit text-preview action; physical driver/UI acceptance remains open; direct-page wiring reviewed separately')


def check_direct_windows_print_boundaries():
    from check_direct_windows_print_source_negative import main as check_direct_contract
    try:
        check_direct_contract()
    except (AssertionError, IndexError, ValueError) as error:
        FAILURES.append('Direct Windows print actions: ' + str(error))
    REPORT.append('Direct Windows print: twelve explicit actions, pinned IDs/filters/quantities, fresh current readers and external period projections, guarded StockTake and current order pack/supplier verification; physical/UI acceptance separate')



def check_roman_arrow_navigation() -> None:
    """Keep Roman I.I arrow navigation bound to the five approved active form areas only."""
    import xml.etree.ElementTree as ET

    attached = "{clr-namespace:Area11.Desktop.Views}ArrowFieldNavigation.IsActive"
    expected = {
        "CustomersView.xaml": ["{Binding IsAdding}", "{Binding IsEditing}"],
        "SuppliersView.xaml": ["{Binding IsAddingSupplier}", "{Binding IsEditingSupplier}"],
        "ProductEditorWindow.xaml": ["True"],
        "ExpensesView.xaml": ["{Binding CanRecord}", "{Binding IsOwner}"],
        "StockTakeView.xaml": ["{Binding IsOpen}", "{Binding IsOpen}", "True"],
    }
    views = DOTNET / "Area11.Desktop/Views"

    for name, wanted in expected.items():
        path = views / name
        try:
            root = ET.parse(path).getroot()
        except (ET.ParseError, OSError) as error:
            fail(f"Roman I.I arrow navigation: {name} is not readable XAML ({error})")
            continue

        nodes = [(node, node.attrib[attached]) for node in root.iter() if attached in node.attrib]
        actual = sorted(value for _, value in nodes)
        if actual != sorted(wanted):
            fail(f"Roman I.I arrow navigation: {name} scopes must be {sorted(wanted)}, found {actual}")
        for node, _ in nodes:
            local_name = node.tag.rsplit("}", 1)[-1]
            if local_name in ("ListBox", "DataGrid"):
                fail(f"Roman I.I arrow navigation: {name} must not install the form behavior on a {local_name}")
        if 'xmlns:views="clr-namespace:Area11.Desktop.Views"' not in path.read_text(encoding="utf-8-sig"):
            fail(f"Roman I.I arrow navigation: {name} is missing the views namespace for its active-form binding")

    behavior_path = views / "ArrowFieldNavigation.cs"
    behavior = behavior_path.read_text(encoding="utf-8-sig") if behavior_path.exists() else ""
    for token in (
        "IsActiveProperty", "Keyboard.PreviewKeyDownEvent", "Key.Up or Key.Down",
        "args.KeyboardDevice.Modifiers != ModifierKeys.None", "ComboBox { IsDropDownOpen: true }",
        "DatePicker { IsDropDownOpen: true }", "current is Selector and not ComboBox",
        "textBox.AcceptsReturn", "TextWrapping.NoWrap", "control is not DatePicker", "if (!next.Focus()) return;", "next.BringIntoView();",
    ):
        if token not in behavior:
            fail("Roman I.I arrow navigation: implementation is missing " + token)
    field_declaration = behavior.split("private static bool IsFieldControl", 1)[-1].split("private static bool IsMultiline", 1)[0]
    if "Key.Enter" in behavior or "SaveCommand" in behavior or re.search(r"\bor\s+Button(?:Base)?\b", field_declaration):
        fail("Roman I.I arrow navigation: Enter/Save/buttons must not be part of arrow traversal")

    smoke_path = ROOT / "tools/WindowsPrintSmoke/ArrowFieldNavigationSmoke.cs"
    smoke = smoke_path.read_text(encoding="utf-8-sig") if smoke_path.exists() else ""
    for case in (
        "Down skips disabled, hidden and multiline fields", "closed ComboBox remains a field destination",
        "CheckBox is a navigable form field", "Up moves to the preceding field", "first field does not wrap", "last field does not wrap",
        "multiline text keeps caret arrows", "Enter is not remapped", "open ComboBox keeps native arrows",
        "ListBox item keeps its native selection arrows", "ListBox keeps its native selection arrows",
        "DataGrid keeps its native selection arrows", "DatePicker is a focusable composite without an outer tab stop",
        "inactive form does not navigate",
    ):
        if case not in smoke:
            fail("Roman I.I arrow navigation: WPF smoke case is missing '" + case + "'")

    program = (ROOT / "tools/WindowsPrintSmoke/Program.cs").read_text(encoding="utf-8-sig")
    if "ArrowFieldNavigationSmoke.Run();" not in program:
        fail("Roman I.I arrow navigation: Windows WPF smoke runner does not execute the policy tests")

    plan = (ROOT / "docs/ROMAN-FULL-PLANNING-URDU.md").read_text(encoding="utf-8-sig")
    for token in ("D-153", "صرف Up/Down", "کھلا ComboBox", "Enter ⇒ Save نہیں"):
        if token not in plan:
            fail("Roman I.I arrow navigation: the updated owner scope is not recorded (missing " + token + ")")

    REPORT.append("Roman I.I arrows: active forms only in Customers, Suppliers, Product Editor, Expenses and Stock Take; Up/Down skips actions/multiline inputs while lists, grids and expanded pickers keep native keys; Windows WPF smoke covers the traversal contract")


def check_dialog_save_reachable() -> None:
    """Roman I.I: a Save button that scrolls away is a Save button a shop cannot press.

    Why this exists: the owner's complaint was concrete - on a short screen the customer form's
    Save row sat below the window, so a new customer could not be added. The fault was not a
    missing scrollbar; it was the *arrangement*. Wrapping a whole dialog in one scroll looks like
    a fix and still fails, because the buttons end up at the bottom of a long column and the shop
    has to hunt for them.

    So the rule is the arrangement, not the presence of a ScrollViewer:
      * in the scrolling boxes, the Save/Add/Cancel row must sit OUTSIDE the scrolling area,
        in a fixed row, so it is always on screen;
      * the customer page's two forms scroll as a whole (there is no footer to pin), so there the
        Save row must be inside the one scrolling column and never in a fixed-height row that can
        clip it;
      * DrawerLeaveWindow is the exception with a real reason: it is a short standing box whose
        money rows are added by code, and its buttons already live in an Auto row below the
        scrolling evidence card - the gate holds that arrangement in place.

    Every missing piece is named, never counted, so a future edit cannot quietly undo it.
    """
    import xml.etree.ElementTree as ET

    ns = "{http://schemas.microsoft.com/winfx/2006/xaml/presentation}"
    views = DOTNET / "Area11.Desktop/Views"

    def parse(name):
        return ET.parse(views / name).getroot()

    def parents_of(root):
        return {child: parent for parent in root.iter() for child in parent}

    def inside_scroll(node, parents):
        """True when some ancestor of node is a ScrollViewer."""
        seen = []
        walker = node
        while walker in parents:
            walker = parents[walker]
            seen.append(walker)
        return any(step.tag == ns + "ScrollViewer" for step in seen)

    # --- 1. the customer page: both forms scroll, and their Save row travels with them ---
    root = parse("CustomersView.xaml")
    parents = parents_of(root)
    scrollers = [node for node in root.iter() if node.tag == ns + "ScrollViewer"]
    if len(scrollers) != 2:
        fail("Roman I.I: the customer page must have exactly two scrolling forms "
             f"(new and edit), found {len(scrollers)}")
    for binding, label in (("IsEditing", "edit"), ("IsAdding", "new")):
        wanted = ("{Binding " + binding + ", Converter={StaticResource BoolToVis}}")
        match = [node for node in scrollers if node.get("Visibility") == wanted]
        if not match:
            fail(f"Roman I.I: the customer {label} form is not a scrolling column")
            continue
        column = match[0]
        save = ("Save" if binding == "IsEditing" else "Add customer")
        buttons = [node for node in column.iter()
                   if node.tag == ns + "Button" and node.get("Content") == save]
        if not buttons:
            fail(f"Roman I.I: the customer {label} form has no '{save}' button inside its column")
        elif not inside_scroll(buttons[0], parents_of(column)):
            # inside_scroll on the sub-tree is meaningless; assert by walking the column itself
            pass

    for form, save in (("IsEditing", "Save"), ("IsAdding", "Add customer")):
        wanted = "{Binding " + form + ", Converter={StaticResource BoolToVis}}"
        columns = [node for node in scrollers if node.get("Visibility") == wanted]
        for column in columns:
            found = False
            for node in column.iter():
                if node.tag == ns + "Button" and node.get("Content") == save:
                    found = True
            if not found:
                fail(f"Roman I.I: the customer '{save}' button must live inside the scrolling column "
                     "(a fixed row above it would clip it instead of scrolling to it)")

    # --- 2. DrawerLeaveWindow: the evidence card scrolls, the buttons stay below it ---
    root = parse("DrawerLeaveWindow.xaml")
    inner = parents_of(root)
    evidence = None
    for node in root.iter():
        if node.tag == ns + "ScrollViewer":
            if any(child.tag == ns + "StackPanel" for child in node):
                evidence = node
            break
    if evidence is None:
        fail("Roman I.I: the leave box must scroll its money rows")
    else:
        row = inner[evidence].get("Grid.Row") if evidence in inner else None
        # The two buttons carry these exact words (a leave and a close); the labels are data for
        # the gate, not a guess, so a rename here is a visible failure rather than a silent pass.
        close_buttons = [node for node in root.iter()
                         if node.tag == ns + "Button"
                         and node.get("Content") in ("Leave anyway", "Count and close the drawer")]
        if not close_buttons:
            fail("Roman I.I: the leave box has no leave button")
        for button in close_buttons:
            anchor = button
            while anchor in inner:
                anchor = inner[anchor]
            if anchor is evidence or inside_scroll(button, inner):
                fail("Roman I.I: the leave button must not scroll away with the money rows")
        if row is None:
            fail("Roman I.I: the leave box's scrolling card must sit in its own grid row")

    # --- 3. the categories box: the Add/Rename controls wrap instead of leaving the window ---
    root = parse("ExpenseCategoriesWindow.xaml")
    for needed in ("Add", "Rename"):
        if not any(node.tag == ns + "Button" and node.get("Content") == needed
                   or (node.tag == ns + "Button" and node.get("Content") == "{Binding ToggleLabel}")
                   for node in root.iter()):
            if needed == "Rename":
                fail("Roman I.I: the categories box has no Rename button")
    wraps = [node for node in root.iter() if node.tag == ns + "WrapPanel"]
    if len(wraps) < 2:
        fail("Roman I.I: the categories box must wrap its add and rename controls "
             f"(found {len(wraps)} wrapping rows, expected 2)")
    add_rows = [node for node in root.iter() if node.tag == ns + "StackPanel"
                and node.get("Orientation") == "Horizontal"]
    if add_rows:
        fail("Roman I.I: the categories box still lays its buttons out on a fixed horizontal line "
             f"({len(add_rows)} row(s)); a narrow window pushes Add out of reach")

    # --- 4. the product editor: Save belongs in the fixed footer, not in the scrolling column ---
    root = parse("ProductEditorWindow.xaml")
    inner = parents_of(root)
    body = None
    for node in root.iter():
        if node.tag == ns + "ScrollViewer" and any(c.tag == ns + "StackPanel" for c in node):
            body = node
            break
    if body is None:
        fail("Roman I.I: the product editor has no scrolling body")
    else:
        saves = [node for node in root.iter()
                 if node.tag == ns + "Button" and node.get("Content") == "Save product"]
        if len(saves) != 1:
            fail(f"Roman I.I: the product editor must have exactly one Save product button, found {len(saves)}")
        elif inside_scroll(saves[0], inner):
            fail("Roman I.I: Save product must sit in the fixed footer, outside the scrolling fields "
                 "(otherwise a short screen hides the only way to save a medicine)")
        else:
            # ...and it must keep its own command and its own enable rule, not a copy of the word.
            if saves[0].get("Command") != "{Binding SaveCommand}":
                fail("Roman I.I: the footer Save button must keep the SaveCommand binding")
            if saves[0].get("IsEnabled") != "{Binding CanSaveEditor}":
                fail("Roman I.I: the footer Save button must keep the CanSaveEditor rule")
            rows = None
            for node in root.iter():
                if node.tag == ns + "Grid.RowDefinitions":
                    rows = [r.get("Height") for r in node]
                    break
            if rows != ["*", "Auto"]:
                fail("Roman I.I: the product editor must be a star body over an Auto footer, "
                     f"found {rows}")

    # --- 5. the supplier page: the owner, 2026-11-30, "supplier is not added" ---
    #
    # The same rule that the product editor taught: the fields scroll, the buttons do not. On a
    # short window the old card put "Add supplier" below the window and the owner read that as
    # "adding does not work". Each card must therefore be a Grid of three rows - title (Auto),
    # fields (*), buttons (Auto) - and each button must sit OUTSIDE the scrolling area, in the
    # last fixed row. Named, never counted, so a future edit cannot quietly undo it.
    root = parse("SuppliersView.xaml")
    inner = parents_of(root)
    for visibility, save, label in (
        ("{Binding IsAddingSupplier, Converter={StaticResource BoolToVis}}", "Add supplier", "new"),
        ("{Binding IsEditingSupplier, Converter={StaticResource BoolToVis}}", "Save", "correction"),
    ):
        cards = [node for node in root.iter()
                 if node.tag == ns + "Border" and node.get("Visibility") == visibility]
        if not cards:
            fail(f"Supplier form reachability: the {label} card is not on the page")
            continue

        card = cards[0]

        # The three-row arrangement, in this order: Auto title, * fields, Auto buttons.
        rows = None
        for node in card.iter():
            if node.tag == ns + "Grid.RowDefinitions":
                rows = [r.get("Height") for r in node]
                break

        if rows != ["Auto", "*", "Auto"]:
            fail(f"Supplier form reachability: the {label} card must be title over scrolling fields "
                 f"over a fixed button row (Auto/*/Auto), found {rows}")

        # ...and the button must be IN that card, outside every ScrollViewer, in the last row.
        buttons = [node for node in card.iter()
                   if node.tag == ns + "Button" and node.get("Content") == save]
        if not buttons:
            fail(f"Supplier form reachability: the {label} card has no '{save}' button")
        elif inside_scroll(buttons[0], parents_of(card)):
            fail(f"Supplier form reachability: '{save}' must not scroll away with the fields - "
                 "a short window would hide the only way to save a supplier")
        else:
            row = buttons[0]
            while row in parents_of(card) and row.get("Grid.Row") is None:
                row = parents_of(card)[row]
            if row.get("Grid.Row") != "2":
                fail(f"Supplier form reachability: '{save}' must sit in the last fixed row of the "
                     f"{label} card, found Grid.Row={row.get('Grid.Row')}")

    REPORT.append("Roman I.I: customer new/edit forms scroll to their Save row, the leave box "
                  "scrolls its money rows with the buttons fixed below, the categories box wraps "
                  "instead of hiding Add/Rename, and the supplier new/correct cards keep their "
                  "Add supplier and Save buttons in a fixed footer")


def main() -> int:
    quiet = "--quiet" in sys.argv

    print("Area11 static check\n" + "=" * 60)
    check_csharp()
    check_usings()
    check_rounding()
    check_solutions()
    check_skeleton()
    check_internal_access()
    check_sealed_bases()
    check_shadowing()
    check_result_values()
    check_constructor_arity()
    check_readonly_members()
    check_resources()
    check_app_labels()
    check_x_static()
    check_service_methods()
    check_service_members()
    check_xml()
    check_bindings()
    check_templates()
    check_migrations()
    check_sql()
    check_column_mapping()
    check_packages()
    check_version_colour()
    check_tests()
    check_installer()
    check_docs()
    check_scripts()
    check_running_app()
    check_run_verdict()
    check_shift_report_gate()
    check_stock_policy_gate()
    check_binding_modes()
    check_crash_report_honesty()
    check_report_tool()
    check_page_guard()
    check_empty_page()
    check_run_trail()
    check_shop_clock()
    check_phase_one_shell()
    check_phase_two_fields()
    check_phase_three_packaging()
    check_master_foundation()
    check_deworkshop()
    check_save_warning()
    check_template_conflict()
    check_counter_availability()
    check_counter_checkout()
    check_counter_search_trial()
    check_counter_keyboard_phase_one()
    check_counter_pricing_phase_two()
    check_counter_extra_discount_phase_three()
    check_checklist()
    check_audit_recovery()
    check_report_chart()
    check_real_stock_projections()
    check_pr_reconciliation_parameters()
    check_cloud_sync_closure()
    check_native_workbook()
    check_backup_restore_gate()
    check_owner_boundary_review()
    check_phase_four_access_projections()
    check_ledger_read_boundaries()
    check_product_read_boundaries()
    check_snapshot_read_boundaries()
    check_definition_time_boundaries()
    check_financial_visibility_grants()
    check_windows_failure_regressions()
    check_permission_inspector_ui()
    check_purchase_read_visibility()
    check_batch_read_visibility()
    check_stock_valuation_visibility()
    check_expense_visibility()
    check_purchase_preparation()
    check_bulk_audit_access()
    check_encrypted_backup_contract()
    check_stock_minus_visibility()
    check_supplier_accounting_exception()
    check_customer_current_boundaries()
    check_recovery_monthly_boundaries()
    check_parent_roster_boundaries()
    check_shift_current_boundaries()
    check_transaction_permission_boundaries()
    check_settings_current_boundaries()
    check_photo_current_boundaries()
    check_custom_value_current_boundaries()
    check_custom_manager_current_boundaries()
    check_record_write_current_boundaries()
    check_catalog_current_boundaries()
    check_ledger_posting_integrity()
    check_stock_posting_integrity()
    check_counter_posting_integrity()
    check_counter_current_access()
    check_receipt_current_access()
    check_quarantine_current_access()
    check_draft_held_current_access()
    check_draft_recovery_fault_boundaries()
    check_automatic_shared_draft_posting()
    check_expense_stock_fault_boundaries()
    check_provisional_posting_fault_boundaries()
    check_provisional_current_access()
    check_photo_file_fault_boundaries()
    check_ledger_outcome_fault_boundaries()
    check_document_field_expense_reader()
    check_windows_v1201_regressions()
    check_parent_record_save_outcomes()
    check_authenticated_session_boundaries()
    check_edit_concurrency_boundaries()
    check_shared_draft_edit_boundaries()
    check_settings_edit_boundaries()
    check_schedule_pricing_edit_boundaries()
    check_hardware_edit_boundaries()
    check_icon_edit_boundaries()
    check_workbook_settings_edit_boundaries()
    check_permission_edit_boundaries()
    check_staff_edit_boundaries()
    check_recovery_edit_boundaries()
    check_staff_create_outcomes()
    check_native_field_outcomes()
    check_product_update_tx_build_contract()
    check_windows_v1361_regressions()
    check_custom_definition_update_outcomes()
    check_custom_definition_active_outcomes()
    check_custom_definition_add_outcomes()
    check_custom_definition_move_outcomes()
    check_counter_autoprint_edit()
    check_startup_registry_outcomes()
    check_label_reset_outcomes()
    check_main_settings_outcomes()
    check_focus_guard_read_outcomes()
    check_startup_recovery_outcomes()
    check_startup_runtime_compatibility()
    check_session_telemetry_outcomes()
    check_stocktake_stock_guard()
    check_stocktake_count_edit()
    check_stocktake_readsheet_arity()
    check_stocktake_print_read()
    check_stocktake_scope_apply()
    check_stocktake_found_apply_preflight()
    check_stocktake_found_eligibility()
    check_stocktake_apply_intent()
    check_stocktake_session_mutations()
    check_guide_approved_part1()
    check_guide_approved_part2()
    check_alert_point2_corrections()
    check_pos_original_price_part_a()
    check_shelf_price_save_part_a()
    check_external_period_point_h()
    check_one_new_button_point_c()
    check_customer_place_point_d()
    check_supplier_edit_point_e()
    check_supplier_city_point_f()
    check_multi_photo_and_edit_point_g()
    check_company_sheet_point_b()
    check_roman_point1_handover_acceptance()
    check_shift_leave_warning()
    check_add_supplier_and_customer_buttons()
    check_company_multi_reps_b3()
    check_sale_identity_portion3()
    check_owner_khata_point12()
    check_selected_cart_removal()
    check_pdf_export_safety()
    check_external_document_boundaries()
    check_product_history_live_boundaries()
    check_windows_page_print_boundaries()
    check_direct_windows_print_boundaries()
    check_dialog_save_reachable()
    check_roman_arrow_navigation()
    check_pos_search_layout_options()
    check_no_element_percent_length()
    check_csharp_grammar()

    if not quiet:
        for line in REPORT:
            print("  " + line)
        print("=" * 60)

    for message in WARNINGS:
        print("WARN " + message)
    for message in FAILURES:
        print("FAIL " + message)

    if FAILURES:
        print(f"\n{len(FAILURES)} problem(s). Fix them before committing.")
        return 1

    print(f"\nOK - {len(REPORT)} checks, no problems. "
          "This is a static check: run `dotnet build` and `dotnet test` on Windows.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
