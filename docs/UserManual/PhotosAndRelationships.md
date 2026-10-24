# Manage consumable photos and tool relationships

[Back to the manual](README.md)

## Add a primary consumable photo

Each consumable can have one primary photo.

1. Open **Add Consumable** or edit an existing consumable.
2. In **Photo**, select **Select photo** or **Replace photo**.
3. Choose one JPEG, PNG, or WebP file in **Select consumable photo**.
4. Wait for processing to finish and check the preview, dimensions, and size shown in the form.
5. Optionally select **Open preview**.
6. Save the consumable.

While processing, **Cancel photo processing** keeps the previous photo choice, including a pending replacement or removal. The form shows when cancellation is in progress. If processing fails, choose another file to retry; the previous choice remains available.

![Consumable Photo section with a saved sample image and photo controls](images/consumable-photo.png)

The selected image is normalized for orientation, reduced when necessary without being enlarged, and stored in the catalog with a thumbnail. The original file and its metadata are not retained as an archive.

### Supported input and current default limits

| Item | Limit |
| ---- | ----- |
| Source format | Still JPEG, PNG, or WebP |
| Number of photos | One primary photo per consumable |
| Source file size | 20 MB |
| Decoded source pixels | 40,000,000 pixels |
| Stored main-image longest edge | 1,920 pixels |
| Stored main-image size | 5 MB |
| Thumbnail longest edge | 256 pixels |
| Thumbnail size | 256 KB |

Animated images are rejected. The selected file must also be structurally valid, decodable with available memory, and reducible to the stored-image and thumbnail limits. An installation can have different configured limits; the message shown after a failure describes the active restriction.

## Preview a photo

- In the editor, select **Open preview**.
- In consumable details, select **Open larger preview**.
- **Fit to window** (**F**) shows the whole photo without enlarging small images and follows window resizing.
- **Actual size** (**0**) maps each image pixel to one screen pixel, including on high-DPI displays.
- Use **Zoom in**, **Zoom out**, **+**, **-**, or the mouse wheel to zoom. Wheel zoom keeps the point under the pointer in place where the image bounds allow it.
- Drag the image, use the arrow keys, or select the **Pan** buttons to move around a zoomed image.
- Press **Tab** to reach every preview control and **Enter** or **Space** to activate the focused button.
- Select **Close** or press **Escape** to close the preview window. Opening it again starts in Fit to window.

![Photo preview with fit, actual-size, zoom, pan, and Close controls](images/photo-preview.png)

If a stored image cannot be displayed or read, **Retry loading photo** reloads just the photo. Other consumable details and relationships remain available. If retry still fails, edit the consumable to replace or remove the photo. Its database content stays unchanged unless you deliberately replace or remove it and save; other fields can still be saved.

## Replace or remove a photo safely

Replacement and removal stay pending until you save the consumable.
The Photo section explicitly labels pending replacement and removal. A failed or canceled replacement preserves that pending choice as well as the saved photo.

To replace a photo:

1. Edit the consumable.
2. Select **Replace photo** and choose a new supported file.
3. Check the processed preview.
4. Select **Save changes**.

To remove a photo:

1. Edit the consumable.
2. Select **Remove photo**. The form reports that the stored photo will be removed when you save.
3. Select **Save changes**.

Select **Reset** to restore the currently saved edit state, or **Cancel** to return. When prompted, **Discard** abandons pending form and photo changes, **Save** saves them before continuing, and **Stay** keeps the draft open. Save waits for pending photo processing; Discard cancels it. A new consumable's processed image is not written to the catalog unless the consumable saves successfully.

Deleting a consumable also permanently deletes its stored photo.

## Protect and export photos

- A database backup includes the stored main image and thumbnail.
- Restoring the database restores those images with the consumable.
- CSV export contains no consumables.
- Excel export reports only whether a photo exists, its content type, dimensions, and main-image byte length. It does not contain the image bytes or extract image files.

Use a database backup, not export, when you need complete photo recovery. Replacing or deleting photos may not immediately reduce the database file size.

## Understand tool-consumable relationships

A relationship connects one tool and one consumable for reference. Available types are:

- **Required**
- **Replacement part**
- **Recommended**
- **Compatible**

Relationships do not reserve stock, add purchases, create a shopping list, or automatically change quantities. A tool's Required group displays a useful stock summary, but remains informational.

![Tool details with maintenance attention and required-consumable stock summary](images/tool-details.png)

Scroll down in the same details pane to manage the grouped links:

![Tool consumables grouped by relationship type with Open, Edit, and Remove actions](images/tool-relationships.png)

## Add a relationship from a tool

1. Select the tool on **Tools**.
2. In **Consumables**, select **Add relationship**.
3. Choose **Relationship type**.
4. Search by consumable name, manufacturer, or product code.
5. Select a candidate. Results show current stock and storage and are limited to 50.
6. Enter optional **Relationship notes**.
7. Select **Add relationship**.

## Add a relationship from a consumable

1. Select the consumable on **Consumables**.
2. In **Related Tools**, select **Add relationship**.
3. Choose **Relationship type**.
4. Search by tool name, manufacturer, or product code.
5. Select a candidate from the results.
6. Enter optional notes.
7. Select **Add relationship**.

![Relationship editor with endpoint, type, candidate search, and notes](images/relationship-editor.png)

Search updates after a short delay. Select **Refresh** to reload candidates immediately. Changing the search or type clears the previous selection and results while the new search runs. Both directions show up to 50 results. Candidates exclude only an already-linked combination of the same tool, consumable, and selected type. The same tool and consumable can therefore be linked again under a different type. If there are no matches, try a different search or type.

An exact tool-consumable-type duplicate is rejected. Relationship notes are optional and limited to 4,000 characters.

## Edit a relationship

1. Select **Edit relationship** beside the link.
2. Change the type and/or notes.
3. Select **Save relationship**.

The two linked records cannot be changed in edit mode. If the new type would duplicate another existing link for that pair, the save is rejected.

## Open the linked item

Select **Open** on a relationship to navigate to the opposite record.

- From consumable details, the linked tool opens in **Tools** details.
- From tool details, the linked consumable opens in **Consumables** details.

Both directions reveal the details automatically, including in a compact window or when the destination is outside the current filters. Filters and sorting stay in place. Use the labeled **Back to [record]** button in details to return to the originating record. Following more relationships keeps a route back through the records you opened. Choosing another page from the main navigation clears that route.

In compact windows, **Back to tools** or **Back to consumables** returns to that inventory list. Resizing from desktop to compact keeps explicitly opened details visible.

## Remove a relationship

1. Select **Remove relationship** beside the link.
2. Read the message naming the relationship type and opposite item.
3. Select **Remove**.

Only the relationship row is removed. Neither the tool nor the consumable is deleted.

