# Track consumables, stock, and expiration

[Back to the manual](README.md)

## Find and inspect consumables

1. Open **Consumables** under **WORKSHOP**.
2. Enter text in **Search** to match a name, manufacturer, product code, description, or notes.
3. Filter by **Category**, **Manufacturer**, **Tracking mode**, **Stock status**, **Storage**, or **Expiration**.
4. Choose **Sort by** and optionally **Descending**.
5. Select a row to load its details.

Sort choices are **Name**, **Category**, **Manufacturer**, **Stock status**, **Expiration date**, and **Purchase date**. Select **Clear all** to return to name order with no filters.

<!-- SCREENSHOT: SS-016 | Consumables showing Low stock and Categories, all filters, Low or out of stock, thumbnails, stock and expiration columns, and row actions -->

Details show the primary photo, overview, formatted notes, current stock, quick stock actions, purchase and lifecycle data, and related tools. Select **Open product URL** to open a valid HTTP or HTTPS address.

On a smaller window, use **View consumable details** and **Back to consumables**.

## Add a consumable

1. Open **Consumables** and select **Add consumable**.
2. Enter **Name** and choose **Category**.
3. Choose a **Tracking mode**.
4. Complete the stock fields shown for that mode.
5. Add optional location, seller, cost, lifecycle, photo, and notes information.
6. Select **Add consumable**.

<!-- SCREENSHOT: SS-018 | Add or Edit Consumable showing Tracking mode, a visible mode-specific stock section, and purchase/opened/expiration dates -->

New consumables default to **Not tracked**, current quantity 0, unit **Pieces**, and approximate level **Unknown**. Values entered in one tracking mode remain preserved when you switch to another mode, but only the selected mode controls current stock status.

### Consumable fields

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
| **Original cost/currency** and converted costs | Optional nonnegative amounts. Original and local amounts each require their own currency code. **Recalculate using preferred currency** uses the fixed mock rates shown in the editor; saved local values retain their currency across preference changes. |
| **Product URL** | Optional absolute HTTP or HTTPS address; up to 2,048 characters. |
| **Purchase date** | Optional. |
| **Opened date** | Optional. |
| **Expiration date** | Optional; cannot be earlier than either the purchase date or opened date. |
| **Photo** | Optional single processed primary photo. See [Manage consumable photos and tool relationships](PhotosAndRelationships.md). |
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

There are two similarly named presets with different scope:

- **Low Stock** in the left navigation shows only items whose computed state is **Low stock**.
- **Low stock** at the top of **Consumables**, and the **Low or out of stock** checkbox, show both **Low stock** and **Out of stock** items.

Summary's **Low stock** card uses the left-navigation behavior and shows only Low stock. Summary's **Out of stock** card opens that exact state separately.

## Change stock quickly

<!-- SCREENSHOT: SS-017 | Consumable details showing the photo, computed stock state, exact or approximate quick actions, expiration status, and related tools -->

For an exact-quantity item:

1. Select **+1** to add one, or **-1** / **Use one** to subtract one.
2. To replace the count, enter a nonnegative value in **Set quantity** and select **Set**.

For an approximate-level item:

1. Choose the new level.
2. Select **Set level**.

The update is saved immediately through the normal consumable validation. A quantity cannot go below zero.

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

## Edit or reset a consumable

1. Double-tap a row or select its **Edit consumable** action.
2. Make changes.
3. Select **Save changes**.

Select **Reset** to reload all saved fields and the saved photo state. Select **Cancel** to discard pending form and photo changes.

## Delete a consumable permanently

> **Warning:** deleting a consumable cannot be undone.

1. Select the row's **Delete consumable** action.
2. Read the confirmation. If tools are linked, the message reports how many.
3. Select **Delete**.

The consumable and its primary photo are removed. Relationship rows are removed, but the linked tools remain.

## Manage consumable categories

1. Open **Consumables** and select **Categories**.
2. Select **New** for a new category, or select an existing row to edit it.
3. Complete **Name**, **Description**, **Sort order**, and **Active**.
4. Select **Add category** or **Save category**.
5. Select **Back to consumables** when finished.

Category rules are the same as tool categories:

- Name is required, unique without regard to case, and up to 100 characters.
- Description is optional and up to 1,000 characters.
- Sort order must be a whole number; lower values appear first and negative values are accepted.
- Inactive categories remain on assigned records but are omitted from normal new choices.
- An unused category can be deleted permanently after confirmation.
- A category used by a consumable cannot be deleted.

