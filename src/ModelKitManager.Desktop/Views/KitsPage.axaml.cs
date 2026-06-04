using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using ModelKitManager.Desktop.ViewModels;

namespace ModelKitManager.Desktop.Views;

public sealed partial class KitsPage : UserControl
{
    public KitsPage()
    {
        InitializeComponent();
    }

    private void KitsGrid_OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is not KitsListViewModel viewModel
            || e.Source is not Control source
            || source.FindAncestorOfType<DataGridRow>()?.DataContext is not KitListItemViewModel kit)
        {
            return;
        }

        if (viewModel.ViewDetailsCommand.CanExecute(kit))
        {
            viewModel.ViewDetailsCommand.Execute(kit);
            e.Handled = true;
        }
    }
}
