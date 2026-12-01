#!/usr/bin/env python3
"""
Inspect any OrderSphere SQLite database file (live DB or online backup snapshot)
without requiring the sqlite3 CLI to be installed.

Usage:
    ./scripts/inspect_db.py src/OrderSphere.Api/ordersphere.db
    ./scripts/inspect_db.py backups/ordersphere_backup_YYYYMMDD_HHMMSS.db
"""
import os
import sqlite3
import sys


def main() -> None:
    db_path = sys.argv[1] if len(sys.argv) > 1 else "src/OrderSphere.Api/ordersphere.db"

    if not os.path.exists(db_path):
        print(f"Database file not found: {db_path}")
        sys.exit(1)

    size_kb = os.path.getsize(db_path) / 1024
    print(f"📦 SQLite Database: {db_path} ({size_kb:.1f} KB)")

    conn = sqlite3.connect(f"file:{db_path}?mode=ro", uri=True)
    cur = conn.cursor()

    tables = [r[0] for r in cur.execute("SELECT name FROM sqlite_master WHERE type='table' ORDER BY name;")]
    print(f"📋 Tables: {', '.join(tables)}")

    if "Orders" in tables:
        rows = cur.execute(
            "SELECT Id, CustomerId, Status, Currency, CreatedAtUtc, CancellationReason "
            "FROM Orders ORDER BY CreatedAtUtc DESC LIMIT 10;"
        ).fetchall()
        print(f"\n🧾 Latest Orders ({len(rows)} shown):")
        print("-" * 110)
        print(f"{'OrderId':<38} {'Status':<11} {'Cur':<4} {'CreatedAtUtc':<28} {'Reason'}")
        print("-" * 110)
        for order_id, _cust_id, status, currency, created, reason in rows:
            print(f"{str(order_id):<38} {str(status):<11} {str(currency):<4} {str(created):<28} {reason or '-'}")

    conn.close()


if __name__ == "__main__":
    main()
