using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;

namespace ModelKitManager.Desktop.Controls;

/// <summary>Page-scoped accelerators; dialogs and text editing keep their native keys.</summary>
public sealed class PageKeyboard : AvaloniaObject
{
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<PageKeyboard, Control, bool>("IsEnabled");
    public static readonly AttachedProperty<ICommand?> NewCommandProperty =
        AvaloniaProperty.RegisterAttached<PageKeyboard, Control, ICommand?>("NewCommand");
    public static readonly AttachedProperty<ICommand?> EditCommandProperty =
        AvaloniaProperty.RegisterAttached<PageKeyboard, Control, ICommand?>("EditCommand");
    public static readonly AttachedProperty<object?> EditParameterProperty =
        AvaloniaProperty.RegisterAttached<PageKeyboard, Control, object?>("EditParameter");
    public static readonly AttachedProperty<ICommand?> SaveCommandProperty =
        AvaloniaProperty.RegisterAttached<PageKeyboard, Control, ICommand?>("SaveCommand");
    public static readonly AttachedProperty<bool> PreferDetailsFocusProperty =
        AvaloniaProperty.RegisterAttached<PageKeyboard, Control, bool>("PreferDetailsFocus");

    static PageKeyboard() => IsEnabledProperty.Changed.AddClassHandler<Control>((control, change) =>
    {
        if (change.NewValue is true)
        {
            control.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
            control.AttachedToVisualTree += OnAttached;
        }
        else
        {
            control.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);
            control.AttachedToVisualTree -= OnAttached;
        }
    });

    public static bool GetIsEnabled(Control control) => control.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(Control control, bool value) => control.SetValue(IsEnabledProperty, value);
    public static ICommand? GetNewCommand(Control control) => control.GetValue(NewCommandProperty);
    public static void SetNewCommand(Control control, ICommand? value) => control.SetValue(NewCommandProperty, value);
    public static ICommand? GetEditCommand(Control control) => control.GetValue(EditCommandProperty);
    public static void SetEditCommand(Control control, ICommand? value) => control.SetValue(EditCommandProperty, value);
    public static object? GetEditParameter(Control control) => control.GetValue(EditParameterProperty);
    public static void SetEditParameter(Control control, object? value) => control.SetValue(EditParameterProperty, value);
    public static ICommand? GetSaveCommand(Control control) => control.GetValue(SaveCommandProperty);
    public static void SetSaveCommand(Control control, ICommand? value) => control.SetValue(SaveCommandProperty, value);
    public static bool GetPreferDetailsFocus(Control control) => control.GetValue(PreferDetailsFocusProperty);
    public static void SetPreferDetailsFocus(Control control, bool value) => control.SetValue(PreferDetailsFocusProperty, value);

    private static void OnAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is not Control page) return;
        var context = page.DataContext;
        Dispatcher.UIThread.Post(() =>
        {
            if (TopLevel.GetTopLevel(page) is null || !ReferenceEquals(context, page.DataContext)) return;
            if (GetPreferDetailsFocus(page))
            {
                var details = page.GetVisualDescendants().OfType<Control>().FirstOrDefault(control => control.Name == "DetailsPanel");
                var action = details?.GetVisualDescendants().OfType<Control>().FirstOrDefault(control =>
                    control.Focusable && control.IsTabStop && control.IsEffectivelyVisible && control.IsEffectivelyEnabled);
                if (action is not null) { Focus(action); return; }
            }
            Focus(page.GetVisualDescendants().OfType<Control>().FirstOrDefault(control =>
                control.Classes.Contains("initial-focus") && control.IsEffectivelyVisible && control.IsEffectivelyEnabled)
                ?? page.GetVisualDescendants().OfType<TabControl>().FirstOrDefault(control => control.Classes.Contains("manager-tabs")));
        }, DispatcherPriority.Loaded);
    }

    private static async void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled || sender is not Control page) return;
        if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.F)
        {
            var search = page.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(control =>
                control.Classes.Contains("search-input") && control.IsEffectivelyVisible && control.IsEffectivelyEnabled);
            if (search is null) return;
            Focus(search);
            search.SelectAll();
            e.Handled = true;
            return;
        }

        ICommand? command = null;
        object? parameter = null;
        if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.N) command = GetNewCommand(page);
        else if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.S) command = GetSaveCommand(page);
        else if (e.KeyModifiers == KeyModifiers.None && e.Key == Key.F2)
        {
            command = GetEditCommand(page);
            parameter = GetEditParameter(page);
            if (command is not null && parameter is null) return;
        }
        if (command is null)
        {
            var targetClass = e.KeyModifiers == KeyModifiers.Control && e.Key == Key.N ? "new-focus"
                : e.KeyModifiers == KeyModifiers.None && e.Key == Key.F2 ? "edit-focus" : null;
            if (targetClass is not null) ShowManagerEditor(page);
            var target = targetClass is null ? null : page.GetVisualDescendants().OfType<Control>()
                .FirstOrDefault(control => control.Classes.Contains(targetClass) && control.IsEffectivelyEnabled && control.IsEffectivelyVisible);
            if (target is not null) { e.Handled = true; Focus(target); }
            return;
        }
        e.Handled = true;
        var context = page.DataContext;
        if (command.CanExecute(parameter)) ShowManagerEditor(page);
        if (ReferenceEquals(command, GetSaveCommand(page)))
        {
            // Move focus first so LostFocus bindings commit before validation and persistence.
            Focus(page.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => ReferenceEquals(button.Command, command)));
        }
        if (!command.CanExecute(parameter)) return;
        if (command is IAsyncRelayCommand asyncCommand) await asyncCommand.ExecuteAsync(parameter);
        else command.Execute(parameter);
        if (ReferenceEquals(command, GetNewCommand(page)) && TopLevel.GetTopLevel(page) is not null
            && ReferenceEquals(context, page.DataContext))
            Focus(page.GetVisualDescendants().OfType<Control>().FirstOrDefault(control => control.Classes.Contains("edit-focus")));
        if (!ReferenceEquals(command, GetSaveCommand(page)) || TopLevel.GetTopLevel(page) is null
            || !ReferenceEquals(context, page.DataContext)) return;
        var validation = page.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(text =>
            text.Classes.Contains("validation") && text.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(text.Text)
            && text.GetVisualParent() is StackPanel);
        if (validation?.GetVisualParent() is StackPanel field)
            Focus(field.GetVisualDescendants().OfType<Control>().FirstOrDefault(control =>
                control is TextBox or ComboBox or DatePicker && control.IsEffectivelyEnabled));
    }

    public static void Focus(Control? control)
    {
        if (control is null || !control.IsEffectivelyVisible || !control.IsEffectivelyEnabled) return;
        if (!control.Focus(NavigationMethod.Tab))
        {
            control = control.GetVisualDescendants().OfType<Control>().FirstOrDefault(child =>
                child.Focusable && child.IsTabStop && child.IsEffectivelyEnabled && child.IsEffectivelyVisible);
            control?.Focus(NavigationMethod.Tab);
        }
        if (control is null) return;
        control.BringIntoView();
    }

    private static void ShowManagerEditor(Control page)
    {
        var tabs = page.GetVisualDescendants().OfType<TabControl>().FirstOrDefault(control => control.Classes.Contains("manager-tabs"));
        if (tabs is not null) tabs.SelectedIndex = 1;
    }
}
