"""Add audit hash columns to an existing SensitiveFlow SQLite database."""

import argparse
import sqlite3
from contextlib import closing
from pathlib import Path


def upgrade(database: Path) -> None:
    uri = database.resolve().as_uri() + "?mode=rw"
    with closing(sqlite3.connect(uri, uri=True)) as connection, connection:
        connection.execute("BEGIN IMMEDIATE")
        columns = {
            column[1]
            for column in connection.execute('PRAGMA table_info("SensitiveFlow_AuditRecords")')
        }
        if not columns:
            raise sqlite3.OperationalError("SensitiveFlow_AuditRecords does not exist. Apply 01-audit.sql first.")
        if "PreviousRecordHash" not in columns:
            connection.execute('ALTER TABLE "SensitiveFlow_AuditRecords" ADD COLUMN "PreviousRecordHash" TEXT NULL')
        if "CurrentRecordHash" not in columns:
            connection.execute('ALTER TABLE "SensitiveFlow_AuditRecords" ADD COLUMN "CurrentRecordHash" TEXT NULL')


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("database", type=Path, help="Path to the existing audit database")
    args = parser.parse_args()
    try:
        upgrade(args.database)
    except sqlite3.Error as error:
        parser.exit(1, f"{error}\n")


if __name__ == "__main__":
    main()
