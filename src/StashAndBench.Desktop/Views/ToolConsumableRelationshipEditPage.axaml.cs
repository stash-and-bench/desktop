using Avalonia.Controls;
using Avalonia.Input;
using StashAndBench.Desktop.ViewModels;

namespace StashAndBench.Desktop.Views;

public sealed partial class ToolConsumableRelationshipEditPage : UserControl
{
    public ToolConsumableRelationshipEditPage()
    {
        InitializeComponent();
        KeyDown += (_, e) =>
        {
            if (e.Handled || e.Key != Key.Escape ||
                DataContext is not ToolConsumableRelationshipEditViewModel editor) return;
            e.Handled = true;
            editor.CancelCommand.Execute(null);
        };
    }
}
