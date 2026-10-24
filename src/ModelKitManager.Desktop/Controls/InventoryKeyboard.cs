using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;

namespace ModelKitManager.Desktop.Controls;

public static class InventoryKeyboard
{
    public static void Attach(Control page, DataGrid grid, Control details,
        Func<IAsyncRelayCommand?> openCommand, Func<bool> isCompact, Action showDetails, Action closeDetails)
    {
        var attachment = 0;
        page.AttachedToVisualTree += (_, _) => attachment++;
        page.DetachedFromVisualTree += (_, _) => attachment++;
        page.AddHandler(InputElement.KeyDownEvent, async (_, e) =>
        {
            if (e.Handled || e.KeyModifiers != KeyModifiers.None) return;
            var source = e.Source as Control;
            var combo = source as ComboBox ?? source?.FindAncestorOfType<ComboBox>();
            if (combo?.IsDropDownOpen == true && e.Key is Key.Enter or Key.Escape) return;
            var inGrid = source == grid || source?.FindAncestorOfType<DataGrid>() == grid;
            if (e.Key == Key.Escape && isCompact() && details.IsEffectivelyVisible && details.IsKeyboardFocusWithin)
            {
                e.Handled = true;
                closeDetails();
                PageKeyboard.Focus(grid);
                return;
            }
            if (e.Key == Key.F6 && details.IsKeyboardFocusWithin)
            {
                e.Handled = true;
                closeDetails();
                PageKeyboard.Focus(grid);
                return;
            }
            if (e.Key != Key.F6 && !(e.Key == Key.Enter && inGrid
                && source is not Button && source?.FindAncestorOfType<Button>() is null)) return;
            var selected = grid.SelectedItem;
            var command = openCommand();
            if (selected is null || command?.CanExecute(selected) != true)
            {
                if (e.Key == Key.F6) { e.Handled = true; PageKeyboard.Focus(grid); }
                return;
            }
            e.Handled = true;
            var context = page.DataContext;
            var currentAttachment = attachment;
            await command.ExecuteAsync(selected);
            if (TopLevel.GetTopLevel(page) is null || !ReferenceEquals(context, page.DataContext)
                || currentAttachment != attachment || !ReferenceEquals(selected, grid.SelectedItem)) return;
            showDetails();
            PageKeyboard.Focus(details.GetVisualDescendants().OfType<Control>().FirstOrDefault(control =>
                control.Focusable && control.IsTabStop && control.IsEffectivelyEnabled && control.IsEffectivelyVisible));
        }, RoutingStrategies.Tunnel);
    }
}
