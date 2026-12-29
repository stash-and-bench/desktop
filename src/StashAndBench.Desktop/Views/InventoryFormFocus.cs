using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StashAndBench.Desktop.Controls;
using StashAndBench.Desktop.ViewModels;

namespace StashAndBench.Desktop.Views;

internal static class InventoryFormFocus
{
    public static void Attach(UserControl page)
    {
        InventoryEditorViewModelBase? editor = null;
        page.AttachedToVisualTree += (_, _) => Subscribe(page.DataContext as InventoryEditorViewModelBase);
        page.DetachedFromVisualTree += (_, _) => Subscribe(null);
        page.DataContextChanged += (_, _) =>
        {
            if (TopLevel.GetTopLevel(page) is not null) Subscribe(page.DataContext as InventoryEditorViewModelBase);
        };

        void Subscribe(InventoryEditorViewModelBase? next)
        {
            if (editor is not null)
            {
                editor.ValidationFailed -= RevealError;
                editor.NewDraftReady -= FocusName;
            }
            editor = next;
            if (editor is null) return;
            editor.ValidationFailed += RevealError;
            editor.NewDraftReady += FocusName;
        }

        void FocusName(object? sender, EventArgs e)
        {
            foreach (var section in page.GetLogicalDescendants().OfType<Expander>())
                section.IsExpanded = false;
            PageKeyboard.Focus(page.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(box =>
                box.Classes.Contains("initial-focus")));
        }

        void RevealError(object? sender, EventArgs e)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (sender != editor) return;
                var error = page.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault(text =>
                    text.Classes.Contains("validation") && !string.IsNullOrWhiteSpace(text.Text)
                    && text.GetLogicalAncestors().OfType<ResponsiveFormGrid>().All(grid => grid.IsVisible));
                if (error is null) return;
                foreach (var section in error.GetLogicalAncestors().OfType<Expander>()) section.IsExpanded = true;
                Dispatcher.UIThread.Post(() =>
                {
                    if (sender != editor || !error.IsEffectivelyVisible) return;
                    var input = error.Tag is string name
                        ? page.FindControl<Control>(name)
                        : (error.Parent as StackPanel)?.GetVisualDescendants().OfType<Control>()
                            .FirstOrDefault(control => control is TextBox or ComboBox or DatePicker && control.IsEffectivelyVisible);
                    if (input is null) error.BringIntoView();
                    else PageKeyboard.Focus(input);
                }, DispatcherPriority.Loaded);
            }, DispatcherPriority.Loaded);
        }
    }
}
