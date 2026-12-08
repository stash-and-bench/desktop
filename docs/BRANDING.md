# Stash & Bench identity and compatibility

Product name: **Stash & Bench**. Subtitle: **Scale-model collection and workshop
organizer**. The application organizes kits, build statuses and Markdown memos,
tools, consumables, maintenance, and flat workshop storage locations. It remains
a local-first Windows application with no cloud catalog, background maintenance
jobs, shopping lists, or automatic stock changes.

The solution is `StashAndBench.slnx`. Project and namespace prefixes are
`StashAndBench`, with `.Domain`, `.Application`, `.Infrastructure`, `.Desktop`,
and `.Tests` suffixes. Desktop keeps the `.Desktop` namespace but sets its
assembly name to `StashAndBench`, producing **StashAndBench.exe**. Absolute
application resource URIs therefore start with `avares://StashAndBench/`.
XML/XAML and project metadata spell the product name `Stash &amp; Bench`.

## Storage and generated filenames

| Item | Path or name |
| --- | --- |
| Active catalog | `%LOCALAPPDATA%\StashAndBench\stash-and-bench.db` |
| Desktop preferences | `%LOCALAPPDATA%\StashAndBench\desktop-settings.json` |
| Backup folders | `%OneDrive%\StashAndBench\Backups`, then the configured fallback, which defaults to `%LOCALAPPDATA%\StashAndBench\Backups` |
| Backup filenames | `stash-and-bench-backup-<timestamp>.db` and `stash-and-bench-before-restore-<timestamp>-<id>.db` |
| Diagnostics | `stash-and-bench.log` and archives `.1`–`.4` in `%LOCALAPPDATA%\StashAndBench\Logs`, with `%TEMP%\StashAndBench\Logs` as a fallback |
| Diagnostics rotation mutex | `Local\StashAndBenchLogs-{hash}` |
| Export fallback | `Stash & Bench Exports` under Documents or, if Documents is unavailable, the application folder |
| Suggested catalog export filenames | `stash-and-bench-<timestamp>.csv` or `.xlsx` |

Desktop and Infrastructure share the folder name and filename stem from
`ApplicationPaths`. Existing installations can follow the
[manual migration steps](UserManual/BackupAndRestore.md#move-data-from-the-old-storage-folder).

`StashAndBenchDbContext`, its factory, database helper, initializer, and snapshot
were renamed. Migration namespaces, `[DbContext]` references, and CLR entity
names in generated metadata were updated mechanically. All five migration IDs,
SQL operations, tables, columns, indexes, and `__EFMigrationsHistory` are
unchanged; there is no branding migration. Domain names such as `ModelKit`,
`ModelKitService`, and `IModelKitStore` still describe the entities they manage.

## Icon source and maintenance

The Stash Finder icon shows an amber-handled magnifying glass over a teal
carrying case. A Supermarine Spitfire Mk I kit box sits above a sprue and a
paint jar. The rounded blue tile has transparent corners.

The sidebar and README share the 1024 × 1024 RGBA [PNG master](../src/StashAndBench.Desktop/Assets/app-icon.png).
After editing the master, run `./tools/Build-Icon.ps1` on Windows. The script
resamples the PNG at 16, 24, 32, 48, 64, 128, and 256 px and packages the frames
in the [Windows icon](../src/StashAndBench.Desktop/Assets/app-icon.ico).
The executable and every application window use this ICO. Inspect the small
frames on both light and dark backgrounds after an artwork change.

## Isolated verification

`BrandingCompatibilityTests` checks the branded default paths without opening them,
the original migration IDs, and the absence of pending model changes. The
shared STA layout fixture checks branding and the `avares://StashAndBench/`
resource, renders navigation and representative screens, and uses only temporary
synthetic catalogs and settings. Startup, backup/restore, and preferences have
separate isolated regression coverage.

Refresh the illustrated manual with the procedure in
[ManualCoverage.md](UserManual/ManualCoverage.md). Its opt-in environment variable
is now `STASH_AND_BENCH_MANUAL_SCREENSHOTS`; it is development tooling, not a
persisted user setting. Inspect the captured PNGs and chapter links. See
[Windows publishing](windows-publishing.md) for packaging and executable checks.
