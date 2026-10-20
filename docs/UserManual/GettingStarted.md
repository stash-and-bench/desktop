# Get started and find your way around

[Back to the manual](README.md)

## Start Model Kit Manager

1. Open **Model Kit Manager** from Windows.
2. Wait for the main window to appear. On first use, startup can take a little longer while the local catalog and suggested reference values are prepared.
3. Check the database path at the bottom-right of the window if you need to confirm which catalog is open.

The application opens on **Kits**. A new catalog may already contain suggested manufacturers, scales, kit kinds, and Workshop categories. Sellers and storage locations are not created automatically.

<!-- SCREENSHOT: SS-001 | Main application window on Kits showing the native title bar, COLLECTION, WORKSHOP, and UTILITIES navigation groups, page title and subtitle, Ready status, and Database path -->

## Understand the main window

The left navigation is divided into three groups:

| Group | Pages | Use |
| ----- | ----- | --- |
| **COLLECTION** | **Kits**, **Summary**, **Add Kit**, **Lookups** | Maintain and review the scale-model collection. |
| **WORKSHOP** | **Tools**, **Consumables**, **Maintenance Due**, **Low Stock** | Maintain tools, maintenance records, consumables, stock, and relationships. |
| **UTILITIES** | **Import**, **Export**, **Backup**, **Settings** | Exchange, protect, and personalize local data. |

The current page title and a short description appear above the main content. The footer shows **Ready** and the active **Database** path.

Hidden editing pages, such as **Edit Tool** or **Add Maintenance**, appear only when you start the corresponding task. Use **Save**, **Cancel**, or the page-specific back button to return.

## Use a smaller window

When the window is narrower than about 980 pixels, the navigation becomes an overlay.

1. Select **Toggle navigation** near the page title.
2. Select a destination.
3. The overlay closes and the selected page appears.

<!-- SCREENSHOT: SS-002 | Compact main window showing the navigation overlay, Toggle navigation button, and page content behind the overlay -->

At widths below about 720 pixels, **Kits**, **Tools**, and **Consumables** show the list and details one at a time:

1. Select an item in the list.
2. Select the row's **View details** action.
3. Use **Back to collection**, **Back to tools**, or **Back to consumables** to return.

<!-- SCREENSHOT: SS-026 | Compact Consumables view showing a list with View details and a details pane with Back to consumables -->

## Common list interactions

The three main inventory lists use the same basic pattern:

- Select a row to load its details. At a wide window size, details appear beside the list.
- Double-tap a row to edit it.
- Use the row actions to view, edit, trash, or delete the item.
- Type in a search box to update results after a short delay; you do not need to press Enter.
- Choose **Sort by** and optionally **Descending**. Use these controls instead of relying on column-header sorting.
- Select **Clear all** to restore that page's normal filters and sort.
- Select **Refresh** to reload data from the local catalog.

An icon-only button shows its name in a tooltip when you point to it.

## Select values from lists

Many filters and form fields are drop-down lists.

- With a list closed, the mouse wheel moves the selection without going past the first or last item.
- With a list open, the wheel scrolls the choices.
- In supported manufacturer fields, begin typing to open the list and select a name that starts with the typed text. The typed prefix resets after about one second. Repeating one letter cycles through names that start with that letter.

Inactive reference values remain visible on records that already use them. New-record lists normally show active values only.

Where a form shows **Clear** beside a drop-down, select it to remove that field's current value. If the field is required, choose another value before saving.

## Keyboard and dialog behavior

- Use normal Tab and Shift+Tab navigation to move between controls.
- Press Escape to cancel a confirmation dialog.
- Error and information dialogs close with **OK**; Enter or Escape also closes them.
- The consumable photo preview closes with **Close**, Enter, or Escape.
- The application has no menu bar, context menus, or application-wide keyboard shortcuts.

For destructive confirmations, read the message and select the intended button explicitly.

## Local-first operation

The catalog is not synchronized automatically. If the device or database is lost, the application cannot download a copy from an account. Create regular backups and keep at least one copy away from the active database location. See [Back up and restore the catalog](BackupAndRestore.md).
