# Troubleshooting and data-safety reference

[Back to the manual](README.md)

## Lists and selections

### A list is empty or an item disappeared

**Likely reason:** search text, filters, a preset, or the Trashed rule excludes the item.

**What to do:**

1. Select **Clear all** on the affected list.
2. For a trashed kit, select **Trashed** under Kits options and choose status **Trashed** if you want to isolate it.
3. For consumables, remember that **Low Stock** in the navigation means Low stock only, while the page's **Low stock** button means Low or Out of stock.
4. Select **Refresh**.

### A value is missing from a form list

**Likely reason:** a lookup or category is inactive, has not been created, or was removed.

**What to do:**

- For kit manufacturers, scales, sellers, and kit kinds, open **Lookups**, enable **Show inactive**, and reactivate or add the value.
- For a tool or consumable category, open its category manager and select **Active** on the category.
- Open **Storage Locations** under **WORKSHOP**, or **Manage** beside an editor's storage-location field, to add or reactivate a location. **Return to editor** preserves the draft and applies the selected active location.
- Return to the editor and reload or reopen it if its choices have not refreshed.

### Search appears to lag behind typing

Search waits briefly before reloading results. Finish typing or clearing the field and allow about a quarter of a second for the list to settle.

## Saving and validation

### A form will not save

**Likely reason:** a required field is missing or a number, date, length, link, or selected value is invalid.

**What to do:**

1. Read the messages beside the fields and the summary near the action buttons.
2. Complete every field marked with an asterisk.
3. In the kit editor, also complete **Original cost amount** and **Original cost currency**; the amount is required even though its label currently has no asterisk.
4. Use nonnegative costs and quantities. Tool quantity must be a whole number of at least 1.
5. Use only absolute HTTP or HTTPS links.
6. Correct date order: warranty cannot precede purchase; next maintenance cannot precede maintenance; expiration cannot precede purchase or opened date.
7. Save again.

### A lookup or category name is rejected as a duplicate

Names are compared without regard to uppercase and lowercase. Search active and inactive entries, then rename or reactivate the existing value instead of adding another spelling of it.

### A category cannot be deleted

The category is still assigned to one or more tools or consumables. Reassign those records first, or leave the category present and clear **Active** so it is omitted from normal new choices.

### A memo formatting button makes no change

The result would exceed the 4,000-character memo or notes limit. Shorten the content and try again. Unsupported Markdown such as images, HTML, tables, and task lists also does not become active rich content in Preview.

### An external or product link does not open

Only absolute HTTP and HTTPS addresses are supported. Edit the record, correct the address, and save it. If the address is valid but still does not open, confirm that Windows has a default browser available and try again.

## Costs and Summary

### A converted amount looks old or is missing

Converted costs are saved values, not live calculations. Changing local currency or refreshing Summary does not rewrite them.

Edit the record, enter the original amount and currency, select **Recalculate using preferred currency**, then save. The original purchase values remain intact, and the local amount and its currency code are replaced together using the fixed mock rates shown in the editor.

### Summary totals do not match original costs

USD and EUR totals add the corresponding converted fields already saved on active kits. Saved local totals and original cost totals each group their amounts by saved currency; UAH and PLN are separate totals. Trashed kits are excluded from both active-kit views.

## Tools and maintenance

### A tool does not appear on Maintenance Due

Check all of the following:

- **Track maintenance** is selected on the tool.
- The newest-dated maintenance record has a **Next maintenance date**.
- That date is overdue, today, or within the next 30 days.
- The due-list filters are not excluding the tool.

Only the newest-dated record drives the current schedule. If two records share a date, the later-added one is active.

### A next-maintenance date changed after editing history

Editing dates can change which history record is newest. Review the active summary and newest-first history. An older record's next date is ignored while a newer record exists.

## Consumable stock and expiration

### Stock status is not what you expected

Confirm the selected **Tracking mode**:

- Exact quantity: zero is Out of stock; only a positive quantity strictly below minimum is Low stock.
- Approximate level: Empty is Out of stock and Low is Low stock.
- Not tracked: no stock or low-stock calculation is performed.

Values from inactive tracking sections remain stored but do not control the current state.

### A quick stock update fails

The new quantity may be negative or the **Set quantity** text may not be a valid number. Enter a nonnegative number and select **Set**. Quick stock changes have no undo history.

### An expiration state looks one day off

Expiration uses the computer's local calendar date. A date before today is Expired; today through 30 days from today is Expiring soon. Check the Windows date and the saved expiration date.

## Consumable photos

### A selected image is rejected

The message identifies the active problem. Common causes are:

- the file is not a still JPEG, PNG, or WebP;
- an animated image was selected;
- the source exceeds the configured byte or pixel limit;
- the image is corrupt or cannot be decoded;
- there is not enough memory to process it safely;
- the processed main image or thumbnail cannot fit its stored-size limit.

Choose a valid still image, reduce its dimensions or file size outside the application if necessary, and select it again. The previous saved photo is not changed by a failed selection.

### A stored photo cannot be displayed

Edit the consumable and either replace the photo with a valid file or remove it and save. If the photo is important, create a database backup before changing the record.

## Relationships

### A relationship cannot be added or saved

Select a relationship type and, for a new link, select the opposite item. The exact tool-consumable-type combination must be unique. A pair can have several links only when each uses a different type.

### Removing a relationship removed no inventory item

That is expected. **Remove relationship** deletes only the informational link. Deleting a tool or consumable is a separate, permanent action.

## Import and export

### A Scalemates file is rejected before import

The CSV may lack a header row or one of the required Scalemates columns. Compare the header with [the required list and formats](ImportAndExport.md). Select the actual Scalemates **My stash** CSV rather than an application export.

### Import completes with invalid rows

Valid rows have already been added. Use the **CSV row** and **Reason** grid to correct only the invalid source rows, then import the file again. Link-bearing rows already imported are skipped. Rows without links can be added again, so review them before repeating the import.

### Export fails or is cancelled

Cancellation before the final save leaves existing exports intact. Once the save commits, the page reports success even if Cancel was just pressed. Local write or replacement failures leave the destination unchanged; close the destination in Excel or other applications, check folder permissions and free space, and retry. Providers without a local file path cannot safely replace exports: choose a local folder. For an unexpected failure, follow the message to check the destination before retrying.

## Backup and restore

### A backup file is not listed

1. Confirm the **Backup folder location** shown on **Backup**.
2. Ensure the file is a `.db` file directly inside that folder, not in a subfolder.
3. Select **Refresh backups**.

Use **Restore from file…** to select a compatible `.db` backup from another directory.

### Backup cannot be created

Check that the displayed destination exists or can be created, is writable, and has enough space. If the OneDrive folder is unavailable, restart the application and check whether the page resolves to the fallback folder. The result area and error dialog identify whether a file was created.

### Restore reports that the database is in use

Close other Model Kit Manager windows and any other program using the active database, then retry. Restore waits for this app's open database operations and blocks new work. A busy checkpoint or a locked replacement is a failure; the app preserves the current catalog and any completed safety backup. Read the reported failure stage and safety-backup path.

### Restore rejects a database

The source may be the active database itself, have the wrong extension, be corrupt, fail integrity checks, or not be a compatible Model Kit Manager catalog. Select a known database backup from the displayed folder. Do not rename an unrelated file to `.db`.

### Restore requires restart or recovery

After successful replacement, the app blocks navigation and database work, including saves from cached editors. Select **Close application** and reopen it to load the restored catalog. If the result says replacement could not be verified, preserve the displayed safety backup and close the app before recovery. The safety backup can be selected for restore after restart if needed.

## Settings are not remembered

Theme and currency changes normally save immediately. If they revert after restart, select them again and confirm that your Windows account can write to `%LOCALAPPDATA%\ModelKitManager`. The application may not show a dedicated settings-file error.

## Destructive-action reference

| Action | Consequence | Recovery |
| ------ | ----------- | -------- |
| Move kit to trash | Changes status to Trashed. | Edit the kit and choose another status. |
| Delete tool | Permanently removes the tool, its maintenance, and its links; keeps consumables. | Restore a suitable database backup. |
| Delete consumable | Permanently removes the item, its photo, and its links; keeps tools. | Restore a suitable database backup. |
| Delete maintenance | Permanently removes one history record. | Restore a suitable database backup. |
| Delete category | Permanently removes an unused category. | Re-create it, or restore a backup. |
| Deactivate lookup/category | Retains the value and assignments but omits it from normal new choices. | Reactivate it. |
| Remove relationship | Removes only the link. | Add the relationship again. |
| Quick stock update | Replaces the current stock value with no history. | Enter the previous value manually if known, or restore a backup. |
| Restore database | Replaces the entire active catalog after making a safety backup. | Restore the safety backup if needed. |

## Features that are intentionally absent

The current application does not provide cloud sync, accounts, a global search, permanent kit deletion, storage-location management, stock history, shopping lists, automatic stock changes from relationships, recurring reminders, multiple photos, tool or maintenance photos, or import of its own exports.
