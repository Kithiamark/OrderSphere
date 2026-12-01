#!/usr/bin/env python3
"""
Mini terminal 'Kibana' for OrderSphere structured JSON logs.
Reads JSON lines saved by:
    Backup__Directory=./backups dotnet run --project src/OrderSphere.Api | tee /tmp/ordersphere.log

Usage:
    ./scripts/query_logs.py --sql               # Show only SQL queries executed by EF Core
    ./scripts/query_logs.py --cid <id>          # Trace a single request by CorrelationId
    ./scripts/query_logs.py --warnings          # Show Warnings & Errors (validation, conflicts)
    ./scripts/query_logs.py --timing            # Show CQRS request timings (ElapsedMs)
    ./scripts/query_logs.py --all               # Pretty-print all structured JSON logs
"""
import argparse
import json
import sys


def extract_correlation_id(entry: dict) -> str:
    for scope in entry.get("Scopes", []):
        if isinstance(scope, dict) and "CorrelationId" in scope:
            return str(scope["CorrelationId"])
    return "-"


def main() -> None:
    parser = argparse.ArgumentParser(description="Query OrderSphere JSON logs (Kibana-style)")
    parser.add_argument("--file", default="/tmp/ordersphere.log", help="Path to JSON log file")
    parser.add_argument("--sql", action="store_true", help="Filter to EF Core SQL commands")
    parser.add_argument("--cid", help="Filter to a specific CorrelationId")
    parser.add_argument("--warnings", action="store_true", help="Filter to Warning/Error/Critical logs")
    parser.add_argument("--timing", action="store_true", help="Filter to LoggingBehavior timing logs")
    parser.add_argument("--all", action="store_true", help="Show all structured log lines")
    args = parser.parse_args()

    try:
        with open(args.file, "r", encoding="utf-8") as fh:
            lines = fh.readlines()
    except FileNotFoundError:
        print(f"Log file not found: {args.file}")
        print("Start the API first with:")
        print("  Backup__Directory=./backups dotnet run --project src/OrderSphere.Api | tee /tmp/ordersphere.log")
        sys.exit(1)

    matched = 0
    for raw in lines:
        raw = raw.strip()
        if not raw.startswith("{"):
            continue
        try:
            entry = json.loads(raw)
        except json.JSONDecodeError:
            continue

        category = entry.get("Category", "")
        level = entry.get("LogLevel", "")
        cid = extract_correlation_id(entry)
        state = entry.get("State", {}) if isinstance(entry.get("State"), dict) else {}

        if args.sql and "EntityFrameworkCore.Database.Command" not in category:
            continue
        if args.cid and cid != args.cid:
            continue
        if args.warnings and level not in ("Warning", "Error", "Critical"):
            continue
        if args.timing and "LoggingBehavior" not in category:
            continue

        matched += 1
        ts = entry.get("Timestamp", "")
        msg = entry.get("Message", "")
        elapsed = state.get("ElapsedMs")
        extra = f" | ElapsedMs={elapsed}ms" if elapsed is not None else ""
        print(f"[{ts}] [{level}] [CID:{cid}] [{category}]{extra}")
        print(f"  {msg}\n")

    if matched == 0:
        print("No matching JSON log entries found.")


if __name__ == "__main__":
    main()
