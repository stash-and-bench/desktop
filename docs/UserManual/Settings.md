# Change appearance and local currency

[Back to the manual](README.md)

Open **Settings** under **UTILITIES**. Theme and local-currency changes apply immediately and are saved automatically. **Preference storage** shows whether they were saved successfully or are active only for this session.

<!-- SCREENSHOT: SS-025 | Settings showing the Theme list and description plus the Local currency choices with one selection in each -->

## Change the theme

1. Open **Settings**.
2. Select **Theme**.
3. Choose one of the available palettes.

| Theme | Description shown by the application |
| ----- | ------------------------------------ |
| **Light** | Light surfaces with the current green accent. |
| **Dark** | Dark surfaces with a softened green accent. |
| **Standard Windows colors** | Windows-style neutral surfaces and blue accent. |
| **Bootstrap-like colors** | Bootstrap-inspired blue accent with clean light surfaces. |
| **Bootstrap Dark** | Compact dark surfaces inspired by Bootstrap 5.3 dark color mode. |

The choice affects the shell, forms, grids, dialogs, focus and validation colors, and rendered Markdown. It is restored at the next startup when settings can be saved successfully.

## Change the local currency

1. Open **Settings**.
2. Select **Local currency**.
3. Choose the required currency.

Built-in choices are:

| Code | Currency |
| ---- | -------- |
| UAH | Ukrainian hryvnia |
| PLN | Polish zloty |
| DKK | Danish krone |
| GBP | British pound |
| CAD | Canadian dollar |
| JPY | Japanese yen |
| USD | US dollar |
| EUR | Euro |

The selection is the default for new entries and the target of future explicit recalculations. Existing records and populated drafts keep their saved amount and currency together, including after restart. Their labels continue to show that saved currency. Unsupported currencies cannot be selected or converted with the current fixed mock rates.

> **Existing saved costs are not recalculated or relabeled.** To store a new local-currency amount on an existing kit, tool, maintenance record, or consumable, edit that record, select **Recalculate using preferred currency**, and save it. Original purchase amounts and currencies are preserved.

## Where preferences are stored

Theme and local currency are saved separately from the catalog at:

```text
%LOCALAPPDATA%\ModelKitManager\desktop-settings.json
```

Database backup and restore do not include or replace this file. Settings are written atomically: a failed write keeps the previous valid file. If a change cannot be saved, it stays active for this session, and **Preference storage** offers **Retry settings storage**. Check that your Windows account can read and write the settings location and that disk space is available, then retry. A successful retry saves all pending choices together; it does not recalculate existing costs.

If the file cannot be read at startup, defaults are used with retry feedback in Settings. Retrying restores the saved preferences when access is available again. Corrupt or unsupported preferences fall back to defaults, while valid preferences in the same file are recovered. Startup does not rewrite the file; choosing a preference saves corrected settings.

For conversion behavior and current fixed rates, see [Build and manage the kit collection](ManagingKits.md).

