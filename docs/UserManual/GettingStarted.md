# Get started and find your way around

[Back to the manual](README.md)

## Start Stash & Bench

1. Open **Stash & Bench** (`StashAndBench.exe`) from Windows.
2. Wait for the main window to appear. On first use, startup can take a little longer while the local catalog and suggested reference values are prepared.
3. Check the database path at the bottom-right of the window if you need to confirm which catalog is open.

The application opens on **Kits**. A new catalog may already contain suggested manufacturers, scales, kit kinds, and Workshop categories. Sellers and storage locations are not created automatically.

![Kits page with collection, Workshop, and utility navigation](images/kits-overview.png)

## Understand the main window

Look for the teal case with the magnifying glass and Spitfire kit box at the
top of the sidebar. The subtitle,
**Scale-model collection and workshop organizer**, describes both parts of the
application. The left navigation is divided into three groups:

| Group | Pages | Use |
| ----- | ----- | --- |
| **COLLECTION** | **Kits**, **Summary**, **Add Kit**, **Lookups** | Maintain and review the scale-model collection. |
| **WORKSHOP** | **Inventory**, **Maintenance Due**, **Lookups** | Maintain tools, supplies, maintenance, stock, relationships, categories, and shared locations. |
| **UTILITIES** | **Import**, **Export**, **Backup** | Exchange and protect local data. |

**Settings** stays at the bottom-left of the navigation pane. Select it to open the Settings page, where you can change the theme and local currency and check preference storage. In compact navigation, the Settings gear opens the same page directly.

The current page title and a short description appear above the main content. The footer shows **Ready** and the active **Database** path.

Hidden editing pages, such as **Edit Tool** or **Add Maintenance**, appear only when you start the corresponding task. Use **Save**, **Cancel**, or the page-specific back button to return.

## Find or add a Workshop item

Open **Inventory** under **WORKSHOP**. **All** searches tools and materials together. Use **Tools** or **Materials** to see fields and filters for just that type. Search text, manufacturer and storage location follow you between views. Category choices stay with their item type. Choose **Low stock**, **Out of stock**, **Expired** or **Expiring soon** to open a focused list of materials.

![Workshop Inventory with both tools and materials](images/inventory.png)

Use **+ Add** or **Ctrl+N** in **All** to choose a tool or material. In a single type, the same shortcut opens that form directly. Only name and category require a choice with the default tracking settings. Open the optional sections to record more information.

- **Save** or **Ctrl+S** opens the saved item. When it falls outside your filters, the details say **Outside current filters** and the search stays in place.
- **Save and add another** keeps the same item type and reuses the category and storage location if they are still active. All other fields start fresh. Cancel the empty form when finished.
- **Link material** or **Link tool** in details connects an existing record. See [Link items](PhotosAndRelationships.md#add-a-relationship-from-a-tool).

## Use a smaller window

When the window is narrower than about 980 pixels, the navigation becomes an overlay.

1. Select **Toggle navigation** near the page title.
2. Select a destination.
3. The overlay closes and the selected page appears.

![Navigation overlay in a compact window](images/compact-navigation.png)

At widths below about 720 pixels, **Kits** and **Inventory** show the list and details one at a time:

1. Select an item in the list.
2. Select the row's **View details** action, or press **Enter** while the grid has focus.
3. Use **Back to collection** or **Back to inventory** to return.

![Compact Workshop inventory](images/compact-inventory.png)

![Compact material details with Back to inventory](images/consumable-details.png)

## Common list interactions

Kits and Workshop Inventory share these controls.

- Select a row to load its details. At a wide window size, details appear beside the list.
- Double-tap a row to edit it.
- Use the row actions to view, edit, trash, or delete the item.
- Type in a search box to update results after a short delay; you do not need to press Enter.
- In **All**, select **Filters** for manufacturer, location and sorting. In the other views, select **More filters and sorting**. Search and active filter fields stay visible when you collapse this area. Scroll within the filter area if all choices do not fit.
- Choose **Sort by** and optionally **Descending**. On **Kits**, selecting a sortable grid header also changes the sort; selecting it again reverses direction.
- **Clear filters** in **All** and **Clear all** in **Kits** keep your sort order. **Clear all** in **Tools** and **All Materials** in **Materials** clear the filters and return to name order.
- Select **Refresh** to reload data from the local catalog.

Wide grids have a horizontal scrollbar. Scroll right to reach additional columns and row actions, or use the keyboard shortcuts below for the selected record.

An icon-only button shows its name in a tooltip when you point to it.

## Select values from lists

Many filters and form fields are drop-down lists.

- With a list closed, the mouse wheel moves the selection without going past the first or last item.
- With a list open, the wheel scrolls the choices.
- In supported manufacturer fields, begin typing to open the list and select a name that starts with the typed text. The typed prefix resets after about one second. Repeating one letter cycles through names that start with that letter.

Inactive reference values remain visible on records that already use them. New-record lists normally show active values only.

Where a form shows **Clear** beside a drop-down, select it to remove that field's current value. If the field is required, choose another value before saving.

## Keyboard and dialog behavior

Shortcuts apply to the current page and available actions. They do not replace normal text editing, drop-down, or dialog keys.

| Key | Action |
| --- | ------ |
| **Ctrl+F** | Focus and select the current page's search text, where available. |
| **Ctrl+N** | Choose a tool or material in **All**. In a single type, open its Add form directly. In a lookup manager, start a new value. |
| **F2** | Edit the selected inventory record or manager value. |
| **Ctrl+S** | Save the current editor or manager value. Invalid forms remain open and focus an invalid field. |
| **Enter** in an inventory grid | Open selected details. |
| **F6** in an inventory | Move focus between the inventory and its details. |
| **Escape** in compact details | Return to the inventory list. |
| **Tab** / **Shift+Tab** | Move forward/backward between controls. |

In narrow category and location managers, use **Existing values** and **Editor** tabs. Enter or F2 on a selected value opens its editor; Ctrl+N opens a new value.

Escape cancels a confirmation dialog. Error and information dialogs close with **OK**, Enter, or Escape. In the photo preview, Enter activates the focused control; **Close** or Escape closes the window. See the [photo controls](PhotosAndRelationships.md#preview-a-photo) for zoom and pan shortcuts.

For destructive confirmations, read the message and select the intended button explicitly.

## Save or discard an unfinished edit

Kit, tool, material, maintenance, and relationship editors protect unsaved changes when you navigate away, select **Cancel** or **Reset**, or close the application. When **Unsaved changes** appears, choose:

- **Save** to validate and save, then continue the requested action. A failed save keeps the draft open.
- **Discard** to abandon the changes and continue. Reset then reloads saved values or new-entry defaults.
- **Stay** to keep editing. Escape also stays in the editor.

![Unsaved changes dialog with Stay, Discard, and Save](images/unsaved-changes.png)

Saved-value changes count as edits; search text and validation messages do not. Opening **Manage** beside a tool or material's storage location preserves the draft while you manage locations; use **Return to editor** afterward.

During photo processing, **Save** waits for processing, **Discard** cancels it and abandons the draft, and **Stay** keeps it running. Cancel and Reset remain available while the form is busy.

## Local-first operation

The catalog is not synchronized automatically. If the device or database is lost, the application cannot download a copy from an account. Create regular backups and keep at least one copy away from the active database location. See [Back up and restore the catalog](BackupAndRestore.md).
