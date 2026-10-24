# Build and manage the kit collection

[Back to the manual](README.md)

## Add a kit

1. Open **Add Kit** under **COLLECTION**, or open **Kits** and select **Add kit**.
2. Enter the required basic information: **Name**, **Status**, **Manufacturer**, **Scale**, and **Kit type / kind**.
3. Enter **Original cost amount** and choose **Original cost currency**. These fields are required in the kit editor even though the amount label does not currently show an asterisk.
4. Complete any optional purchase information, external link, and memo.
5. To fill the converted cost fields, select **Recalculate using preferred currency**.
6. Select **Create Kit**.

After a successful save, the application returns to **Kits** and reloads the list. A new kit's status defaults to **Stash**. After you create a kit successfully, the next new entry may remember the last manufacturer, scale, and seller you used.

![Kit editor with basic and purchase information](images/kit-editor.png)

### Kit fields

| Field | Description |
| ----- | ----------- |
| **Name** | Required. The main display and name-search value; up to 200 characters. |
| **Status** | Required. New kits start as **Stash**. See status behavior below. |
| **Manufacturer** | Required. Managed on **Lookups**. An assigned inactive manufacturer remains visible while editing. |
| **Manufacturer Code** | Optional maker or catalog code; up to 100 characters. The Kits grid calls this **Code**. |
| **Scale** | Required. The text of the selected scale is preserved exactly. |
| **Kit type / kind** | Required. The grid and details sometimes shorten this to **Kind**. |
| **External link** | Optional absolute HTTP or HTTPS address; up to 2,048 characters. Other address types are rejected. |
| **Bought date** | Optional purchase date. |
| **Seller** | Optional shared seller value managed on **Lookups**. |
| **Original cost amount** | Required nonnegative number. |
| **Original cost currency** | Required. Choices include USD, EUR, UAH, PLN, DKK, GBP, CAD, and JPY; an assigned historical code is retained when editing. |
| **Cost USD**, **Cost EUR**, **Cost [local currency]** | Saved nonnegative values. They may be entered directly or filled by recalculation. |
| **Exchange rate updated at** | Source update time of the rates used for conversion. |
| **Memo** | Optional formatted text; up to 4,000 characters. |

If a required value is unavailable, add or reactivate it on **Lookups**, return to the editor, and select **Reload lookups**. See [Use Summary and manage kit reference data](SummaryAndLookups.md).

## Understand kit statuses

Available statuses are **Wishlist**, **Preordered**, **In Transit**, **Backlog**, **Stash**, **Started**, **On Hold**, **Completed**, **For Sale**, **Sold**, **Reserved for Kitbash**, and **Trashed**.

The application uses some statuses in specific calculations:

- **Trashed** kits are excluded from the normal Kits list and from Summary's active-kit figures.
- **Stash** supplies the **Stash status** count on Summary.
- **Started** and **On Hold** are combined in the **In progress** count.
- **Completed** supplies the completed count.

Other statuses are available for organizing and filtering the collection; the application does not attach additional automatic workflow to them.

## Use saved currency conversions

Cost conversions are saved with each record. They do not update continuously.

To calculate the saved values:

1. Enter **Original cost amount**.
2. Choose **Original cost currency**.
3. Select **Recalculate using preferred currency**.
4. Check the USD, EUR, local-currency, and update-time fields.
5. Save the kit.

Recalculation fetches rates from the free [ExchangeRate-API](https://www.exchangerate-api.com), with no account or API key required. The rates are stored in desktop settings and reused for six hours, including after restarting the app. The source publishes daily rates. Settings shows the cached values, when they were fetched, and when the cache expires.

When the cache is missing or expired, recalculation requires internet access. If fetching fails, the editor shows an error and keeps the existing converted amounts. Retry when the connection is available.

Conversion divides the original amount by its USD-relative rate, multiplies by the target rate, then rounds to two decimal places away from zero. The record's rate timestamp identifies the source's rate update time. Unsupported source or target currencies are rejected instead of receiving a 1:1 rate.

Changing the local currency in **Settings** affects new empty entries and future explicit recalculations. Saved costs keep their currency labels, and unrelated edits preserve original purchase values and decimal precision. Open and explicitly recalculate a record when you want a new saved local-currency value. A historical amount without a currency is shown as **Currency unspecified**; recalculation can replace it with a known amount/currency pair before saving.

## Write and preview a memo

The **Memo** editor has compact **Write** and **Preview** tabs. Each tab uses the full editor width, and a character counter remains visible below it.

1. Enter text under **Write**.
2. To format existing text, select it and choose **Bold**, **Italic**, **Inline code**, or another toolbar action.
3. With no selection, **Bold**, **Italic**, and **Inline code** insert and select placeholder text for you to replace.
4. **Heading**, **Bulleted list**, and **Numbered list** apply to the selected or current lines. Select the same action again to remove that line formatting.
5. **Link** inserts editable link text and an `https://` target. Only HTTP and HTTPS links are active in the saved preview.
6. Switch to **Preview** to check the result, then save the kit. Returning to **Write** preserves your text, selection, and undo history.

While editing in **Write**, use **Ctrl+B** for bold, **Ctrl+I** for italic, **Ctrl+K** for a link, and **Ctrl+`** for inline code. Use **Ctrl+Alt+2** for a heading, **Ctrl+Shift+8** for bullets, and **Ctrl+Shift+7** for numbering. **Ctrl+Z** undoes edits; **Ctrl+Y** or **Ctrl+Shift+Z** redoes them. Toolbar tooltips also show the formatting shortcuts.

![Memo Write tab with Markdown source and toolbar](images/memo-write.png)

![Memo Preview tab rendering the same text](images/memo-preview.png)

Supported preview content includes paragraphs, line breaks, headings, bold, italic, lists, safe links, and inline code. Raw HTML, images, tables, and task lists do not become active rich content. The counter includes Markdown markers and line breaks. At 4,000 characters it shows **Limit reached**. If toolbar or keyboard formatting would exceed the limit, an inline message explains how many characters over the limit it would be; the text and selection are kept so you can shorten the memo and retry.

Existing plain notes are still valid memo text. Export writes the Markdown source rather than the formatted appearance.

## Find, filter, and sort kits

1. Open **Kits**.
2. Enter part of a name, manufacturer code, or manufacturer in **Search kits**, if needed.
3. Expand **More filters and sorting** and choose any combination of **Manufacturer**, **Status**, **Scale**, **Kit type / kind**, **Seller**, and **External link**. The scale and kind lists also offer unassigned values.
4. Choose **Sort by**: **Name**, **Manufacturer**, **Scale**, **Kit kind**, **Status**, **Bought date**, **Seller**, **Cost**, or **Updated**. You can also select the corresponding grid header; select it again to reverse direction.
5. Select **Descending** to reverse the selected sort.
6. Select a row to load its full details.

The **External link** filter offers any link state, only records with a link, or only records without a link.

Active filters appear below the filter controls. Select an indicator to remove just that filter. Select **Clear all** to remove search and filters and exclude trashed kits while keeping your sort choice and direction.

Refresh, sorting, and saved edits keep the selected kit and refresh its details while it remains in the results. If a filter or status change removes it from the results, both selection and details clear. An empty collection offers **Add kit**; a search or filter with no results offers filter controls instead.

Drag the right edge of the **Name** column header to resize it between 100 and 600 logical pixels. Its width is saved automatically and restored when you return to Kits or restart the application. The default width is 220 logical pixels.

![Kits with secondary filters and sorting expanded](images/kits-filters.png)

### Find trashed kits

The **Include trash** checkbox includes trashed kits alongside other kits. Choosing **Trashed** under **Status** shows only trashed kits and automatically enables **Include trash**. Turning **Include trash** off clears the Trashed status filter.

To show only trashed kits:

1. Choose **Trashed** under **Status**.
2. Remove other filters if needed.

## View kit details

Select a Kits row to see details at the right side of a wide window. On a smaller window, select **View details** in the row first.

Details include the original and converted costs, rate timestamp, update time, external address, and rendered memo. To open the address in the system browser, double-click the address in the details pane or use the link action in the row's **External** column.

![Selected kit details with saved costs and rendered memo](images/kit-details.png)

If an address is not a valid HTTP or HTTPS link, the application does not open it.

## Edit, reset, or cancel

To edit a kit:

1. Double-tap its row, select the row's **Edit kit** action, or select **Edit** from its details.
2. Change the required or optional fields.
3. Select **Save Changes**.

While editing:

- **Reset** reloads the values currently saved in the catalog, including the memo.
- **Cancel** starts the return to Kits. If the draft has changed, choose **Save**, **Discard**, or **Stay**.
- In a new-kit form, **Reset** clears the form and restores new-entry defaults.

Reset also asks **Save / Discard / Stay** when changes are pending. Navigation and application close use the same protection. See [unfinished edits](GettingStarted.md#save-or-discard-an-unfinished-edit).

## Move a kit to trash

Moving a kit to trash changes its status; it does not permanently delete the kit.

1. Open **Kits**.
2. Select the row's **Move to trash** action.
3. Read the confirmation, then select **Move to trash**.

The kit disappears from the normal list because its status is now **Trashed**.

## Recover a trashed kit

1. Open **Kits**.
2. Enable **Include trash**, or choose **Trashed** under **Status**.
3. Select the row's **Restore to Stash** action, or select the kit and use **Restore to Stash** in its details.

Restore sets the kit's status to **Stash** and keeps its other saved data, including its memo and costs. A restored kit disappears from a Trashed-only view. You can still edit a trashed kit to choose another status.

There is no permanent kit-delete action in the application.
