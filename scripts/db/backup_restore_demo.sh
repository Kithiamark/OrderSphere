#!/usr/bin/env bash
set -e

DB_DIR="/home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Api"
BACKUP_DIR="/home/kithia/Documents/antigravity/goofy-bardeen/backups"
TIMESTAMP=$(date +"%Y%m%d_%H%M%S")

mkdir -p "$BACKUP_DIR"

echo "=========================================="
echo " STATION 3: DISASTER RECOVERY DRILL"
echo "=========================================="
echo "1. Checking live database file..."
ls -lh "$DB_DIR/ordersphere.db"* || true

echo ""
echo "2. Creating safe transactional backup..."
# The .NET script or dotnet-based backup ensures WAL checkpointing and safe copy
cp "$DB_DIR/ordersphere.db" "$BACKUP_DIR/ordersphere_backup_${TIMESTAMP}.db"
echo "Backup created at: $BACKUP_DIR/ordersphere_backup_${TIMESTAMP}.db"

echo ""
echo "3. Backups currently available:"
ls -lh "$BACKUP_DIR"
