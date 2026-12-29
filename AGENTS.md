# Stash & Bench agent guide

This file applies to the entire repository. Treat the checkout, including any
uncommitted user changes, as the source of truth.

## Project overview

Stash & Bench is a local-first Windows desktop application: **Scale-model
collection and workshop organizer**. It has no web server or remote database. The current
application supports kit management, filtering and summary views, lookup
management, Scalemates CSV import, CSV/Excel export, SQLite backup and restore,
theme selection, configurable local currency, Markdown-formatted kit memos,
and one Workshop inventory for tools and materials with category, maintenance,
stock-state, expiration, and bidirectional tool-consumable relationship
management.

Stash & Bench is source-available under the PolyForm Strict License 1.0.0.
Keep licensing summaries consistent with the root `LICENSE` file and distinguish
the app's terms from the licenses of third-party components.

Current platform and main libraries:

- .NET 11 and nullable reference types.
- Avalonia 12.2 with the Fluent theme and DataGrid 12.1.2, the latest stable
  release of the separately versioned DataGrid package.
- CommunityToolkit.Mvvm for observable view models and relay commands.
- EF Core 11 with SQLite.
- CsvHelper 34 and ClosedXML for import/export.
- Markdig 1.6.0 for parsing the supported Markdown memo subset.
- SkiaSharp 4.159.0 for cross-platform consumable-photo decoding,
  orientation, resizing, and re-encoding. It is isolated in Infrastructure.
- Central package management in `Directory.Packages.props`.
- `NuGet.Config` clears inherited package sources and uses only `nuget.org`.
- Windows x64, self-contained, single-file publishing from the desktop project.

## Repository structure and dependency direction

The product name is **Stash & Bench** (escape the ampersand in XML/XAML).
Technical names use `StashAndBench`; Desktop's root namespace is
`StashAndBench.Desktop`, but its assembly is `StashAndBench` so publishing
produces `StashAndBench.exe`. Application resource URIs must use the assembly
name. `ApplicationPaths` defines the `StashAndBench` storage folder and the
`stash-and-bench` generated filename stem. The export fallback is
`Stash & Bench Exports`. See `docs/BRANDING.md` for file naming and icon
maintenance. Preserve the existing migration IDs, tables, columns, and
import/export data contracts when changing branding or paths.

The solution entry point is `StashAndBench.slnx` and contains four production
projects plus one test project:

| Project | Responsibility |
| --- | --- |
| `StashAndBench.Domain` | Entities, enums, value objects, and domain display helpers. It has no project dependencies. |
| `StashAndBench.Application` | Use cases, validation, DTOs, persistence abstractions, Workshop services, import/export, backup contracts, and currency conversion. It depends only on Domain. |
| `StashAndBench.Infrastructure` | EF Core stores, SQLite mapping/migrations for kits and Workshop data, database initialization, backup, and restore. It depends on Application and Domain. |
| `StashAndBench.Desktop` | Avalonia views, controls, view models, dialogs, file pickers, desktop settings, navigation, and the composition root. It depends on Application and Infrastructure. |
| `StashAndBench.Tests` | xUnit tests for domain rules, application validation and ordering, EF persistence/migrations, and focused desktop view-model behavior. It references Domain, Application, Infrastructure, and Desktop. |

Keep this direction intact. Domain must not reference EF Core or Avalonia.
Application services must work through interfaces such as `IModelKitStore` and
`ILookupStore<T>`. Put SQLite-specific behavior in Infrastructure and UI-only
behavior in Desktop.

## Startup and composition

- `Program.BuildAvaloniaApp()` configures the platform and Inter font.
- `Program.Main()` opens `LocalDiagnostics` before loading configuration or
  starting Avalonia. `App.OnFrameworkInitializationCompleted()` uses
  `DesktopStartup` to build the service provider via `AddDesktop()`, validate
  registrations, initialize the database, apply the theme, and resolve
  `MainWindow`. Failure shows `StartupFailureWindow` instead of the normal shell.
- `AddDesktop()` loads desktop configuration, then calls `AddApplication()` and
  `AddInfrastructure()` before registering desktop services and view models.
  `DesktopStartup` explicitly runs `IAsyncStartupValidator` after building the
  service provider and before entering the database phase. Database directory
  creation is deferred until database services are resolved, so invalid settings
  cannot touch the catalog or create its directory.
- View models are currently singletons. Be careful with event subscriptions and
  retained state when adding navigation or page lifecycle behavior.
- `StashAndBenchDatabaseInitializer.Initialize()` runs synchronously at
  startup. It bootstraps migration history for compatible legacy databases,
  applies EF migrations, normalizes legacy date values, and seeds missing
  lookup rows.

### Local diagnostics and startup recovery

- `LocalDiagnostics` is the shared `ILoggerProvider`. Logs rotate at 1 MiB with
  five files (current `stash-and-bench.log` plus `.1` through `.4`) in
  `%LOCALAPPDATA%\StashAndBench\Logs`. An inaccessible primary folder falls
  back to `%TEMP%\StashAndBench\Logs`; surfaces report the actual folder or
  explicitly report that logging failed. Writes flush synchronously and rotation
  is coordinated across processes. Keep logging failures from hiding the original
  application failure.
- Log constant operation templates, exception types, stack traces, HResults, and
  SQLite error codes. Argument values, scopes, exception messages/Data, and
  external message templates/SQL are deliberately omitted because they can carry
  memo, CSV, or photo content. Never interpolate user data into log templates or
  enable EF sensitive-data logging.
- Unexpected operation failures use the exception-aware
  `IUserDialogService.ShowErrorAsync` overload with stable text. It logs the
  exception and adds the current diagnostic location. Avalonia dispatcher,
  unobserved task, and process failures are also logged; a native Windows message
  provides a last fallback if Avalonia itself cannot run.
- Startup recovery shows selectable configuration/database/log paths, folder-open
  and Close actions, and guidance for invalid settings, access problems, and
  migration failures. Failed startup disposes services and clears only that
  database's connection pool. Never delete/recreate a failing database or infer
  that a partially completed migration left it unchanged. Repair/recovery is
  followed by a restart; there is no automatic destructive reset.
- `DiagnosticsTests` and `ImportViewModelTests` use isolated paths, real failing
  migrations/queries/saves, and injected failures to verify retention, privacy,
  stable dialogs, and preservation. The shared STA fixture renders
  `startup-recovery-*.png` and checks the recovery controls at minimum size.

The main navigation is owned by `NavigationViewModel`:

- Primary pages: Kits, Summary, Add Kit, and Lookups.
- Workshop pages: Inventory, Maintenance Due, and Lookups. Inventory owns
  All, Tools and Materials. The old Tools, Consumables and LowStock keys are
  internal navigation intents. Never resolve them as separate sidebar items.
  Keep Consumable identifiers, stored data and workbook sheet names stable.
  Workshop Lookups manages Storage Locations, Tool Categories and Material
  Categories. Tool, material and maintenance editors are hidden subpages.
  Link editing is hosted inside Inventory and shares the departure guard.
- Utility pages: Import, Export, and Backup. Settings is a single, non-expandable
  item pinned below the scrolling navigation in the lower-left corner. Both the
  labeled item and compact gear open the shared Settings page through guarded
  navigation. Preference storage, theme, local currency, exchange rates, and
  Feedback on GitHub share that page.
- `App.axaml` maps page view-model types to views with data templates.
- Kit creation and editing both use `KitEditViewModel`, `AddKitPage`, and the
  shared `KitEditForm`.
- Kit details are shown in the right-hand pane of `KitsPage`; there is currently
  no separately navigated details page. `KitDetailsViewModel` is registered but
  is not mapped by `App.axaml`, so do not build new behavior around it unless
  intentionally wiring a new navigation flow.

Navigation between the kit list and editor is event-driven. `KitsListViewModel`
raises new/edit requests, `KitEditViewModel` raises save/cancel events, and
`NavigationViewModel` changes pages and reloads the list.

Kit, tool, consumable, maintenance, and relationship editors derive from
`EditorViewModelBase`. Compare explicit draft snapshots by saved values (lookup
IDs, normalized amounts/text, and dates), including pending photo replacement
or removal; search text, validation, and status messages are not draft fields.
Accept a clean baseline only after a successful load, new draft, or save.
Navigation waits for a successful editor load before publishing the page, and
invalidates pending loads when another destination or application close wins.
Every asynchronous editor operation owns a cancellable session scope; check
its token/identity after awaits before changing fields, photos, or collections.
Keep persistence, conversion, lookup reload, and photo work mutually exclusive.
Use `CanLeaveAsync` for Save/Discard/Stay on navigation, Cancel, Reset, and close;
a failed save must retain the draft and prevent departure. Guarded saves suppress
the normal saved-event navigation so the requested destination or reset wins.
Save waits for pending photo processing; Discard cancels and invalidates it;
Stay preserves it. Form sections bind to `IsEditingEnabled` while Cancel and
Reset remain available to resolve pending work. Window and lifetime shutdown
use the same guard, and dispose services only after actual application exit.
`EditorLifecycleTests` verifies these paths with isolated SQLite databases and
delayed services that can ignore cancellation. Do not use the active catalog.

## Data model and persistence

The active database is:

```text
%LOCALAPPDATA%\StashAndBench\stash-and-bench.db
```

`ModelKit` stores the kit name, optional lookup foreign keys, manufacturer code,
status, seller, purchase date, original and converted costs, local currency,
exchange-rate timestamp, external URL, notes/memo, and created/updated
timestamps. Manufacturer, Scale, Seller, and KitKind derive from
`LookupEntity`.

Important behavior:

- Lookup foreign keys are nullable in the domain and database. The current
  desktop editor still requires Manufacturer, Scale, and Kit Kind before save;
  the application service validates an optional lookup only when an ID is
  supplied.
- Deleting a kit is a soft-delete operation: `ModelKitService.DeleteAsync()`
  changes its status to `Trashed`.
- Kits browsing uses `IModelKitStore.ListItemsAsync`, a projection that excludes
  `Notes` and lookup entity graphs. Keep full entity reads for import/export and
  focused details. `EfModelKitStore` owns filtering; `ModelKitService` sorts the
  projected values in C# and supplies display names. Preserve nullable raw lookup
  names until sorting, then normalize missing display names to empty strings.
- Kit Summary uses `IModelKitSummaryService` and the dedicated
  `IModelKitSummaryStore`/`EfModelKitSummaryStore` scalar stream. Read all kits
  outside trash in one query, independently of catalog filters. Never use the
  kit list/details or entity graphs for dashboard totals. Sum decoded decimals
  in C# (SQLite amounts are TEXT), retaining only aggregates; preserve nullable
  amounts so missing valuations differ from recorded zero. Group local amounts
  by their saved currency, labeling missing/invalid codes as unspecified.
  Order raw scale names with `ModelScaleComparer` and key breakdowns by lookup
  ID, including null assignments, rather than display labels.
- Summary status/scale/kind rows open Kits with just the matching filter.
  `OnlyWithoutScale`/`OnlyWithoutKitKind` represent unassigned lookups; the
  catalog's filter-only zero-ID choices never become persisted IDs. Both Kits
  and Summary reload on navigation entry. Reject obsolete Summary results and
  errors when refreshes overlap. `KitsBrowsingTests` and `EditorLifecycleTests`
  cover count parity, query shape, valuations, and return refreshes.
- Kit search matches name, manufacturer code, or manufacturer name using an
  escaped literal substring. An explicit `Trashed` status includes trash even
  when `IncludeTrashed` is false. The UI enables Include trash when Trashed is
  selected and clears that status when Include trash is disabled.
- `KitsListViewModel` exposes removable active-filter indicators and distinguishes
  an empty catalog from no matches (including catalogs containing only trash).
  Clearing filters preserves sorting. Dropdown and grid header sorts use the
  same application query. Refresh replaces rows in one publication, reselects
  the current kit by ID if still visible, and reloads its details. Suppress grid
  selection callbacks during row replacement; discard obsolete list/detail
  responses. Filtering a selected kit out clears both selection and details.
- Trash and restore change only kit status through `SetStatusAsync`. Restore
  accepts only a currently trashed kit and returns it to `Owned` (displayed as
  Stash); it does not infer a previous status or require unrelated editor fields.
- `StashAndBenchDbContext` owns field lengths, relationships, SQLite value
  conversions, and timestamp updates. Dates and currency amounts are stored in
  SQLite `TEXT` columns through explicit converters.
- `CreatedAt` is preserved during updates and `UpdatedAt` is refreshed by the
  DbContext.
- Migrations live in
  `src/StashAndBench.Infrastructure/Persistence/Migrations` and are applied at
  application startup.

The Workshop module adds:

- `ToolCategory`, `Tool`, and `ToolMaintenanceRecord` for durable tools and
  deliberately simple maintenance history.
- `ConsumableCategory` and `Consumable`, including exact-quantity,
  approximate-level, and not-tracked stock modes.
- `ConsumablePhoto`, an optional one-to-one row keyed by `ConsumableId` that
  stores only the processed main image, processed thumbnail, dimensions,
  content type, lengths, and timestamps. BLOBs stay out of `Consumables`.
- `ToolConsumable`, whose composite key is tool, consumable, and relationship
  type.
- A shared, flat `StorageLocation` lookup. Do not introduce hierarchical
  locations without an explicit product decision.
- `WorkshopService` for application-boundary validation and persistence
  workflows, `WorkshopLookupService` for the richer category/location lookups,
  and `IWorkshopStore`/`EfWorkshopStore` for persistence.
- `WorkshopReportingService` and `IWorkshopReportingStore`/
  `EfWorkshopReportingStore` provide time-aware overview counts and projected
  multi-sheet export data without loading complete entity graphs.

The implemented Workshop UI covers tools, consumables, and simple maintenance
history:

- `InventoryViewModel` and `InventoryPage` coordinate the scopes. All combines the
  two projected lists, sorts across kinds, and uses kind plus ID for selection.
  Keep search, manufacturer and location across scope switches. Keep type-specific
  filters separate, and reset previous filters on Summary and stock shortcuts.
  Both scopes share focused detail controls with All. Preserve selection and
  reject stale searches, photos and navigation. Refresh All after mutations.
- `InventoryEditorViewModelBase` shares persistence for Save and Save and add
  another. Open saved items even outside current filters. Repeated Add starts
  a fresh session with just the two active lookup IDs for category and storage.
  Never copy photos, money or tracking state. A queued save waits for a successful
  photo selection. Failure or cancellation keeps the draft open, and discarding
  the draft releases its queued save. Guarded navigation owns its destination.
- `ToolsListViewModel` and `ToolsPage` provide debounced search, filters, all
  supported sorts, a responsive list/details layout, and delete confirmation.
  Entering Tools reloads its projected list and selected details so consumable
  stock, relationships, maintenance, and lookup changes made elsewhere appear
  without a manual refresh, including after guarded editor saves. Preserve
  filters, sorting, and selection by ID; publish rows together while suppressing
  grid selection callbacks, await the selected details refresh, and reject stale
  responses. A normal selection filtered out clears its details; explicitly
  opened details outside the filters survive refresh. Category filters include
  inactive values. The Active Tools preset has a visible removal control that
  clears only that preset. Status, maintenance attention, and required-stock
  shortages lead the details pane; purchase/warranty and maintenance history/costs
  are collapsible. `EditorLifecycleTests.Tools_*` covers the refresh paths using
  isolated databases.
- `ToolEditViewModel` and `ToolEditPage` provide create/edit validation,
  currency conversion, shared manufacturer/seller/location selection, and
  Markdown notes.
- Tool category management opens the Tool Categories type in Workshop Lookups.
  Category deletion must use `WorkshopLookupService`, which explicitly blocks
  referenced categories.
- The Tool details pane shows maintenance tracking, the active maintenance
  summary, total costs grouped by representable currency, and complete
  newest-first history with an Active maintenance record badge and an explanation
  of schedule precedence. No Schedule and Tracking Disabled have explicit
  explanations; disabling tracking preserves history. Add/edit uses `MaintenanceEditViewModel` and
  `MaintenanceEditPage`; delete stays on Tools and requires confirmation.
- `MaintenanceDueViewModel` and `MaintenanceDuePage` show tracked tools that are
  overdue, due today, or due in the next 30 days. They support status, category,
  and maintenance-type filters and can open a tool directly in the Tools
  details pane or add maintenance directly through the shared editor. Save and
  Cancel return to the initiating due list or tool. Category choices refresh on entry, Refresh, and successful tool-category mutations.
  Preserve valid selections by ID with current metadata, include labeled inactive
  categories for historical filtering, and clear deleted category selections.
  Reject obsolete category and due-list responses. Controlled-clock maintenance
  regression coverage also lives in `EditorLifecycleTests.Maintenance*`.
- Tool list/details reads use the projected `ListToolItemsAsync` and
  `GetToolDetailsAsync` queries. Do not replace them with entity/history loads;
  maintenance summaries come from the latest maintenance record without
  loading the complete history.
- The active maintenance record is the one with the greatest maintenance date,
  then greatest ID for same-date ties. Only that record supplies the active
  next-maintenance date. `ListMaintenanceDueItemsAsync` applies this rule and
  its filters in one projected query; `ListMaintenanceHistoryAsync` loads
  complete history only for one selected tool.
- Maintenance state is centralized in
  `ToolMaintenanceSummaryCalculator`: disabled tracking is `NotTracked`, no
  active next date is `NoSchedule`, dates before/today/after the local date are
  `Overdue`/`DueToday`/`Upcoming`. Date-dependent Workshop behavior uses the
  injected `TimeProvider`.
- `ConsumablesListViewModel` and `ConsumablesPage` provide debounced search,
  category/manufacturer/location/tracking/stock/expiration filters, all
  supported sorts, a responsive list/details layout, delete confirmation, and
  a predefined Low Stock view. List/details reads use the projected
  `ListConsumableItemsAsync` and `GetConsumableDetailsAsync` queries.
- `ConsumableEditViewModel` and `ConsumableEditPage` provide create/edit
  validation, currency conversion, shared manufacturer/seller/location
  selection, and dynamic exact-quantity, approximate-level, and not-tracked
  sections. They also manage one primary photo through explicit unchanged,
  replace, and remove states. A new consumable keeps its processed photo in
  memory until the consumable and photo are saved atomically. Switching stock
  modes must preserve values from inactive sections.
- Consumable photos use `IConsumablePhotoProcessor` and
  `IConsumablePhotoService`; file picking and Avalonia bitmap decoding remain
  Desktop concerns. Details load the full image through a focused query.
  DataGrid row virtualization loads only thumbnail BLOBs for visible rows
  through a 32-entry, idle-expiring cache. All and Materials share thumbnail
  leases and clear cached photos together when replacing rows. Never add photo content to normal
  consumable list/details projections or eager-load the photo navigation.
- The single-photo preview opens fitted without enlarging small images. Its
  viewport supports actual size (one image pixel per screen pixel, accounting
  for display scaling), bounded zoom/pan, pointer input, and focusable buttons
  with F/0/+/-/arrow/Escape shortcuts. Each preview owns a separate decoded
  bitmap; cancellation closes the window before releasing it, and closing
  clears its image source. Never share the editor/details bitmap with a window.
  Photo read/decode failures stay inline with a focused retry; details and
  relationships publish before the independent photo read. Reject obsolete
  photo results after selection changes, refresh, or disposal. Editor retries
  preserve draft fields and their baseline. Processing cancellation retains
  the previous photo choice and rejects late results, including processors
  that ignore cancellation. Pending replacement/removal remains explicit until
  a successful atomic save. `EditorLifecycleTests.Photos.cs` and
  `ConsumablePhotoPreviewTests` cover these paths with isolated data and UI
  windows; the existing STA layout test renders `photo-preview.png`.
- Exact quantities support increment, decrement, and set-quantity
  actions; approximate stock supports setting its level. Quick actions validate
  the complete proposed consumable, then conditionally update only stock and its
  timestamp through `TryUpdateConsumableStockAsync`. Compare every scalar in the
  original snapshot, not just `UpdatedAt`: fixed or equal timestamps must still
  detect conflicts. Extend that comparison when adding consumable fields. Never
  use an unconditional entity update for quick actions or add stock history.
  Capture the target ID and inputs before publishing busy state or awaiting;
  share an exclusive mutation guard across stock, delete, and relationship
  actions. Refresh preserves the current selection by ID and clears ordinary
  details when an adjustment filters the item out. Both Low Stock entry points
  exclude Out of Stock; the separately labeled Low or out of stock filter
  includes both. All Materials clears every filter. Quantity controls display
  units and disable subtract-one actions below one, retaining fractional values.
- Consumable category management opens the Material Categories type in
  Workshop Lookups. Referenced category deletion is blocked through
  `WorkshopLookupService`. Startup seeds only missing
  suggested category names and never overwrites existing rows.
- `WorkshopLookupsViewModel` and `WorkshopLookupsPage` manage all three Workshop
  lookup types through `WorkshopLookupService`, with per-type active/inactive
  counts, name/description search, Show inactive, quick add, a full editor for
  name/description/sort order/active state, and confirmed activation/deletion.
  Below 680 logical pixels the type sidebar becomes a dropdown so the manager
  retains the page width; its list/editor still uses `ResponsiveManagerGrid`.
  Root both manager panes' DataContext at the page so reparenting them into
  compact tabs cannot clear the selected value or the current edit fields.
  Grid selection flows back only for an actual row; transient null selections
  during reparenting must not clear the model. New/Clear and filtering clear it.
  Type changes clear the selection and draft; pending confirmations and results
  must match their captured type, version, and row. Successful mutations await
  the affected inventory lists and editor choices; tool category changes also
  refresh Maintenance Due. Category refreshes retain assigned inactive values
  with current metadata without resetting editor drafts or baselines.
  Storage-location deletion confirms that assignments are cleared while
  inventory records are kept. Filters include inactive
  locations; editors retain only their assigned inactive location with current
  metadata. Deleted locations must disappear from editor choices.
- Storage Locations is reachable from Workshop Lookups and the tool/consumable editors.
  `NavigationViewModel` keeps the originating editor session alive during this
  excursion and applies the selected active location on return, preserving the
  draft, dirty baseline, and pending photo. Returning from a category type must
  never apply its selected ID as a storage location. Other navigation and application
  close still guard the suspended draft. The manager blocks departure during
  lookup mutations and their consumer refreshes.
- Tool details group linked consumables as Required, Replacement Parts,
  Recommended, and Compatible. Required links form a prominent informational
  stock summary. Material details expose the reverse Linked tools list.
  Both directions support add, edit type/notes, confirmed removal, and direct
  navigation to the other entity.
  Relationship navigation loads the destination before publishing its page,
  preserves filters, opens details even outside those filters, and retains a
  labeled record-return trail. Explicit main navigation clears the trail.
  Both lists retain `IsDetailsOpen` across attachment and width changes; compact
  inventory-back actions clear it. Views subscribe only while attached.
- `ToolConsumableRelationshipEditViewModel` is hosted in Inventory. New
  links use projected, debounced candidate searches limited to 50 rows; tool-side
  search covers consumable name/manufacturer/product code and includes computed
  stock, while consumable-side search covers the corresponding tool fields.
  Candidate queries exclude only the already-linked combination of tool,
  consumable, and selected relationship type.
  Candidate responses and errors must match the current editor operation,
  request version, origin, endpoint IDs, search, and type before publication.
  Invalidate rows and selection immediately on search/type changes or session
  end. Empty results explain type exclusion and duplicate feedback suggests
  choosing another type or editing the existing link.
- Relationship list, candidate, and distinct-count reads are projected queries
  in `EfWorkshopStore`; do not replace them with complete inventory or entity
  graph loads. `WorkshopService` applies `ConsumableStockStateCalculator` to
  projected consumable stock inputs.
- The composite key permits different relationship types for the same
  tool-consumable pair and prevents an exact duplicate type. Editing a type
  must reject a collision with an existing key; editing notes keeps the same
  link. Removing only a relationship never deletes either endpoint.
- Tool and consumable deletion confirmations query distinct related-entity
  counts and warn that relationship rows will be removed. Existing cascade
  mappings delete those rows while preserving the opposite endpoint.
- The main Summary page includes actionable Workshop counts. Cards open the
  corresponding active/broken tool, maintenance, stock, or expiration view.
  Active tools exclude Retired, Sold, and Discarded.
- Shopping lists, purchase planning, automatic stock changes,
  stock-adjustment history, multiple-photo galleries, tool and maintenance
  photos, general attachments, recurring schedules, reminders, notifications,
  and background processing are not implemented.

Workshop categories and storage locations derive from `WorkshopLookupEntity`,
which extends the existing lookup convention with description and sort order.
Their trimmed names are validated case-insensitively and backed by unique
SQLite `NOCASE` indexes. Manufacturers and sellers remain shared lookups.
Workshop purchase and maintenance costs use the same original, USD, EUR, local
amount, currency-code, and exchange-rate timestamp fields as model kits.

`ConsumableStockStateCalculator` must branch on tracking mode. Exact stock is
`OutOfStock` at zero, `LowStock` only when positive and strictly below minimum,
`InStock` at or above minimum, and `Unknown` for missing or invalid values.
Approximate stock maps empty/low to `OutOfStock`/`LowStock`, full/high/half to
`InStock`, and missing/unknown to `Unknown`; not-tracked stock is always
`NotTracked`. `ConsumableExpirationStateCalculator` classifies dates before the
local date as expired, dates through the inclusive 30-day window as expiring
soon, and later dates as valid. Keep these rules centralized and use the
injected `TimeProvider` for date-dependent application behavior. Do not add
stock-adjustment history or shopping-list behavior during Workshop work.

Workshop category foreign keys use restricted deletion; shared manufacturer,
seller, and storage-location foreign keys use `SetNull`; tools cascade-delete
their maintenance and tool-consumable rows; consumables cascade-delete their
tool-consumable rows and optional photo row. Keep these behaviors explicit
when changing relationships. Workshop timestamps, including photo timestamps,
are assigned through the injected `TimeProvider`; do not introduce direct
system-clock calls in this module.

## Lookup management and refresh

`LookupsViewModel` owns the four shared kit lookup types. Capture the type,
row ID, and request version before asynchronous work; rows also carry their
own type. Type changes clear the old rows immediately. Reject obsolete loads,
errors, and confirmations, including when different types have the same ID.
Mutations are exclusive and recheck their captured selection after confirmation.
Loads requested during a mutation wait for it to finish before reading values.
Successful mutations await `LookupChanged` consumers even after a type switch.
`NavigationViewModel` refreshes kit filters, Summary, and the kit editor, plus
Workshop lists and editors for shared manufacturers and sellers.

Filters include inactive shared values so historical records remain filterable.
Editors offer active values plus their current assignments, retaining inactive
assignments by ID and showing their current names/state. `LookupChoices` reuses
unchanged DTO references and replaces renamed or reactivated DTOs. Editor lookup
refreshes wait for exclusive work and remain scoped to the current session;
they must not reset draft fields or accept a new baseline. Inventory lookup
loads publish complete current responses, preserving the selection at publish
time. Lookup search and inactive visibility filter the current ordered snapshot.
Regression coverage lives in `LookupsViewModelTests`, `EditorLifecycleTests`,
and the scale-ordering tests, using delayed services and isolated databases.

`SellerLookupQuery` supplies both lookup services with active sellers first,
then inactive sellers. Sort each group by name using `CurrentCultureIgnoreCase`,
then ordinal spelling and ID. Keep the Kits grid's Seller sort independent of
activity status. `EditorLifecycleTests.Sellers.cs` covers both behaviors.

## Model scale ordering

Scale lookup values are stored and displayed through `Scale.Name`; sorting must
never normalize, trim, or rewrite that value. The reusable rule lives in
`src/StashAndBench.Domain/Scales`:

- `ModelScaleParser` accepts only the complete grammar
  `1[/:][1-9][0-9]*` with an `int`-range denominator. Whitespace, leading
  zeroes, other separators, signs, and overflow are invalid.
- `ModelScaleComparer` places valid scales first by ascending numeric
  denominator, using the original text as a deterministic tie-break. Invalid
  non-empty values follow using `CurrentCultureIgnoreCase` plus an ordinal
  tie-break; empty string and `null` are last, in that order.

Apply this comparer in C# rather than provider-specific SQL whenever a
user-visible scale collection, kit scale sort, or scale report is ordered.
`KitLookupService` supplies the sorted scale collections used by the shared
create/edit form and Kits filter; `LookupManagementService` sorts the Scales
management list; and Summary applies it to the scale breakdown. Preserve
selected lookup references across collection reloads, and insert an assigned
inactive scale at its comparer-determined position.

Scale merges keep the selected active scale. Only the other spelling returned
by `ModelScaleParser.AlternateName` is eligible, including an inactive source.
Use `ILookupManagementService` and `IScaleMergeStore` to preview the counts
and recheck both entries and counts inside the transaction. Move every kit
including trash before deleting the source, since the foreign key uses SetNull.
Pass the committed mapping to lookup consumers so filters, editor drafts and
remembered selections cannot retain a deleted ID. Startup, restore and Scalemates
import reuse equivalent spellings, including inactive ones. Prefer exact names
and leave existing pairs alone until explicitly merged. Hold the shared
`ScaleAssignmentGate` while importing rows so a merge cannot delete a cached
scale ID between validation and save. Validation-only runs need no gate.
See the ScaleMerge tests.

When adding or changing a persisted kit field, trace it through all relevant
layers: domain entity, save/details/list DTOs, `ModelKitService` validation and
mapping, `EfModelKitStore.ApplyModelKitValues`, DbContext configuration,
migration and model snapshot, import/export contracts, view models, and views.
Do not add a list DTO/grid field when the requirement explicitly excludes it.

## Markdown memo contract

The property and storage column are still named `Notes` for compatibility, but
the desktop UI presents them as a formatted Memo.

- Markdown source is stored directly in `ModelKit.Notes`; there is no separate
  memo table or schema migration. `ModelKitService` trims only outer whitespace
  before persistence and normalizes blank content to `null`; interior Markdown
  and line breaks are preserved.
- The existing 4,000-character validation limit remains in the application and
  editor.
- `Notes` stays out of `ModelKitListItemDto` and the DataGrid. It is loaded by
  the details DTO and rendered only in the selected-kit detail pane. That pane
  is scrollable for long content and shows `No memo.` when the value is empty.
- `MarkdownMemoEditor` provides compact full-width Write/Preview tabs, a live
  character count, and toolbar actions for bold, italic, heading, bulleted list,
  numbered list, HTTP/HTTPS link, and inline code formatting. The corresponding
  shortcuts are Ctrl+B, Ctrl+I, Ctrl+Alt+2, Ctrl+Shift+8, Ctrl+Shift+7, Ctrl+K,
  and Ctrl+backtick, scoped to the source TextBox. Preserve its native undo/redo
  history across formatting and tab changes. Reject formatting above 4,000
  characters atomically with inline feedback, retaining the original selection.
  Line actions preserve LF/CRLF/CR separators and exclude a following line when
  the selection ends at its start.
- The shared `KitEditForm` places Memo after every other data-entry section and
  immediately before the Save/Reset/Cancel action bar. Keep it available for
  both new and existing kits.
- Toolbar buttons are deliberately non-focusable. The editor captures the
  current `TextBox` selection during the toolbar's tunneled pointer-press event,
  before the click command runs, and then restores focus/selection after the
  Markdown markers are inserted. Preserve this behavior: otherwise clicking
  Bold or Italic can lose the user's selection and insert placeholder text at
  the caret instead of wrapping the selected text.
- `MarkdownMemoViewer` uses Markdig and native Avalonia controls. It supports
  paragraphs, preserved line breaks, headings, emphasis, lists, safe links, and
  inline code. Unsupported blocks, raw HTML, images, tables, and task lists are
  non-active/plain content.
- `MarkdownMemoViewer` resolves its inline-code background from semantic
  resources through the resource ancestry and rebuilds generated runs when
  `ActualThemeVariant` changes. Resource changes also refresh existing code-run
  backgrounds when palettes share a variant (Light, Windows, and Bootstrap).
  Keep non-XAML rendering theme-aware when adding cached brushes or visuals.
- Bold and italic preview styling is applied directly to generated Avalonia
  `Run` instances through the viewer's inline-style context. Do not replace
  this with nested Avalonia `Bold`/`Italic` span containers: those containers
  compiled but did not produce visible emphasis in this control. Nested
  Markdown emphasis must combine `FontWeight.Bold` and `FontStyle.Italic` on
  the same generated run.
- Existing plain notes and Scalemates-generated notes remain valid Markdown.
- Import/export schemas continue to call the field `Notes`; export writes the
  raw Markdown source.

Keep Markdown parsing and rendering in Desktop. Do not introduce Avalonia Pro
controls or HTML/WebView rendering for this feature without an explicit product
decision.

## Settings, currency, and themes

The copied desktop `appsettings.json` provides currency and photo defaults and
can override the local backup fallback:

- `Backup:FallbackBackupFolder`
- `Currency:BaseCurrencies`
- `Currency:LocalCurrency`
- `Currency:DefaultOriginalCurrency`
- `Currency:ExchangeRateApiBaseUrl`
- `ConsumablePhotos:MaximumSourceFileSizeBytes`
- `ConsumablePhotos:MaximumSourcePixelCount`
- `ConsumablePhotos:MaximumStoredImageDimension`
- `ConsumablePhotos:MaximumStoredImageSizeBytes`
- `ConsumablePhotos:ThumbnailMaximumDimension`
- `ConsumablePhotos:MaximumThumbnailSizeBytes`

Consumable photo defaults are 20 MB source size, 40 megapixels, a 1920-pixel
main-image edge, 5 MB stored main image, a 256-pixel thumbnail edge, and a
256 KB thumbnail. `ConsumablePhotoOptionsValidator` validates positive values
and cross-limit relationships during startup.

Configuration identifiers live in the shared
`StashAndBench.Application/Configuration/ConfigurationNames.cs`, including
section names, relative property names, and names used in validation messages.
`DesktopOptionsConfiguration` retains the packaged JSON reader's case-sensitive
names, token handling, defaults, and replacement-array semantics before binding.
Application options binding, data annotations, semantic validation, and
`ValidateOnStart` are centralized in `OptionsRegistration.AddOptions`;
`DesktopOptionsRegistration.AddOptions` applies the saved currency override.
Concrete options resolve the same validated `IOptions<T>.Value` singleton.
Keep `CurrencyOptions` mutable and shared with preference, conversion, import,
and editor services; do not introduce independent snapshots or reload wrappers.
The database path record is supplied by the runtime composition root rather
than the packaged configuration sections.

User-selected theme, local currency, kit Name column width, and cached exchange
rates are shared in:

```text
%LOCALAPPDATA%\StashAndBench\desktop-settings.json
```

`DesktopSettingsStore` is shared by both preference services and Settings.
The kit list restores `KitNameColumnWidth` through the same store and saves it
after resizing or leaving the page. Keep its 220-logical-pixel default and
100–600 limits consistent between the grid and saved-setting validation.
`DesktopSettingsFile` validates each saved preference, recovers valid siblings
from corrupt settings, and stages writes in unique files beside the destination.
Flush and close the staged file before committing with a same-directory rename;
never truncate/delete the destination or fall back to copying over it. Preserve
the previous valid file on failure. Startup reads never rewrite settings and
ignore orphaned staging files. An unreadable file must not be overwritten with
defaults: retry reading it before merging pending changes.
Preference APIs return `SettingsPersistenceResult`. Applied preferences remain
active for the session after save failures; the store retains pending
choices, and Settings shows failure/recovery feedback and a storage retry action.
A save retry must not raise another currency-change event or recalculate values.
A read retry restores recovered preferences and synchronizes the selectors.
`DesktopSettingsTests` covers malformed files, interrupted writes, and Windows
read-only file/directory access; the shared STA layout test verifies all directed
theme switches and return paths, isolated startup restoration, UI resources,
and retry bindings, rendering `settings-<theme>.png` without the active catalog.
The saved local currency overrides the packaged local-currency default at startup.
`LocalCurrencySettingsService` updates the shared `CurrencyOptions` instance and
raises `LocalCurrencyChanged`; affected view models subscribe and refresh their
labels/values. `ApplicationThemeService` updates the Avalonia theme variant and
the color resources defined in `App.axaml`.

Theme choices are persisted by enum name in `desktop-settings.json`.
`ApplicationTheme` uses explicit numeric values; append new choices without
renaming, reordering, or reusing existing values. The legacy light `Bootstrap`
palette and the independent `BootstrapDark` custom variant must remain distinct
for saved-setting compatibility.

The eight collection palettes have brand-free persisted names and values 5–12:
ScarletLinen, JadeCircuit, PorcelainSky, OchreCarbon, CrimsonOrbit, IvorySignal,
MidnightHarbor, and CopperField. `ApplicationThemeService.Collection.cs` supplies
their complete palettes using the native Light/Dark variants; no custom variant
is needed. `ThemeControlResources` maps Fluent lightweight colors to semantic
roles in a detached dictionary and removes that complete dictionary before every
theme application, including when a different service instance restores settings. Keep information
blue independently of focus/accent colors. Research, palette choices, and
verification details live in `docs/THEME-COLLECTION.md`.

Infrastructure's `ExchangeRateApiProvider` fetches USD-relative rates from
ExchangeRate-API's free, keyless endpoint (`https://open.er-api.com/v6/latest/USD`).
`Currency:ExchangeRateApiBaseUrl` overrides the HTTPS API base; blank uses the
default. Requests time out after 15 seconds. Desktop registers
`CachedExchangeRateProvider`, which serializes refreshes and reuses valid rates
for strictly less than six hours from `RetrievedAt`, including across restarts.
`DesktopSettingsStore` merges the `ExchangeRates` snapshot through the existing
atomic settings writer; failed saves retain a session cache and pending retry.
Corrupt cache values must not discard valid sibling preferences. Expired or
future-dated cache entries require a fetch; failed refreshes preserve previous
converted amounts and do not silently reuse expired rates. Cancellation rejects
late responses before settings or draft publication. Rate timestamps saved on
records use the source's `UpdatedAt`, distinct from cache retrieval time.
Settings shows cached values and fetch/expiry/source timestamps. Settings and
conversion editors link the required provider attribution. The source publishes
daily; the six-hour interval controls fetching, not publication frequency.
`ExchangeRateSource` lists supported codes (USD, EUR, UAH, PLN, DKK, GBP, CAD,
JPY) independently of rate data. Unsupported conversion currencies must fail;
never synthesize a 1:1 rate. Original-currency choices include all supported
codes independently of the preference, plus assigned historical codes.
`ExchangeRateProviderTests` uses fake HTTP responses, a controlled clock, and
isolated settings/catalog files. Fixed rates exist only in the test project's
`MockExchangeRateProvider`; automated tests must not call the live API.

`CostLocal` and `LocalCurrencyCode` are one saved value throughout kits, tools,
consumables, and maintenance. An amount (including zero) requires an explicit
valid code at the application boundary. Never infer a missing saved code from
preferences; display it as unspecified and require correction before saving.
Preference changes affect new empty drafts and explicit recalculation only.
Existing editors retain the saved pair, including across preference events;
recalculation replaces the amount and code together and preserves the original
purchase amount/currency. Editor formatting must preserve decimal precision.
Summary groups historical local amounts by saved code. Kit grid rows include
the saved currency, and all detail labels use the record's code.

## Import, export, backup, and restore

- `ScalematesCsvImporter` imports the Scalemates "My stash" CSV shape, creates
  missing lookup values, normalizes special source values, and reports row-level
  validation failures. Storage-location/topic fields become plain text in
  `Notes`. Existing-link accounting is used to make repeated imports
  idempotent while preserving legitimate duplicate-link copies from one source
  file.
- Scalemates validation is read-only and shares the import row checks. Import
  commits each kit independently; newly created lookups commit separately and
  may remain after a kit fails. The importer returns immutable partial counts,
  typed row errors, and Completed/Canceled/Failed outcomes for parsing, storage,
  and cancellation stops. Never discard those results or infer rollback from
  cancellation. Kit creation reads its saved details inside the transaction,
  honors cancellation before commit, and reports a completed commit as success.
  The Import page runs validation before saving, supports progress/cancellation
  and CSV error reports through the atomic export-save service, and raises its
  change event for any committed kit or lookup so affected screens refresh.
  Rows without links are skipped by default; importing them requires an explicit
  option warning that retries may duplicate them. Preserve count-based matching
  for linked rows and multiple legitimate copies. Import tests use isolated
  temporary databases, never the active catalog.
- CSV remains a model-kit-only export. Excel combines the same model-kit rows
  with projected Workshop reporting data in `Model Kits`, `Tools`,
  `Tool Maintenance`, `Consumables`, `Tool Consumable Relationships`,
  `Tool Categories`, `Consumable Categories`, and `Storage Locations` sheets.
  Kit columns use `Cost Local` followed by `Local Currency Code` in both formats,
  independent of preferences. Workshop sheets export original purchase values,
  saved USD/EUR/local amounts, the local code, and calculation timestamp.
  Keep the model-kit columns aligned between CSV and Excel; preserve
  stable Workshop IDs needed to understand maintenance and relationships.
  Consumable export adds only photo presence, content type, dimensions, and
  main-image byte length; it never loads or exports BLOB content.
- `ExportFileSaveService` stages local exports in a uniquely named file beside
  the destination, flushes it to disk, closes it, then commits with a same-volume
  rename. Never truncate/delete the destination or fall back to copying over it.
  Honor cancellation before the commit; a committed save remains successful if
  cancellation arrives afterward. The fallback export directory uses no-overwrite
  renames and numbered names on collisions, including concurrent saves. Storage
  providers without a local path are explicitly unsupported: never open their
  write streams, since they do not guarantee atomic replacement. Only a known
  pre-commit local save failure may claim the destination was left unchanged;
  unexpected failures must not make a blanket preservation claim. Export progress
  callbacks must ignore reports queued after completion or cancellation.
  Export tests use temporary directories and isolated databases, never the active
  catalog or the user's Documents export folder.
- Backups use SQLite `VACUUM INTO`, preferring
  `%OneDrive%\StashAndBench\Backups` when OneDrive exists and otherwise using
  the configured fallback folder, which defaults to
  `%LOCALAPPDATA%\StashAndBench\Backups`. Tests that write backups set
  `DatabaseBackupOptions.UseOneDriveWhenAvailable` to `false`; never let backup
  tests write into a user's OneDrive or active application-data folder.
- Restore is an exclusive application operation. Runtime contexts must come
  from the registered `IDbContextFactory<StashAndBenchDbContext>`;
  `CoordinatedDbContextFactory` holds a `DatabaseOperationCoordinator` lease
  until context disposal. Restore rejects new contexts and drains existing
  contexts before touching the active database. Do not bypass this gate with
  direct runtime contexts or SQLite connections outside the restore service.
- Restore snapshots the selected source into a temporary database beside the
  active database, validates migration history, runs the normal startup
  initializer on that copy, and checks the upgraded schema, integrity, and
  foreign keys. This accepts compatible pre-Workshop and pre-photo catalogs
  without modifying the selected source. A safety backup is retained in the
  configured backup folder before checkpointing or replacing the active file.
  Checkpoint result rows must report complete success before deleting sidecars.
  Replacement is atomic; failures report whether the active database is known
  unchanged. Uncertain replacement outcomes require recovery and restart.
- Successful replacement permanently blocks database access in that process,
  including saves from cached singleton editors. The shell displays a blocking
  restart-required surface with the selectable safety-backup path and a Close
  application action. There is no in-process reset of this state. Cancellation
  is honored before replacement; committed replacement returns success even if
  cancellation arrives afterward. Restore tests use temporary databases and
  disable OneDrive backup resolution. The Backup page also supports selecting
  an external `.db` file through `IDatabaseRestoreFileOpenService`.
  Photos and thumbnails are database BLOBs, so the
  same backup/restore operation includes them automatically. Photo replacement
  or deletion may leave free SQLite pages until a later compaction; never run
  `VACUUM` after each photo change.

Do not test restore behavior against the user's active database casually.

## Avalonia conventions

- Compiled bindings are disabled, so the project uses classic binding syntax.
- `App.axaml` loads the base Fluent and DataGrid themes, then merges the
  application design system under `src/StashAndBench.Desktop/UI/Themes`.
  Keep semantic colors in `Colors.axaml`, dimensions in `Metrics.axaml`, shared
  icon paths in `Icons.axaml`, shared pane-gradient geometry in
  `PaneGradients.axaml`, and class-scoped styles in the remaining theme files.
  `AppLeftPaneBackgroundBrush` and `AppMainPaneBackgroundBrush` are the only
  shell pane backgrounds; their six `App*PaneGradient*Color` resources must
  receive deliberate values in every theme and must not be hardcoded in views.
  `BootstrapDarkTheme.axaml` is the isolated dictionary for the custom
  `AppThemeVariants.BootstrapDark` variant, whose fallback is
  `ThemeVariant.Dark`. `ApplicationThemeService` promotes that dictionary's
  semantic brushes, gradient colors, and metrics while selected, then removes
  those overrides before applying another theme. Update every standard palette
  in `ApplicationThemeService` and the Bootstrap Dark dictionary when adding a
  semantic brush or color; use `DynamicResource` for theme-dependent colors and
  metrics, and do not add view-specific literal colors.
- The main shell uses `SplitView`. It is expanded inline at desktop widths and
  becomes a compact overlay below 980 px. Keep navigation icons in
  `UI/FluentIconData.cs`, retain tooltips and accessible names for icon-only
  states, and keep the native platform title bar.
- Page titles and subtitles belong to the main shell. Page views should begin
  with contextual commands, filters, or content and use the shared
  `command-bar`, card, typography, input, and DataGrid style classes rather than
  repeating a page header.
- The shell minimum is 640 by 800 logical pixels, leaving at least three full
  kit rows visible even with expanded filters. The shared STA layout fixture
  checks compact and wide layouts across all themes. Compact navigation and page
  padding use the available logical width; keep all sizing independent of DPI.
  `ResponsiveFormGrid` stacks its declared cells in row/column reading order
  below its breakpoint and restores their original spans at wider sizes. Use
  `ResponsiveManagerGrid` for category/location managers; below 680 logical
  pixels it exposes Existing values/Editor tabs, with Enter/F2/Ctrl+N routes
  into the editor. Long labels and validation feedback must wrap.
- Inventory `FilterPanel` controls start collapsed. Search, primary controls,
  and active filter fields stay visible; sorting and unused secondary filters
  are revealed with the toggle. `ActiveValue` uses non-null presence (including
  nullable false); boolean presets use `IsActive`. Keep the existing kit chips
  and Workshop preset removal controls outside the collapsible area.
- Editor action bars are outside the form's vertical ScrollViewer. Memo stays
  the final data-entry section, immediately before the pinned Cancel/Reset/Save
  bar in logical order. Keep Cancel and Reset enabled during pending work.
- `PageKeyboard` scopes Ctrl+F (search/select all), Ctrl+N (new), F2 (edit), and
  Ctrl+S (save) to the current page's commands and CanExecute guards. It commits
  LostFocus bindings before saving and focuses inline field errors on failure.
  Mark entry fields with `initial-focus`, searches with `search-input`, and
  lookup manager targets with `new-focus`/`edit-focus`. Set accessible names
  and bind field validation to automation help text. `InventoryKeyboard` owns
  Enter into selected details, F6 between inventory/details, and Escape back
  from compact details; preserve native text, popup, and dialog key handling.
- `MessageDialogWindow` is the shared confirmation and error-dialog surface.
  Preserve its safe focus, Enter/Escape, and action-order behavior when changing
  dialogs.
- Keep view state and commands in view models; use code-behind for control-level
  input/selection behavior that is awkward to express through MVVM.
- Use application brush resources from `App.axaml` so controls respond to theme
  changes. Avoid hard-coded foreground/background colors unless they are part of
  a deliberate control treatment.
- Use `WheelComboBox` for the repository's lookup/filter combo boxes. Its custom
  popup wheel handling directly changes the dropdown `ScrollViewer.Offset`; do
  not replace it with a plain ComboBox without rechecking mouse-wheel behavior.
- Desktop filesystem and shell interactions belong behind services such as
  `IImportFileOpenService`, `IExportFileSaveService`, `IExternalLinkService`, and
  `IUserDialogService`.
- Use the exception-aware `IUserDialogService.ShowErrorAsync` overload for
  unexpected UI failures. It logs technical exception details and presents the
  supplied stable message; do not expose raw database or stack details.

## Build, verification, migrations, and publishing

Restore and build:

```powershell
dotnet restore StashAndBench.slnx
dotnet build StashAndBench.slnx -v minimal
```

Run automated tests with:

```powershell
dotnet test StashAndBench.slnx -v minimal
```

The minimum verification for every change is a successful full solution test
run and build plus `git diff --check`. For UI changes, also perform focused
manual verification when it is safe to use the active local database.
`EditorLifecycleTests.Responsive.cs` shares the isolated STA layout fixture;
it verifies minimum-size forms, active filter visibility, accelerators, focus,
all thirteen themes, and 125/150/175/200% DPI rendering with small logical viewports.
Its PNGs are written beside the test assembly, without opening the active catalog.
The same STA fixture runs the directed theme-transition matrix, composites alpha
brushes over sampled gradients for contrast checks, and renders populated pages,
control states, dropdowns, dialogs, and photo previews into `theme-gallery` beside
the test assembly. Its watchdog allows six minutes normally and twelve minutes
when manual screenshot capture is enabled.

The illustrated user manual starts at `docs/UserManual/README.md`.
`ManualCoverage.md` records chapter coverage and the screenshot refresh command.
Set `STASH_AND_BENCH_MANUAL_SCREENSHOTS` to a private staging directory when running
the shared STA layout test to opt into `EditorLifecycleTests.ManualScreenshots.cs`.
It renders real controls with synthetic data in temporary databases and settings;
never capture the active catalog or invoke native pickers for manual assets.
Unset the variable after capture. Keep neutral display paths in Backup, restore
confirmation, and startup recovery while preserving the isolated test storage.
Inspect the PNGs for personal data and copy only reviewed assets into the manual.
The separate website generator reads the chapter order from the manual README.
Keep its relative links and headings stable and exclude the maintainer checklist.

`KitsBrowsingTests` verifies projection SQL, all supported sorts, search/filter
composition, selection races, details, and trash recovery with temporary SQLite
databases. Its Performance test creates 20,000 kits with 4,000-character memos
and reports median query time and managed allocation over five warm runs, plus
view-model load/refresh timings and the streaming kit summary. Summary query
checks also assert that no kit or lookup entities are materialized. Run it
separately for measurements with
`dotnet test StashAndBench.slnx -c Release --filter Category=Performance --logger "console;verbosity=detailed"`.
These timings exclude visual rendering and are observations, not CI thresholds.

For memo-editor changes, explicitly verify both paths: formatting with no
selection inserts and selects a placeholder, while formatting existing selected
text wraps that exact text. Confirm the preview renders `**bold**`, `*italic*`,
and `***bold italic***` with the expected run-level font properties. The shared
STA layout test calls `EditorLifecycleTests.Memo.cs` to verify toolbar selection
capture, keyboard shortcuts, undo/redo, line formatting, length boundaries,
preview safety/theme resources, and compact layout without opening a catalog.

Running the app uses the real database under `%LOCALAPPDATA%` and may apply
migrations or seed data. Do not use `dotnet run` as a throwaway smoke test when
the change could mutate data; ask before exercising destructive workflows.

Create a migration with `dotnet-ef` 11.x and the Infrastructure project as both
target and startup:

```powershell
dotnet ef migrations add <MigrationName> `
  --project src/StashAndBench.Infrastructure `
  --startup-project src/StashAndBench.Infrastructure `
  --context StashAndBenchDbContext `
  --output-dir Persistence/Migrations
```

Publish the configured Windows build with:

```powershell
dotnet publish src/StashAndBench.Desktop/StashAndBench.Desktop.csproj `
  -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

Website updates use `.github/workflows/website.yml` to dispatch a stable
`vX.Y.Z` tag to the separate website repository. For releases created with
`GITHUB_TOKEN`, call the same workflow explicitly after publishing. Keep the
site credential in Actions secrets, send only the tag, and retry from an existing
release. See `docs/windows-publishing.md` for the asset contract and recovery.

For theme changes, verify runtime switching from every existing option to the
changed theme and back, then verify startup restoration with isolated
application data. Exercise the shell, form controls, DataGrids, dialogs,
flyouts, Markdown preview, focus, disabled, validation, and selection states
without using the active user database.

## Working practices

- GitHub issue forms live in `.github/ISSUE_TEMPLATE/`. Bug reports use the
  `bug` label and feature requests use `enhancement`. Keep blank issues disabled
  in `config.yml`. GitHub still offers them to users with write access or higher.
  Keep `BugReportLink`, `SettingsPage.axaml` and `README.md` aligned with the
  form filenames. Only the Settings bug link prefills `app-version` and
  `windows-version`. Keep those query keys aligned with the form field IDs.
  Exclude build metadata, paths and catalog data from the link. Keep public
  examples fictional and ask for redacted excerpts instead of catalogs or backups.
- `AGENTS.md` is a living document. Whenever a task changes the project's
  tools, dependencies, architecture, workflows, commands, conventions,
  structure, or direction, review the relevant `AGENTS.md` files and update
  them as part of the same task. Remove obsolete guidance and do not wait for a
  separate request. Do not edit an unchanged file merely to create a
  documentation diff.
- Inspect `git status` and the relevant diff before editing. Preserve unrelated
  user changes; the worktree is often intentionally dirty.
- Prefer the smallest change consistent with the existing layer and UI pattern.
- Use explicit constructors for non-record classes, including test helpers.
  DI registration methods use C# 14 `extension(IServiceCollection services)`
  blocks. Name configuration options constructor parameters `options`.
- Inject `TimeProvider` for timestamps, debounce delays, expiration, and elapsed
  durations. Preserve local time for backup/export filenames and Summary text,
  and UTC for exchange-rate/persistence timestamps and thumbnail idle expiry.
  Tests use `TestTimeProvider` or another controlled provider and advance timers
  explicitly; real watchdog deadlines and performance measurements are separate
  from the behavior under test.
- Keep package versions in `Directory.Packages.props`; project files should use
  versionless `PackageReference` items.
- Preserve async APIs and pass cancellation tokens through application,
  persistence, import/export, and backup flows.
- Keep validation at the application boundary and mirror important validation
  messages in the desktop editor for immediate feedback.
- If a change affects persisted or exported data, verify the full end-to-end
  path rather than stopping after compilation.
- Do not hand-edit generated migration designer files or the model snapshot
  except as part of a deliberate migration workflow.
