#!/usr/bin/env python3
"""Executes actual new read SQL on all39 migrations in Python-owned in-memory fixtures.
The projection/reference below is Python, NOT C#/Dapper/auth/WPF execution evidence.
"""
from pathlib import Path
import re
import sqlite3

ROOT = Path(__file__).resolve().parents[1]


def main():
    source = (ROOT / 'dotnet/Area11.Core/Services/ExternalDocumentService.cs').read_text(encoding='utf-8')
    sqls = re.findall(r'@"(.*?)"', source, re.S)
    assert len(sqls) == 9, len(sqls)
    connection = sqlite3.connect(':memory:'); connection.row_factory = sqlite3.Row
    connection.execute('PRAGMA foreign_keys=ON')
    migrations = sorted((ROOT / 'dotnet/Area11.Core/Data/Migrations').glob('*.sql'))
    assert len(migrations) == 39
    for path in migrations: connection.executescript(path.read_text(encoding='utf-8'))
    connection.executescript("""
INSERT INTO users(id,name,role) VALUES(1,'Synthetic owner','owner');
INSERT INTO customers(id,name,opening_balance_paisa,balance_paisa) VALUES(1,'Account',1000,7000),(2,'Other account',0,0);
INSERT INTO suppliers(id,name,opening_balance_paisa,balance_paisa) VALUES(1,'Supplier',2000,2000);
INSERT INTO products(id,name) VALUES(1,'selected goods'),(2,'outside-only-name');
INSERT INTO sales(id,code,date,customer_id,total_paisa,due_paisa,status) VALUES
 (1,'BEFORE','2026-11-09 23:59:59',1,2000,2000,'credit'),
 (2,'FIRST','2026-11-10 00:00:00',1,3000,3000,'credit'),
 (3,'LAST','2026-11-12 23:59:59',1,4000,4000,'credit'),
 (4,'AFTER','2026-11-13 00:00:00',1,5000,5000,'credit'),
 (5,'FUTURE','2026-11-16 00:00:00',1,9000,9000,'credit'),
 (6,'OTHER','2026-11-11 12:00:00',2,999999,999999,'credit'),
 (7,'VOID','2026-11-11 12:00:00',1,888888,888888,'void');
INSERT INTO sale_items(id,sale_id,product_id,name_snapshot,qty_entered,qty_base,unit_price_paisa,line_total_paisa,cost_paisa_at_sale)
VALUES (1,2,1,'selected goods',1,1,3000,3000,1234),(2,1,2,'outside-only-name',1,1,2000,2000,1234);
INSERT INTO payments(id,date,method,amount_paisa,customer_id) VALUES(1,'2026-11-11 12:00:00','cash',1000,1),(2,'2026-11-14 12:00:00','cash',2000,1);
INSERT INTO sale_returns(id,date,sale_id,sale_item_id,product_id,qty_base,qty_entered,unit_sold,refund_paisa,credit_reduced_paisa,code)
VALUES(1,'2026-11-12 12:00:00',2,1,1,0.5,0.5,'base',1500,1500,'RET-1');
INSERT INTO purchases(id,code,date,supplier_id,total_paisa,paid_paisa,due_paisa)
VALUES(1,'PUR-1','2026-11-11 12:00:00',1,3000,1000,2000);
INSERT INTO purchase_items(id,purchase_id,product_id,qty_base,qty_entered,cost_paisa,line_total_paisa)
VALUES(1,1,1,1,1,3000,3000);
INSERT INTO supplier_returns(id,code,date,supplier_id,total_paisa,settled)
VALUES(1,'SR-1','2026-11-12 12:00:00',1,500,0);
INSERT INTO supplier_return_items(id,return_id,product_id,qty_base,cost_paisa,line_total_paisa)
VALUES(1,1,1,0.1,3000,500);
""")
    params = dict(id=1, **{'from': '2026-11-10', 'until': '2026-11-13', 'prices': 1})
    before = tuple(connection.iterdump())
    for sql in sqls:
        rows = connection.execute(sql, params).fetchall()
        for row in rows:
            assert not any('profit' in key.lower() or 'lifetime' in key.lower() for key in row.keys())
    customer_sql = next(sql for sql in sqls if "FROM sales WHERE customer_id=@id" in sql)
    events = [dict(row) for row in connection.execute(customer_sql, params)]
    def priority(row):
        return 0 if row['kind'] == 'bill' else 1 if row['source'] == 'sale_pay' else 2 if row['kind'] == 'payment' else 3
    running = previous = 1000; selected = later = 0; shown = []
    for row in sorted(events, key=lambda r: (r['date'], priority(r), r['id'])):
        day = row['date'][:10]
        if day > '2026-11-15': continue
        old = running; running += row['debitPaisa'] - row['creditPaisa']
        if row['kind'] == 'return' and row['creditPaisa'] > 0 and running < 0: running = 0
        change = running - old
        if day < params['from']: previous = running
        elif day >= params['until']: later += change
        else: selected += change; shown.append(row)
    assert previous == 3000 and selected == 4500 and later == 3000
    assert [row['code'] for row in shown] == ['FIRST', 'PAY-0001', 'RET-1', 'LAST']
    assert sum(row['amountPaisa'] for row in shown if row['kind'] == 'bill') == 7000
    assert sum(row['amountPaisa'] for row in shown if row['kind'] == 'return') == 1500
    assert sum(row['amountPaisa'] for row in shown if row['kind'] == 'payment') == 1000
    history_sql = next(sql for sql in sqls if "'bought' AS kind" in sql)
    visible = [dict(row) for row in connection.execute(history_sql, params)]
    assert {row['code'] for row in visible} == {'FIRST', 'PUR-1'}
    masked = [dict(row) for row in connection.execute(history_sql, {**params, 'prices': 0})]
    bought = next(row for row in masked if row['kind'] == 'bought')
    assert bought['ratePaisa'] is None and bought['amountPaisa'] is None
    assert tuple(connection.iterdump()) == before, 'read-only SQL changed database'
    connection.close()
    print(f'PASS {len(sqls)} actual external read queries /39 migrations; boundary, selected totals and cost mask reference; read-only DB unchanged. NOT C#/auth/WPF proof.')


if __name__ == '__main__':
    main()
