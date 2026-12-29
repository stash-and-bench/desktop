# Use Summary and manage kit reference data

[Back to the manual](README.md)

## Review the collection on Summary

1. Open **Summary** under **COLLECTION**.
2. Figures reload when you enter or return to Summary. Select **Refresh** to reload them while staying here.
3. Review kit counts, saved cost totals, and the status, kind, and scale breakdowns.
4. Select a kit status, kind, or scale breakdown row, or a Workshop card, to open the related filtered list.

![Summary with kit metrics, cost coverage, breakdowns, and Workshop shortcuts](images/summary.png)

### Kit figures

| Figure | Meaning |
| ------ | ------- |
| **Active kits** | All kits except those with status **Trashed**. |
| **Stash status** | Active kits with status **Stash**. |
| **In progress** | Active kits with status **Started** or **On Hold**. |
| **Completed** | Active kits with status **Completed**. |
| **Kits with cost** | Active kits that have at least one recorded cost value. |
| **Missing cost** | Active kits without a recorded cost value. |

**By status**, **By kit kind**, and **By scale** show a count and share of active kits. The scale breakdown uses model-scale ordering rather than plain alphabetical ordering.

Kit counts and percentages cover the **whole collection outside trash**, independently of any catalog search or filters. This includes wishlist, sold, and other non-trashed statuses. Each breakdown row opens Kits with that status or lookup assignment and clears unrelated filters, so its count matches the destination at the time of the summary. **Unspecified** opens kits without that lookup assignment; an assigned empty lookup name appears separately as **(empty name)**. Inactive lookups remain filterable. Catalog results describe the filtered subset; returning to Summary refreshes the collection totals after changes.

### Cost figures

- **Total USD** and **Total EUR** add the corresponding saved values on active kits. **Saved local [currency]** totals group local amounts by their saved currency code; for example, UAH and PLN appear separately. Changing preferences does not convert these historical totals.
- **Original cost totals** group original amounts by their saved currency codes.
- Refreshing Summary does not fetch exchange rates or recalculate records.
- A missing converted value is not inferred from the original amount.
- Missing amounts are excluded from totals. **Not recorded** means there are no saved amounts in that valuation; a saved zero displays **0.00** and counts as valued. USD and EUR show how many kits have that saved valuation and how many are missing it. Original and local groups show their contributing kit counts, so totals may represent only part of the collection.
- A legacy local amount without a valid saved currency code appears under **Currency unspecified**. It is never assigned the current preferred currency.

See [Build and manage the kit collection](ManagingKits.md) for exchange-rate caching and the recalculation procedure.

### Workshop shortcuts

Workshop shortcuts open Inventory or Maintenance Due and clear previous filters.

| Card | Destination |
| ---- | ----------- |
| **Active tools** | **Tools**, excluding Retired, Sold, and Discarded tools. |
| **Maintenance due** | **Maintenance Due** for tracked tools due through the next 30 days. |
| **Broken tools** | **Tools** filtered to status Broken. |
| **Low stock** | **Materials** filtered to Low stock, excluding Out of stock. |
| **Out of stock** | **Materials** filtered to Out of stock. |
| **Expired** | **Materials** filtered to Expired. |
| **Expiring soon** | **Materials** filtered to Expiring soon. |

These cards are shortcuts into existing lists. They do not change inventory records.

## Understand kit reference data

**Lookups** maintains the reusable values used by kit forms and filters:

- **Manufacturers**
- **Scales**
- **Sellers**
- **Kit Types / Kinds**

You can add, rename, deactivate and reactivate lookup values. [Merging equivalent scales](#merge-scales) is the only action here that permanently removes an entry.

Manufacturers and sellers are also shared with tools and materials. Changes refresh the affected inventory filters and editor choices, including pages you have already opened. Current filter and editor selections stay assigned to the same values when names or active states change.

In **Lookups**, the **Kits** seller filter, and the kit, tool, and material editors, active sellers appear first, followed by any visible inactive sellers. Each group is alphabetical, ignoring capitalization. Sorting the **Kits** grid by **Seller** keeps all seller names in one alphabetical list regardless of status.

Use **Search lookup values** to filter the selected type by name. Search ignores letter case and works together with **Show inactive**. The shown/total count describes the current results. The type list keeps separate active and inactive totals. Search preserves the order of scales and sellers.

## Add a lookup value

1. Open **Lookups** under **COLLECTION**.
2. Select **Manufacturers**, **Scales**, **Sellers**, or **Kit Types / Kinds**.
3. Enter a name in **New value**.
4. Select the corresponding **Add** button.

The name is trimmed, required, limited to 100 characters, and must be unique within that lookup type without regard to uppercase or lowercase.

## Rename a lookup value

1. Select the lookup type.
2. Select the value in the grid.
3. Edit **Selected value**.
4. Select **Save**.

Existing kits immediately refer to the renamed value because it is the same shared entry.

## Deactivate or reactivate a value

Deactivate a value when it should remain on existing records but should no longer be offered for new selections.

1. Select the lookup type and value.
2. Select **Deactivate**.
3. Read the confirmation and select **Deactivate**.

To restore it:

1. Select **Show inactive** if the inactive row is not visible.
2. Select the inactive value.
3. Select **Reactivate** and confirm.

The page normally includes inactive values and labels each row **Active** or **Inactive**. The selected-value editor explains whether a value is available for new selections. Assigned inactive values remain visible on existing kits, tools, and materials and can remain selected while editing them. Inventory filters include inactive values and mark them **(inactive)** so older records remain easy to find. New drafts offer active values.

## Clear the selected editor

Select **Clear** to clear the current row selection and the **Selected value** editor. This does not delete or deactivate anything.

## Enter and understand scales

Scale names are stored and displayed exactly as entered. For numeric model-scale ordering, use one of these exact forms:

```text
1/35
1:72
```

The denominator must be a positive whole number without leading zeroes. Spaces, signs, other separators, overflow values, and text such as `1 / 35` are not recognized as numeric scales for ordering.

Recognized scales appear first by increasing denominator, so 1/24 appears before 1/35 and 1/72. Unrecognized non-empty text follows in text order; an empty value and then a missing value appear last where those values are present.

The application does not rewrite a scale name to a different format.

### Merge scales

If **Summary** splits your kits between `1/24` and `1:24`, choose which spelling to keep. If you have only one entry and want to change its spelling, [rename it](#rename-a-lookup-value).

1. Open **Collection → Lookups → Scales**. Search for `24` to see both spellings. Use **Show inactive** if needed.
2. Select **1:24** to keep it. If it is inactive, select **Reactivate** first.
3. Select **Merge 1/24 into 1:24**. Check the direction and the number of kits, including any in Trash. To keep `1/24` instead, cancel and select that row.
4. Choose **Merge** to move the kits and permanently remove the old scale, or **Cancel** to leave both entries unchanged.

![Scales filtered by 24 with 1:24 selected and the Merge 1/24 into 1:24 button visible](images/lookups.png)

The old entry can be inactive or unused. The merge covers all kits assigned to it, even those hidden by filters. It preserves kit status, so **Summary** still excludes Trash. A filter on the removed scale switches to the spelling you kept.

Only matching ratios in the two supported forms can merge. For example, `1/14`, `1/124` and `1/024` cannot merge into `1:24`. Startup, restore and [Scalemates imports](ImportAndExport.md#scalemates-field-mapping) reuse the existing spelling. If both spellings already exist, they remain separate until you merge them.

## Reference-data limitations

The **COLLECTION** and **WORKSHOP** groups each have a **Lookups** page. Workshop Lookups uses the same type selector, counts, search, **Show inactive**, quick-add, and selected-value editing pattern for **Storage Locations**, **Tool Categories**, and **Material Categories**. Categories and locations also have descriptions and sort orders. Tool and material category rules are described in [Catalog tools and record maintenance](ToolsAndMaintenance.md) and [Track materials, stock, and expiration](Consumables.md).

## Manage storage locations

1. Open **Lookups** under **WORKSHOP** and select **Storage Locations**, or select **Manage** beside the storage-location field in a tool or material editor.
2. Search by name or description and use **Show inactive** to include inactive values. The type selector shows active/inactive counts; the search bar shows the number of matching values.
3. For a quick addition, enter **New value** and select **Add location**. To enter more details, select **New**, complete **Name**, optional **Description**, a whole-number **Sort order**, and **Active**, then select **Add location**. Select an existing row and **Save** to update it; **Clear** clears the selected editor.
4. If opened from an editor, select **Return to editor**. Your draft, including an unsaved material photo, is preserved and the selected active location is applied. A newly saved location is selected automatically.

Locations are shared between tools and materials and included in filters and Excel export. Names are required, unique without regard to case, and limited to 100 characters; descriptions allow 1,000 characters. Lower sort-order values appear first, with ties ordered by name. Negative sort orders are accepted.

![Workshop Lookups with Storage Locations selected, type counts, search, and value editor](images/storage-locations.png)

In a narrow window, choose the lookup type from the dropdown and switch between **Existing values** and **Editor**. Enter or F2 edits the selected location; Ctrl+N starts a new one. The manager waits for a pending save/delete and its inventory refreshes before allowing you to leave.

Renaming a location updates its displayed name on assigned inventory. **Deactivate** and **Reactivate** ask for confirmation. Deactivating hides the value from new assignments; existing assignments remain selectable and are marked **inactive**. Inactive locations remain available in inventory filters. Switching lookup types clears the selected row and its editor. If you return from a category type, your draft's storage-location choice stays as it was.

To remove a location, select its row, select **Delete**, and read the confirmation. Deletion clears that location's assignments on tools and materials without deleting inventory records, maintenance, relationships, or photos. This cannot be undone.

