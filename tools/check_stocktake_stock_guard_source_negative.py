#!/usr/bin/env python3
"""D-120/A lexical mutations only; restore exact bytes. NOT runtime/trigger/provider/WPF proof."""
from pathlib import Path
import ast
import check_repo as checks
ROOT = Path(__file__).resolve().parents[1]


def run():
    service = ROOT / 'dotnet/Area11.Core/Services/StockTakeService.cs'
    migration = ROOT / 'dotnet/Area11.Core/Data/Migrations/038_stock_take_stock_guard.sql'
    source = (ROOT / 'tools/check_repo.py').read_text().split('def check_stocktake_stock_guard():', 1)[1].split('def check_session_telemetry_outcomes():', 1)[0]
    tree = ast.parse('def gate():' + source)
    originals = {p: p.read_bytes() for p in (service, migration)}; cases = []
    for node in ast.walk(tree):
        if isinstance(node, ast.Call) and isinstance(node.func, ast.Name) and node.func.id == 'need':
            path = migration if getattr(node.args[0], 'id', '') == 'migration' else service
            for element in node.args[1].elts:
                if isinstance(element, ast.Constant) and isinstance(element.value, str):
                    token = element.value; assert token in originals[path].decode(), token
                    cases.append((path, token))
    cases += [(service, 'CaptureStockGuard(connection, foundLineId, productId, null);',
               'CaptureStockGuard(connection, foundLineId, productId, null);\n                CaptureStockGuard(connection, foundLineId, productId, null);')]
    cases = list(dict.fromkeys(cases))
    try:
        checks.check_stocktake_stock_guard(); assert not checks.FAILURES, checks.FAILURES
        for case in cases:
            path, token = case[:2]; replacement = case[2] if len(case) == 3 else 'REMOVED_STOCKTAKE_A_CONTRACT'
            path.write_text(originals[path].decode().replace(token, replacement))
            checks.FAILURES.clear(); checks.REPORT.clear(); checks.check_stocktake_stock_guard()
            assert checks.FAILURES, 'Survived: ' + token
            path.write_bytes(originals[path]); print('REJECT', path.name, repr(token))
    finally:
        for path, raw in originals.items(): path.write_bytes(raw)
    assert all(path.read_bytes() == raw for path, raw in originals.items())
    print(f'PASS {len(cases)} D-120/A lexical mutations rejected; exact bytes restored. NOT runtime proof.')


if __name__ == '__main__': run()
