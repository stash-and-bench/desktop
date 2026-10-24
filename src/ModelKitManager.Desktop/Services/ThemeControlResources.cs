using Avalonia.Controls;
using Avalonia.Media;

namespace ModelKitManager.Desktop.Services;

// Fluent 12 lightweight resource keys. Keep the native templates, keyboard
// behavior and geometry; coordinate their colors with the semantic palette.
internal static class ThemeControlResources
{
    private static readonly IReadOnlyDictionary<string, string> BrushRoles = BuildBrushRoles();
    private static readonly IReadOnlyDictionary<string, string> ColorRoles = new Dictionary<string, string>
    {
        ["SystemAccentColor"] = "AccentBrush",
        ["SystemAccentColorLight1"] = "AccentHoverBrush",
        ["SystemAccentColorLight2"] = "AccentStrongBrush",
        ["SystemAccentColorLight3"] = "AccentStrongBrush",
        ["SystemAccentColorDark1"] = "AccentPressedBrush",
        ["SystemAccentColorDark2"] = "AccentPressedBrush",
        ["SystemAccentColorDark3"] = "AccentPressedBrush",
        ["SystemErrorTextColor"] = "ValidationErrorBrush"
    };

    public static void Apply(IResourceDictionary resources)
    {
        var controls = new CollectionControlDictionary();
        // Fluent also fades placeholder controls, independently of brush alpha.
        // The palette's muted color already supplies the intended hierarchy.
        controls["TextControlPlaceholderOpacity"] = 1d;
        foreach (var (key, role) in BrushRoles)
            controls[key] = new SolidColorBrush(((SolidColorBrush)resources[role]!).Color);
        foreach (var (key, role) in ColorRoles)
            controls[key] = ((SolidColorBrush)resources[role]!).Color;
        // Publish once; hundreds of individual resource notifications make a
        // populated window unnecessarily expensive to switch between palettes.
        resources.MergedDictionaries.Add(controls);
    }

    public static void Remove(IResourceDictionary resources)
    {
        // Identity is independent of service instances (startup recovery can
        // recreate a service). The entire brush/color/scalar set leaves together.
        foreach (var dictionary in resources.MergedDictionaries.OfType<CollectionControlDictionary>().ToArray())
            resources.MergedDictionaries.Remove(dictionary);
    }

    private sealed class CollectionControlDictionary : ResourceDictionary
    {
        public CollectionControlDictionary() { }
    }

    private static Dictionary<string, string> BuildBrushRoles()
    {
        var roles = new Dictionary<string, string>();
        foreach (var prefix in new[] { "Button", "RepeatButton", "ToggleButton", "DatePickerButton", "CalendarDatePicker", "ExpanderHeader" })
            States(prefix, "TextBrush", "SubtleSurfaceBrush", "StrongBorderBrush");
        States("AccentButton", "AccentForegroundBrush", "AccentBrush", "AccentBrush", "AccentHoverBrush", "AccentPressedBrush");
        States("ComboBox", "TextBrush", "InputBackgroundBrush", "StrongBorderBrush");
        States("TextControl", "TextBrush", "InputBackgroundBrush", "StrongBorderBrush");
        States("TextControlButton", "TextBrush", "InputBackgroundBrush", "StrongBorderBrush");
        States("MenuFlyoutItem", "TextBrush", "ElevatedSurfaceBrush", "BorderBrush");

        foreach (var prefix in new[] { "ComboBoxItem", "ListBoxItem" })
        {
            foreach (var state in new[] { "", "PointerOver", "Pressed", "Selected", "SelectedPointerOver", "SelectedPressed", "Disabled", "SelectedDisabled" })
            {
                roles[prefix + "Foreground" + state] = state.EndsWith("Disabled", StringComparison.Ordinal) ? "DisabledTextBrush" : "SelectionTextBrush";
                roles[prefix + "Background" + state] = state is "" or "Disabled" or "SelectedDisabled" ? "ElevatedSurfaceBrush" : "SelectionBrush";
                roles[prefix + "BorderBrush" + state] = state.StartsWith("Selected", StringComparison.Ordinal) ? "SelectionBorderBrush" : "BorderBrush";
            }
        }
        foreach (var state in new[] { "Checked", "CheckedPointerOver", "CheckedPressed" })
        {
            roles["ToggleButtonBackground" + state] = "AccentBrush";
            roles["ToggleButtonForeground" + state] = "AccentForegroundBrush";
            roles["ToggleButtonBorderBrush" + state] = "AccentBrush";
        }
        foreach (var state in new[] { "", "PointerOver", "Pressed", "Disabled" })
        {
            var disabled = state == "Disabled";
            var accent = state switch { "PointerOver" => "AccentHoverBrush", "Pressed" => "AccentPressedBrush", "Disabled" => "DisabledTextBrush", _ => "AccentBrush" };
            foreach (var check in new[] { "Unchecked", "Checked", "Indeterminate" })
            {
                var isChecked = check != "Unchecked";
                roles["CheckBoxForeground" + check + state] = disabled ? "DisabledTextBrush" : "TextBrush";
                roles["CheckBoxCheckBackgroundFill" + check + state] = isChecked ? accent : "InputBackgroundBrush";
                roles["CheckBoxCheckBackgroundStroke" + check + state] = isChecked ? accent : "StrongBorderBrush";
                roles["CheckBoxCheckGlyphForeground" + check + state] = disabled ? "DisabledTextBrush" : "AccentForegroundBrush";
            }
            roles["RadioButtonOuterEllipseStroke" + state] = "StrongBorderBrush";
            roles["RadioButtonOuterEllipseFill" + state] = "InputBackgroundBrush";
            roles["RadioButtonOuterEllipseCheckedStroke" + state] = accent;
            roles["RadioButtonOuterEllipseCheckedFill" + state] = "InputBackgroundBrush";
            roles["RadioButtonCheckGlyphFill" + state] = accent;
            roles["ToggleSwitchFillOn" + state] = accent;
            roles["ToggleSwitchStrokeOn" + state] = accent;
            roles["ToggleSwitchKnobFillOn" + state] = "AccentForegroundBrush";
            roles["ToggleSwitchStrokeOff" + state] = "StrongBorderBrush";
            roles["ToggleSwitchKnobFillOff" + state] = "TextBrush";
            roles["TextControlPlaceholderForeground" + state] = disabled ? "DisabledTextBrush" : "MutedTextBrush";
        }

        foreach (var state in new[] { "Unselected", "Selected" })
        foreach (var interaction in new[] { "", "PointerOver", "Pressed" })
        {
            roles["TabItemHeaderBackground" + state + interaction] = interaction == "" ? "SubtleSurfaceBrush" : "SelectionBrush";
            roles["TabItemHeaderForeground" + state + interaction] = "TextBrush";
        }
        Add("AccentBrush", "TabItemHeaderSelectedPipeFill", "ProgressBarForeground", "SliderThumbBackground", "SliderTrackValueFill");
        Add("DisabledTextBrush", "TabItemHeaderForegroundDisabled", "MenuFlyoutSubItemChevronDisabled", "MenuFlyoutItemKeyboardAcceleratorTextForegroundDisabled");
        Add("TextBrush", "MenuFlyoutSubItemChevron", "MenuFlyoutSubItemChevronPointerOver", "MenuFlyoutSubItemChevronPressed", "MenuFlyoutSubItemChevronSubMenuOpened",
            "MenuFlyoutItemKeyboardAcceleratorTextForeground", "MenuFlyoutItemKeyboardAcceleratorTextForegroundPointerOver", "MenuFlyoutItemKeyboardAcceleratorTextForegroundPressed",
            "ToolTipForeground", "CalendarViewForeground", "CalendarViewCalendarItemForeground", "CalendarDatePickerCalendarGlyphForeground", "CalendarDatePickerTextForeground");
        Add("MutedTextBrush", "ComboBoxPlaceHolderForeground", "CalendarViewOutOfScopeForeground", "CalendarViewBlackoutForeground");
        Add("InputBackgroundBrush", "TextControlBackgroundFocused", "CalendarDatePickerBackgroundFocused");
        Add("TextBrush", "TextControlForegroundFocused");
        Add("FocusBrush", "TextControlBorderBrushFocused", "SystemControlFocusVisualPrimaryBrush", "CalendarViewSelectedBorderBrush", "CalendarViewSelectedHoverBorderBrush", "CalendarViewSelectedPressedBorderBrush");
        Add("SurfaceBrush", "SystemControlFocusVisualSecondaryBrush");
        Add("SelectionBrush", "TextControlSelectionHighlightColor", "ComboBoxBackgroundUnfocused", "DatePickerFlyoutPresenterHighlightFill");
        // DataGrid paints a translucent selection rectangle above RowBackground.
        // Using the primary accent here produces saturated rows and can destroy
        // text contrast even when the semantic SelectionBrush itself is safe.
        Add("SelectionBrush", "DataGridRowSelectedBackgroundBrush", "DataGridRowSelectedHoveredBackgroundBrush",
            "DataGridRowSelectedUnfocusedBackgroundBrush", "DataGridRowSelectedHoveredUnfocusedBackgroundBrush",
            "DataGridRowHoveredBackgroundColor", "DataGridColumnHeaderHoveredBackgroundBrush", "DataGridColumnHeaderPressedBackgroundBrush");
        Add("FocusBrush", "DataGridCellFocusVisualPrimaryBrush");
        Add("SurfaceBrush", "DataGridCellFocusVisualSecondaryBrush");
        Add("ValidationErrorBrush", "DataGridRowInvalidBrush", "DataGridCellInvalidBrush", "SystemControlErrorTextForegroundBrush");
        Add("StrongBorderBrush", "ComboBoxBackgroundBorderBrushUnfocused");
        Add("SelectionTextBrush", "CalendarDatePickerTextForegroundSelected");
        Add("ElevatedSurfaceBrush", "ComboBoxDropDownBackground", "MenuFlyoutPresenterBackground", "FlyoutPresenterBackground", "ToolTipBackground", "DatePickerFlyoutPresenterBackground", "CalendarViewBackground");
        Add("StrongBorderBrush", "ComboBoxDropDownBorderBrush", "MenuFlyoutPresenterBorderBrush", "FlyoutBorderThemeBrush", "ToolTipBorderBrush", "DatePickerFlyoutPresenterBorderBrush");
        Add("BorderBrush", "MenuFlyoutSeparatorThemeBrush", "DatePickerSpacerFill", "DatePickerFlyoutPresenterSpacerFill", "CalendarViewBorderBrush", "ExpanderContentBorderBrush");
        Add("SubtleSurfaceBrush", "ExpanderContentBackground", "ScrollBarTrackFill", "ScrollBarBackground", "ScrollBarBorderBrush", "ScrollBarTrackStroke");
        Add("StrongBorderBrush", "ScrollBarPanningThumbBackground");
        Add("MutedTextBrush", "ScrollBarThumbFillPointerOver");
        Add("TextBrush", "ScrollBarThumbFillPressed");
        Add("DisabledTextBrush", "ScrollBarThumbFillDisabled");
        Add("LinkBrush", "HyperlinkButtonForeground", "HyperlinkButtonForegroundVisited");
        Add("LinkHoverBrush", "HyperlinkButtonForegroundPointerOver", "HyperlinkButtonForegroundPressed", "HyperlinkButtonForegroundVisitedPointerOver", "HyperlinkButtonForegroundVisitedPressed");
        return roles;

        void Add(string role, params string[] keys)
        {
            foreach (var key in keys) roles[key] = role;
        }

        void States(string prefix, string foreground, string background, string border,
            string hover = "SelectionBrush", string pressed = "SelectionBrush")
        {
            foreach (var state in new[] { "", "PointerOver", "Pressed", "Disabled" })
            {
                roles[prefix + "Foreground" + state] = state == "Disabled" ? "DisabledTextBrush" : foreground;
                roles[prefix + "Background" + state] = state switch { "PointerOver" => hover, "Pressed" => pressed, "Disabled" => "SubtleSurfaceBrush", _ => background };
                roles[prefix + "BorderBrush" + state] = state == "Disabled" ? "BorderBrush" : border;
            }
        }
    }
}
