# Model Kit Manager User Manual Coverage Specification

## Purpose and investigation basis

This document originated as the Phase 1 coverage specification for the Phase 2 end-user manual. It remains the implementation-audit and screenshot-planning record rather than the manual itself. Phase 2 corrections discovered while writing the manual are recorded here. Its purpose is to define what the manual must explain, which application surfaces are genuinely reachable by an end user, which terminology it must use, and which screenshots should be captured.

The inventory was prepared from the current checkout, including its uncommitted changes, by tracing the Avalonia navigation shell, every AXAML view and dialog, view-model commands, application services, persistence behavior, import/export contracts, settings, and focused tests. The solution was also restored through the test/build process: all 180 automated tests passed and the full solution built successfully. The desktop application was not launched against the user's active local database, so observations that depend on rendered layout, native Windows pickers, or live focus behavior are called out in Section 12.

Reachability classifications used throughout:

- **Confirmed user-facing** — a visible navigation item, button, row action, or application-driven dialog reaches the surface in the current source.
- **Conditionally user-facing** — reachable only when a record, file, configuration state, or error condition makes the action available.
- **Internal/not user-facing** — registered or implemented code with no current user route, or developer-only infrastructure.
- **Unclear** — source suggests a behavior, but its actual rendered or platform-specific behavior needs interactive verification.

## 1. Application overview

Model Kit Manager is a local-first Windows desktop application for cataloging scale-model kits and workshop supplies. It stores its working data in a local SQLite database and has no user account, web server, cloud database, or automatic online synchronization.

The application covers three broad jobs:

1. Maintain a scale-model kit collection, including status, reference data, purchase details, converted costs, external links, and Markdown-formatted memos.
2. Maintain workshop inventories for durable tools and consumables, including categories, locations, costs, maintenance, stock and expiration state, a primary consumable photo, and informational tool-consumable relationships.
3. Import, export, back up, restore, and configure the local application.

The main window is titled **Model Kit Manager**. Its left navigation is grouped exactly as follows:

- **COLLECTION:** Kits, Summary, Add Kit, Lookups
- **WORKSHOP:** Tools, Consumables, Maintenance Due, Low Stock
- **UTILITIES:** Import, Export, Backup, Settings

The current page title and subtitle appear in the shell rather than inside individual pages. At desktop widths the navigation stays open beside the content. Below approximately 980 pixels it becomes a compact overlay. Kit, tool, and consumable list/detail layouts become compact below approximately 720 pixels, showing one pane at a time.

The footer shows **Ready** and the active database path. The standard database location is:

    %LOCALAPPDATA%\ModelKitManager\model-kits.db

Theme and local-currency choices are stored separately at:

    %LOCALAPPDATA%\ModelKitManager\desktop-settings.json

The application creates or upgrades the database at startup and seeds missing default reference values. It seeds common scales, manufacturers, kit kinds, tool categories, and consumable categories. It does not seed sellers or storage locations.

The future manual should introduce the shell, local-storage model, and backup responsibility before explaining individual features. It should explicitly distinguish saved cost conversions from live exchange-rate conversion: the current application uses fixed mock rates and does not call a live exchange-rate service.

## 2. UI inventory

| Screen/View/Dialog | User-facing name | How reached | Purpose | Important actions | Reachability classification | Proposed manual section |
| --- | --- | --- | --- | --- | --- | --- |
| MainWindow | Model Kit Manager | Start the application | Hosts navigation, page title/subtitle, content, and database-path status | Toggle navigation; choose any primary page | Confirmed user-facing | Getting oriented |
| KitsPage | Kits | COLLECTION > Kits; save/cancel from kit editor; kit summary navigation | Browse, filter, sort, inspect, edit, and trash kits | Refresh; Add kit; Clear all; View details; Edit kit; Move to trash; open external link | Confirmed user-facing | Managing kits |
| AddKitPage with KitEditForm | Add Kit / Edit Kit | COLLECTION > Add Kit; Kits > Add kit; double-tap or Edit kit on an existing row | Create or update a kit using the shared editor | Reload lookups; recalculate currencies; format/preview memo; Reset; Cancel; Create Kit/Save Changes | Confirmed user-facing | Adding and editing kits |
| Kit detail pane inside KitsPage | Selected kit name | Select a kit row; View details in compact layout | Show full kit metadata, converted costs, external link, and rendered memo | Back to list at compact width; link opening and editing remain row actions | Conditionally user-facing | Viewing kit details |
| SummaryPage | Summary | COLLECTION > Summary | Show collection totals, cost summaries, breakdowns, and actionable workshop counts | Refresh; open filtered Tools, Maintenance Due, or Consumables views from cards | Confirmed user-facing | Using the summary |
| LookupsPage | Lookups | COLLECTION > Lookups | Manage kit manufacturers, scales, sellers, and kit types/kinds | Select lookup type; Show inactive; Refresh; New value; Add/Save; Clear; Deactivate/Reactivate | Confirmed user-facing | Managing kit reference data |
| ToolsPage | Tools | WORKSHOP > Tools; return from tool/category/maintenance/relationship editors; Summary card | Browse, filter, sort, inspect, edit, and delete tools | Manage categories; Refresh; Add tool; Clear all; View; Edit; Delete; open product URL | Confirmed user-facing | Managing tools |
| Tool detail pane inside ToolsPage | Selected tool name | Select a tool row; View in compact layout; open a tool from Maintenance Due or a relationship | Show overview, purchase data, notes, linked consumables, maintenance summary, and history | Back; Add relationship; edit/remove/open relationship; Add/edit/delete maintenance; open product URL; tool editing remains a row action | Conditionally user-facing | Viewing tool details |
| ToolEditPage | Add Tool / Edit Tool | Tools > Add tool; double-tap or Edit on a tool | Create or update a tool | Recalculate using preferred currency; Reset; Cancel; Add tool/Save changes | Confirmed user-facing | Adding and editing tools |
| ToolCategoriesPage | Tool Categories | Tools > Manage categories | Manage tool category names, descriptions, order, and active state | Back to tools; Refresh; New; Add/Save; Delete | Confirmed user-facing | Managing workshop categories |
| MaintenanceDuePage | Maintenance Due | WORKSHOP > Maintenance Due; Summary > Maintenance due; maintenance editor return | Find tracked tools that are overdue, due today, or due within 30 days | Refresh; filter; Clear all; Open tool | Confirmed user-facing | Managing maintenance |
| MaintenanceEditPage | Add Maintenance / Edit Maintenance | Selected tool details > Add maintenance or Edit history row | Add or change one maintenance record | Recalculate using preferred currency; Reset; Cancel; Add record/Save changes | Conditionally user-facing | Recording maintenance |
| ConsumablesPage | Consumables / Low Stock | WORKSHOP > Consumables; WORKSHOP > Low Stock; Summary stock/expiration cards; relationship navigation | Browse, filter, sort, inspect, edit, and delete consumables | Low stock; Categories; Refresh; Add consumable; Clear all; View; Edit; Delete; stock quick actions; open URL | Confirmed user-facing | Managing consumables |
| Consumable detail pane inside ConsumablesPage | Selected consumable name | Select a row; View in compact layout; open a consumable from a tool relationship | Show photo, overview, stock, purchase/lifecycle data, notes, and related tools | Back; preview photo; quick stock changes; Add/edit/remove/open relationship; open URL; consumable editing remains a row action | Conditionally user-facing | Viewing consumable details |
| ConsumableEditPage | Add Consumable / Edit Consumable | Consumables > Add consumable; double-tap or Edit on a consumable | Create or update a consumable and its optional primary photo | Change tracking mode; Recalculate using preferred currency; Select/Replace/Remove/Open photo; Reset; Cancel; Add consumable/Save changes | Confirmed user-facing | Adding and editing consumables |
| ConsumablePhotoPreviewWindow | [Consumable name] photo | Consumable editor or details > Open preview/Open larger preview | Display the processed primary image at a larger size | Close; Enter/Escape | Conditionally user-facing | Managing consumable photos |
| ConsumableCategoriesPage | Consumable Categories | Consumables > Categories | Manage consumable category names, descriptions, order, and active state | Back to consumables; Refresh; New; Add/Save; Delete | Confirmed user-facing | Managing workshop categories |
| ToolConsumableRelationshipEditPage | Add Relationship / Edit Relationship | Tool or consumable details > Add relationship or Edit relationship | Create or edit an informational link between one tool and one consumable | Search/select candidate; Refresh; choose type; enter notes; Cancel; Add relationship/Save relationship | Conditionally user-facing | Relating tools and consumables |
| ImportPage | Import | UTILITIES > Import | Import a Scalemates “My stash” CSV into the kit collection | Select Scalemates CSV; choose imported status; Import selected file; review result/errors | Confirmed user-facing | Importing kits |
| ExportPage | Export | UTILITIES > Export | Export kits to CSV or kits plus Workshop data to Excel | Export to Excel; Export to CSV; review saved path/status | Confirmed user-facing | Exporting data |
| BackupPage | Backup | UTILITIES > Backup | Create database snapshots and restore a selected backup | Back up database/Back up to OneDrive; Refresh backups; select backup; Restore selected backup | Confirmed user-facing | Backing up and restoring |
| SettingsPage | Settings | UTILITIES > Settings | Change the application theme and local currency | Select theme; select local currency | Confirmed user-facing | Personalizing the application |
| MessageDialogWindow | Varies: confirmation, error, or information title | Opened by destructive actions and application errors | Ask for confirmation or communicate an error/information state | Confirm/cancel or OK; Enter/Escape | Conditionally user-facing | Confirmations and troubleshooting |
| KitDetailsViewModel without mapped view | No user-facing standalone name | No navigation route or App data template | Legacy/unused standalone details model; actual details are embedded in KitsPage | None | Internal/not user-facing | Excluded functionality |
| Native Windows open/save picker | Select Scalemates stash export / Save model kit export / Select consumable photo | Import, export, or consumable photo actions | Choose a source or destination file | Select, save, overwrite, or cancel | Conditionally user-facing | Importing, exporting, and photos |

## 3. Feature inventory

### 3.1 Shell and navigation

- **Location:** main window and left navigation.
- **User-visible terms:** Model Kit Manager, COLLECTION, WORKSHOP, UTILITIES, Ready, Database.
- **Capabilities:** navigate to all primary pages; display contextual titles/subtitles; collapse or overlay the navigation at narrow widths.
- **Constraints:** hidden editors are not direct sidebar destinations; navigation between lists and editors is application-controlled.
- **Related workflows:** every workflow begins in the shell; compact behavior affects the list/detail instructions.

### 3.2 Kit collection

- **Location:** Kits, Add Kit/Edit Kit, kit details pane.
- **Capabilities:** search by kit name; filter by manufacturer, status, scale, kit type, seller, external-link presence, and inclusion of trashed items; sort; create, edit, view, and move a kit to trash; open HTTP/HTTPS links; write and preview Markdown memos.
- **List terminology:** Name, Manufacturer, Code, Scale, Kind, Status, Bought, Seller, Original Cost, USD, EUR, the configured local currency, External, Actions.
- **Status terms:** Wishlist, Preordered, In Transit, Backlog, Stash, Started, On Hold, Completed, For Sale, Sold, Reserved for Kitbash, Trashed.
- **Important constraints:** the **Trashed** option means “include trashed” rather than “show only trashed.” To see only trashed kits, include trashed and also select status **Trashed**. Moving to trash is a status change, not permanent deletion. Recovery is done by finding the trashed kit, editing it, and selecting a different status.
- **Related features:** Lookups supply manufacturer, scale, seller, and kind; Summary counts kits and saved costs; import creates kits; export and backup include them.

### 3.3 Kit editor and currency conversion

- **Location:** Add Kit/Edit Kit.
- **Sections and fields:** Basic information (Name, Status, Manufacturer, Manufacturer Code, Scale, Kit type/kind, External link); Purchase (Bought date, Seller, original and converted costs, rate timestamp); Memo.
- **Capabilities:** reload lookup lists; calculate USD, EUR, and local-currency values; reset; save; preview formatted memo.
- **Important constraints:** Name, Manufacturer, Scale, Kit type, Status, original cost amount, and original currency are required in the desktop editor. The original cost label is not currently marked with an asterisk even though validation requires it. Converted cost fields are saved values rather than continuously recalculated values.
- **Rate behavior:** the current provider uses fixed rates, not live network rates. Changing Settings > Local currency affects new empty local amounts and explicit future calculations. Existing amounts retain their saved currency labels. The user must use **Recalculate using preferred currency** when a new saved conversion is wanted.
- **Reset behavior:** editing reset reloads the stored kit. Adding reset clears the form, while the next new entry may remember the last successfully used manufacturer, scale, and seller. New status defaults to **Stash**.

### 3.4 Markdown memo and notes editor

- **Location:** kit Memo; tool and consumable Notes.
- **User-visible terms:** Write, Preview, Bold, Italic, Heading, Bulleted list, Numbered list, Link, Inline code, Nothing to preview.
- **Capabilities:** format a current selection or insert a selected placeholder using the toolbar or keyboard shortcuts; switch between compact full-width Write/Preview tabs; show a live character counter and native Avalonia preview; render headings, paragraphs, preserved line breaks, emphasis, lists, safe links, and inline code.
- **Interaction details:** Bold, Italic, and Inline code wrap selected text. With no selection they insert and select a placeholder. Heading and list actions operate on selected lines. Link inserts a Markdown label and an HTTP placeholder, selecting the part the user is expected to edit.
- **Constraints:** content is limited to 4,000 characters. Toolbar or keyboard formatting that would exceed the limit leaves text/selection unchanged and shows inline feedback with the excess character count. Raw HTML, active images, tables, task lists, and other unsupported constructs are not interactive rich content.
- **Related features:** details panes render saved content; CSV/Excel export writes the raw Markdown source.

### 3.5 Summary and actionable counts

- **Location:** Summary.
- **Capabilities:** show active-kit totals, Stash, in-progress, and completed counts; display saved USD/EUR/local totals, missing-cost counts, status/kind/scale breakdowns, and original totals by currency; show actionable Workshop counts.
- **Workshop card terms:** Active tools, Maintenance due, Broken tools, Low stock, Out of stock, Expired, Expiring soon.
- **Constraints:** active kits exclude Trashed. “In progress” combines Started and On Hold. Active tools exclude Retired, Sold, and Discarded. Totals use saved converted amounts and do not fetch rates.
- **Related workflows:** selecting Workshop counts opens the corresponding filtered inventory page.

### 3.6 Kit lookups

- **Location:** Lookups.
- **Types:** Manufacturers, Scales, Sellers, Kit Types / Kinds.
- **Capabilities:** list active/inactive values, create or rename values, deactivate, and reactivate.
- **Constraints:** trimmed names are required, at most 100 characters, and unique without regard to case. There is no permanent-delete command. Inactive values remain on existing records but are normally omitted from new-record selectors.
- **Ordering:** scale lists use modeling-scale order where valid forms such as 1/35 and 1:72 are ordered by denominator. Invalid or empty scale text follows in deterministic text order.
- **Related features:** kit filters and editor choices reload when lookup data changes.

### 3.7 Tool inventory

- **Location:** Tools, Tool details, Add/Edit Tool.
- **Capabilities:** debounced search across name, manufacturer, product code, description, and notes; filter by category, manufacturer, status, condition, and storage location; favorite-only and descending options; sort; create, edit, view, and delete.
- **Sort terms:** Name, Category, Manufacturer, Purchase date, Status, Condition, Next maintenance.
- **Status terms:** Available, In use, Loaned, Under maintenance, Broken, Retired, Sold, Discarded.
- **Condition terms:** New, Excellent, Good, Worn, Damaged.
- **Editor fields:** name, category, manufacturer, product code, description, quantity, storage, status, condition, purchase/seller/cost, URL, serial number, warranty expiration, favorite, maintenance tracking, and Markdown notes. The details pane reports warranty as Active, Expired, or Unknown.
- **Important constraints:** quantity is an integer of at least one; category is required; URLs must be absolute HTTP/HTTPS; warranty expiration cannot precede purchase date. Deleting a tool is permanent, cascades its maintenance and relationship rows, and preserves linked consumables.
- **Related features:** categories, maintenance, relationships, cost conversion, Summary.

### 3.8 Workshop categories and storage locations

- **Location:** Tools > Manage categories; Consumables > Categories; selectors throughout Workshop.
- **Capabilities:** create, edit, activate/deactivate, order, and delete tool or consumable categories.
- **Fields:** Name, Description, Sort order, Active.
- **Constraints:** category name is required, unique without regard to case, and at most 100 characters; description is at most 1,000 characters; sort order must be an integer. A referenced category cannot be deleted. Inactive categories are retained on assigned records and omitted from normal new choices.
- **Storage locations:** Workshop > Storage Locations and Manage beside either editor's location field provide name/description search and create/edit/delete operations with Name, Description, Sort order, and Active. Names are case-insensitively unique. Both inventories share the same flat lookup; assigned inactive locations remain in editors and filters. Returning to an editor preserves its draft and applies the selected active location. Deletion clears assignments without deleting inventory records, maintenance, relationships, or photos.
- **Related features:** tool and consumable filtering/editing and Excel export.

### 3.9 Tool maintenance

- **Location:** tool details, Add/Edit Maintenance, Maintenance Due.
- **Capabilities:** add, edit, list, and permanently delete maintenance history; record costs; filter a due list; open the relevant tool.
- **Maintenance type terms:** Cleaning, Inspection, Lubrication, Calibration, Part replacement, Repair, Filter replacement, Other.
- **Due-state terms:** Not tracked, No schedule, Overdue, Due today, Upcoming.
- **Important rules:** the active maintenance record is the one with the latest maintenance date; same-date ties use the greatest record ID. Only that record's next-maintenance date drives due state. Maintenance Due includes tracked tools that are overdue, due today, or due within the inclusive next 30 days. Not-tracked and no-schedule tools are excluded.
- **Editor fields:** maintenance date/type, description, parts replaced, performed by, next date, original/converted cost, and notes.
- **Constraints:** next maintenance cannot precede the maintenance date. Deleting history is irreversible.
- **Related features:** Tools filter/sort, Summary, local date and currency settings.

### 3.10 Consumable inventory and stock

- **Location:** Consumables, Low Stock, consumable details, Add/Edit Consumable.
- **Capabilities:** search; filter by category, manufacturer, tracking mode, stock status, location, and expiration; sort; use predefined low/out-of-stock views; create, edit, view, delete; apply quick stock changes.
- **Tracking terms:** Exact quantity, Approximate level, Not tracked.
- **Approximate levels:** Full, High, Half, Low, Empty, Unknown.
- **Stock states:** Not tracked, Unknown, In stock, Low stock, Out of stock.
- **Expiration states:** No expiration date, Valid, Expiring soon, Expired.
- **Exact-stock rules:** zero is Out of stock; a positive quantity strictly below the minimum is Low stock; a positive quantity at/above minimum, or positive with no minimum, is In stock; missing or invalid data is Unknown.
- **Approximate-stock rules:** Empty is Out of stock; Low is Low stock; Full, High, and Half are In stock; missing/Unknown is Unknown. Not tracked is always Not tracked.
- **Expiration rules:** a date before the local day is Expired; today through 30 days from today inclusive is Expiring soon; later is Valid.
- **Quantity units:** Pieces, Packs, Sheets, Rolls, Bottles, Tubes, Milliliters, Grams.
- **Quick actions:** exact stock supports **+1**, **-1**, **Use one**, and a **Set quantity** entry followed by **Set**; approximate stock supports selecting a level and **Set level**. These update current state but deliberately create no stock-history record.
- **Predefined-view distinction:** sidebar **Low Stock** selects only the Low stock state. The page button **Low stock** and checkbox **Low or out of stock** select both low and out-of-stock items.
- **Important constraints:** tracking-mode-specific values are preserved while another mode is selected. Deleting a consumable is permanent, removes its photo and relationship rows, and preserves linked tools.
- **Related features:** photos, categories, relationships, Summary, export, backup.

### 3.11 Consumable photos

- **Location:** Add/Edit Consumable and consumable details.
- **Capabilities:** select or replace one primary image, preview it, mark it for removal, and save it atomically with the consumable. Details show a thumbnail/main image and can open a larger preview.
- **Supported sources:** JPEG, PNG, and WebP; one file at a time. Animated images are rejected.
- **Default limits:** 20 MB source file, 40 million decoded pixels, 1,920-pixel longest stored edge, 5 MB stored main image, 256-pixel thumbnail edge, and 256 KB thumbnail.
- **Processing:** orientation is normalized, oversized images are reduced without upscaling, metadata is not retained, and processed main/thumbnail images are stored in the database.
- **Save semantics:** replace/remove is pending until **Save changes**. Reset restores the stored edit state; Cancel discards pending photo changes. A new consumable's processed image remains in memory until the record saves successfully.
- **Related features:** database backup includes image BLOBs; Excel includes only photo metadata, never image content.

### 3.12 Tool-consumable relationships

- **Location:** tool details and consumable details.
- **Relationship terms:** Required, Replacement part, Recommended, Compatible.
- **Capabilities:** add, edit type/notes, remove, and navigate to the opposite endpoint. Add mode provides debounced projected candidate search limited to 50 rows.
- **Constraints:** the same tool-consumable pair may have different relationship types, but an exact pair-and-type duplicate is rejected. Editing to a colliding type is also rejected. Removing a relationship never deletes either endpoint.
- **Behavioral boundary:** links are informational. Required links can summarize stock prominently, but relationships do not reserve, purchase, or automatically change consumable stock.
- **Related features:** delete warnings count distinct linked endpoints; Excel exports relationships with stable IDs.

### 3.13 Scalemates CSV import

- **Location:** Import.
- **Capabilities:** choose a Scalemates stash CSV, select the default imported kit status, create missing lookup values, import valid rows, skip identifiable prior link copies, and show row-level errors.
- **Initial status choice:** Backlog.
- **Required headers:** Scale, Title, Brand, Number, Topic, Type, Price, Bought on, Bought at, Location, Room, Shelf, Box, Link.
- **Visible mapping:** Title to Name; Brand to Manufacturer; Number to Manufacturer Code; Scale to Scale; Type to Kit Kind; Price to original/matching currency cost; Bought on to Bought Date; Bought at to Seller; Link to External Link. Topic/location/room/shelf/box information is appended to Notes.
- **Special values and formats:** **No** in Scale becomes empty. Price is blank or a three-letter currency plus a nonnegative invariant amount. Bought date is blank, 0000-00-00, or yyyy-MM-dd.
- **Idempotence boundary:** external links are compared without regard to case and used for count-based already-imported detection. Rows without a link cannot be reliably recognized as already imported.
- **Result terms:** Rows read, Imported, Already imported, Invalid, CSV row, Reason.
- **Related features:** imports only model kits, not Workshop records or photos.

### 3.14 Export

- **Location:** Export.
- **Capabilities:** export model kits to CSV, or model kits and Workshop data to a multi-sheet Excel workbook.
- **Excel sheet names:** Model Kits, Tools, Tool Maintenance, Consumables, Tool Consumable Relationships, Tool Categories, Consumable Categories, Storage Locations.
- **Important boundaries:** export includes trashed kits and all Workshop records. CSV is model-kit-only. Consumable export reports Has Photo, content type, dimensions, and byte length but never exports photo BLOBs.
- **Destination behavior:** the save picker suggests a timestamped model-kits filename. If a picker is unavailable, the application uses a Model Kit Manager Exports folder beneath Documents, or an application-directory fallback.
- **Related features:** raw Notes/Markdown is exported; stable Workshop IDs make maintenance and relationship rows interpretable.

### 3.15 Backup and restore

- **Location:** Backup.
- **Capabilities:** create a complete SQLite snapshot, list database files in the configured backup destination, browse for an external backup, create a safety backup, validate and restore a selected database, and enforce restart before further database work.
- **Destination behavior:** OneDrive\ModelKitManager\Backups is preferred only when the OneDrive environment/folder is available; otherwise the fallback is normally %LOCALAPPDATA%\ModelKitManager\Backups.
- **Backup content:** all database content, including kit/Workshop data and consumable images. The separate desktop-settings.json file is not included.
- **Restore boundaries:** top-level .db files in the displayed backup folder are listed; Restore from file… also selects backups elsewhere. Restore rejects the active database itself, non-database files, corrupt or incompatible schemas, unsupported migration histories, and invalid relationships. Compatible older databases are upgraded and validated on a staged copy before replacement.
- **Safety behavior:** restore blocks new database work, drains existing contexts, validates the staged copy, retains a safety backup, verifies a complete checkpoint, removes sidecars, and atomically replaces the active file. The shell and persistence layer require restart after replacement; cached editors cannot write. Cancellation before replacement retains the current catalog and any completed safety backup. Uncertain replacement failures require recovery and restart.
- **Related features:** settings must be re-created separately if lost; restoring affects the local catalog, including photos.

### 3.16 Appearance and currency settings

- **Location:** Settings.
- **Themes:** Light, Dark, Standard Windows colors, Bootstrap-like colors, Bootstrap Dark.
- **Local currencies:** UAH Ukrainian hryvnia, PLN Polish zloty, DKK Danish krone, GBP British pound, CAD Canadian dollar, JPY Japanese yen, USD US dollar, EUR Euro. Currencies outside this fixed-rate list are unsupported for conversion or preferences.
- **Behavior:** selection is applied and persisted immediately; there is no Save or Apply button.
- **Constraints:** local currency sets the target of future explicit recalculations. Historical amounts retain their saved codes; Summary groups local totals by code. Read/write failures for the settings file are not surfaced by a dedicated user dialog.
- **Related features:** every editor with cost fields, list/detail local-cost columns, Summary, and theme-aware Markdown rendering.

## 4. Workflow inventory

### 4.1 Start and navigate the application

- **Entry point:** launch Model Kit Manager.
- **Steps:** wait for startup database initialization; identify the COLLECTION, WORKSHOP, and UTILITIES groups; select a destination; use the navigation toggle when the sidebar is compact.
- **Result:** the selected page title/subtitle and content replace the main pane; the active database path remains visible in the footer.
- **Special conditions:** the database may be created, migrated, and seeded synchronously during startup. A failed startup has no separately inventoried recovery screen.
- **Related features:** Settings, Backup, all primary workflows.

### 4.2 Find and inspect a kit

- **Entry point:** COLLECTION > Kits.
- **Steps:** type in **Search by name**; optionally choose Manufacturer, Status, Scale, Kit type, Seller, External link, Sort by, Descending, or Trashed; select a row.
- **Result:** results update after a short debounce and the selected kit's full details appear beside the list, or after **View details** at compact width.
- **Special conditions:** **Trashed** includes trashed rows in addition to normal rows. Use status **Trashed** to isolate them.
- **Related features:** open external link, edit, move to trash, clear filters.

### 4.3 Add a kit

- **Entry point:** COLLECTION > Add Kit or Kits > Add kit.
- **Steps:** complete Name, Status, Manufacturer, Scale, Kit type/kind, original amount/currency, and any optional fields; select Seller if applicable; use **Recalculate using preferred currency** if converted values are wanted; write/preview Memo; choose **Create Kit**.
- **Result:** the kit is saved and the application returns to/reloads Kits.
- **Validation:** see Sections 6.2 and 6.3. Save failure remains in the editor and displays validation or an error dialog.
- **Special conditions:** New status defaults to Stash. Last-used manufacturer, scale, and seller may be remembered after a successful prior creation.
- **Related features:** Lookups, memo formatting, currency settings.

### 4.4 Edit, reset, trash, and recover a kit

- **Entry point:** double-tap a Kits row or select its **Edit kit** row action.
- **Steps:** change fields and **Save Changes**; use **Reset** to reload stored values; use **Cancel** to return without saving.
- **Result:** successful save returns to the refreshed Kits page.
- **Trash:** choose **Move to trash**; confirm **Move kit to trash**. The status becomes Trashed.
- **Recover:** enable Trashed, optionally filter status Trashed, edit the record, select a non-Trashed status, and save.
- **Confirmation:** `Move "[kit name]" to trashed kits? You can show trashed kits from the filter bar.`
- **Special conditions:** there is no permanent kit-delete workflow.

### 4.5 Format and preview a memo or notes field

- **Entry point:** Kit Memo or Tool/Consumable Notes in an editor.
- **Steps:** select existing text and choose a toolbar action, or place the caret and choose an action to insert a placeholder; edit in **Write** and inspect **Preview**.
- **Result:** Markdown source is saved with the record and rendered in its details pane.
- **Special conditions:** formatting is capped by the 4,000-character field limit; an insertion that would exceed it preserves text/selection and explains the excess inline. Formatting and Write/Preview tab changes preserve native undo/redo. Safe HTTP/HTTPS links can be opened from rendered content.
- **Related features:** export preserves source Markdown.

### 4.6 Manage kit reference data

- **Entry point:** COLLECTION > Lookups.
- **Steps:** select Manufacturers, Scales, Sellers, or Kit Types / Kinds; toggle **Show inactive** if necessary; choose **New value** or select a row; enter/edit the name; Add/Save; use Deactivate/Reactivate when appropriate.
- **Result:** active choices become available to kit filters/editors after reload; assigned inactive values remain visible on existing kits.
- **Confirmation:** deactivation explains that existing kits keep the value while new selections omit it; reactivation explains that it returns to selectors.
- **Special conditions:** duplicates ignoring case are rejected; there is no delete command.

### 4.7 Use Summary to open focused work

- **Entry point:** COLLECTION > Summary.
- **Steps:** review collection/cost breakdowns; select an actionable Workshop card.
- **Result:** Tools, Maintenance Due, or Consumables opens with the corresponding active, broken, stock, or expiration preset.
- **Special conditions:** cost totals are based on saved conversions; refreshing does not fetch live rates.

### 4.8 Find and inspect a tool

- **Entry point:** WORKSHOP > Tools.
- **Steps:** search or filter Category, Manufacturer, Status, Condition, Storage location; optionally select Favorites, Sort by, or Descending; select a row.
- **Result:** overview, notes, purchase data, linked consumables, maintenance summary, and history appear in details.
- **Special conditions:** double-tap edits; compact width requires View/Back pane switching.
- **Related features:** product link, category manager, maintenance, relationships.

### 4.9 Add or edit a tool

- **Entry point:** Tools > Add tool, or Edit/double-tap an existing tool.
- **Steps:** enter required name/category/quantity/status/condition; add optional maker, purchase, lifecycle, and notes data; choose **Track maintenance** if due tracking is wanted; recalculate costs if needed; Add/Save.
- **Result:** the tool is stored and selected/reloaded on Tools.
- **Validation:** see Section 6.5.
- **Special conditions:** defaults are quantity 1, Available, Good, not favorite, and maintenance tracking off.

### 4.10 Delete a tool

- **Entry point:** the **Delete tool** action on a Tools row.
- **Steps:** choose Delete; review linked-consumable count when present; confirm.
- **Result:** the tool, its maintenance records, and its relationship rows are permanently removed; consumable records remain.
- **Confirmation:** `Delete "[tool name]" and its maintenance history?` followed, when applicable, by the number of linked consumables and an explanation that consumables remain, then **This cannot be undone.**
- **Special conditions:** cancellation changes nothing.

### 4.11 Manage tool or consumable categories

- **Entry point:** Tools > Manage categories or Consumables > Categories.
- **Steps:** refresh; choose New or select a row; enter Name, Description, Sort order, Active; Add/Save; choose Delete only for an unused category.
- **Result:** active categories are available to their inventory editor/filter. Deleted unused categories disappear permanently.
- **Confirmation:** delete asks `Delete "[category name]"? This cannot be undone.`
- **Special conditions:** deleting a referenced category is blocked with an explanation that it is used by one or more tools/consumables.

### 4.12 Record, edit, or delete maintenance

- **Entry point:** selected Tool details.
- **Steps:** choose Add maintenance, or Edit on a history row; enter date, type, description, optional parts/performer/next date/cost/notes; save. To remove history, choose Delete and confirm.
- **Result:** history reloads newest first and the active due summary is recalculated from the newest dated record.
- **Confirmation:** delete identifies the yyyy-MM-dd maintenance date and tool, and says it cannot be undone.
- **Special conditions:** an older record's next date does not drive the active schedule. Same-date records are resolved by record ID.
- **Related features:** Maintenance Due and Summary refresh.

### 4.13 Work the Maintenance Due list

- **Entry point:** WORKSHOP > Maintenance Due or Summary > Maintenance due.
- **Steps:** filter Due status, Tool category, and Maintenance type; choose **Open** for a row.
- **Result:** the relevant tool opens in Tools details.
- **Special conditions:** list membership requires Track maintenance plus an active next date no later than 30 days from local today. No-schedule and not-tracked tools are absent.

### 4.14 Find and inspect a consumable

- **Entry point:** WORKSHOP > Consumables or WORKSHOP > Low Stock.
- **Steps:** search; filter Category, Manufacturer, Tracking mode, Stock status, Storage, Expiration; select Sort/Descending or **Low or out of stock**; select a row.
- **Result:** photo, notes, stock, lifecycle/purchase information, quick actions, and related tools appear.
- **Special conditions:** sidebar Low Stock and the page's low/out-of-stock preset have different scope as described in Section 3.10.

### 4.15 Add or edit a consumable

- **Entry point:** Consumables > Add consumable, or Edit/double-tap an existing row.
- **Steps:** enter required Name and Category; choose Tracking mode; complete its visible stock fields; add optional location, seller, cost, lifecycle, photo, and notes; Add/Save.
- **Result:** consumable and any pending processed photo save together, then Consumables reloads.
- **Validation:** see Section 6.7.
- **Special conditions:** switching tracking mode preserves values in inactive sections. New defaults are Not tracked, current quantity 0, Pieces, and approximate Unknown.

### 4.16 Adjust consumable stock quickly

- **Entry point:** selected consumable details.
- **Exact tracking steps:** choose **+1**, **-1**, or **Use one**; or enter a value in **Set quantity** and choose **Set**.
- **Approximate tracking steps:** select Full, High, Half, Low, Empty, or Unknown and choose **Set level**.
- **Result:** the normal validated consumable update path saves the new current state and refreshes computed stock.
- **Special conditions:** negative quantity is rejected. No adjustment-history entry is created because stock history is not implemented.

### 4.17 Add, replace, preview, or remove a consumable photo

- **Entry point:** Add/Edit Consumable; preview is also available from details.
- **Steps:** choose **Select photo** or **Replace photo**; pick one JPEG, PNG, or WebP; wait for validation/processing; use **Open preview** if desired; choose **Remove photo** to mark removal; save the consumable.
- **Result:** one processed main image and thumbnail are stored in the database. Details can open **Open larger preview**.
- **Special conditions:** removal/replacement is not committed until save. Cancel leaves the stored photo unchanged. Over-limit, animated, unsupported, or corrupt inputs show a processing error.

### 4.18 Delete a consumable

- **Entry point:** the **Delete consumable** action on a Consumables row.
- **Steps:** choose Delete; review related-tool count; confirm.
- **Result:** the consumable, primary photo, and relationship rows are permanently removed; tools remain.
- **Confirmation:** `Delete "[consumable name]"?` followed, when applicable, by the linked-tool count and endpoint-preservation explanation, then **This cannot be undone.**

### 4.19 Relate a tool and consumable

- **Entry point:** Tool details > Add relationship or Consumable details > Add relationship.
- **Steps:** choose relationship type; search and select the opposite endpoint from up to 50 candidates; enter optional notes; Add relationship. Use Edit to change type/notes, Remove to unlink, or Open to navigate.
- **Result:** the relationship appears in both directions, grouped by type where appropriate.
- **Validation:** an exact endpoint/type duplicate is rejected. Notes are limited to 4,000 characters.
- **Confirmation:** removal names the relationship and opposite endpoint and explains that neither record is deleted.
- **Special conditions:** relationships do not change stock.

### 4.20 Import a Scalemates CSV

- **Entry point:** UTILITIES > Import.
- **Steps:** choose **Select Scalemates CSV**; select the desired default Status (initially **Backlog**); review selected file name/location; choose **Import selected file**; inspect counts and row errors.
- **Result:** valid kit rows and missing lookup values are saved; recognizable prior linked copies are skipped; invalid rows are reported with CSV row and reason.
- **Whole-file validation:** missing/empty required headers, unreadable input, or file-level failure stops the import and shows an error dialog.
- **Special conditions:** a cancelled picker changes no data. Rows without external links cannot be idempotently recognized.

### 4.21 Export data

- **Entry point:** UTILITIES > Export.
- **Steps:** choose **Export to Excel** or **Export to CSV**; select a destination in **Save model kit export**; confirm overwrite if Windows asks; review the completion status/path.
- **Result:** Excel contains eight documented sheets; CSV contains Model Kits only. Completion shows the saved size and selectable actual path.
- **Failure behavior:** local writes are flushed to a temporary file and atomically committed; write, flush, or replacement failures preserve the previous export. Unexpected failures ask the user to check the destination. Providers without a local path are rejected before writing.
- **Special conditions:** the default filename includes a timestamp; fallback-directory collisions use numbered names. Cancel is honored before commit; a completed commit reports success. Photo binary content is never exported.

### 4.22 Create a backup

- **Entry point:** UTILITIES > Backup.
- **Steps:** verify **Current database location** and **Backup folder location**; choose **Back up to OneDrive** or **Back up database**, depending on the resolved destination; wait for completion; refresh the list if needed.
- **Result:** a timestamped model-kits-backup .db snapshot appears in the configured folder/list.
- **Special conditions:** OneDrive is used only when available. Desktop theme/currency settings are outside the database and therefore outside the snapshot.

### 4.23 Restore a backup

- **Entry point:** UTILITIES > Backup.
- **Steps:** choose **Refresh backups**; select a listed .db; choose **Restore selected backup**; review the replacement/safety-backup warning; confirm.
- **Result:** a safety backup is created, the active database is replaced, and the application recommends restart.
- **Validation:** source must be a different, compatible, integral SQLite database with expected Model Kit Manager tables.
- **Special conditions:** only .db files in the displayed backup folder are selectable. On failure or cancellation the current database should remain unchanged.

### 4.24 Change theme or local currency

- **Entry point:** UTILITIES > Settings.
- **Steps:** select one of the five themes and/or one of the available local currencies.
- **Result:** the setting applies immediately and is saved for the next startup.
- **Special conditions:** there is no Save/Apply action. A currency change does not recalculate saved amounts; use editor recalculation for records that need new stored conversions.

## 5. Settings and configuration

### 5.1 End-user settings

| Setting | Where changed | Choices/format | When it takes effect | Persistence and impact |
| --- | --- | --- | --- | --- |
| Theme | UTILITIES > Settings > Appearance | Light; Dark; Standard Windows colors; Bootstrap-like colors; Bootstrap Dark | Immediately on selection | Saved by enum name in desktop-settings.json; affects application colors, dimensions, controls, dialogs, and rendered Markdown |
| Local currency | UTILITIES > Settings > Local currency | UAH, PLN, DKK, GBP, CAD, JPY, USD, EUR, plus any existing configured value | Immediately on selection | Saved in desktop-settings.json; updates local-currency labels and target of future recalculations; does not rewrite saved costs |
| Imported-kit status | UTILITIES > Import | Any kit status | For the selected import operation | Page state only; sets the status of imported rows |
| List filters and sorts | Kits, Tools, Consumables, Maintenance Due | Screen-specific choices | Immediately; search is debounced | View-model session state; **Clear all** returns that screen to its normal defaults |

Theme descriptions visible on Settings:

- **Light:** Light surfaces with the current green accent.
- **Dark:** Dark surfaces with a softened green accent.
- **Standard Windows colors:** Windows-style neutral surfaces and blue accent.
- **Bootstrap-like colors:** Bootstrap-inspired blue accent with clean light surfaces.
- **Bootstrap Dark:** Compact dark surfaces inspired by Bootstrap 5.3 dark color mode.

The future manual should avoid promising that every setting-file write failure will be shown: theme/currency settings persistence deliberately suppresses file read/write failures.

### 5.2 Packaged configuration not exposed as Settings controls

The following values come from the desktop appsettings file and are not normal end-user controls:

- fallback backup folder;
- base currencies and initial local currency;
- default original currency;
- an exchange-rate API base URL placeholder that is not used by the current registered rate provider;
- consumable photo source, pixel, stored-image, and thumbnail limits.

The database location is also not changeable from Settings. The footer and Backup page show the effective path, but the application has no database-location picker.

The manual may mention these values only where they explain observed behavior. It should not instruct ordinary users to edit application configuration files.

### 5.3 Time- and environment-dependent configuration

- Maintenance and expiration status use the application's local calendar date.
- OneDrive backup is conditional on a usable OneDrive environment/folder. The Backup page displays the actual resolved folder and explains whether OneDrive or fallback storage is active.
- A restored older compatible database is migrated by the normal startup initializer.
- Native file-picker wording and overwrite prompts come partly from Windows and may differ by OS version.

## 6. Validation and constraints

### 6.1 General patterns

- Required fields are normally marked with an asterisk, with the known kit original-cost label exception noted below.
- Text values are trimmed at the application boundary where appropriate; blank optional values become empty/null.
- Unexpected failures generally retain the current editor/page and use the shared error dialog.
- Dates are local dates unless a timestamp is explicitly displayed.
- Cost amounts must be nonnegative. Converted amounts are independently storable and are not guaranteed to have been recalculated recently.
- External/product links must be absolute HTTP or HTTPS links. Other URI schemes are rejected or not opened.
- Inactive lookup/category values can remain assigned to existing records, while new selectors normally show active values only.

### 6.2 Kit fields

| Field | Requirement/constraint | Manual note |
| --- | --- | --- |
| Name | Required; maximum 200 characters | Primary display/search value |
| Status | Required | New kits default to Stash |
| Manufacturer | Required by desktop editor | May retain an inactive assigned value during edit |
| Manufacturer Code | Optional; maximum 100 | Shown as Code in list |
| Scale | Required by desktop editor | Display text is preserved exactly |
| Kit type/kind | Required by desktop editor | UI uses both “Kit type” and “Kind” contextually |
| Seller | Optional | Shared lookup |
| Original cost amount | Required by desktop editor; valid nonnegative number | Current label is not marked with an asterisk |
| Original cost currency | Required | Choices normally include USD, EUR, and configured local currency; an existing saved currency remains editable |
| Cost USD/EUR/local | Optional; if present, valid nonnegative number | Saved values; may be manually entered |
| External link | Optional; maximum 2,048; absolute HTTP/HTTPS | Opens through the system browser |
| Memo | Optional; maximum 4,000 | Raw Markdown is stored/exported |

The application service allows certain lookup/cost fields to be omitted for non-desktop callers, but the manual must document the actual desktop editor, which currently requires Manufacturer, Scale, Kit type, original amount, and original currency.

### 6.3 Cost conversion

- A currency is required when an original amount is present.
- Every entered original or converted amount must parse as a nonnegative number.
- **Recalculate using preferred currency** needs an original amount and currency and then stores USD, EUR, current-local values plus an update timestamp.
- The current fixed rates relative to USD are: USD 1; EUR 0.92; UAH 41; PLN 3.95; DKK 6.86; GBP 0.78; CAD 1.37; JPY 157.
- These are implementation defaults, not live or guaranteed market rates. The future manual should say **fixed application rates** and show the timestamp rather than represent them as financial quotes.

### 6.4 Lookup and category fields

| Entity | Name | Description | Sort order | Delete behavior |
| --- | --- | --- | --- | --- |
| Kit lookup | Required; maximum 100; unique case-insensitively within type | Not applicable | Application-controlled | No delete UI; deactivate/reactivate |
| Tool category | Required; maximum 100; unique case-insensitively | Optional; maximum 1,000 | Required integer; negative values are not explicitly forbidden | Blocked while referenced |
| Consumable category | Required; maximum 100; unique case-insensitively | Optional; maximum 1,000 | Required integer; negative values are not explicitly forbidden | Blocked while referenced |

### 6.5 Tool fields

| Field | Requirement/constraint |
| --- | --- |
| Name | Required; maximum 200 |
| Category | Required |
| Manufacturer | Optional shared lookup |
| Product code | Optional; maximum 100 |
| Description | Optional; maximum 2,000 |
| Quantity | Required integer at least 1 |
| Storage location | Optional shared flat lookup |
| Status | Required |
| Condition | Required |
| Purchase date | Optional |
| Seller | Optional |
| Cost fields | Optional; entered amounts nonnegative; currency required with original amount |
| Product URL | Optional; maximum 2,048; absolute HTTP/HTTPS |
| Serial number | Optional; maximum 200 |
| Warranty expiration | Optional; cannot be earlier than purchase date |
| Favorite | Boolean |
| Track maintenance | Boolean |
| Notes | Optional Markdown; maximum 4,000 |

### 6.6 Maintenance fields

| Field | Requirement/constraint |
| --- | --- |
| Maintenance date | Required; new record defaults to local today |
| Type | Required; new record defaults to Cleaning |
| Description | Required; maximum 2,000 |
| Parts replaced | Optional; maximum 2,000 |
| Performed by | Optional; maximum 200 |
| Next maintenance date | Optional; cannot precede maintenance date |
| Cost fields | Optional; entered amounts nonnegative; currency required with original amount |
| Notes | Optional plain multiline text; maximum 4,000 |

Maintenance Notes use a plain multiline editor rather than the Markdown toolbar used for kit/tool/consumable notes.

### 6.7 Consumable fields

| Field | Requirement/constraint |
| --- | --- |
| Name | Required; maximum 200 |
| Category | Required |
| Manufacturer | Optional |
| Product code | Optional; maximum 100 |
| Description | Optional; maximum 2,000 |
| Tracking mode | Required |
| Exact current quantity | Required in Exact quantity mode; nonnegative decimal |
| Quantity unit | Required in Exact quantity mode; defaults to Pieces |
| Minimum quantity | Optional; nonnegative |
| Target quantity | Optional; nonnegative and not below minimum |
| Approximate level | Required in Approximate level mode |
| Package size | Optional; nonnegative |
| Storage location/Seller | Optional shared lookups |
| Cost fields | Optional; entered amounts nonnegative; currency required with original amount |
| Product URL | Optional; maximum 2,048; absolute HTTP/HTTPS |
| Purchase/Opened dates | Optional |
| Expiration date | Optional; cannot precede either purchase date or opened date |
| Notes | Optional Markdown; maximum 4,000 |

There is no explicit constraint ordering purchase date versus opened date. The manual should describe only the enforced expiration relationships.

### 6.8 Consumable photo input

The file must:

- be a supported JPEG, PNG, or WebP;
- be a still image rather than an animation;
- be no larger than the configured source-byte limit;
- decode to no more than the configured pixel count;
- be structurally valid and decodable within available memory;
- be processable into the configured stored-image and thumbnail limits.

User-facing failures distinguish unsupported type, animation, oversized source, excessive dimensions/pixels, invalid/corrupt data, memory limits, and inability to meet stored size. Exact numeric limits may be configuration-dependent; the current defaults are in Section 3.11.

### 6.9 Relationship fields

- Relationship type is required.
- The opposite tool/consumable candidate is required for a new link.
- Notes are optional and limited to 4,000 characters.
- A tool, consumable, and relationship type form one unique combination.
- Editing notes preserves the combination. Editing type must not collide with an existing link.

### 6.10 Import input

- The CSV must contain all required headers listed in Section 3.13; missing or empty header sets prevent the entire import.
- Title is required and at most 200 characters.
- Brand, Scale, Type, and Bought at values used as lookups are at most 100 characters.
- Number is at most 100 characters.
- Link is at most 2,048 characters and must be HTTP/HTTPS.
- Price is blank or a three-letter currency code followed by a nonnegative invariant amount.
- Bought on is blank, 0000-00-00, or yyyy-MM-dd.
- Generated Notes must remain within 4,000 characters.
- Invalid rows do not prevent other valid rows from importing; their CSV row and reason are reported.

### 6.11 Backup/restore input

- Restore source must exist, differ from the active database path, have a .db extension, have a SQLite header, pass integrity checking, and contain the expected core Model Kit Manager tables.
- The restore list is restricted to top-level .db files in the displayed backup folder.
- Current database locks, inaccessible files/folders, insufficient disk access, invalid backups, and interrupted operations can prevent completion.
- Restore creates a safety backup before replacement. If the application reports that the database is in use, the future troubleshooting section should tell the user to close other Model Kit Manager/database operations and retry, then restart after success.

## 7. Keyboard and interaction behavior

### 7.1 Selection, double-click equivalent, and responsive panes

- Selecting a Kits, Tools, or Consumables row loads its details.
- Double-tapping a row opens its editor.
- At wide sizes list and details can appear together. Below approximately 720 pixels, **View details** switches to details and **Back** returns to the list.
- Below approximately 980 pixels the navigation opens as an overlay and closes after a destination is selected.
- Search fields update results after roughly 250 milliseconds rather than requiring Enter.

### 7.2 Combo boxes and type search

- The repository's WheelComboBox changes selection with the mouse wheel while closed and keeps the selection within the first/last item.
- While its dropdown is open, the wheel scrolls the dropdown rather than the page behind it.
- Certain manufacturer selectors support printable-key prefix search. The dropdown opens, matching starts at the beginning of the display name without regard to case, and the typed buffer resets after about one second.
- Repeated presses of the same single character cycle matching entries.
- Ctrl, Alt, and Meta-modified input is not treated as type-search text.

This behavior should be covered briefly in “Finding and selecting values,” not as a separate advanced feature.

### 7.3 Markdown toolbar

- Toolbar buttons deliberately do not take focus from the text box.
- A click preserves the current selection, applies formatting, then restores focus/selection.
- With no selection, Bold, Italic, and Inline code insert and select **bold text**, **italic text**, or **code** placeholders.
- With selected text, the exact selection is wrapped.
- Heading and list buttons work on the selected/current lines.
- Link inserts editable Markdown link text and an https:// target.
- No dedicated keyboard shortcuts for these formatting commands were found.

### 7.4 Dialog keyboard behavior

- In confirmation dialogs, Cancel initially receives focus for safety.
- Escape cancels/closes a confirmation.
- Enter invokes the confirmation action even when Cancel currently has focus. This is source-confirmed and should be called out only if interactive testing confirms that Avalonia's routed input produces the same runtime result.
- Error/information dialogs focus OK; Enter or Escape closes them.
- The consumable photo preview closes with its **Close** button, Enter, or Escape.

### 7.5 Absent interaction patterns

No application-wide keyboard shortcuts, menu bar, context menus, drag-and-drop workflows, inline undo system, or command palette were found. The future manual should not invent them. The visible list sort/filter controls and action buttons are the supported routes.

## 8. Errors, warnings, confirmations

### 8.1 Confirmation inventory

| Action | Title/action wording | Essential message content | Default/safe exit |
| --- | --- | --- | --- |
| Move kit to trash | Move kit to trash / Move to trash | Names kit; explains it can be shown from the filter bar | Cancel; Escape |
| Deactivate lookup | Deactivate [type] | Names value; existing kits retain it, new selections omit it | Cancel; Escape |
| Reactivate lookup | Reactivate [type] | Names value; it will return to kit selections | Cancel; Escape |
| Delete tool | Delete tool / Delete | Names tool and maintenance history; reports linked consumable count; consumables stay; cannot undo | Cancel; Escape |
| Delete maintenance | Delete maintenance record / Delete | Names date/tool; cannot undo | Cancel; Escape |
| Delete consumable | Delete consumable / Delete | Names consumable; reports linked tool count; tools stay; cannot undo | Cancel; Escape |
| Delete category | Delete category / Delete | Names category; cannot undo | Cancel; Escape |
| Remove relationship | Remove relationship / Remove | Names type/opposite endpoint; neither endpoint is deleted | Cancel; Escape |
| Restore backup | Restore selected backup / Restore selected backup | Active database will be replaced; names backup; safety copy will be made; restart may be needed | Cancel; Escape |

The future manual should reproduce exact messages only when they help users make an irreversible decision. Dynamic names/counts should be shown as examples, not fixed text.

### 8.2 Validation/error presentation

- Editor validation normally appears as a summary or field-associated message and prevents save.
- Duplicate lookup/category names explain that the name already exists.
- Referenced category deletion is blocked with **This category is used by one or more tools/consumables and cannot be deleted.**
- Duplicate relationship save reports **This tool-consumable relationship already exists.**
- Invalid or unavailable URLs do not open.
- Cross-page navigation failures use a stable message similar to **The requested page or record could not be opened. Try again.**
- A missing/deleted record can cause the details selection to clear or an editor load to report that the item was not found.

### 8.3 File and image failures

- Cancelling a picker is a normal no-change outcome.
- Import file-level failures use an error dialog; row-level errors remain in the result grid.
- Export local-save failures identify the destination and confirm it was left unchanged. Unexpected failures ask the user to check the destination. Unsupported storage prompts the user to choose a local folder.
- Photo processing errors state why the selected image cannot be used. A stored photo that fails to decode displays **The stored photo could not be displayed.** Attempting its larger preview reports **Photo unavailable**.
- Backup/restore reports inaccessible folders, locked database state, corrupt/incompatible backup, safety-backup failure, cancellation, and replacement failure without presenting the operation as successful.

### 8.4 Status feedback

The application primarily uses page status text and shared modal dialogs rather than transient toast notifications. Import shows numerical results and row errors; Export shows the saved path/status; Backup shows resolved paths and completion/restore state; list pages show counts or empty-state messages. The manual should tell users where completion is reported after each file operation.

## 9. Data management

### 9.1 Local files and ownership

| Data | Default location | Contents | Included in database backup |
| --- | --- | --- | --- |
| Active database | %LOCALAPPDATA%\ModelKitManager\model-kits.db | Kits, lookups, tools, maintenance, consumables, categories, locations, relationships, processed photos, migrations | It is the backup source |
| Desktop settings | %LOCALAPPDATA%\ModelKitManager\desktop-settings.json | Selected theme and local currency | No |
| Database backups | OneDrive\ModelKitManager\Backups when available; otherwise configured fallback, normally %LOCALAPPDATA%\ModelKitManager\Backups | Timestamped SQLite snapshots and pre-restore safety copies | Not applicable |
| Exports | User-selected path; fallback beneath Documents\Model Kit Manager Exports | CSV or XLSX snapshots | No |

The application is local-first. Users are responsible for protecting the device and backup destination. A database backup includes consumable photos because they are stored as BLOBs in SQLite.

### 9.2 Create/update/delete semantics

- Kit “delete” is soft deletion: status becomes Trashed and can be changed back.
- Tool deletion is permanent and cascades its maintenance and relationship rows.
- Consumable deletion is permanent and cascades its primary photo and relationship rows.
- Category deletion is permanent only when no record references the category.
- Lookup values are deactivated/reactivated rather than deleted.
- Relationship removal deletes only the link.
- Maintenance deletion removes only the selected history record.
- Quick stock changes overwrite current values and do not create history.

These differences need conspicuous manual wording because “Move to trash,” “Delete,” “Deactivate,” and “Remove” have intentionally different consequences.

### 9.3 Import behavior and field mapping

The manual's import chapter should include this exact mapping table:

| Scalemates column | Model Kit Manager destination | Special handling |
| --- | --- | --- |
| Title | Name | Required |
| Brand | Manufacturer | Missing value may be created |
| Number | Manufacturer Code | Maximum 100 |
| Scale | Scale | **No** becomes empty; missing value may be created |
| Type | Kit Kind | Missing value may be created |
| Price | Original cost and matching converted-currency field | Parses currency code plus amount |
| Bought on | Bought Date | yyyy-MM-dd; 0000-00-00 becomes empty |
| Bought at | Seller | Missing value may be created |
| Link | External Link | HTTP/HTTPS; used for repeat-import accounting |
| Topic, Location, Room, Shelf, Box | Notes | Combined as plain text that remains valid Markdown |

Import is not a full synchronization or merge engine. Existing-link accounting makes repeated link-bearing imports idempotent while preserving legitimate duplicate copies found in the same source file. Rows without links may import again.

### 9.4 Export schemas

CSV and the **Model Kits** Excel sheet share:

Name; Manufacturer; Manufacturer Code; Scale; Kit Type / Kind; Status; Bought Date; Seller; Original Cost Amount; Original Cost Currency; Cost USD; Cost EUR; Cost Local; Local Currency Code; Exchange Rate Updated At; External Link; Notes.

Workshop Excel sheets provide:

- **Tools:** stable ID; descriptive/category/manufacturer/product fields; quantity/status/condition/location; purchase/seller/cost; URL/serial/warranty; maintenance tracking and active dates; Notes.
- **Tool Maintenance:** stable ID and Tool ID/name; date/type/description/parts/cost/performer/next date/Notes.
- **Consumables:** stable ID; descriptive/category/manufacturer/product fields; tracking inputs and computed stock; package/location/seller; purchase/opened/expiration and computed expiration; Notes; photo presence/content type/dimensions/main-image byte length.
- **Tool Consumable Relationships:** Tool ID/name; Consumable ID/name; type; Notes.
- **Tool Categories, Consumable Categories, Storage Locations:** ID; Name; Description; Sort Order; Active.

Exports include trashed kits and inactive lookup-style Workshop rows. They are snapshots, not files that can be re-imported into the application.

### 9.5 Backup content and restoration

- Backup uses SQLite snapshot behavior to create a consistent database copy.
- File names begin model-kits-backup- followed by a timestamp; collisions gain a suffix.
- Restore first validates the backup, then creates a model-kits-before-restore safety snapshot.
- Restore replaces all catalog data as one database; it is not selective and does not merge records.
- The application requires restart after database replacement so all singleton view models reload the restored catalog. Normal database work remains blocked until restart.
- Compatible pre-Workshop or pre-photo databases are upgraded at startup.
- Desktop settings remain independent and unchanged by database restore.

### 9.6 Photo storage and export implications

- Only the processed primary image and thumbnail are retained by the application; there is no original-file archive or multiple-photo gallery.
- Database backup/restore includes both stored versions.
- CSV has no consumable records and therefore no photo fields.
- Excel contains metadata only; it does not embed or extract image files.
- Replacing or deleting images can leave free pages inside SQLite until a later compaction, so database file size may not shrink immediately.

### 9.7 Recovery and troubleshooting principles for the future manual

- Before restore, identify the active database and selected backup paths shown on Backup.
- Keep a copy of desktop-settings.json separately if appearance/currency preference recovery matters.
- Do not instruct users to edit the SQLite database directly.
- Do not describe export as a backup substitute when consumable photos or exact restoration are required.
- If restoration reports a lock, close other application/database activity and retry; restart after a successful replacement.
- If a restore candidate is not listed, use Restore from file… to select a compatible .db file from another folder.

## 10. Screenshot plan

Phase 2 status: the available environment did not provide a reliable desktop-GUI capture surface, and launching normally would use the active local database. The end-user manual therefore uses explicit Markdown placeholders for all screenshot IDs below; no screenshots were captured.

General capture rules:

- Capture the current Windows build at a representative desktop size first, then capture only the compact views needed to explain pane switching.
- Use a disposable test database and isolated application-data/settings folder. Do not expose the user's real collection, paths, OneDrive identity, seller names, serial numbers, or photos.
- Seed realistic but fictitious records covering active/inactive, maintenance, stock, expiration, relationships, and one safe sample photo.
- Use the **Light** theme for the main sequence unless the screenshot's purpose is theme choice. Capture one Settings comparison only; do not duplicate every workflow in every theme.
- Keep the native title bar and shell in full-screen captures when orientation matters. Crop dense editor sections only when a full page would make labels unreadable.
- Do not capture trivial one-button states. Confirmation screenshots are proposed only where the warning communicates consequences users must understand.

| ID | Filename | Screen/dialog | Full/cropped | What must be visible | Proposed manual section | Reason |
| --- | --- | --- | --- | --- | --- | --- |
| SS-001 | 01-main-window-navigation.png | Main window on Kits | Full | Native title, three navigation groups, selected Kits item, page title/subtitle, Ready and Database footer | Getting oriented | Establishes the permanent shell and navigation vocabulary |
| SS-002 | 02-compact-navigation.png | Main window below 980 px | Full | Navigation overlay, toggle button, content behind it | Getting oriented on a smaller window | Explains the only materially different shell layout |
| SS-003 | 03-kits-filters-and-grid.png | Kits | Full | Command bar, all filters, Trashed option, sort controls, representative grid, row actions | Finding kits | Shows the primary collection workspace and filter scope |
| SS-004 | 04-kit-details.png | Kits selected details | Cropped | Details metadata, cost/rate timestamp, External Link, rendered Memo | Viewing a kit | Shows information not present in the grid |
| SS-005 | 05-add-kit-basic-purchase.png | Add Kit | Cropped | Basic information and Purchase sections, required labels, Recalculate using preferred currency | Adding a kit | Makes required data and saved conversion workflow concrete |
| SS-006 | 06-markdown-editor.png | Kit Memo editor | Cropped | Write/Preview tabs, toolbar shortcuts, character counter, source and visibly formatted preview | Writing memos and notes | Explains a nonstandard editor more clearly than prose |
| SS-007 | 07-summary.png | Summary | Full | Collection totals, cost summary, breakdowns, all actionable Workshop cards | Reviewing the collection | Connects summary information to filtered actions |
| SS-008 | 08-lookups.png | Lookups | Full | Type selector, Show inactive, active/inactive counts, grid, New/Selected value editor | Managing kit reference data | Shows the shared management pattern and inactive state |
| SS-009 | 09-tools-list.png | Tools | Full | command bar, filters, Favorites/Descending, grid, actions | Finding tools | Establishes the Workshop list pattern |
| SS-010 | 10-tool-details-maintenance.png | Tool details | Cropped | Overview, maintenance summary, newest-first history and row actions | Viewing tools and maintenance | Captures the relationship between active summary and history |
| SS-011 | 11-tool-details-consumables.png | Tool details | Cropped | Required stock summary and relationships grouped by type, Add/Edit/Remove/Open actions | Relating tools and consumables | Explains informational relationship grouping |
| SS-012 | 12-add-edit-tool.png | Add/Edit Tool | Cropped | Required overview fields, lifecycle toggles including Track maintenance, cost controls | Adding or editing a tool | Shows the principal tool decisions without an unreadable full form |
| SS-013 | 13-workshop-category-manager.png | Tool Categories | Full | grid and New/Selected category fields including Sort order and Active | Managing workshop categories | One representative category screen is enough; Consumable Categories uses the same pattern |
| SS-014 | 14-maintenance-due.png | Maintenance Due | Full | all three filters, representative Overdue/Due today/Upcoming rows, timing, Open action | Working maintenance due | Makes the inclusive due-list concept visible |
| SS-015 | 15-maintenance-editor.png | Add Maintenance | Cropped | date/type/description/next date, cost conversion, plain Notes | Recording maintenance | Distinguishes maintenance records from tool notes |
| SS-016 | 16-consumables-list.png | Consumables | Full | Low stock/Categories buttons, filters, Low or out of stock checkbox, photo thumbnails, stock and expiration columns | Finding consumables | Shows the densest inventory surface and preset terminology |
| SS-017 | 17-consumable-details-stock.png | Consumable details | Cropped | photo, stock state, exact or approximate quick actions, expiration, related tools | Checking and changing stock | Explains computed state and quick-update controls |
| SS-018 | 18-consumable-editor-tracking.png | Add/Edit Consumable | Cropped | Tracking mode plus one visible mode-specific stock section and lifecycle dates | Adding or editing a consumable | Shows dynamic form behavior |
| SS-019 | 19-consumable-photo-editor.png | Add/Edit Consumable photo section | Cropped | processed preview, Replace/Open/Remove controls, pending-state help text | Managing a primary photo | Clarifies that one processed photo is saved with the database |
| SS-020 | 20-relationship-editor.png | Add Relationship | Full | endpoint summary, type, candidate search/results, Notes, action buttons | Adding a relationship | Candidate selection and endpoint direction need visual context |
| SS-021 | 21-import-mapping-and-result.png | Import | Full | picker/status controls, visible mapping, selected file, result counts and sample row error | Importing from Scalemates | Captures both preparation and partial-success reporting |
| SS-022 | 22-export-options.png | Export | Full | Excel/CSV choices, exact coverage descriptions, completion path/status | Exporting data | Prevents confusion between model-kit CSV and combined Excel |
| SS-023 | 23-backup-and-restore.png | Backup | Full | current database, resolved backup folder/description, backup button, backup grid, restore action | Backing up and restoring | Paths and destination resolution are operationally important |
| SS-024 | 24-restore-confirmation.png | Restore selected backup dialog | Cropped | selected backup path, replacement warning, safety-backup promise, restart note, Cancel/Restore | Restoring safely | This confirmation contains consequences not obvious from the button |
| SS-025 | 25-settings.png | Settings | Full | theme descriptions and local-currency choices; one selection in each | Personalizing the application | Shows immediate-choice settings and exact theme names |
| SS-026 | 26-compact-list-details.png | Consumables below 720 px | Full | list state with View action, then details state with Back (two-panel composite if house style permits) | Using a smaller window | Documents the significant responsive list/detail change once for all three inventories |

Screenshots deliberately not proposed:

- Consumable Categories separately, because Tool Categories already documents the identical management pattern and text can name the other entry point.
- Every delete/error dialog, because the visible button/message is adequately documented in prose and repeated captures would add noise.
- Native file pickers, because their appearance and wording are Windows-version-dependent.
- Empty states and every filter option, unless final manual usability testing identifies confusion.

## 11. Proposed manual structure

The final manual should be task-oriented. The sidebar hierarchy can provide orientation, but chapters should answer what users are trying to accomplish rather than mirror source-code/view names.

### 11.1 Welcome to Model Kit Manager

- What the application stores.
- Local-first data and user responsibility.
- What is and is not synchronized.
- Database and settings locations.
- Supported scope: kits, tools, consumables, maintenance, relationships, import/export, backup/restore.

### 11.2 Get oriented

- Start the application.
- Understand COLLECTION, WORKSHOP, and UTILITIES.
- Read page titles, status, and database path.
- Use desktop, compact-navigation, and compact list/detail layouts.
- Understand row selection, double-tap edit, Refresh, Clear all, and common combo boxes.

### 11.3 Build and manage your kit collection

- Add the first kit.
- Understand statuses and required fields.
- Find, filter, sort, and view kits.
- Edit/reset/cancel.
- Move to trash and recover.
- Open safe external links.
- Write and preview Memo content.

### 11.4 Maintain kit reference data

- Choose a lookup type.
- Add/rename values.
- Deactivate/reactivate.
- Understand inactive assigned values.
- Enter scales and understand their displayed ordering.

### 11.5 Review collection progress and costs

- Read Summary counts and breakdowns.
- Understand active, in-progress, and completed definitions.
- Read original and converted cost totals.
- Use Workshop cards as shortcuts.
- Understand fixed saved conversions and their timestamps.

### 11.6 Catalog workshop tools

- Add/edit a tool.
- Use statuses, conditions, quantity, favorite, storage, purchase, warranty, and notes.
- Find/view tools.
- Enable maintenance tracking.
- Delete a tool safely.
- Manage tool categories.

### 11.7 Record and plan maintenance

- Add/edit/delete a maintenance record.
- Understand the active newest record.
- Understand Not tracked, No schedule, Overdue, Due today, and Upcoming.
- Work the Maintenance Due page and its 30-day window.
- Open the affected tool.

### 11.8 Track consumables and stock

- Add/edit a consumable.
- Choose Exact quantity, Approximate level, or Not tracked.
- Set minimum/target/package values.
- Understand stock-state calculations.
- Find low/out-of-stock items and distinguish the two Low Stock presets.
- Use quick quantity/level actions and understand the absence of history.
- Track purchase/opened/expiration dates.
- Understand expiration-state calculations.
- Delete a consumable safely.
- Manage consumable categories.

### 11.9 Add and protect a consumable photo

- Select supported image types.
- Understand processing and current limits.
- Preview, replace, remove, reset, cancel, and save.
- Understand backup inclusion and export exclusion.

### 11.10 Connect tools and consumables

- Choose Required, Replacement part, Recommended, or Compatible.
- Search/select the opposite endpoint.
- Edit type/notes.
- Navigate in either direction.
- Remove a link without deleting records.
- Understand that relationships are informational and do not change stock.

### 11.11 Import a Scalemates stash

- Prepare/check the CSV headers and formats.
- Choose the default kit status.
- Review the mapping.
- Run the import.
- Interpret Imported, Already imported, and Invalid.
- Understand duplicate-link accounting and rows without links.
- Correct row errors and re-import.

### 11.12 Export and share a snapshot

- Choose CSV versus Excel.
- Understand included records/sheets/columns.
- Choose a destination and overwrite safely.
- Understand that export is not re-import or full photo backup.

### 11.13 Back up and restore the catalog

- Identify active database and resolved backup folder.
- Create and locate a backup.
- Understand OneDrive versus fallback selection.
- Refresh/select a restore candidate.
- Read the restore warning and safety-backup behavior.
- Restart after restore.
- Protect desktop settings separately.
- Troubleshoot locks, missing candidates, and invalid databases.

### 11.14 Personalize appearance and currency

- Select and persist a theme.
- Select local currency.
- Understand immediate application.
- Recalculate records when new local-currency saved amounts are required.

### 11.15 Validation and troubleshooting reference

- Required fields and length/date/amount rules.
- Photo and file errors.
- Category/relationship conflicts.
- Import row errors.
- Backup/restore failures.
- Confirmation/action consequences.
- Features that are intentionally absent.

## 12. Uncertainties and items requiring runtime verification

The source audit establishes reachability and command behavior, but the following statements should be verified in an isolated interactive run before the final manual and screenshots are produced.

| Uncertainty | Source files/classes and evidence | What to verify |
| --- | --- | --- |
| Actual rendered layout, clipping, and scroll behavior across supported window sizes | MainWindow.axaml; KitsPage.axaml.cs; ToolsPage.axaml.cs; ConsumablesPage.axaml.cs define 980/720 thresholds and responsive state | Resize a test window through both thresholds; confirm navigation overlay, View/Back switching, editor scrolling, and that labels/actions remain visible |
| Theme appearance and runtime switching | SettingsPage.axaml; ApplicationThemeService; App.axaml and UI/Themes resources | Switch from every theme to every changed target and back; check shell, form controls, grids, dialogs, photo preview, Markdown, validation, focus, disabled, and selected states; restart to confirm restoration |
| Confirmation-dialog Enter behavior | MessageDialogWindow.axaml.cs focuses Cancel but handles Enter as confirm and Escape as cancel | With Cancel focused, press Enter and confirm whether the destructive action is invoked; word the manual accordingly, because this is safety-sensitive |
| Native file-picker and overwrite wording | ImportFileOpenService; ExportFileSaveService; ConsumablePhotoFileOpenService use Avalonia storage-provider dialogs | Capture Windows-specific picker flow; verify file filters and overwrite prompt without documenting OS-dependent button text |
| Cross-navigation to compact consumable details | NavigationViewModel loads the consumable; ToolsPage listens for external tool details, while ConsumablesPage has no equivalent external-details event in the inspected source | At width below 720, open a linked consumable from tool details and open consumable cards from Summary; verify whether details become visible or the list pane remains active |
| Non-backup DataGrid header sorting | List pages expose explicit Sort by controls; only the Backup grid explicitly enables user column sorting in AXAML | Click representative list headers. Unless verified and intentional, the manual should teach Sort by controls only |
| Exact first-run and migration feedback | App startup and ModelKitManagerDatabaseInitializer synchronously initialize/migrate/seed before MainWindow; no dedicated progress page was found | Start with isolated empty and compatible older databases; observe startup delay, failures, and first visible state; never use the active user database |
| Current OneDrive/fallback wording and paths | BackupViewModel and DatabaseBackupService resolve destination from environment/configuration | Test isolated sessions with and without a valid OneDrive folder; confirm button label, explanatory text, list folder, and collision filenames |
| Restore lock/cancellation wording and post-restore state | DatabaseRestoreService; BackupViewModel; MessageDialogWindow | Automated temporary-database tests cover current, older, incompatible, locked, canceled, and replacement-denied restores, context draining, stale editor saves, and safety-backup retention. Manually verify the native picker and blocking restart surface, including selectable paths and Close application. Uncertain replacement failures must not claim the database is unchanged. |
| Markdown output for unsupported constructs and nested emphasis | MarkdownMemoViewer; MarkdownMemoEditor; focused Markdown tests verify run-level bold/italic behavior | Verify no-selection placeholders, exact selected-text wrapping, bold, italic, bold-italic, lists, links, inline code, raw HTML, images, tables, task-list text, long memo scrolling, and theme changes |
| Consumable photo rendering/format outcomes | SkiaConsumablePhotoProcessor; ConsumableEditViewModel; ConsumablesListViewModel thumbnail cache; preview window | Exercise JPEG/PNG/WebP, EXIF orientation, transparency, near-limit images, corrupt and animated inputs; confirm preview, thumbnail virtualization, replace/remove pending state, and exact messages |
| Focus, wheel, and type-search behavior | WheelComboBox; LookupTypeSearchComboBox; MarkdownMemoEditor code-behind | Test keyboard-only traversal, dropdown wheel scrolling, closed-combo selection, prefix cycling/timing, and memo selection retention |
| Search and filtered-count timing | KitsListViewModel, ToolsListViewModel, ConsumablesListViewModel use debounce/cancellation | Type rapidly and clear/change filters; confirm visible delay, count text, retained selection, and no stale result flashes |
| External URL launch and failure presentation | ExternalLinkService plus list/detail commands validate HTTP/HTTPS | Open a harmless test URL and an invalid/unavailable one; confirm browser handoff and user-visible failure wording |
| Local-currency change propagation | LocalCurrencySettingsService, record labels, editors, and grouped Summary totals | Change currency with editors/lists open; confirm historical amounts keep their saved code, empty drafts use the preference, and explicit recalculation replaces amount/code together |

### 12.1 Independent second-pass audit completed

A second enumeration was completed after the first full draft, independently of the feature-by-feature trace:

1. All 21 AXAML views/windows under src/ModelKitManager.Desktop/Views were reconciled with Section 2. This includes the shared KitEditForm and the two modal windows.
2. All 17 App.axaml DataTemplates were compared with NavigationViewModel destinations and desktop registrations. Every mapped page is inventoried. KitDetailsViewModel is registered but has neither a template nor a navigation route and remains explicitly excluded.
3. Every view-model RelayCommand, AXAML command binding, row action, Summary shortcut, editor transition, and dialog creation path was rechecked against Sections 3, 4, and 8.
4. AXAML and code-behind were searched again for menus, context menus, hotkeys, key handlers, double taps, pointer/wheel behavior, file pickers, and responsive thresholds. No omitted menu/context-menu/global-shortcut workflow was found.
5. Application services and EF stores were rechecked for soft versus hard deletion, cascades, time-based calculations, projected list/reporting behavior, import duplicate accounting, export coverage, atomic photo persistence, and backup/restore safety.

Kit, tool, maintenance, and consumable editors use **Recalculate using preferred currency** and identify the fixed mock rates. Maintenance uses **Add record**, relationships use **Save relationship**, and exact stock uses the **Set quantity** field plus **Set** button. Kit link opening and item editing/deletion are row actions rather than detail-pane buttons, and Scalemates import initially selects **Backlog**. Remaining UI verification items in the table above require an interactive application session.

### 12.2 Phase 2 manual coverage audit completed

After the end-user chapters were drafted, a separate Phase 2 audit reconciled the finished manual against the implementation and this specification:

1. All 21 AXAML views and windows were enumerated again. Every reachable page, embedded details pane, category manager, relationship editor, and modal window is covered by an end-user chapter. The unmapped standalone KitDetailsViewModel remains intentionally excluded.
2. All 17 App.axaml page templates, every primary navigation destination, and every visible RelayCommand were compared with the manual procedures. Visible refresh, clear, row, editor, stock, relationship, import/export, backup/restore, and settings actions are represented.
3. Literal view labels, field names, filter names, sort choices, action tooltips, enum display names, validation limits, and confirmation paths were rechecked. This pass produced the detail-pane and imported-status corrections recorded above.
4. Code-behind and controls were searched again for context menus, menu items, hotkeys, key handlers, double taps, responsive thresholds, wheel handling, prefix search, and Markdown selection behavior. The manual documents the confirmed interaction patterns and does not invent absent ones.
5. All 26 planned screenshot IDs appear exactly once as explicit placeholders. No GUI screenshots were captured because the available environment did not provide a safe, reliable desktop-capture route isolated from the active database.
6. A terminology audit found no developer-centric audit terms in the end-user chapters. All relative links resolve, all ten topic files are indexed, no topic is orphaned, and no unresolved image reference is present.

## 13. Excluded functionality

The following should not appear as available end-user workflows in the final manual:

### 13.1 Implemented internals without a current user route

- **Standalone Kit Details:** KitDetailsViewModel is registered, but no KitDetailsPage or App.axaml data template/navigation route exists. Kit details are shown only inside KitsPage.
- **Direct database schema/migration controls:** database initialization, migrations, legacy-date normalization, and seeding are startup internals.
- **Live exchange-rate configuration:** an API base URL exists in packaged configuration, but MockExchangeRateProvider is registered. The application does not fetch live rates.
- **Developer/build operations:** restore/build/test, EF migration commands, publish settings, appsettings edits, service registration, telemetry/log details, and database queries are outside an end-user manual.

### 13.2 Features not implemented

- permanent deletion of kits;
- importing Workshop tools, maintenance, consumables, categories, locations, relationships, or photos;
- importing the application's own CSV/Excel exports;
- cloud sync, multi-device merge, accounts, permissions, or remote database;
- shopping lists, purchase planning, automatic ordering, or stock reservation;
- automatic stock changes from Required/Replacement/Recommended/Compatible relationships;
- stock-adjustment history, audit log, or undo for quick stock changes;
- recurring maintenance schedules, reminders, notifications, or background processing;
- multiple consumable photos, galleries, camera capture, crop tools, original-file retention, or exported photo files;
- tool photos, maintenance photos, general attachments, or kit-photo management;
- hierarchical storage locations;
- permanent deletion of shared kit lookups;
- global search across all modules;
- global keyboard shortcuts, command palette, menu bar, context-menu workflows, or drag-and-drop;
- online Scalemates synchronization or metadata lookup;
- live currency conversion or automatic refresh of saved converted amounts.

### 13.3 Technical detail intentionally outside ordinary manual scope

The manual may state data locations and high-level backup consequences, but should not teach direct SQLite editing, table/column names, EF relationships, cache sizes, image codecs chosen during re-encoding, migration history, dependency-injection lifetime, or projected-query implementation. Export sheet/column names, file limits, and data-loss consequences remain in scope because users directly depend on them.
