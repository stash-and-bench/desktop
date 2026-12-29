using Avalonia.Controls;

namespace StashAndBench.Desktop.Views;

public sealed partial class ToolEditPage : UserControl
{
    public ToolEditPage()
    {
        InitializeComponent();
        InventoryFormFocus.Attach(this);
    }
}
