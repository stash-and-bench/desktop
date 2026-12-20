# Stash & Bench user manual

**Scale-model collection and workshop organizer**

Stash & Bench is a Windows desktop application for organizing a scale-model kit collection and a workshop inventory. It keeps its catalog on this device. There is no account, cloud database, or automatic synchronization.

Use this manual to add and find kits, track tools and consumables, plan maintenance, protect photos, exchange data, and back up the complete catalog.

Updated for the current application on **24 October 2026**. Screenshots use an isolated sample catalog; your records, paths, regional number/date formatting, and selected theme may differ. Long forms and details panes scroll, so each image shows the relevant part of the workflow.

Editor examples show saved records. Creating a record uses the same fields, with **Create Kit**, **Add tool**, **Add consumable**, or **Add record** in place of the save-changes action.

> **Protect your catalog.** Create database backups regularly. CSV and Excel exports are useful snapshots, but they are not complete backups and do not contain consumable photo files.

## Contents

1. [Get started and find your way around](GettingStarted.md)
2. [Build and manage the kit collection](ManagingKits.md)
3. [Use Summary and manage kit reference data](SummaryAndLookups.md)
4. [Catalog tools and record maintenance](ToolsAndMaintenance.md)
5. [Track consumables, stock, and expiration](Consumables.md)
6. [Manage consumable photos and tool relationships](PhotosAndRelationships.md)
7. [Import and export data](ImportAndExport.md)
8. [Back up and restore the catalog](BackupAndRestore.md)
9. [Change appearance and local currency](Settings.md)
10. [Troubleshooting and data-safety reference](Troubleshooting.md)

## What the application manages

- Scale-model kits, including reference values, status, purchase information, saved converted costs, external links, and formatted memos.
- Workshop tools, including categories, condition, purchase information, warranty dates, maintenance tracking, and notes.
- Consumables, including three stock-tracking modes, low-stock and expiration status, one primary photo, and notes.
- Informational links between tools and consumables.
- Scalemates kit imports, CSV and Excel exports, database backups, and database restore.

## Where your data is kept

If you are upgrading from a build that used the `ModelKitManager` folder,
follow the [manual migration steps](BackupAndRestore.md#move-data-from-the-old-storage-folder).

The active catalog is normally stored at:

```text
%LOCALAPPDATA%\StashAndBench\stash-and-bench.db
```

This database contains kits, Workshop records, categories, relationships, and processed consumable photos. The database path is shown at the bottom of the main window and on **Backup**.

Theme and local-currency choices are stored separately at:

```text
%LOCALAPPDATA%\StashAndBench\desktop-settings.json
```

Database backups do not include that settings file. See [Back up and restore the catalog](BackupAndRestore.md) for the complete protection and restore procedure.

## Important boundaries

- When you recalculate a cost, Stash & Bench reuses valid [ExchangeRate-API](https://www.exchangerate-api.com) rates saved less than six hours ago, even after a restart. If the cache is missing, invalid, or expired, recalculation needs an internet connection. A failed request leaves your existing converted amounts unchanged. See [Exchange rates](Settings.md#exchange-rates).
- Kit deletion means moving a kit to **Trashed**; it can be recovered.
- Tool and consumable deletion is permanent after confirmation.
- Quick stock changes replace the current value and do not create stock history.
- Tool-consumable relationships are informational and never reserve or automatically change stock.
- [Storage Locations](SummaryAndLookups.md#manage-storage-locations) is shared by tools and consumables; deleting a location clears assignments and keeps inventory records.
- The application cannot import its own CSV or Excel exports.

