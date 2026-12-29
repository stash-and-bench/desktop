# Manual coverage and screenshot maintenance

This is the maintainer checklist for the [user manual](README.md), updated on 27 December 2026. End-user instructions belong in the linked chapters.

## Coverage

| Chapter | Workflows and behavior to keep aligned with the application |
| --- | --- |
| [Getting started](GettingStarted.md) | Inventory scopes, stock shortcuts, repeated entry and Workshop Lookups; compact overlay and inventory details; collapsed secondary filters; page-scoped shortcuts; Save/Discard/Stay on navigation, Cancel, Reset, and close. |
| [Managing kits](ManagingKits.md) | Required fields; saved original/local currencies; online conversion and six-hour rate cache; Markdown Write/Preview and shortcuts; filtering, grid/drop-down sorting, selection refresh; trash and Restore to Stash. |
| [Summary and lookups](SummaryAndLookups.md) | Whole-collection totals outside trash, valuation coverage, currency groups, breakdown drilldowns, inactive/shared lookups, numeric scale order, scale merging including trash, spelling reuse on startup, import and restore, and the flat storage-location manager and editor return. |
| [Tools and maintenance](ToolsAndMaintenance.md) | Filters and Active Tools preset; editing and permanent deletion; categories; newest-date/ID schedule precedence; disabled/no-schedule states; costs/history; 30-day due list and direct Add Maintenance. |
| [Materials](Consumables.md) | Exact, approximate, and untracked modes; strict stock thresholds; low-only versus low-or-out filters; immediate fractional quantity actions and conflict handling; expiration; categories; permanent deletion. |
| [Photos and relationships](PhotosAndRelationships.md) | One processed photo; limits and pending states; read retry and processing cancellation; fit/actual size/zoom/pan controls; backup versus export; both relationship directions, candidate exclusions, duplicate types, and record-return trail. |
| [Import and export](ImportAndExport.md) | Read-only preflight; missing-link opt-in; per-kit commits and retained partial results; retry accounting; error-report export; CSV versus eight-sheet Excel; atomic local saves, cancellation, and preservation claims. |
| [Backup and restore](BackupAndRestore.md) | Effective destination and OneDrive preference; full database/photo coverage; external file restore; replacement warning; staged validation/upgrade, safety backup, cancellation, uncertain failure, and blocking restart requirement. |
| [Settings](Settings.md) | Thirteen palettes, supported currencies and cached online rates, saved amount/code pairs, immediate session application, storage feedback, retry, recovery, preferences separate from database backups, and GitHub feedback forms. |
| [Troubleshooting](Troubleshooting.md) | Current filter terminology; validation and quick-action conflicts; photo retries; partial imports; settings recovery; startup diagnostics and selectable paths; destructive consequences and absent features. |

Source checks use the actual views and controls in `src/StashAndBench.Desktop`, their view models and services, application validators/contracts, and focused tests. In particular, preserve the distinction between kit soft deletion and Workshop permanent deletion, and between a database backup and a one-way report export.

## Screenshot set

The 35 captures cover the expanded and compact shell, startup recovery, and the
Light and Bootstrap Dark themes. The 27 shell views show the Stash Finder icon
in the sidebar. The product subtitle describes both collection and workshop
organization. The [branding guide](../BRANDING.md) lists the default paths and generated filenames.

Images are PNGs in [images](images/). They render the application's actual Avalonia controls with synthetic data in an isolated SQLite catalog. They show the client area, without Windows title bars or native file pickers. Captures normally use Light. Settings also illustrates Bootstrap Dark. The fixture generates the sample material label. Catalog examples use 24 October 2026. Backup file timestamps reflect the time of capture, and the displayed database and backup paths point to temporary demonstration locations.

| Images | Used to explain |
| --- | --- |
| `kits-overview.png`, `compact-navigation.png`, `unsaved-changes.png` | Main navigation, current page, footer, compact overlay, and protected departure. |
| `kits-filters.png`, `kit-details.png`, `kit-editor.png` | Secondary filters/sorting, saved details, and shared create/edit form. |
| `memo-write.png`, `memo-preview.png` | Same Markdown source and formatted result. |
| `summary.png` | Kit counts, costs, breakdowns, and Workshop shortcuts. |
| `lookups.png`, `storage-locations.png` | Collection and Workshop Lookups, type counts, search/inactive filtering, equivalent scales and merge direction, and flat location management. |
| `inventory.png`, `compact-inventory.png` | Shared list, type and stock filters, compact layout. |
| `add-tool.png`, `add-material.png` | Essential fields, tracking choices and repeated entry. |
| `compact-link.png` | Linking inside compact Inventory. |
| `tools.png`, `tool-editor.png`, `tool-categories.png` | Tool inventory, editor, and category management. |
| `tool-details.png`, `tool-relationships.png`, `maintenance-history.png` | Maintenance attention, required-stock warning, grouped links, and active/history records. |
| `maintenance-due.png`, `maintenance-editor.png` | Due-date states, actions, and schedule fields. |
| `consumables.png`, `consumable-editor.png` | Material inventory and mode-specific fields. |
| `compact-consumables.png`, `consumable-details.png`, `stock-actions.png` | Compact list, linked tools and immediate stock controls. |
| `consumable-photo.png`, `photo-preview.png` | Photo choice controls and preview navigation. |
| `relationship-editor.png` | Origin, type, candidates, and notes. |
| `import-validation.png`, `import-results.png`, `export.png` | Validation before import, row errors/report action, and export coverage. |
| `backup.png`, `restore-confirmation.png` | Backup selection and consequences of full-catalog replacement. |
| `settings.png`, `settings-dark.png` | Themes, currencies, preference storage, exchange rates, and GitHub feedback links. |
| `startup-recovery.png` | Startup-failure guidance, paths, and diagnostic actions. |

A screenshot is an example viewport, not an exhaustive view of a long page. Explain off-screen sections in the chapter instead of shrinking the interface until labels are unreadable. Keep alt text specific to the controls visible in each image. Do not add images of trivial actions that the prose already explains adequately.

## Regenerate safely

On Windows, run the shared fixture from the repository root. Stage captures before replacing individual images.

```powershell
$env:STASH_AND_BENCH_MANUAL_SCREENSHOTS = Join-Path (Get-Location) 'artifacts/manual-review'
try {
    dotnet test StashAndBench.slnx --filter FullyQualifiedName~RelationshipsAndSummary_LayoutPreservesDetailsAndBindsDrilldownButtons -v minimal
} finally {
    Remove-Item Env:STASH_AND_BENCH_MANUAL_SCREENSHOTS
}
```

The opt-in renderer is `tests/StashAndBench.Tests/EditorLifecycleTests.ManualScreenshots.cs`, called by the existing shared STA layout test. With the variable unset, ordinary tests do not generate manual assets. No new package, desktop launch, native picker interaction, active database, user photo, or user preference file is needed. Backup capture writes only into the fixture's temporary directory; restore capture displays the real warning and declines the restore. The fixture removes its temporary catalog after capture.

Backup, restore confirmation, and startup recovery display `C:\Sample\StashAndBench` in place of the fixture root. This is a display label only. The capture checks rendered text for profile and fixture paths. Inspect every image for names, paths and private data before copying approved PNGs to `docs/UserManual/images`.

The website builds its manual from `README.md`, the ten linked chapters in order, and their referenced PNGs. Keep this checklist out of the chapter list. Run the generator and local preview checks in the separate website checkout after changing the manual.

The environment may need normal write access to existing build outputs. If Avalonia build telemetry cannot write its machine-local log, `-p:UsedAvaloniaProducts=` disables that build task for the command without changing project files.

After changing UI or behavior:

1. Update the relevant chapter from the current implementation, retaining user-visible labels.
2. Regenerate affected images and inspect them at native size. Check text, scroll position, selection, expanded sections, compact overlays, and photo state.
3. Check local Markdown links, image references, and fragment targets; leave no screenshot placeholders or unused PNGs.
4. Run the full solution tests, build, and `git diff --check` as required by `AGENTS.md`.

These captures verify rendered application controls and sample-data workflows. Native Windows file-picker appearance, system browser behavior, OneDrive synchronization, and operating-system access failures require separate interactive verification when those integrations change.
