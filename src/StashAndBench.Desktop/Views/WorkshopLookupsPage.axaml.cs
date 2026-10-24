using Avalonia.Controls;
using StashAndBench.Application.Workshop;
using StashAndBench.Desktop.ViewModels;

namespace StashAndBench.Desktop.Views;

public sealed partial class WorkshopLookupsPage : UserControl
{
    public WorkshopLookupsPage()
    {
        InitializeComponent();
        SizeChanged += (_, _) => UpdateLayoutMode();
        UpdateLayoutMode();
    }

    private void UpdateLayoutMode()
    {
        var compact = Bounds.Width < 680;
        CompactTypeSelector.IsVisible = compact;
        TypeRail.IsVisible = !compact;
        TypeAndContentGrid.ColumnDefinitions[0].Width = new GridLength(compact ? 0 : 160);
        TypeAndContentGrid.ColumnSpacing = compact ? 0 : 14;
    }

    private void ValuesGrid_OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        // Reparenting can transiently clear the grid. New/Clear and filtering own
        // explicit clearing of the model selection and its edit fields.
        if (ValuesGrid.SelectedItem is WorkshopLookupValueDto row && DataContext is WorkshopLookupsViewModel model)
            model.SelectedValue = row;
    }
}
