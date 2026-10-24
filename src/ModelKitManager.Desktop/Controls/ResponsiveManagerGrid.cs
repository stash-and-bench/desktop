using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace ModelKitManager.Desktop.Controls;

/// <summary>Keeps a useful editor viewport by presenting narrow managers as list/editor tabs.</summary>
public sealed class ResponsiveManagerGrid : Grid
{
    private readonly TabControl _tabs = new()
    {
        Classes = { "manager-tabs" }, HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
        VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Stretch
    };
    private readonly TabItem _listTab = new() { Header = "Existing values" };
    private readonly TabItem _editorTab = new() { Header = "Editor" };
    private Control[]? _panes;
    private ColumnDefinition[]? _columns;
    private bool _compact;

    public ResponsiveManagerGrid()
    {
        _tabs.Items.Add(_listTab);
        _tabs.Items.Add(_editorTab);
        ToolTip.SetTip(_editorTab, "F2 opens the editor; Ctrl+N starts a new value");
        _tabs.SelectionChanged += (_, e) =>
        {
            if (e.Source != _tabs || _tabs.SelectedIndex != 1) return;
            Dispatcher.UIThread.Post(() =>
            {
                if (_compact && _tabs.SelectedIndex == 1)
                    PageKeyboard.Focus(_panes?[1].GetVisualDescendants().OfType<Control>()
                        .FirstOrDefault(control => control.Classes.Contains("edit-focus")));
            });
        };
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (!_compact || e.Handled || e.Key != Key.Enter || e.KeyModifiers != KeyModifiers.None
                || e.Source is not Control source || source is Button || source.FindAncestorOfType<Button>() is not null) return;
            var grid = source as DataGrid ?? source.FindAncestorOfType<DataGrid>();
            if (grid?.SelectedItem is null) return;
            _tabs.SelectedIndex = 1;
            e.Handled = true;
        }, RoutingStrategies.Tunnel);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        _panes ??= Children.ToArray();
        _columns ??= ColumnDefinitions.ToArray();
        var compact = availableSize.Width < 680;
        if (_panes.Length == 2 && compact != _compact)
        {
            _compact = compact;
            Children.Clear();
            ColumnDefinitions.Clear();
            if (compact)
            {
                ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
                _listTab.Content = _panes[0];
                _editorTab.Content = _panes[1];
                Children.Add(_tabs);
            }
            else
            {
                _listTab.Content = null;
                _editorTab.Content = null;
                foreach (var column in _columns) ColumnDefinitions.Add(column);
                foreach (var pane in _panes) Children.Add(pane);
            }
        }
        return base.MeasureOverride(availableSize);
    }
}
