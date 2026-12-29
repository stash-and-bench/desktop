# Stash & Bench

**Scale-model collection and workshop organizer**

<img src="src/StashAndBench.Desktop/Assets/app-icon.png" width="96" alt="Stash &amp; Bench icon showing a magnifying glass over a teal case with a Spitfire model kit" />

Stash & Bench is a local-first Windows desktop app for cataloging scale-model
collections and organizing the workshop. It tracks kit build statuses and
formatted memos, tools, materials, maintenance, and shared storage locations.
It is built with Avalonia, .NET 11, EF Core, and SQLite.

The app focuses on practical collection management: tracking kits, normalizing
lookup values, importing existing Scalemates stash data, exporting the catalog,
and keeping local database backups.

The app also includes one Workshop inventory for tools and materials, category
management, maintenance history, stock and expiration states, and a 30-day
Maintenance Due view. Tools and materials can also be linked as required,
replacement-part, recommended, or compatible.

[Report a bug](https://github.com/stash-and-bench/desktop/issues/new?template=bug_report.yml) ·
[Request a feature](https://github.com/stash-and-bench/desktop/issues/new?template=feature_request.yml)

## Features

- Manage model kits with manufacturer, kit number, scale, type, status, seller,
  purchase date, original cost, converted costs, external link, and notes.
- Browse and filter the full kit list.
- Add and edit kits from the desktop UI.
- Browse, search, filter, sort, add, edit, and delete Workshop tools.
- View tool purchase and warranty details, manage tool categories, and add,
  edit, view, or delete maintenance records.
- Review tracked tools that are overdue, due today, or due for maintenance
  within 30 days, with status, category, and maintenance-type filters.
- Browse, search, filter, sort, add, edit, and delete Workshop materials using
  exact-quantity, approximate-level, or not-tracked stock modes.
- Add, preview, replace, remove, and view one normalized primary photo for each
  material, including efficient list thumbnails.
- Review low/out-of-stock items, track expiration dates, use quick stock
  actions, and manage material categories without creating stock history or
  shopping lists.
- Manage links between tools and materials from either details pane, review a
  tool's stock summary for required materials, and navigate directly between
  related tools and materials.
- View collection totals plus actionable Workshop counts for active/broken
  tools, maintenance due, stock attention, and expiration attention.
- Manage lookup values for manufacturers, scales, kit types, and sellers.
- [Merge equivalent scales](docs/UserManual/SummaryAndLookups.md#merge-scales)
  such as `1/24` and `1:24` while keeping your preferred spelling.
- Import Scalemates "My stash" CSV exports.
- Export model kits to CSV or the complete catalog and Workshop data to a
  multi-sheet Excel workbook.
- Back up and restore the local SQLite database.
- Apply EF Core migrations automatically at startup.

## Technology

- .NET 11
- Avalonia 12.2 desktop UI
- CommunityToolkit.Mvvm for view models and commands
- EF Core 11 with SQLite persistence
- CsvHelper for CSV import/export
- ClosedXML for Excel export
- SkiaSharp for cross-platform decoding of material photos, orientation,
  resizing, and encoding
- Central package management via `Directory.Packages.props`

## Project Layout

| Path | Purpose |
| --- | --- |
| `StashAndBench.slnx` | Solution entry point. |
| `src/StashAndBench.Domain` | Domain entities, value objects, and enums. |
| `src/StashAndBench.Application` | Application services for kits, Workshop data, lookups, import, export, backup, and currency conversion. |
| `src/StashAndBench.Infrastructure` | EF Core SQLite persistence and migrations for kits and Workshop data, plus database backup/restore implementations. |
| `src/StashAndBench.Desktop` | Avalonia desktop app, views, view models, configuration, and desktop services. |
| `docs/ef-core-migrations.md` | Migration creation and manual update commands. |
| `docs/windows-publishing.md` | Windows publish commands and publish output details. |

## Requirements

- Windows x64 with a processor that meets the [.NET 11 hardware requirements](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-11/runtime#x86x64-requirements).
- .NET 11 SDK to build from source.
- `dotnet-ef` 11.x to create or apply migrations manually.

## Quick Start

For application workflows and illustrated instructions, see the [user manual](docs/UserManual/README.md).

Restore and build the solution:

```powershell
dotnet restore StashAndBench.slnx
dotnet build StashAndBench.slnx
```

Run the desktop app:

```powershell
dotnet run --project src/StashAndBench.Desktop/StashAndBench.Desktop.csproj
```

On first startup, the app creates the SQLite database, applies pending
migrations, and seeds missing lookup rows.

## Local Data

If you are upgrading from a build that stored data under `ModelKitManager`,
follow the [manual migration steps](docs/UserManual/BackupAndRestore.md#move-data-from-the-old-storage-folder)
to bring over your catalog and preferences.

The desktop app stores its SQLite database at:

```text
%LOCALAPPDATA%\StashAndBench\stash-and-bench.db
```

Backups go to `%OneDrive%\StashAndBench\Backups` when OneDrive is available.
The default local fallback is:

```text
%LOCALAPPDATA%\StashAndBench\Backups
```

The Backup page can create database backups and restore from existing backup
files. A backup is a complete SQLite database and includes model kits, tools,
maintenance history, materials, material photos and thumbnails,
relationships, categories, and storage locations. Restore validates the
selected database and creates a safety backup before replacing the active
file. Pending migrations are applied at the next startup, so valid databases
created before the Workshop module or photo support remain
supported. Photo data can make database and backup files materially larger.
Replacing or deleting a large photo does not necessarily shrink the physical
SQLite file until it is compacted; the app deliberately does not run `VACUUM`
after each photo change.

## Diagnostics and startup recovery

Local logs are written to `%LOCALAPPDATA%\StashAndBench\Logs` as
`stash-and-bench.log` and four rotating archives. Each file is limited to
1 MiB. If that folder is unavailable, logging tries
`%TEMP%\StashAndBench\Logs`. Error dialogs and startup recovery show the
actual log location, or explain when logs could not be written.

Logs retain operation templates, exception types, stack traces, and error codes.
They omit memo and photo content, CSV rows, SQL text, and exception messages or
argument values that might contain personal data.

Invalid configuration, database access problems, and migration failures open a
recovery window with selectable paths, an **Open log folder** action, and
**Close application**. Check the indicated configuration file, folder access,
available disk space, and other running copies of the app before restarting.
Keep the database and its sidecar files when investigating an upgrade failure;
an upgrade may have partly completed. The app never deletes or recreates a
failing database automatically. Use a known backup for recovery if needed.

## Workshop

Workshop keeps durable equipment and replaceable supplies distinct:

- **Tools** are reusable equipment such as airbrushes, cutters, compressors,
  and drills. Tools have status, condition, quantity, warranty information,
  optional maintenance tracking, and maintenance history.
- **Materials** are supplies that are depleted or replaced, such as blades,
  filters, adhesives, and sanding media. Materials have stock and expiration
  information but no stock-adjustment history.

Workshop has **Inventory**, **Maintenance Due** and **Lookups**. Inventory
starts in **All**. Search both item types, switch to **Tools** or **Materials**,
or open a stock or expiration preset. Summary opens the same focused views.

Use **+ Add** to choose a type. The form shows essentials and tracking first.
**Save** opens the saved item without clearing filters. **Save and add another**
starts a clean entry of the same type with the active category and storage
location. Link an existing material or tool directly from item details.

Maintenance status uses only the newest maintenance record by maintenance date,
then greatest record ID for a same-day tie. Tracking disabled is **Not
tracked**; tracking enabled without an active next date is **No schedule**.
Dates before today are **Overdue**, today is **Due today**, and later dates are
**Upcoming**. Maintenance Due includes overdue, due-today, and next-30-day
records.

Materials have three stock tracking modes.

- **Exact quantity**: zero is Out of stock; a positive quantity below the
  minimum is Low stock; the minimum or above is In stock. Missing or invalid
  quantities are Unknown.
- **Approximate level**: Empty is Out of stock, Low is Low stock, and Half,
  High, or Full is In stock.
- **Not tracked**: stock status is always Not tracked.

An expiration date before today is Expired. Today through 30 days ahead,
inclusive, is Expiring soon; later dates are Valid. A missing date is shown as
No expiration date.

Each material can have one primary photo. JPEG, PNG, and WebP source files
are identified by decoded content rather than extension. Animated and
unsupported images are rejected. The app applies metadata orientation,
preserves aspect ratio, does not upscale, strips source metadata through
re-encoding, and stores only a normalized main image plus a separate thumbnail
in the `ConsumablePhotos` SQLite table. Opaque images are normally encoded as
JPEG at a quality/size-balanced setting; transparent PNG input stays PNG when
it fits and otherwise falls back to WebP with transparency.

The default photo limits are a 20 MB source file, 40 megapixels, a 1920-pixel
longest stored edge, a 5 MB stored image, a 256-pixel thumbnail edge, and a
256 KB thumbnail. List rows query only whether a photo exists; thumbnail BLOBs
are loaded asynchronously for visible rows and kept in a small bounded cache.
The full image is loaded only for the editor, details pane, or enlarged
in-application preview.

Tools and materials can be linked as **Required**, **Replacement part**,
**Recommended**, or **Compatible**. The same pair may have multiple types, but
an exact tool/material/type duplicate is rejected. Removing a link preserves
both records. Deleting either endpoint warns about affected links and removes
only those relationship rows plus data owned by the deleted endpoint.

## Configuration

Desktop configuration lives in:

```text
src/StashAndBench.Desktop/appsettings.json
```

The file is copied to the app output folder during builds. Current settings
include:

- `Backup:FallbackBackupFolder` to override the local backup fallback.
- `Currency:BaseCurrencies` for tracked base currencies.
- `Currency:LocalCurrency` for the local converted cost column.
- `Currency:DefaultOriginalCurrency` for new kit entries.
- `Currency:ExchangeRateApiBaseUrl` for the exchange-rate API base URL
  (default `https://open.er-api.com/v6/`).
- `ConsumablePhotos:MaximumSourceFileSizeBytes`,
  `MaximumSourcePixelCount`, `MaximumStoredImageDimension`,
  `MaximumStoredImageSizeBytes`, `ThumbnailMaximumDimension`, and
  `MaximumThumbnailSizeBytes` for validated photo-processing limits.

Explicit currency recalculation uses the free, keyless
[ExchangeRate-API](https://www.exchangerate-api.com/docs/free). Rates are saved
in `desktop-settings.json` and reused for six hours, including after restart.
The source publishes daily rates. A missing or expired cache requires internet
access; failed refreshes retain the record's converted amounts. Settings shows
cached rates and their fetch/expiry times.

## Importing Scalemates Data

Use the Import page to select a Scalemates "My stash" CSV export. The importer
expects the Scalemates export shape with columns such as scale, title, brand,
number, topic, type, price, purchase information, storage location, and link.

The import flow reports total rows, imported rows, skipped existing rows, and
row-level validation errors. Lookup values are created as needed during import.

## Exporting Data

Use the Export page to write model kits to CSV or create one Excel workbook.
CSV retains the existing model-kit-only schema. Excel contains separate
`Model Kits`, `Tools`, `Tool Maintenance`, `Consumables`,
`Tool Consumable Relationships`, `Tool Categories`,
`Consumable Categories`, and `Storage Locations` sheets. Workshop sheets
include stable IDs where they are needed to understand tool, maintenance, and
consumable relationships. Consumable rows include their calculated stock and
expiration statuses plus `Has Photo`, content type, dimensions, and stored
main-image size. Normal export does not contain BLOBs, Base64 image data, or
separate photo files.

Workshop import is not implemented.

## Current Workshop Limitations

The following Workshop features remain outside the current release.

- Shopping lists
- Stock-adjustment history
- Automatic ordering
- Notifications
- Multiple consumable photos and photo galleries
- Tool photos
- Maintenance photos and attachments
- Original unprocessed photo retention, photo-file export, cropping, and
  camera capture
- Material usage prediction
- Model-kit build integration
- Specialized paint inventory
- Material import

The catalog works offline; currency recalculation needs internet access when
its six-hour rate cache is missing or expired. The app does not run background
maintenance or stock jobs and does not automatically change stock from relationships.

## Database Migrations

Migrations live under:

```text
src/StashAndBench.Infrastructure/Persistence/Migrations
```

See [docs/ef-core-migrations.md](docs/ef-core-migrations.md) for the exact
`dotnet ef` commands used by this repository.

The app also applies pending migrations automatically during startup.

## Publishing

See [docs/windows-publishing.md](docs/windows-publishing.md) for Release build
and Windows publish commands.

The desktop project is configured for a Windows x64 single-file, self-contained
publish by default.

## Development Notes

- Keep domain model changes in `StashAndBench.Domain`.
- Put workflow and validation logic in `StashAndBench.Application`.
- Keep storage details in `StashAndBench.Infrastructure`.
- Keep Avalonia views, view models, dialogs, and file picker services in
  `StashAndBench.Desktop`.
- Prefer adding migrations through the infrastructure project so startup
  initialization and manual EF commands stay aligned.

Run the complete automated suite with:

```powershell
dotnet test StashAndBench.slnx -v minimal
```

Use a successful full solution test run and build as the baseline verification
after changes.

## License

Stash & Bench is available under the [PolyForm Strict License 1.0.0](LICENSE).
You may browse and study the source code and run the unmodified app for
noncommercial purposes, including managing your personal collection.

The license does not permit commercial use or redistribution. You may not
modify the source code, alter the app, or create derivative works, even for
private use.

Third-party components remain subject to their own licenses.
