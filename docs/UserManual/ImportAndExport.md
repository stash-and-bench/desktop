# Import and export data

[Back to the manual](README.md)

## Import a Scalemates stash CSV

Import adds model kits from a Scalemates **My stash** CSV. It does not import tools, maintenance, materials, photos, categories, storage locations, or relationships.

1. In Scalemates, obtain the CSV export for **My stash**.
2. Open **Import** under **UTILITIES**.
3. Select **Select Scalemates CSV** and choose the file.
4. Choose **Status for imported kits**. The initial choice is **Backlog**.
5. Review the automatic **Pre-import validation** summary. Validation reads the file and current catalog without saving kits or lookups.
6. Rows without links are skipped by default for retry safety. To include them, select **Include rows without links** and then **Validate selected file**. Including these rows can add duplicate copies on every retry.
7. Read **Commit and retry policy**, then select **Import validated rows**. Progress shows rows read, committed, skipped, and invalid. Use **Cancel** to stop processing.
8. Review **Rows read**, **Imported**, **Already imported**, **Invalid**, and the missing-link count. A stopped or canceled import keeps its partial counts and errors.
9. Select **Export error report (CSV)** to save the file name, operation, outcome, partial counts, CSV record numbers, error kinds, and reasons. Record zero denotes a file/catalog error. The report uses the same safe local save process as other CSV exports.
10. Correct the source file, reselect it if edited, and validate before retrying. **Validate selected file** rereads the selected in-memory file and current catalog; reselecting loads changed file contents.

![Import validation with a sample CSV and a read-only validation summary](images/import-validation.png)

Scroll to **Last validation or import result** to inspect counts and row errors before saving any kits:

![Validation result counts, invalid-row reason, and CSV error-report action](images/import-results.png)

Canceling the file picker changes no data. Each kit is committed separately. Invalid individual rows are skipped. Malformed CSV or a storage failure stops processing at that record; Cancel stops at the next cancellation point. Kits committed before stopping remain saved, and their counts and earlier row errors remain visible. Lookup values are saved separately and can remain even if the associated kit is never saved. A canceled kit transaction rolls back that kit; cancellation after its commit still counts it as imported. Affected lists, filters, lookups, and Summary refresh whenever any kit or lookup was committed.

If validation stops after readable records, the summary describes only that prefix. You can import its valid rows, but parsing will stop again at the malformed record. Rows after that point have not been validated or imported. Validation counts are a snapshot; import checks the catalog again before saving, so a stale summary cannot bypass duplicate accounting.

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

| Scalemates column | Stash & Bench destination | Special handling |
| ----------------- | ----------------------------- | ---------------- |
| Title | Name | Required; up to 200 characters. |
| Brand | Manufacturer | A non-empty value not already present is created as a lookup. |
| Number | Manufacturer Code | Up to 100 characters. |
| Scale | Scale | **No** becomes missing. Import uses an exact match first, then an equivalent spelling, even if inactive. It creates a new scale only when neither exists. |
| Type | Kit Kind | A non-empty value not already present is created as a lookup. |
| Price | Original cost and the matching converted-currency field | See the price format below. |
| Bought on | Bought Date | See the date format below. |
| Bought at | Seller | A non-empty value not already present is created as a lookup. |
| Link | External Link | Must be HTTP/HTTPS; used for repeat-import accounting. |
| Topic, Location, Room, Shelf, Box | Notes | Combined as plain text that remains valid Markdown. |

For example, if you have only `1:24`, a row with `1/24` uses `1:24`. The same rule works in reverse. If both already exist, you can [merge scales](SummaryAndLookups.md#merge-scales) in Lookups. This changes the scale assigned to the kits and keeps each kit as a separate record.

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
- Rows without a link cannot be reliably recognized. They are skipped by default and appear in the error report. Explicitly including them preserves multiple copies, but each retry can add those copies again. Supply links for repeat-safe imports.

Import is an add operation, not a two-way synchronization or record merge. It does not update existing kits from later Scalemates changes.

## Export a snapshot

1. Open **Export** under **UTILITIES**.
2. Choose **Export to Excel** or **Export to CSV**.
3. In **Save model kit export**, choose a folder and file name.
4. Confirm an overwrite if Windows asks.
5. Check the completion message for the saved size and selectable file path.

![Export page explaining Excel and CSV coverage](images/export.png)

The suggested name includes a timestamp, for example `stash-and-bench-20260819-143000.xlsx`. If a save picker is unavailable, the app saves to **Stash & Bench Exports** under Documents, or under the application folder when Documents is unavailable. If the file already exists, the app adds a number, as in `stash-and-bench-20260819-143000 (1).xlsx`. The completion path shows the actual name used.

The fallback folder deliberately retains its former name so earlier exports
remain together after the Stash & Bench update.

The page reports creation, saving progress, waiting for disk writes, and finalizing the save. Use **Cancel export** to cancel before the final save commits. A save that has already committed is reported as saved even if Cancel was just pressed. Workbook creation and the system file picker may need to finish their current operation before cancellation takes effect.

Local exports are written and flushed to a temporary file in the selected folder before atomically replacing the destination. Cancellation before commit and known failures before replacement leave an existing export intact. An unexpected failure may require checking the destination; follow the reported outcome. Storage providers that cannot supply a local file path are rejected before writing; choose a local folder when prompted.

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

Inventory uses the label **Materials**. For workbook compatibility, the sheet names still use **Consumables** and **Consumable Categories**.

Workshop sheets include stable identifiers so maintenance rows and relationship endpoints can be understood alongside the main inventory sheets. Tools, maintenance, and consumables include original purchase amounts/currencies and saved USD, EUR, and local amounts with the local currency code and rate update timestamp. Consumables also include tracking inputs, computed stock, lifecycle and computed expiration, notes, and photo metadata.

### Photo and recovery limits of export

Excel reports **Has Photo**, content type, dimensions, and the stored main-image byte length. It never contains photo bytes or exported image files. CSV has no material data.

Exports are one-way snapshots. The application cannot import its own CSV or Excel output, and export does not provide exact full-catalog recovery. Use [database backup](BackupAndRestore.md) when you need to preserve photos, relationships, and the complete catalog in a restorable form.

## If export fails

The page remains open and reports the format-specific outcome. A local save failure identifies the destination and confirms that it was left unchanged. Check free disk space, folder permissions, and whether Excel or another application has the destination open, then try again. Unexpected failures ask you to check the destination rather than assuming its state. See [Troubleshooting](Troubleshooting.md) for focused guidance.
