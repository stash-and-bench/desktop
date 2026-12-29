# Manage material photos and tool relationships

[Back to the manual](README.md)

## Add a primary material photo

Each material can have one primary photo.

1. Open **Add Material** or edit an existing material.
2. Expand **Photo** and select **Select photo** or **Replace photo**.
3. Choose one JPEG, PNG, or WebP file in **Select material photo**.
4. Wait for processing to finish and check the preview, dimensions, and size shown in the form.
5. Optionally select **Open preview**.
6. Save the material.

Select **Cancel photo processing** to stop processing the new file. The form shows when cancellation is in progress. If processing fails or you cancel it, your previous photo choice stays intact, including any pending replacement or removal.

If you selected **Save and add another** while the photo was processing, a failure or cancellation stops the save. The form stays open with your entries and a message in **Photo**. Choose another file to retry, or keep the previous choice, even if that means no photo. Select **Save and add another** again to save this material and start the next one.

![Material Photo section with a saved sample image and photo controls](images/consumable-photo.png)

The selected image is normalized for orientation, reduced when necessary without being enlarged, and stored in the catalog with a thumbnail. The original file and its metadata are not retained as an archive.

### Supported input and current default limits

| Item | Limit |
| ---- | ----- |
| Source format | Still JPEG, PNG, or WebP |
| Number of photos | One primary photo per material |
| Source file size | 20 MB |
| Decoded source pixels | 40,000,000 pixels |
| Stored main-image longest edge | 1,920 pixels |
| Stored main-image size | 5 MB |
| Thumbnail longest edge | 256 pixels |
| Thumbnail size | 256 KB |

Animated images are rejected. The selected file must also be structurally valid, decodable with available memory, and reducible to the stored-image and thumbnail limits. An installation can have different configured limits; the message shown after a failure describes the active restriction.

## Preview a photo

- In the editor, select **Open preview**.
- In material details, select **Open larger preview**.
- **Fit to window** (**F**) shows the whole photo without enlarging small images and follows window resizing.
- **Actual size** (**0**) maps each image pixel to one screen pixel, including on high-DPI displays.
- Use **Zoom in**, **Zoom out**, **+**, **-**, or the mouse wheel to zoom. Wheel zoom keeps the point under the pointer in place where the image bounds allow it.
- Drag the image, use the arrow keys, or select the **Pan** buttons to move around a zoomed image.
- Press **Tab** to reach every preview control and **Enter** or **Space** to activate the focused button.
- Select **Close** or press **Escape** to close the preview window. Opening it again starts in Fit to window.

![Photo preview with fit, actual-size, zoom, pan, and Close controls](images/photo-preview.png)

If a stored image cannot be displayed or read, **Retry loading photo** reloads just the photo. Other material details and relationships remain available. If retry still fails, edit the material to replace or remove the photo. Its database content stays unchanged unless you deliberately replace or remove it and save; other fields can still be saved.

## Replace or remove a photo safely

Replacement and removal stay pending until you save the material.
The Photo section explicitly labels pending replacement and removal. A failed or canceled replacement preserves that pending choice as well as the saved photo.

To replace a photo:

1. Edit the material.
2. Select **Replace photo** and choose a new supported file.
3. Check the processed preview.
4. Select **Save changes**.

To remove a photo:

1. Edit the material.
2. Select **Remove photo**. The form reports that the stored photo will be removed when you save.
3. Select **Save changes**.

Select **Reset** to restore the currently saved edit state, or **Cancel** to return. When prompted, **Discard** abandons pending form and photo changes, **Save** saves them before continuing, and **Stay** keeps the draft open. Save waits for pending photo processing; Discard cancels it. A new material's processed image is not written to the catalog unless the material saves successfully.

Deleting a material also permanently deletes its stored photo.

## Protect and export photos

- A database backup includes the stored main image and thumbnail.
- Restoring the database restores those images with the material.
- CSV export contains no materials.
- Excel export reports only whether a photo exists, its content type, dimensions, and main-image byte length. It does not contain the image bytes or extract image files.

Use a database backup, not export, when you need complete photo recovery. Replacing or deleting photos may not immediately reduce the database file size.

## Understand links between tools and materials

A relationship connects one tool and one material for reference. Available types are:

- **Required**
- **Replacement part**
- **Recommended**
- **Compatible**

Relationships do not reserve stock, add purchases, create a shopping list, or automatically change quantities. A tool's Required group displays a useful stock summary, but remains informational.

![Tool details with maintenance attention and required-material stock summary](images/tool-details.png)

Scroll down in the same details pane to manage the grouped links:

![Tool materials grouped by relationship type with Open, Edit, and Remove actions](images/tool-relationships.png)

## Add a relationship from a tool

1. Open the tool in **Inventory**. Select **Link material** under **Linked materials**.
2. Choose the link type and search by name, manufacturer or product code. Check the stock and storage in each result.
3. Select an existing material, enter optional notes and select **Link material**.

## Add a relationship from a material

1. Open the material in **Inventory** and choose **Link tool** under **Linked tools**.
2. Choose a link type, find the tool and select it.
3. Enter optional notes and select **Link tool**.

![Linking an existing material from tool details](images/relationship-editor.png)

The selected item stays fixed while you work. **Ctrl+F** focuses search and **Ctrl+S** saves the link. Use **Cancel** or **Escape** to go back. If you have unsaved changes, choose **Save**, **Discard** or **Stay**. To add a missing item, leave the link editor, create the item in Inventory and then link it.

![Link editor in a compact window](images/compact-link.png)

Search updates after a short delay. Select **Refresh** to reload candidates immediately. Changing the search or type clears the previous selection and results while the new search runs. Both directions show up to 50 results. Candidates exclude only an already-linked combination of the same tool, material, and selected type. The same tool and material can therefore be linked again under a different type. If there are no matches, try a different search or type.

An exact tool-material-type duplicate is rejected. Relationship notes are optional and limited to 4,000 characters.

## Edit a relationship

1. Select **Edit relationship** beside the link.
2. Change the type and/or notes.
3. Select **Save changes**.

The two linked records cannot be changed in edit mode. If the new type would duplicate another existing link for that pair, the save is rejected.

## Open the linked item

Select **Open** on a relationship to navigate to the opposite record.

In **All** you stay in the combined list. From a single type the other item opens in the matching **Tools** or **Materials** view.

Both directions reveal the details automatically, including in a compact window or when the destination is outside the current filters. Filters and sorting stay in place. Use the labeled **Back to [record]** button in details to return to the originating record. Following more relationships keeps a route back through the records you opened. Choosing another page from the main navigation clears that route.

In compact windows, **Back to inventory** returns to that inventory list. Resizing from desktop to compact keeps explicitly opened details visible.

## Remove a relationship

1. Select **Remove relationship** beside the link.
2. Read the message naming the relationship type and opposite item.
3. Select **Remove**.

Removing the link keeps both items and their stock unchanged.

