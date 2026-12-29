# Catalog tools and record maintenance

[Back to the manual](README.md)

## Find and inspect tools

1. Open **Inventory** under **WORKSHOP** and select **Tools**.
2. Enter text in **Search** to match a tool's name, manufacturer, product code, description, or notes.
3. Expand **More filters and sorting**, then filter by **Category**, **Manufacturer**, **Status**, **Condition**, or **Storage location**. Active filter fields remain visible after you collapse the area.
4. Select **Favorites** if you want only favorite tools.
5. Choose **Sort by** and optionally **Descending**.
6. Select a row to load its details.

Sort choices are **Name**, **Category**, **Manufacturer**, **Purchase date**, **Status**, **Condition**, and **Next maintenance**. Select **Clear all** to return to name order with no filters.

Summary's **Active tools** card excludes Retired, Sold, and Discarded tools. When this preset is applied, select **Active Tools ×** in the filter area to remove it while keeping your other filters and sort order.

![Tools with expanded filters and selected details](images/tools.png)

Tool details begin with status, condition, maintenance attention, and a required-stock summary. Low and out-of-stock required materials are highlighted; unknown and untracked stock are reported separately. Expand **Maintenance history and costs** or **Purchase and warranty** for secondary details. Select **Open product URL** within the purchase section to open a valid HTTP or HTTPS address.

Returning to **Tools** refreshes the list and selected details automatically, including stock changes made to linked materials. Your filters, sort order, and selected tool are retained if the tool still matches the filters.

On a smaller window, use the row's **View details** action and then **Back to inventory**.

## Add a tool

1. In **Inventory**, choose **Tools** and select **Add tool**.
2. Enter **Name** and choose **Category**. Optionally choose a **Storage location** and enable **Track maintenance**.
3. Expand **Product details and condition** to change quantity, status or condition. The purchase, warranty and notes sections are optional.
4. Select **Save** to open this tool or **Save and add another** to keep the active category and location for another tool.

![New tool with its essential fields and tracking switch](images/add-tool.png)

For a purchase in another currency, **Recalculate using preferred currency** fills the USD, EUR and local amounts. Rates are fetched online when the six-hour cache is missing or expired.

![Tool editor with a saved tool](images/tool-editor.png)

### Tool fields

| Field | Description |
| ----- | ----------- |
| **Name** | Required; up to 200 characters. |
| **Category** | Required Workshop category. |
| **Manufacturer** | Optional shared kit manufacturer value. |
| **Product code** | Optional; up to 100 characters. |
| **Description** | Optional; up to 2,000 characters. |
| **Quantity** | Required whole number of at least 1. |
| **Storage location** | Optional shared flat location. Select **Manage** to create or update locations and return to your draft. See [Manage storage locations](SummaryAndLookups.md#manage-storage-locations). |
| **Status** | Required: Available, In use, Loaned, Under maintenance, Broken, Retired, Sold, or Discarded. |
| **Condition** | Required: New, Excellent, Good, Worn, or Damaged. |
| **Purchase date** and **Seller** | Optional purchase information. |
| **Original cost/currency** and converted costs | Optional nonnegative amounts. A currency is required when an original amount is present. |
| **Product URL** | Optional absolute HTTP or HTTPS address; up to 2,048 characters. |
| **Serial number** | Optional; up to 200 characters. |
| **Warranty expiration date** | Optional; cannot be earlier than the purchase date. |
| **Favorite** | Makes the tool available to the Favorites-only filter. |
| **Track maintenance** | Enables maintenance-state calculations for the tool. It does not create a schedule by itself. |
| **Notes** | Optional Markdown-formatted notes; up to 4,000 characters. |

New tools default to quantity 1, status **Available**, condition **Good**, not favorite, and maintenance tracking off.

The details pane reports warranty as **Active**, **Expired**, or **Unknown**. A missing warranty date produces Unknown.

## Edit or reset a tool

1. Double-tap the row or select its **Edit tool** action.
2. Make changes.
3. Select **Save changes**.

Select **Reset** to reload saved values, or **Cancel** to return. If changes are pending, choose **Save**, **Discard**, or **Stay** before continuing. The same prompt protects maintenance and relationship drafts, navigation, and application close. See [unfinished edits](GettingStarted.md#save-or-discard-an-unfinished-edit).

## Delete a tool permanently

> **Warning:** deleting a tool cannot be undone.

1. Select the row's **Delete tool** action.
2. Read the confirmation. If the tool is linked to materials, the message reports the number of linked materials.
3. Select **Delete**.

The tool and all its maintenance records are removed. Relationship rows are removed, but the materials themselves are kept.

## Manage tool categories

1. Open **Lookups** under **WORKSHOP** and select **Tool Categories**, or open **Tools** and select **Manage categories**.
2. Select **New** for a new category, or select an existing row to edit it.
3. Complete **Name**, **Description**, **Sort order**, and **Active**.
4. Select **Add tool category** or **Save**. You can also add a name directly using **New value** above the list.
5. Use **Show inactive**, **Deactivate**, and **Reactivate** as in Collection Lookups. Select **Back to inventory** when finished.

![Workshop Lookups with Tool Categories selected and the shared value editor](images/tool-categories.png)

| Category field | Rule |
| -------------- | ---- |
| **Name** | Required, unique without regard to case, and up to 100 characters. |
| **Description** | Optional and up to 1,000 characters. |
| **Sort order** | Required whole number. Lower values appear first; ties are ordered by name. Negative values are accepted. |
| **Active** | Active categories appear in normal selectors. An inactive assigned category remains on its existing records. |

To delete an unused category, select it, select **Delete**, and confirm. Deletion is permanent. If a tool still uses the category, deletion is blocked; reassign the tool or leave the category inactive instead.

## Add a maintenance record

1. Select a tool on **Tools**.
2. In its **Maintenance** section, select **Add record**.
3. Choose **Maintenance date** and **Maintenance type**.
4. Enter the required **Description**.
5. Optionally enter parts, performer, next date, costs, and notes.
6. Select **Add record**.

![Maintenance editor with record details, next date, and costs](images/maintenance-editor.png)

### Maintenance fields

| Field | Description |
| ----- | ----------- |
| **Maintenance date** | Required; a new record defaults to the local current date. |
| **Maintenance type** | Required: Cleaning, Inspection, Lubrication, Calibration, Part replacement, Repair, Filter replacement, or Other. |
| **Description** | Required; up to 2,000 characters. |
| **Parts replaced** | Optional; up to 2,000 characters. |
| **Performed by** | Optional; up to 200 characters. |
| **Next maintenance date** | Optional; cannot be earlier than the maintenance date. |
| **Cost** | Optional nonnegative original and converted values. |
| **Notes** | Optional plain multiline text; up to 4,000 characters. This field does not use the Markdown toolbar. |

## Understand the active maintenance record

Maintenance history is shown newest first, with an **Active maintenance record** badge on the record that controls the schedule. The record with the latest **Maintenance date** is active. Only that record's **Next maintenance date** supplies the tool's current schedule. If two records have the same maintenance date, the record with the greatest ID is active.

This means adding an older historical record does not replace a newer schedule. If the active record has no next date, the state is **No Schedule**; an older record's next date is not used as a fallback. Editing a record's maintenance date can change which record is active.

Tool details also summarize recorded maintenance costs by currency. The summary prefers saved USD, EUR, and local converted amounts; when a record has no converted amount, its original amount can be represented instead.

Maintenance state is calculated as follows:

| State | Meaning |
| ----- | ------- |
| **Tracking Disabled** | **Track maintenance** is off. Enable it in **Edit tool** to participate in due calculations. Existing history is kept. |
| **No Schedule** | Tracking is on, but there is no active next date. Add or edit maintenance to set a next date. |
| **Overdue** | The active next date is before the local current date. |
| **Due today** | The active next date is the local current date. |
| **Upcoming** | The active next date is after today. |

![Expanded maintenance history and costs](images/maintenance-history.png)

## Edit or delete maintenance history

To edit a record:

1. Expand **Maintenance history and costs** and select the record's **Edit maintenance record** action.
2. Make changes.
3. Select **Save changes**.

To delete a record:

1. Expand **Maintenance history and costs** and select the record's **Delete maintenance record** action.
2. Confirm the dated record and tool shown in the message.

Maintenance deletion is permanent. If you delete the active record, the next newest record becomes active and may change the tool's due state.

## Work the Maintenance Due list

**Maintenance Due** includes tracked tools whose active next date is overdue, due today, or within the next 30 local calendar days, including the thirtieth day. Tools that are not tracked or have no active schedule are absent.

1. Open **Maintenance Due** under **WORKSHOP**.
2. Optionally filter by **Due status**, **Tool category**, or **Maintenance type**.
3. Select **Open** on a row to open that tool's details.
4. Select **Add Maintenance** directly on a due row to record completed work, or add or edit maintenance from the tool's details.

Save or cancel to return to the filtered **Maintenance Due** list when you started there. A new maintenance record can move a tool out of the list. When you start from tool details, you return to the same tool.

![Maintenance Due with overdue, due-today, and upcoming tools](images/maintenance-due.png)

Category choices refresh when you return to the page, select **Refresh**, or save or delete a tool category. Valid selections stay selected by ID, renamed values show their current names, and inactive categories remain available with an **(inactive)** label. Deleting a selected unused category clears that category filter; the other filters are kept.

Select **Clear all** to remove all three due-list filters. Summary's **Maintenance due** card opens this same list.
