# UI design system

## Visual goals

Stash & Bench remains a native Avalonia desktop application. Its visual
language follows Windows 11 and WinUI 3 Fluent principles without depending on
the Windows App SDK or attempting API or pixel compatibility with WinUI.

The design emphasizes:

- one clear page title supplied by the application shell;
- restrained accent usage for the main action in a context;
- neutral layered surfaces with subtle borders;
- consistent type, spacing, control heights, and corner radii;
- compact but readable data grids;
- visible keyboard focus and nearby validation text;
- responsive navigation and wrapping command/filter areas;
- complete semantic palettes rather than view-specific light/dark colors.

Shell branding uses **Stash & Bench** with the wrapping subtitle **Scale-model
collection and workshop organizer**. The sidebar displays the teal case and
amber-handled magnifier on the artwork's own blue tile across all themes.
High-quality bitmap interpolation keeps the lens rim smooth at the sidebar's
32-pixel size. Find the PNG master and Windows icon workflow in the
[branding guide](BRANDING.md).

## Theme architecture

`App.axaml` loads Avalonia's official `FluentTheme` first, followed by the
DataGrid Fluent theme and application-specific resources. Application
overrides are intentionally class-scoped where a broad selector could affect a
complex control.

The files under `src/StashAndBench.Desktop/UI/Themes` are:

| File | Responsibility |
| --- | --- |
| `Colors.axaml` | Default semantic brush and color resources updated as a coordinated palette by `ApplicationThemeService`. |
| `PaneGradients.axaml` | Shared diagonal left-pane and main-pane gradient brushes; consumes theme-specific semantic colors. |
| `BootstrapDarkTheme.axaml` | Isolated `BootstrapDark` theme dictionary with its Bootstrap 5.3-inspired palette, compact metrics, and Fluent lightweight resource overrides. |
| `Metrics.axaml` | Spacing, padding, control height, navigation widths, and semantic corner radii. |
| `Icons.axaml` | Reusable Fluent-style path resources for commands and editor tools. |
| `Typography.axaml` | Page, section, body, caption, metric, field-label, disabled, and validation text classes. |
| `Controls.axaml` | Cards, command bars, empty states, form sections, buttons, inputs, progress, and responsive filter cells. |
| `Navigation.axaml` | Navigation list-item, pointer-over, selected, and keyboard-focus presentation. |
| `DataGrid.axaml` | Class-scoped grid rows, headers, cells, separators, and pointer-over state. |

`FluentIconData.cs` supplies the single navigation icon family to navigation
view models. Other views reference the named path resources from
`Icons.axaml`; path data should not be copied into individual pages.

## Semantic resources

Colors are named for intent rather than a specific palette:

- backgrounds: `AppBackgroundBrush`, `NavigationBackgroundBrush`,
  `AppLeftPaneBackgroundBrush`, and `AppMainPaneBackgroundBrush`;
- pane gradient colors: `AppLeftPaneGradientStartColor`,
  `AppLeftPaneGradientMiddleColor`, `AppLeftPaneGradientEndColor`,
  `AppMainPaneGradientStartColor`, `AppMainPaneGradientMiddleColor`, and
  `AppMainPaneGradientEndColor`;
- surfaces: `SurfaceBrush`, `SubtleSurfaceBrush`,
  `TertiarySurfaceBrush`, `ElevatedSurfaceBrush`,
  `InputBackgroundBrush`, and `DialogBackgroundBrush`;
- text: `TextBrush`, `MutedTextBrush`, `TertiaryTextBrush`,
  `EmphasizedTextBrush`, `DisabledTextBrush`, `LinkBrush`, and
  `LinkHoverBrush`;
- borders: `BorderBrush`, `TranslucentBorderBrush`,
  `StrongBorderBrush`;
- accent interaction: `AccentBrush`, `AccentHoverBrush`,
  `AccentPressedBrush`, `AccentStrongBrush`,
  `AccentForegroundBrush`;
- status: primary, secondary, success, information, warning, and danger
  brushes, their emphasis brushes, and their subtle background/border pairs;
- interaction: `NavigationSelectionBrush`, `SelectionBrush`,
  `SelectionBorderBrush`, `SelectionTextBrush`, `FocusBrush`, and
  `FocusRingBrush`;
- validation: `ValidationSuccessBrush` and `ValidationErrorBrush`.

Do not add literal colors to pages or controls. Add a semantic resource and
update every standard palette in `ApplicationThemeService` plus
`BootstrapDarkTheme.axaml` when a new role is required.

### Pane gradients

`PaneGradients.axaml` owns the two shared `LinearGradientBrush` resources.
Both run diagonally from `0%,0%` to `100%,100%`. The left pane uses stops at
0, 0.55, and 1; the broader, softer main pane uses stops at 0, 0.5, and 1.
The shared brushes resolve all stop colors through `DynamicResource`, so the
existing `ApplicationThemeService` palette switch updates both live without
reconstructing the shell or restarting the application.

The palettes are intentionally narrow in tonal range. The left pane may carry
a restrained accent-family tint, but it must remain quieter than navigation
selection and focus states. The main pane remains neutral and must not add a
bright center glow. `SurfaceBrush` and related solid semantic brushes continue
to back cards, forms, grids, dialogs, flyouts, toolbars, and status surfaces;
ordinary content surfaces must not be made transparent merely to expose more
of a pane gradient.

The current pane-gradient palettes are:

| Theme | Left start / middle / end | Main start / middle / end |
| --- | --- | --- |
| Light | `#F1F5F3` / `#EFF2F1` / `#EBEEED` | `#F8F9F9` / `#F5F6F6` / `#F2F4F3` |
| Dark | `#222725` / `#1E2321` / `#1B1F1E` | `#232524` / `#202221` / `#1D1F1E` |
| Windows | `#F3F6F9` / `#EFF2F5` / `#EAEEF2` | `#F7F8FA` / `#F4F5F7` / `#F1F3F5` |
| Bootstrap-like | `#F4F6F9` / `#F0F3F6` / `#ECEFF3` | `#FAFAFB` / `#F7F8F9` / `#F4F5F6` |
| Bootstrap Dark | `#2A2F34` / `#272C31` / `#23272B` | `#23272B` / `#212529` / `#1D2124` |

`Colors.axaml` contains safe Light defaults so previews and partially loaded
resource scopes still resolve both brushes. Each standard runtime palette
overrides all six color resources. `BootstrapDarkTheme.axaml` defines the same
six keys in its custom theme dictionary, and the theme service promotes them
with the rest of that palette.

A future theme must define all six colors deliberately:

```xml
<Color x:Key="AppLeftPaneGradientStartColor">#...</Color>
<Color x:Key="AppLeftPaneGradientMiddleColor">#...</Color>
<Color x:Key="AppLeftPaneGradientEndColor">#...</Color>

<Color x:Key="AppMainPaneGradientStartColor">#...</Color>
<Color x:Key="AppMainPaneGradientMiddleColor">#...</Color>
<Color x:Key="AppMainPaneGradientEndColor">#...</Color>
```

For a standard palette, add the equivalent six `ThemePalette` values in
`ApplicationThemeService`; for a custom variant dictionary, define the six
XAML resources and include their keys in its promotion list. Do not hardcode a
pane background or gradient stop in `MainWindow` or an individual page.
Keep one foreground role readable across each gradient's entire tonal range,
preserve the semantic selection and focus contrast, and validate disabled text,
icons, borders, inputs, cards, and grids against both ends of each gradient.

## Spacing and radii

The spacing scale is 4, 8, 12, 16, 24, and 32 device-independent pixels.
`PagePadding`, `CardPadding`, `CompactCardPadding`, `ControlPadding`, and
`CompactControlPadding` cover common layout roles. The semantic radii are:

- `ControlCornerRadius` for controls and small surfaces;
- `CardCornerRadius` for page cards and command bars;
- `DialogCornerRadius` for large or modal surfaces.

Use the scale according to visual grouping. A control may still need a
deliberate local dimension for a column, input width, or icon size.

## Typography

Page titles are rendered once by the shell. Page content uses:

- `section-title` for card and form section headings;
- `body` for primary explanatory text;
- `muted` for secondary information;
- `caption` for compact status and metadata;
- `field-label` for persistent labels above inputs;
- `metric-value` for summary values;
- `validation` for nearby textual validation.

Hierarchy comes from type, whitespace, and alignment. Accent color is not used
as a substitute for hierarchy.

## Control variants

- `primary` is reserved for the current context's main action.
- Standard Fluent buttons are secondary actions. Reusable `secondary`,
  `success`, `outline-primary`, and `outline-secondary` classes are available
  when an explicit semantic variant is needed.
- `link` is a low-emphasis inline action.
- `subtle` is a bordered-on-hover low-emphasis command.
- `icon` and `compact` are used for contextual grid and toolbar commands.
- `danger` is reserved for meaningful destructive actions such as database
  restore or confirmation.
- `card`, `subtle-card`, `metric`, `command-bar`, `empty-state`,
  `form-section`, and `form-actions` define surface roles.
- `form-input` provides consistent input sizing without globally restyling
  controls nested in third-party or composite controls.
- `modern-grid` applies the data-heavy compact treatment without changing every
  DataGrid globally.
- `badge` combines with `primary`, `secondary`, `success`, `info`, `warning`,
  or `danger`; `alert` combines with the four status classes used for messages.

Icon-only controls require both `AutomationProperties.Name` and a tooltip.
Toolbar buttons in `MarkdownMemoEditor` must remain non-focusable so pointer
press preserves the editor selection before formatting. Keep its tunneled
pointer-press selection capture. Compact Write/Preview tabs share the full input
width and retain the same TextBox and undo history. Formatting shortcuts are
scoped to that TextBox, toolbar tooltips expose them, and the character counter
and inline length-limit feedback remain below the tabs.

## Shell and navigation

`MainWindow` uses Avalonia `SplitView` as the navigation shell:

- at 980 px and above, the pane is expanded inline;
- below 980 px, it becomes a compact icon rail with overlay expansion;
- the pane uses `AppLeftPaneBackgroundBrush` and the content host uses the
  separate `AppMainPaneBackgroundBrush`;
- navigation labels are visible when expanded;
- icon-only items retain tooltips and automation names;
- primary collection destinations and tools are visually separated;
- the selected item uses a semantic selected surface and retains a
  focus-visible outline.

The shell owns the page title and subtitle. Individual pages start with their
commands, filters, or content instead of repeating a title.

The application deliberately retains native window chrome. This preserves
platform dragging, resizing, caption buttons, and cross-platform fallbacks
without maintaining custom hit-test regions.

## Page and responsive behavior

Pages use command bar, optional filter/search, then main content. Forms have a
practical maximum width and keep labels above inputs. Search and filter fields
use wrapping layouts. At the minimum window width:

- navigation stays available through the compact rail;
- filter and command groups wrap;
- two-column forms retain usable field widths;
- data grids keep horizontal scrolling because their content is genuinely
  tabular;
- the collection and details views switch to a single-pane flow rather than
  squeezing both below their practical widths.

The application uses width-state code in `MainWindow.axaml.cs` for shell
presentation and in `KitsPage.axaml.cs` for the presentation-only
collection/details layout. Navigation, page selection, commands, and other
application behavior remain in view models.

## Light and dark strategy

`ApplicationThemeService` changes `RequestedThemeVariant` and applies every
semantic brush and pane-gradient color as one palette. The Light and
Windows-style palettes use the Fluent light variant; Dark uses the Fluent dark
variant. The existing Bootstrap-like light palette remains available for
compatibility with saved settings.

`Bootstrap Dark` is independent from that compatibility palette. Its
`AppThemeVariants.BootstrapDark` value has the stable key `BootstrapDark` and
falls back to `ThemeVariant.Dark`, so controls without an explicit override
retain Avalonia's supported dark Fluent presentation.
`BootstrapDarkTheme.axaml` is a theme dictionary keyed by that variant. It
owns the exact dark semantic palette, theme-dependent compact metrics, and
lightweight resource overrides for native buttons, text controls, selectors,
selection controls, tabs, menus, tooltips, and scroll bars. Those overrides
are not visible to Light, Dark, Windows, or the existing Bootstrap-like theme.
While Bootstrap Dark is selected, `ApplicationThemeService` promotes its
semantic brushes, pane-gradient colors, and metrics to the application
resource root so they take precedence over the standard merged defaults. It
removes those temporary overrides before applying another theme. Fluent
lightweight control resources remain variant-scoped in the theme dictionary.

The palette follows Bootstrap 5.3 dark-mode roles: `#212529` for the
application body, layered `#2B3035` and `#343A40` surfaces, `#DEE2E6` primary
text, `#495057` borders, `#0D6EFD` primary actions, and the documented
secondary, success, information, warning, and danger families. Alpha-aware
brushes are used for secondary/tertiary text, translucent borders, and the
focus ring.

Theme-dependent brushes, dimensions, and corner radii must be consumed with
`DynamicResource`. Static icon geometry remains a `StaticResource`.

Every new semantic color must receive a deliberate value in every palette.
Views must not contain separate light and dark implementations. System-following
theme selection is not currently exposed because the application persists an
explicit named palette.

Theme selection is persisted as the enum name in
`%LOCALAPPDATA%\ModelKitManager\desktop-settings.json`. Existing values and
numeric enum assignments remain unchanged; `BootstrapDark = 4` is appended.
The collection palettes append values 5–12; see [the palette collection](THEME-COLLECTION.md)
for their names, visual references, and verification. They use native Light/Dark
variants and retain the standard metrics. `ApplicationThemeService.Collection.cs`
defines their complete semantic inputs, while `ThemeControlResources` maps
Fluent lightweight resources to semantic roles. Its brush and color overrides
are removed before each application, so returning to a legacy palette restores
the original Fluent resources, including Bootstrap Dark's variant dictionary.
Information colors stay blue independently of the keyboard-focus accent.
Unknown values still fall back to Light. Selecting a theme applies it
immediately and saves it through the same settings file.

## Dialogs and accessibility

`MessageDialogWindow` provides the shared confirmation and error-dialog
surface. It uses a concise heading, nearby message, predictable action order,
safe initial focus, Enter/Escape keyboard handling, and destructive styling
for confirmations that change stored data.

Native control keyboard behavior, tab order, DataGrid selection, and default
Fluent focus adorners remain enabled. Validation includes nearby text and does
not rely only on color. Empty and loading states provide text in addition to
visual treatment. `MarkdownMemoViewer` rebuilds its inline-code runs when the
actual theme variant changes because those runs are created in code rather
than XAML.

## Styling a new view

1. Let the shell render the view-model title and subtitle.
2. Start with a `command-bar` only when the page has contextual status or
   commands.
3. Use semantic cards selectively for meaningful groups.
4. Use `section-title`, `field-label`, `form-input`, and nearby `validation`
   text for forms.
5. Use one `primary` action per context and a `danger` action only when the
   consequence warrants it.
6. Reuse a named icon or add one to the central icon source.
7. Verify wrapping at the minimum window width in every available theme,
   including all eight collection palettes.
8. Keep presentation-only input handling in code-behind and all application
   behavior in commands and view models.

## Deliberate deviations and limitations

- This is not a WinUI implementation and does not reproduce WinUI templates
  or animations pixel-for-pixel.
- Bootstrap Dark is an Avalonia resource and style system inspired by
  Bootstrap 5.3 colors. It does not use Bootstrap, CSS, HTML, a responsive web
  grid, or browser rendering.
- Native Avalonia control behavior, templates, keyboard handling, popup
  placement, virtualization, and desktop hit targets are retained. Bootstrap
  web components are represented through semantic resources and lightweight
  styling rather than copied HTML structures.
- Native window chrome and modal ownership remain in place instead of using a
  web-style full-window overlay.
- Native title bars are retained instead of extending custom content into
  platform caption areas.
- The application does not currently expose a system-following theme option.
- DataGrid columns remain intentionally scrollable rather than hiding
  collection data at narrow widths.
- No new animation framework or third-party icon/control package was added.

## Redesign summary

The redesign centralizes the former `App.axaml` literals, replaces the fixed
sidebar with responsive `SplitView` navigation, updates every primary page,
standardizes forms and data grids, adds reusable dialog presentation, and
expands all existing theme palettes. Business logic, persistence, commands,
validation, import/export schemas, and navigation events were not rewritten.

## Verification

- `dotnet restore StashAndBench.slnx --configfile NuGet.Config` succeeds.
- `dotnet build StashAndBench.slnx -v minimal --no-restore` succeeds.
- `dotnet test StashAndBench.slnx -v minimal --no-restore --no-build`
  runs the full `StashAndBench.Tests` suite, including the isolated STA
  layout, persistence, theme-transition, and contrast checks.
- `git diff --check` is part of the final source verification.
- Runtime inspection covered the expanded light shell and editor, compact dark
  shell, responsive collection filters, and the shared destructive dialog.
  Captures used an isolated temporary application-data directory; the active
  user database was not used.
- For theme work, exercise round trips between every pair of themes,
  then restart with an isolated application-data directory to verify
  persistence. Check the shell, forms, Markdown editor/preview, grids, dialogs,
  selector popups, validation, focus, disabled states, and narrow/typical
  window sizes.
