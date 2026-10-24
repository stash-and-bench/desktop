# Collection color themes

Eight palettes extend the original five choices. Their names, persisted enum
identifiers, and Settings descriptions are brand-free. The references below are
creative starting points, not licensed themes or assertions of official brand
color specifications. Colors were adapted for long desktop sessions.

## Reference study and palettes

| Theme / identifier | Inspiration and references | Mode | Surface / primary / secondary |
| --- | --- | --- | --- |
| Scarlet Linen / `ScarletLinen = 5` | [Airfix Spitfire packaging](https://uk.airfix.com/products/supermarine-spitfire-mk1-a05126a): scarlet framing, pale lettering, blue aviation artwork; softened into warm paper and ink. | Light | `#FFFCF8` / `#A72F3C` / `#315E79` |
| Jade Circuit / `JadeCircuit = 6` | [Kotobukiya official site](https://www.kotobukiya.co.jp/en/) and [representative green carton photograph](https://jungle-scs-jpsale.jp/products/detail/351037): green, charcoal, white, and lilac artwork; interpreted as evergreen, jade, and soft lilac. | Dark | `#202E2A` / `#82D3A5` / `#C3B6E6` |
| Porcelain Sky / `PorcelainSky = 7` | [Hasegawa T-4 carton artwork](http://www.hasegawa-model.co.jp/product/d11/): broad white framing, blue sky and markings, small red roundels; interpreted as cool porcelain, steel blue, and garnet. | Light | `#FCFEFF` / `#275E8C` / `#994555` |
| Ochre Carbon / `OchreCarbon = 8` | [Border Model StuG III announcement and carton artwork](https://www.bordermodel.com/en/Newproducts_News/477.html): ochre armor, olive terrain, dark lettering and labels; interpreted as carbon, gold, and sage. | Dark | `#2E2D25` / `#E4C26B` / `#B2C6A4` |
| Crimson Orbit / `CrimsonOrbit = 9` | [Bandai official kit reference](https://manual.bandai-hobby.net/menus/detail/1585) and [published packaging announcement](https://hobby.watch.impress.co.jp/docs/news/1597760.html): black framing and white, red, blue mechanical artwork; interpreted as blue-black, coral, and icy cyan. | Dark | `#262B3D` / `#F2989F` / `#8AD9ED` |
| Ivory Signal / `IvorySignal = 10` | [Tamiya official aircraft page](https://www.tamiyausa.com/shop/148-aircraft/lockheed-f-35-a-lightning-ii/) and [representative Type 61 carton](https://one35scale.com/products/1-35-type-61-tank-jgsdf-tamiya): generous white space and red/blue twin-star marks; interpreted as ivory, cobalt, and brick. | Light | `#FFFDF6` / `#304EA2` / `#A53936` |
| Midnight Harbor / `MidnightHarbor = 11` | [Revell Spitfire carton](https://revell.com/en/products/039279090-spitfire-mk-ixc): blue/yellow mark, dark framing, cool sky; interpreted as layered navy, azure, and warm gold. | Dark | `#20334B` / `#8FC6F4` / `#F0CD79` |
| Copper Field / `CopperField = 12` | [Eduard Spitfire carton](https://www.eduard.com/cs/eduard/plastikove-modely/profipack/letadla/1-48/spitfire-mk-i-rana-verze-1-48.html): tan carton band, charcoal labels, olive and earth artwork; interpreted as parchment, burnt copper, and olive. | Light | `#FDFBF1` / `#985020` / `#4C603B` |

References inspected on 24 October 2026. Product-page availability can change;
the linked packaging examples represent selected visual treatments, not every
box produced by a manufacturer. No logos, product art, web fonts, or downloaded
reference photographs are included in the application or screenshot assets.

## Implementation and compatibility

The existing `ApplicationTheme` values 0–4 and their names remain unchanged.
The new values are appended explicitly. `DesktopSettingsStore` continues to save
enum names atomically; no settings schema, database, or dependency changes are
required. Immediate application, read-only startup restoration, malformed-value
recovery, and session-only preferences after persistence failures use the existing
service and Settings paths.

`ApplicationThemeService.Collection.cs` defines every palette input, including
both pane gradients. Four palettes use `ThemeVariant.Light`, four use
`ThemeVariant.Dark`. Additional custom variants would duplicate the native
fallback behavior, so none are introduced. Bootstrap Dark retains its separate
custom variant and compact metrics.

`ThemeControlResources` maps native Fluent lightweight resources to semantic
roles. A detached dictionary batches their publication; the entire dictionary is
removed before any theme is applied, independently of the service instance.
This avoids retaining collection overrides when returning
to legacy themes, or Bootstrap Dark overrides when entering a collection palette.
Semantic brushes, native controls, and non-XAML memo visuals are covered by
round-trip switching tests, including switches sharing the same base variant.

Relevant corrections found through rendering:

- Native inputs, selectors, checkbox interaction states, date controls, tabs,
  menus, flyouts, tooltips, scrollbars, and focus colors now coordinate with the
  collection palettes. Templates and keyboard behavior stay native.
- DataGrid's selected and hovered overlay resources use the calm selection
  color; its default accent overlay otherwise overwhelms the semantic row color.
- Fluent validation uses `SystemControlErrorTextForegroundBrush`, not only
  `SystemErrorTextColor`. Both are mapped, avoiding its yellow dark-mode error
  treatment in these palettes.
- Native window text inherits the semantic text color, including plain labels
  inside cards and dialogs.
- Placeholder text uses the muted text role without Fluent's additional opacity
  reduction, retaining readable contrast in both base variants.
- Information remains blue, independent of the primary and focus accents.
  Success remains green, warning amber, and error red or warm coral, with labels
  and validation feedback providing additional meaning.
- Fully active filters at 640×480 needed more space for results in standard
  metrics. The four inventory filter viewports can shrink to 96 logical pixels
  instead of 130; their existing scroll behavior retains access to all fields.
  Normal-size layout, typography, control density, and workflow are unchanged.

## Gradients

The geometry remains exclusively in `PaneGradients.axaml`. Opaque reading and
input surfaces isolate dense content from the gentle shell gradients.

| Theme | Navigation start / middle / end | Main start / middle / end |
| --- | --- | --- |
| Scarlet Linen | `#F2E9DF` / `#EDE1D8` / `#E6DCD5` | `#FAF6F0` / `#F5F0EB` / `#F0EBE7` |
| Jade Circuit | `#192D26` / `#15241F` / `#111C1C` | `#1B2826` / `#172321` / `#14201F` |
| Porcelain Sky | `#E7EFF6` / `#DFE9F1` / `#D7E3EE` | `#F8FBFD` / `#F1F6FA` / `#EBF1F6` |
| Ochre Carbon | `#302C20` / `#27251C` / `#1E201B` | `#2A2922` / `#24231E` / `#20211C` |
| Crimson Orbit | `#292234` / `#1E2030` / `#171D2C` | `#222638` / `#1C2130` / `#191E2B` |
| Ivory Signal | `#F0EEE4` / `#E8E9E4` / `#E0E5E8` | `#FCFAF2` / `#F7F6EF` / `#F0F2EF` |
| Midnight Harbor | `#182F4C` / `#14283F` / `#112235` | `#1B3047` / `#17283D` / `#142337` |
| Copper Field | `#ECE8D3` / `#E6E2CE` / `#DDDCCB` | `#F9F6E9` / `#F3F0E4` / `#EDEDE2` |

## Reproduce the verification

```powershell
dotnet restore StashAndBench.slnx --configfile NuGet.Config
dotnet build StashAndBench.slnx --no-restore -v minimal
dotnet test StashAndBench.slnx --no-restore -v minimal
git diff --check
```

The shared STA fixture loads application resources without starting the desktop
composition root. All records, settings, and SQLite databases are temporary and
synthetic. It does not open the active catalog or personal settings. Its theme
gallery writes full-size Kits, Consumables, Tools, Summary, editor, Settings,
interaction-state, dropdown, menu, dialog, and photo-preview PNGs to
`tests/StashAndBench.Tests/bin/Debug/net10.0/theme-gallery`. Comparison sheets
are generated there automatically. The responsive fixture covers every theme
at minimum sizes and 125/150/175/200% rendering scales.

Contrast checks use sRGB relative luminance, composite alpha brushes over their
actual intended surfaces, and sample 51 positions in each segment of both pane
gradients. They require 4.5:1 for reading text, links, status messages, and filled
action labels, and 3:1 for essential strong borders, selection indicators, and
focus colors. Additional checks sample actual rendered selection and shell
pixels to catch native overlays that differ from the semantic tokens.

The sampled semantic combinations have minima of **4.64:1 for reading/action
text** and **3.20:1 for essential indicators/boundaries**. These include tinted
status backgrounds, selected surfaces, and intermediate gradient colors. The
rendered-pixel reports provide separate measurements for actual selected rows
and navigation/main-pane caption backgrounds.

Disabled controls intentionally have lower contrast and are excluded from those
thresholds. Quiet decorative separators are also excluded; essential controls
use the stronger boundary role. This is representative contrast verification,
not an exhaustive accessibility certification. OS title bars, native file
pickers, hardware display calibration, HDR, and real multi-monitor DPI changes
are outside the resource-rendering fixture. The original five palettes retain
their established contrast and control treatments; they are regression-tested
for switching and persistence, not redesigned to meet the new palette targets.

## Previews

Previews were refreshed for Stash & Bench on 24 October 2026 using the same
isolated fixture. The full solution build completed with zero warnings and
errors; all **473 tests passed**, with none skipped (2m55s). The new product
name, wrapping collection/workshop subtitle, and icon appear in all shell views.

The committed [comparison sheet](theme-previews/comparison-kits.png) and
[Settings sheet](theme-previews/comparison-settings.png) are rendered from real
controls with isolated synthetic records. The complete per-theme captures and
contrast reports remain beside the test assembly for closer inspection.

[Compact overview](theme-previews/overview.png) ·
[Interaction states](theme-previews/comparison-states.png)

Full-size inventory views:
[Scarlet Linen](theme-previews/ScarletLinen.png),
[Jade Circuit](theme-previews/JadeCircuit.png),
[Porcelain Sky](theme-previews/PorcelainSky.png),
[Ochre Carbon](theme-previews/OchreCarbon.png),
[Crimson Orbit](theme-previews/CrimsonOrbit.png),
[Ivory Signal](theme-previews/IvorySignal.png),
[Midnight Harbor](theme-previews/MidnightHarbor.png), and
[Copper Field](theme-previews/CopperField.png).
