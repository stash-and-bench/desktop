# Model Kit Manager

Model Kit Manager is a Windows desktop app for cataloging a scale model kit
collection. It is built with Avalonia, .NET 10, EF Core, and SQLite.

The app focuses on practical collection management: tracking kits, normalizing
lookup values, importing existing Scalemates stash data, exporting the catalog,
and keeping local database backups.

The app also includes Workshop inventories for tools and consumables, category
management, maintenance history, stock and expiration states, and a 30-day
Maintenance Due view. Tools and consumables can also be linked as required,
replacement-part, recommended, or compatible.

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
- Browse, search, filter, sort, add, edit, and delete Workshop consumables using
  exact-quantity, approximate-level, or not-tracked stock modes.
- Review low/out-of-stock items, track expiration dates, use quick stock
  actions, and manage consumable categories without creating stock history or
  shopping lists.
- Manage tool-consumable relationships from either details pane, review a
  tool's required-consumable stock summary, and navigate directly between
  related tools and consumables.
- View a read-only summary dashboard for collection totals and breakdowns.
- Manage lookup values for manufacturers, scales, kit types, and sellers.
- Import Scalemates "My stash" CSV exports.
- Export the catalog to CSV or Excel.
- Back up and restore the local SQLite database.
- Apply EF Core migrations automatically at startup.

## Technology

- .NET 10
- Avalonia 12 desktop UI
- CommunityToolkit.Mvvm for view models and commands
- EF Core 10 with SQLite persistence
- CsvHelper for CSV import/export
- ClosedXML for Excel export
- Central package management via `Directory.Packages.props`

## Project Layout

| Path | Purpose |
| --- | --- |
| `ModelKitManager.slnx` | Solution entry point. |
| `src/ModelKitManager.Domain` | Domain entities, value objects, and enums. |
| `src/ModelKitManager.Application` | Application services for kits, Workshop data, lookups, import, export, backup, and currency conversion. |
| `src/ModelKitManager.Infrastructure` | EF Core SQLite persistence and migrations for kits and Workshop data, plus database backup/restore implementations. |
| `src/ModelKitManager.Desktop` | Avalonia desktop app, views, view models, configuration, and desktop services. |
| `docs/ef-core-migrations.md` | Migration creation and manual update commands. |
| `docs/windows-publishing.md` | Windows publish commands and publish output details. |

## Requirements

- Windows for the current desktop runtime/publish profile.
- .NET 10 SDK.
- `dotnet-ef` only if you need to create or apply migrations manually.

## Quick Start

Restore and build the solution:

```powershell
dotnet restore ModelKitManager.slnx
dotnet build ModelKitManager.slnx
```

Run the desktop app:

```powershell
dotnet run --project src/ModelKitManager.Desktop/ModelKitManager.Desktop.csproj
```

On first startup, the app creates the SQLite database, applies pending
migrations, and seeds missing lookup rows.

## Local Data

The desktop app stores its SQLite database at:

```text
%LOCALAPPDATA%\ModelKitManager\model-kits.db
```

Backups default to:

```text
%LOCALAPPDATA%\ModelKitManager\Backups
```

The Backup page can create database backups and restore from existing backup
files. Restores replace the active local database, so create a fresh backup
before restoring older data.

## Configuration

Desktop configuration lives in:

```text
src/ModelKitManager.Desktop/appsettings.json
```

The file is copied to the app output folder during builds. Current settings
include:

- `Backup:FallbackBackupFolder` for the default backup location.
- `Currency:BaseCurrencies` for tracked base currencies.
- `Currency:LocalCurrency` for the local converted cost column.
- `Currency:DefaultOriginalCurrency` for new kit entries.
- `Currency:ExchangeRateApiBaseUrl` for a future live exchange-rate provider.

The current application service registration uses `MockExchangeRateProvider`,
which provides fixed local conversion rates until a real provider is wired in.

## Importing Scalemates Data

Use the Import page to select a Scalemates "My stash" CSV export. The importer
expects the Scalemates export shape with columns such as scale, title, brand,
number, topic, type, price, purchase information, storage location, and link.

The import flow reports total rows, imported rows, skipped existing rows, and
row-level validation errors. Lookup values are created as needed during import.

## Exporting Data

Use the Export page to write the catalog as CSV or Excel. Exported rows include
the main kit fields, original and converted costs, exchange-rate timestamp,
external link, and notes.

## Database Migrations

Migrations live under:

```text
src/ModelKitManager.Infrastructure/Persistence/Migrations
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

- Keep domain model changes in `ModelKitManager.Domain`.
- Put workflow and validation logic in `ModelKitManager.Application`.
- Keep storage details in `ModelKitManager.Infrastructure`.
- Keep Avalonia views, view models, dialogs, and file picker services in
  `ModelKitManager.Desktop`.
- Prefer adding migrations through the infrastructure project so startup
  initialization and manual EF commands stay aligned.

Run the complete automated suite with:

```powershell
dotnet test ModelKitManager.slnx -v minimal
```

Use a successful full solution test run and build as the baseline verification
after changes.
