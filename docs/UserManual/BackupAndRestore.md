# Back up and restore the catalog

[Back to the manual](README.md)

## What a database backup contains

A database backup is the complete restorable catalog. It includes:

- kits and kit reference values;
- tools, maintenance history, and Workshop categories;
- consumables, stock values, categories, and lifecycle dates;
- tool-consumable relationships;
- processed consumable main photos and thumbnails.

It does not include `desktop-settings.json`, which stores only the selected theme and local currency. CSV and Excel exports are not substitutes for a database backup because they cannot be restored and do not contain photo data.

## Check the active and backup locations

1. Open **Backup** under **UTILITIES**.
2. Read **Current database location**.
3. Read **Backup folder location** and its explanation.

<!-- SCREENSHOT: SS-023 | Backup showing Current database location, resolved Backup folder location and description, backup button, available backup grid, selected path, and Restore selected backup -->

When a usable OneDrive folder is available, the preferred destination is normally:

```text
%OneDrive%\ModelKitManager\Backups
```

Otherwise, the normal fallback is:

```text
%LOCALAPPDATA%\ModelKitManager\Backups
```

The page shows the effective path. Follow that displayed path if it differs from these defaults. The backup button says **Back up to OneDrive** when the resolved destination is on OneDrive; otherwise it says **Back up database**.

Select **Backup file name**, **Modified**, **Created**, or **Size** in the backup grid when you need to sort the available files.

## Create a backup

1. Open **Backup**.
2. Confirm that the displayed database and destination are the ones you expect.
3. Select **Back up to OneDrive** or **Back up database**.
4. Wait for **Last backup result** to report the created path.
5. Check that the new file appears under **Available backup files**. Select **Refresh backups** if needed.

A normal backup name begins with `model-kits-backup-` and contains a timestamp. If that name already exists, the application adds a suffix instead of overwriting it.

Keep more than one recent backup. A synchronized OneDrive folder can provide another copy, but synchronization behavior is controlled by OneDrive, not by Model Kit Manager.

## Restore a backup

> **Warning:** restore replaces the entire active catalog. It does not merge records or restore only selected items.

1. Open **Backup**.
2. Select **Refresh backups**.
3. Select the `.db` file to restore, or select **Restore from file…** to browse outside the backup folder.
4. Verify the full path under **Selected backup file**.
5. Select **Restore selected backup**.
6. Read the replacement warning, selected path, safety-backup promise, and restart note.
7. Select **Restore selected backup** in the confirmation dialog.
8. Wait for **Last restore result**.
9. After a successful restore, select **Close application** and reopen Model Kit Manager. Normal work stays blocked until restart, and unsaved editor changes are discarded.

<!-- SCREENSHOT: SS-024 | Restore selected backup confirmation showing the selected path, active-database replacement warning, safety-backup promise, restart note, Cancel, and Restore selected backup -->

During restore, the application pauses normal work and waits for existing database operations to finish. It validates and upgrades a staged copy of the selected file, leaving the source intact. Before replacement, it creates a safety snapshot of the current database. Its name begins `model-kits-before-restore-`. The result and **Safety backup location** report its full, selectable path. Keep this backup if you need to undo the restore.

You can select **Cancel restore** before replacement. Cancellation and failures before replacement leave the current catalog unchanged and retain any completed safety backup. If a replacement failure has an uncertain outcome, the app blocks database work and asks you to close it before recovery. Read the result and preserve the displayed safety backup before restarting or retrying. Cancellation arriving after completed replacement still reports success and requires restart.

## Which files can be restored

The list shows top-level `.db` files in the displayed backup folder. **Restore from file…** opens a picker for a backup in any local folder and uses the same replacement confirmation.

If a valid backup is somewhere else:

1. Close any application that is using the file.
2. Select **Restore from file…** on **Backup**.
3. Choose the `.db` file and verify its full path in the confirmation dialog.
4. Confirm restore when the path is correct.

The restore source must:

- exist and have a `.db` extension;
- be different from the currently active database file;
- be an intact SQLite database;
- contain a compatible Model Kit Manager catalog.

Compatible older catalogs can be accepted, including catalogs created before Workshop or consumable photos were added. Their upgrade is tested and applied on the staged copy before replacing the active catalog. Catalogs from unsupported newer schemas, incomplete schemas, and catalogs with invalid relationships are rejected.

## Protect theme and currency preferences

Database restore does not replace the current theme and local-currency choices. If you need to preserve those preferences separately, copy this file with File Explorer:

```text
%LOCALAPPDATA%\ModelKitManager\desktop-settings.json
```

Do not edit the file as part of normal recovery. You can always choose the theme and currency again on **Settings**.

## Restore safety checklist

Before selecting the final restore button, confirm all of the following:

- The active database path is the catalog you intend to replace.
- The selected backup path and date are correct.
- No other Model Kit Manager window or database tool is using the active catalog.
- There is enough writable disk space for the safety backup and replacement.
- You are prepared to restart the application after success.

For locked, missing, or rejected backups, see [Troubleshooting](Troubleshooting.md).
