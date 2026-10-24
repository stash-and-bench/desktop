using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace ModelKitManager.Desktop.Controls;

/// <summary>Collapsed filters retain their editable active values and primary controls.</summary>
public sealed class FilterPanel : UniformGrid
{
    public static readonly StyledProperty<bool> IsExpandedProperty =
        AvaloniaProperty.Register<FilterPanel, bool>(nameof(IsExpanded));
    public static readonly AttachedProperty<object?> ActiveValueProperty =
        AvaloniaProperty.RegisterAttached<FilterPanel, Control, object?>("ActiveValue");
    public static readonly AttachedProperty<bool> IsPrimaryProperty =
        AvaloniaProperty.RegisterAttached<FilterPanel, Control, bool>("IsPrimary");
    public static readonly AttachedProperty<bool> IsActiveProperty =
        AvaloniaProperty.RegisterAttached<FilterPanel, Control, bool>("IsActive");

    public bool IsExpanded
    {
        get => GetValue(IsExpandedProperty);
        set => SetValue(IsExpandedProperty, value);
    }

    public static object? GetActiveValue(Control control) => control.GetValue(ActiveValueProperty);
    public static void SetActiveValue(Control control, object? value) => control.SetValue(ActiveValueProperty, value);
    public static bool GetIsPrimary(Control control) => control.GetValue(IsPrimaryProperty);
    public static void SetIsPrimary(Control control, bool value) => control.SetValue(IsPrimaryProperty, value);
    public static bool GetIsActive(Control control) => control.GetValue(IsActiveProperty);
    public static void SetIsActive(Control control, bool value) => control.SetValue(IsActiveProperty, value);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        foreach (var child in Children) child.PropertyChanged += OnFilterChanged;
        UpdateFilters();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        foreach (var child in Children) child.PropertyChanged -= OnFilterChanged;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsExpandedProperty) UpdateFilters();
    }

    private void OnFilterChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == ActiveValueProperty || e.Property == IsPrimaryProperty || e.Property == IsActiveProperty) UpdateFilters();
    }

    private void UpdateFilters()
    {
        var restoreFocus = false;
        foreach (var child in Children)
        {
            var value = GetActiveValue(child);
            var visible = IsExpanded || GetIsPrimary(child) || GetIsActive(child) || value is not null;
            restoreFocus |= !visible && child.IsKeyboardFocusWithin;
            child.SetCurrentValue(IsVisibleProperty, visible);
        }
        if (restoreFocus)
            Dispatcher.UIThread.Post(() => PageKeyboard.Focus(this.GetVisualAncestors().OfType<Grid>()
                .FirstOrDefault(grid => grid.Name == "FiltersLayout")?.Children.OfType<ToggleButton>().FirstOrDefault()));
    }
}
