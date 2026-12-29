# Track materials, stock, and expiration

[Back to the manual](README.md)

## Find and inspect materials

1. Open **Inventory** under **WORKSHOP** and select **Materials**.
2. Enter text in **Search** to match a name, manufacturer, product code, description, or notes.
3. Expand **More filters and sorting**, then filter by **Category**, **Manufacturer**, **Tracking mode**, **Stock status**, **Storage**, or **Expiration**. Active filter fields remain visible when you collapse the area.
4. Choose **Sort by** and optionally **Descending**.
5. Select a row to load its details.

Sort choices are **Name**, **Category**, **Manufacturer**, **Stock status**, **Expiration date**, and **Purchase date**. Select **All Materials** to return to name order with no filters. The command bar identifies the current preset and whether additional filters are active.

![Materials with expanded filters and the selected item's stock controls](images/consumables.png)

Details start with current stock, quick actions and linked tools. Scroll down for the photo, notes, purchase information and dates. Select **Open product URL** to open a valid HTTP or HTTPS address.

On a smaller window, use **View material details** and **Back to inventory**.

![Materials list in a compact window](images/compact-consumables.png)

## Add a material

1. In **Inventory**, select **Materials** and choose **Add material**.
2. Enter **Name**, select **Category** and optionally choose a **Storage location**.
3. Leave **Tracking mode** at **Not tracked** or choose an exact quantity and unit or an approximate level.
4. Expand a section to add product details, dates, costs, a photo or notes.
5. Select **Save** to open the material. For repeated entry, select **Save and add another**. The next material keeps only the active category and storage location. Enter stock and choose a photo separately for each item.

**Save and add another** waits for any photo still processing. If processing fails or you cancel it, the material stays unsaved and the current form stays open with your entries intact. Check the message in **Photo**, then [retry or keep your previous photo choice](PhotosAndRelationships.md#add-a-primary-material-photo) and select **Save and add another** again.

![New material with its default tracking mode](images/add-material.png)

![Material editor showing exact-quantity stock fields](images/consumable-editor.png)

New materials default to **Not tracked**, current quantity 0, unit **Pieces**, and approximate level **Unknown**. Values entered in one tracking mode remain preserved when you switch to another mode, but only the selected mode controls current stock status.

### Material fields

| Field | Description |
| ----- | ----------- |
| **Name** | Required; up to 200 characters. |
| **Category** | Required Workshop category. |
| **Manufacturer** | Optional shared kit manufacturer value. |
| **Product code** | Optional; up to 100 characters. |
| **Description** | Optional; up to 2,000 characters. |
| **Tracking mode** | Required: Exact quantity, Approximate level, or Not tracked. |
| **Package size** | Optional nonnegative number in Exact quantity or Approximate level mode. |
| **Storage location** | Optional shared flat location. Select **Manage** to create or update locations and return to your draft. See [Manage storage locations](SummaryAndLookups.md#manage-storage-locations). |
| **Seller** | Optional shared seller value. |
| **Original cost/currency** and converted costs | Optional nonnegative amounts. Original and local amounts each require their own currency code. **Recalculate using preferred currency** fetches online rates when the six-hour settings cache is missing or expired; saved local values retain their currency across preference changes. |
| **Product URL** | Optional absolute HTTP or HTTPS address; up to 2,048 characters. |
| **Purchase date** | Optional. |
| **Opened date** | Optional. |
| **Expiration date** | Optional; cannot be earlier than either the purchase date or opened date. |
| **Photo** | Optional single processed primary photo. See [Manage material photos and tool relationships](PhotosAndRelationships.md). |
| **Notes** | Optional Markdown-formatted notes; up to 4,000 characters. |

There is no enforced ordering between purchase date and opened date; only the expiration-date relationships are validated.

## Choose a stock-tracking mode

### Exact quantity

Use **Exact quantity** when a count or measured amount is meaningful.

| Field | Rule |
| ----- | ---- |
| **Current quantity** | Required nonnegative decimal number. |
| **Quantity unit** | Required: Pieces, Packs, Sheets, Rolls, Bottles, Tubes, Milliliters, or Grams. |
| **Minimum quantity** | Optional nonnegative threshold. |
| **Target quantity** | Optional nonnegative goal; cannot be below the minimum. |

### Approximate level

Use **Approximate level** when an estimate is sufficient. Choose **Full**, **High**, **Half**, **Low**, **Empty**, or **Unknown**.

### Not tracked

Use **Not tracked** when the item should not participate in stock-status or low-stock calculations. Exact and approximate values remain stored for later use, but are inactive while this mode is selected.

## How stock status is calculated

### Exact quantity rules

| Current and minimum quantities | Status |
| ------------------------------ | ------ |
| Current quantity is 0 | **Out of stock** |
| Current is positive and strictly below minimum | **Low stock** |
| Current is at or above minimum | **In stock** |
| Current is positive and no minimum is set | **In stock** |
| Required data is missing or invalid | **Unknown** |

### Approximate level rules

| Level | Status |
| ----- | ------ |
| Empty | **Out of stock** |
| Low | **Low stock** |
| Full, High, or Half | **In stock** |
| Unknown or missing | **Unknown** |

**Not tracked** always produces **Not tracked**.

## Find low and out-of-stock items

The stock filters have explicit scopes:

- **Low stock** at the top of **Inventory** shows only items whose computed state is **Low stock**, excluding **Out of stock**.
- The **Low or out of stock** checkbox includes both states. Choosing a specific **Stock status** clears this checkbox, and enabling the checkbox clears that specific status.
- **All Materials** clears all stock, expiration, search, and lookup filters.

Summary's **Low stock** card also shows only Low stock. Summary's **Out of stock** card opens that exact state separately.

## Change stock quickly

![Material details scrolled to stock and quick quantity actions](images/stock-actions.png)

For an exact-quantity item:

1. Select **+1** to add one in the unit shown beside the controls, or **-1** to subtract one in that unit.
2. To replace the quantity, enter a nonnegative value in **Set quantity** and select **Set**. Fractional quantities are supported without rounding; use your local decimal separator or a decimal point, without thousands separators.

**-1** requires at least 1 unit and is disabled at zero or for a quantity below 1. Use **Set** to consume part of a unit. At zero, use **+1** or **Set** to add stock first.

For an approximate-level item:

1. Choose the new level.
2. Select **Set level**.

The update is saved immediately after full material validation. A quantity cannot go below zero. Conflicting actions are disabled while an update is pending. If another connection changes the record during validation, the action reports a conflict; refresh and retry. The current filters are reapplied after saving, so an item that no longer matches leaves the list and its selected details close. Values belonging to inactive tracking modes remain stored.

> **No stock history is created.** Quick actions overwrite the current stock value. There is no undo or adjustment log.

## Track expiration

Expiration uses the computer's local calendar date:

| State | Meaning |
| ----- | ------- |
| **No expiration date** | No date is saved. |
| **Expired** | The date is before today. |
| **Expiring soon** | The date is today through 30 days from today, inclusive. |
| **Valid** | The date is later than that 30-day window. |

Use the **Expiration** filter or Summary's **Expired** and **Expiring soon** cards to find affected items.

## Edit or reset a material

1. Double-tap a row or select its **Edit material** action.
2. Make changes.
3. Select **Save changes**.

Select **Reset** to reload all saved fields and the saved photo state, or **Cancel** to return. If the draft has changed, choose **Save**, **Discard**, or **Stay**. Pending photo replacements and removals count as changes. See [unfinished edits](GettingStarted.md#save-or-discard-an-unfinished-edit).

## Delete a material permanently

> **Warning:** deleting a material cannot be undone.

1. Select the row's **Delete material** action.
2. Read the confirmation. If tools are linked, the message reports how many.
3. Select **Delete**.

The material and its primary photo are removed. Relationship rows are removed, but the linked tools remain.

## Manage material categories

1. Open **Lookups** under **WORKSHOP** and select **Material Categories**, or open **Materials** and select **Categories**.
2. Select **New** for a new category, or select an existing row to edit it.
3. Complete **Name**, **Description**, **Sort order**, and **Active**.
4. Select **Add material category** or **Save**. You can also add a name directly using **New value** above the list.
5. Use **Show inactive**, **Deactivate**, and **Reactivate** as in Collection Lookups. Select **Back to inventory** when finished.

Category rules are the same as tool categories:

- Name is required, unique without regard to case, and up to 100 characters.
- Description is optional and up to 1,000 characters.
- Sort order must be a whole number; lower values appear first and negative values are accepted.
- Inactive categories remain on assigned records but are omitted from normal new choices.
- An unused category can be deleted permanently after confirmation.
- A category used by a material cannot be deleted.

