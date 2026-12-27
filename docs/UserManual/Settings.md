# Change appearance and local currency

[Back to the manual](README.md)

Select **Settings** at the bottom-left of the navigation pane to open the Settings page. In a compact window, the Settings gear opens the same page directly. Theme and local-currency changes apply immediately and are saved automatically. **Preference storage** shows whether they were saved successfully or are active only for this session.

![Settings with preference storage, theme, local currency, exchange rates, and GitHub feedback links](images/settings.png)

## Change the theme

1. Select **Settings**.
2. Open the **Theme** dropdown.
3. Choose one of the available palettes.

| Theme | Description shown by the application |
| ----- | ------------------------------------ |
| **Light** | Light surfaces with the current green accent. |
| **Dark** | Dark surfaces with a softened green accent. |
| **Standard Windows colors** | Windows-style neutral surfaces and blue accent. |
| **Bootstrap-like colors** | Bootstrap-inspired blue accent with clean light surfaces. |
| **Bootstrap Dark** | Compact dark surfaces inspired by Bootstrap 5.3 dark color mode. |
| **Scarlet Linen** | Light · Warm paper, scarlet accents, and quiet ink blue. A welcoming workbench. |
| **Jade Circuit** | Dark · Deep evergreen and graphite with jade and soft lilac. Precise and restful. |
| **Porcelain Sky** | Light · Cool porcelain, mist blue, and a touch of garnet. Airy and composed. |
| **Ochre Carbon** | Dark · Warm carbon, golden ochre, and muted sage. Grounded and industrial. |
| **Crimson Orbit** | Dark · Blue-black surfaces, luminous coral, and icy cyan. Crisp and energetic. |
| **Ivory Signal** | Light · Soft ivory, deep cobalt, and brick red. Clear and quietly classic. |
| **Midnight Harbor** | Dark · Layered navy with clear azure and warm gold. Calm after hours. |
| **Copper Field** | Light · Parchment and pale stone with burnt copper and olive. Warm and tactile. |

The choice affects the shell, forms, grids, dialogs, focus and validation colors, and rendered Markdown. It is restored at the next startup when settings can be saved successfully.

![Settings in the Bootstrap Dark theme](images/settings-dark.png)

## Change the local currency

1. Select **Settings**.
2. Open the **Local currency** dropdown.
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

The selection is the default for new entries and the target of future explicit recalculations. Existing records and populated drafts keep their saved amount and currency together, including after restart. Their labels continue to show that saved currency. Currency choices remain limited to the supported codes listed above.

> **Existing saved costs are not recalculated or relabeled.** To store a new local-currency amount on an existing kit, tool, maintenance record, or consumable, edit that record, select **Recalculate using preferred currency**, and save it. Original purchase amounts and currencies are preserved.

## Exchange rates

The **Exchange rates** section shows the cached rates, source update time, and cache fetch/expiry times. Recalculation fetches from the free [ExchangeRate-API](https://www.exchangerate-api.com) when no valid cache exists. Rates are reused for six hours; the source updates daily. Fetch failures keep existing converted amounts. Rates cannot be edited manually.

## Feedback on GitHub

In **Settings**, scroll to **Feedback on GitHub** and select **Report a bug** or **Request a feature**. The matching form opens in your browser. Sign in to GitHub if prompted.

**Report a bug** includes your Stash & Bench version and Windows version in the link to GitHub. You can edit or clear either field before submitting the report. **Request a feature** opens without version details.

Issues are public. Use sample data, remove personal details from screenshots, and keep your catalog and backups private.

## Where preferences are stored

Theme, local currency, the Kits **Name** column width, and cached exchange rates are saved separately from the catalog at:

```text
%LOCALAPPDATA%\StashAndBench\desktop-settings.json
```

Database backup and restore do not include or replace this file. Settings are written atomically: a failed write keeps the previous valid file. If a change cannot be saved, it stays active for this session, and **Preference storage** offers **Retry settings storage**. Check that your Windows account can read and write the settings location and that disk space is available, then retry. A successful retry saves all pending choices together; it does not recalculate existing costs.

If the file cannot be read at startup, defaults are used with retry feedback in Settings. Retrying restores the saved preferences when access is available again. Corrupt or unsupported preferences fall back to defaults, while valid preferences in the same file are recovered. Startup does not rewrite the file; choosing a preference saves corrected settings.

For conversion behavior and caching, see [Build and manage the kit collection](ManagingKits.md).

