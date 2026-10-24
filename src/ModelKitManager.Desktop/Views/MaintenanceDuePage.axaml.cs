using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using ModelKitManager.Desktop.ViewModels;

namespace ModelKitManager.Desktop.Views;

public sealed partial class MaintenanceDuePage : UserControl
{
    public MaintenanceDuePage()
    {
        InitializeComponent();
        SizeChanged += (_, e) =>
        {
            FilterGrid.Columns = e.NewSize.Width < 900 ? 2 : 4;
            FiltersLayout.MaxHeight = Math.Clamp(e.NewSize.Height * 0.3, 130, 260);
        };
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Handled || e.Key != Key.Enter || e.KeyModifiers != KeyModifiers.None
                || e.Source is not Control source || source is Button
                || source.FindAncestorOfType<Button>() is not null) return;
            var grid = source as DataGrid ?? source.FindAncestorOfType<DataGrid>();
            if (grid?.SelectedItem is not MaintenanceDueItemViewModel item
                || DataContext is not MaintenanceDueViewModel viewModel
                || !viewModel.OpenToolCommand.CanExecute(item)) return;
            e.Handled = true;
            viewModel.OpenToolCommand.Execute(item);
        }, RoutingStrategies.Tunnel);
    }
}
