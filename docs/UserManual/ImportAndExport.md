# Import and export data

[Back to the manual](README.md)

## Import a Scalemates stash CSV

Import adds model kits from a Scalemates **My stash** CSV. It does not import tools, maintenance, consumables, photos, categories, storage locations, or relationships.

1. In Scalemates, obtain the CSV export for **My stash**.
2. Open **Import** under **UTILITIES**.
3. Select **Select Scalemates CSV** and choose the file.
4. Choose **Status for imported kits**. The initial choice is **Backlog**.
5. Check the selected file name and location.
6. Select **Import selected file**.
7. Review **Rows read**, **Imported**, **Already imported**, and **Invalid**.
8. If invalid rows are present, read the **CSV row** and **Reason** entries, correct the source file, and import it again.

<!-- SCREENSHOT: SS-021 | Import showing file selection, imported-kit status, field mapping, selected file, result counts, and a sample invalid-row reason -->

Cancelling the file picker changes no data. A file-level error, such as missing required columns or unreadable CSV data, stops the import. Invalid individual rows do not prevent valid rows from importing.

### Required CSV columns

The header row must contain all of these column names. Matching is not case-sensitive.

```text
Scale
Title
Brand
Number
Topic
Type
Price
Bought on
Bought at
Location
Room
Shelf
Box
Link
```

### Scalemates field mapping

| Scalemates column | Model Kit Manager destination | Special handling |
| ----------------- | ----------------------------- | ---------------- |
| Title | Name | Required; up to 200 characters. |
| Brand | Manufacturer | A non-empty value not already present is created as a lookup. |
| Number | Manufacturer Code | Up to 100 characters. |
| Scale | Scale | **No** becomes missing; a non-empty value not already present is created as a lookup. |
| Type | Kit Kind | A non-empty value not already present is created as a lookup. |
| Price | Original cost and the matching converted-currency field | See the price format below. |
| Bought on | Bought Date | See the date format below. |
| Bought at | Seller | A non-empty value not already present is created as a lookup. |
| Link | External Link | Must be HTTP/HTTPS; used for repeat-import accounting. |
| Topic, Location, Room, Shelf, Box | Notes | Combined as plain text that remains valid Markdown. |

Imported records may lack Manufacturer, Scale, or Kit Kind when the corresponding source cell is blank. The normal kit editor requires you to choose those values before saving a later edit.

### Accepted price and date formats

- **Price** may be blank, or a three-letter currency code followed by a space and a nonnegative number, for example `USD 24.95`.
- The amount uses invariant number formatting. A decimal point is the safest decimal separator.
- **Bought on** may be blank, `0000-00-00`, or a date in `yyyy-MM-dd` form such as `2026-08-19`.
- **Link** may be blank or an absolute HTTP/HTTPS address of up to 2,048 characters.

Generated notes must fit the 4,000-character limit. Other imported text follows the corresponding kit and lookup length limits.

## Understand repeat imports

External links are used to recognize copies that have already been imported. Link comparison ignores uppercase and lowercase.

The accounting is count-based:

- Importing the same link-bearing export again skips the copies already present.
- If one source file contains multiple legitimately owned copies with the same link, those copies are preserved up to the source count.
- Rows without a link cannot be reliably recognized and may import again.

Import is an add operation, not a two-way synchronization or record merge. It does not update existing kits from later Scalemates changes.

## Export a snapshot

1. Open **Export** under **UTILITIES**.
2. Choose **Export to Excel** or **Export to CSV**.
3. In **Save model kit export**, choose a folder and file name.
4. Confirm an overwrite if Windows asks.
5. Check the completion message for the saved size and selectable file path.

<!-- SCREENSHOT: SS-022 | Export showing Excel and CSV choices, their coverage descriptions, progress/status, and a completed saved path -->

The suggested name includes a timestamp, for example `model-kits-20260819-143000.xlsx`. If a save picker is unavailable, the file is written to **Model Kit Manager Exports** under Documents, or under the application folder when Documents is unavailable. Existing names are preserved: another export uses a numbered name such as `model-kits-20260819-143000 (1).xlsx`. The completion path shows the actual name used.

The page reports creation, saving progress, waiting for disk writes, and finalizing the save. Use **Cancel export** to cancel before the final save commits. A save that has already committed is reported as saved even if Cancel was just pressed. Workbook creation and the system file picker may need to finish their current operation before cancellation takes effect.

Local exports are written and flushed to a temporary file in the selected folder before atomically replacing the destination. Cancellation or a write, disk-space, or replacement failure leaves an existing export intact. Storage providers that cannot supply a local file path are rejected before writing; choose a local folder when prompted.

## Choose CSV or Excel

| Format | Contents |
| ------ | -------- |
| CSV | Model kits only. |
| Excel | Model kits plus all supported Workshop report sheets. |

Both formats include trashed kits. Excel also includes all Workshop records, including inactive Workshop lookup rows.

The CSV and Excel **Model Kits** sheet contain the same kit columns:

```text
Name; Manufacturer; Manufacturer Code; Scale; Kit Type / Kind; Status;
Bought Date; Seller; Original Cost Amount; Original Cost Currency;
Cost USD; Cost EUR; Cost Local; Local Currency Code; Exchange Rate Updated At;
External Link; Notes
```

Each local amount is exported with its own saved currency code. Preferences do not relabel or convert exported values. Original purchase values are preserved. Notes contain the raw Markdown source.

### Excel sheets

The workbook contains eight sheets:

1. **Model Kits**
2. **Tools**
3. **Tool Maintenance**
4. **Consumables**
5. **Tool Consumable Relationships**
6. **Tool Categories**
7. **Consumable Categories**
8. **Storage Locations**

Workshop sheets include stable identifiers so maintenance rows and relationship endpoints can be understood alongside the main inventory sheets. Tools, maintenance, and consumables include original purchase amounts/currencies and saved USD, EUR, and local amounts with the local currency code and calculation timestamp. Consumables also include tracking inputs, computed stock, lifecycle and computed expiration, notes, and photo metadata.

### Photo and recovery limits of export

Excel reports **Has Photo**, content type, dimensions, and the stored main-image byte length. It never contains photo bytes or exported image files. CSV has no consumable data.

Exports are one-way snapshots. The application cannot import its own CSV or Excel output, and export does not provide exact full-catalog recovery. Use [database backup](BackupAndRestore.md) when you need to preserve photos, relationships, and the complete catalog in a restorable form.

## If export fails

The page remains open and reports the format-specific outcome. A local save failure identifies the destination and confirms that it was left unchanged. Check free disk space, folder permissions, and whether Excel or another application has the destination open, then try again. Unexpected failures ask you to check the destination rather than assuming its state. See [Troubleshooting](Troubleshooting.md) for focused guidance.
