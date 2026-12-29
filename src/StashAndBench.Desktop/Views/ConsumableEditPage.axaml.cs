using Avalonia.Controls;

namespace StashAndBench.Desktop.Views;

public sealed partial class ConsumableEditPage : UserControl
{
    public ConsumableEditPage()
    {
        InitializeComponent();
        InventoryFormFocus.Attach(this);
    }
}
