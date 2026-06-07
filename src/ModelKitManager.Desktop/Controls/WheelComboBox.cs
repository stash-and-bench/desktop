using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace ModelKitManager.Desktop.Controls;

public sealed class WheelComboBox : ComboBox
{
    private static readonly AttachedProperty<bool> IsDropDownScrollViewerProperty =
        AvaloniaProperty.RegisterAttached<WheelComboBox, ScrollViewer, bool>(
            "IsDropDownScrollViewer",
            defaultValue: false);

    private Popup? _popup;
    private ScrollViewer? _dropDownScrollViewer;
    private TopLevel? _mainTopLevel;
    private TopLevel? _popupTopLevel;

    protected override Type StyleKeyOverride => typeof(ComboBox);

    static WheelComboBox()
    {
        InputElement.PointerWheelChangedEvent.AddClassHandler<ScrollViewer>(
            OnMarkedDropDownScrollViewerPointerWheelChanged,
            RoutingStrategies.Bubble,
            handledEventsToo: true);
    }

    public WheelComboBox()
    {
        MaxDropDownHeight = 260;
        ScrollViewer.SetIsScrollChainingEnabled(this, false);
        ScrollViewer.SetVerticalScrollBarVisibility(this, ScrollBarVisibility.Auto);

        AddHandler(
            InputElement.PointerWheelChangedEvent,
            OnComboBoxPointerWheelChanged,
            RoutingStrategies.Bubble,
            handledEventsToo: true);

        DropDownOpened += OnDropDownOpened;
        DropDownClosed += OnDropDownClosed;
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        if (_popup is not null)
        {
            _popup.Opened -= OnPopupOpened;
            _popup.Closed -= OnPopupClosed;
        }

        base.OnApplyTemplate(e);

        DetachDropDownWheelRoot();
        _popup = e.NameScope.Find<Popup>("PART_Popup");

        if (_popup is not null)
        {
            _popup.Opened += OnPopupOpened;
            _popup.Closed += OnPopupClosed;
        }
    }

    private void OnComboBoxPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (IsDropDownOpen || e.Delta.Y == 0 || ItemsView.Count == 0)
        {
            return;
        }

        TryMoveSelection(e.Delta.Y);

        if (Focusable)
        {
            Focus(NavigationMethod.Pointer);
        }

        e.Handled = true;
    }

    private void OnDropDownOpened(object? sender, EventArgs e)
    {
        AttachDropDownWheelRoot();
        Dispatcher.UIThread.Post(AttachDropDownWheelRoot);
    }

    private void OnDropDownClosed(object? sender, EventArgs e)
    {
        DetachDropDownWheelRoot();
    }

    private void OnPopupOpened(object? sender, EventArgs e)
    {
        AttachDropDownWheelRoot();
        Dispatcher.UIThread.Post(AttachDropDownWheelRoot);
    }

    private void OnPopupClosed(object? sender, EventArgs e)
    {
        DetachDropDownWheelRoot();
    }

    private void TryMoveSelection(double wheelDeltaY)
    {
        var direction = wheelDeltaY < 0 ? 1 : -1;
        var selectedIndex = SelectedIndex;
        var nextIndex = selectedIndex < 0
            ? (direction > 0 ? 0 : ItemsView.Count - 1)
            : selectedIndex + direction;

        if (WrapSelection)
        {
            nextIndex = (nextIndex + ItemsView.Count) % ItemsView.Count;
        }
        else
        {
            nextIndex = Math.Clamp(nextIndex, 0, ItemsView.Count - 1);
        }

        SelectedIndex = nextIndex;
    }

    private void AttachDropDownWheelRoot()
    {
        var scrollViewer = FindDropDownScrollViewer();
        var mainTopLevel = TopLevel.GetTopLevel(this);
        var popupTopLevel = (_popup?.Child as Visual) is { } popupChild
            ? TopLevel.GetTopLevel(popupChild)
            : null;

        if (ReferenceEquals(scrollViewer, _dropDownScrollViewer)
            && ReferenceEquals(mainTopLevel, _mainTopLevel)
            && ReferenceEquals(popupTopLevel, _popupTopLevel))
        {
            return;
        }

        DetachDropDownWheelRoot();

        _dropDownScrollViewer = scrollViewer;
        _dropDownScrollViewer?.SetValue(IsDropDownScrollViewerProperty, true);

        _mainTopLevel = mainTopLevel;
        _popupTopLevel = popupTopLevel;

        AddTopLevelWheelHandler(_mainTopLevel);

        if (!ReferenceEquals(_popupTopLevel, _mainTopLevel))
        {
            AddTopLevelWheelHandler(_popupTopLevel);
        }
    }

    private void DetachDropDownWheelRoot()
    {
        _dropDownScrollViewer?.SetValue(IsDropDownScrollViewerProperty, false);
        _dropDownScrollViewer = null;

        RemoveTopLevelWheelHandler(_mainTopLevel);

        if (!ReferenceEquals(_popupTopLevel, _mainTopLevel))
        {
            RemoveTopLevelWheelHandler(_popupTopLevel);
        }

        _mainTopLevel = null;
        _popupTopLevel = null;
    }

    private ScrollViewer? FindDropDownScrollViewer()
    {
        return (_popup?.Child as Visual)?
            .GetSelfAndVisualDescendants()
            .OfType<ScrollViewer>()
            .FirstOrDefault()
            ?? this.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
    }

    private static void OnMarkedDropDownScrollViewerPointerWheelChanged(ScrollViewer scrollViewer, PointerWheelEventArgs e)
    {
        if (e.Handled || !scrollViewer.GetValue(IsDropDownScrollViewerProperty) || e.Delta.Y == 0)
        {
            return;
        }

        Scroll(scrollViewer, e.Delta.Y);
        e.Handled = true;
    }

    private void OnOpenDropDownTopLevelPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (!IsDropDownOpen || e.Delta.Y == 0)
        {
            return;
        }

        var scrollViewer = _dropDownScrollViewer ?? FindDropDownScrollViewer();
        if (scrollViewer is null)
        {
            return;
        }

        _dropDownScrollViewer = scrollViewer;
        _dropDownScrollViewer.SetValue(IsDropDownScrollViewerProperty, true);

        Scroll(scrollViewer, e.Delta.Y);
        e.Handled = true;
    }

    private void AddTopLevelWheelHandler(TopLevel? topLevel)
    {
        topLevel?.AddHandler(
            InputElement.PointerWheelChangedEvent,
            OnOpenDropDownTopLevelPointerWheelChanged,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
    }

    private void RemoveTopLevelWheelHandler(TopLevel? topLevel)
    {
        topLevel?.RemoveHandler(
            InputElement.PointerWheelChangedEvent,
            OnOpenDropDownTopLevelPointerWheelChanged);
    }

    private static void Scroll(ScrollViewer scrollViewer, double wheelDeltaY)
    {
        var line = scrollViewer.SmallChange.Height;
        var step = line > 0 ? line : 48;
        var maxY = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
        var delta = wheelDeltaY < 0 ? step : -step;
        var y = Math.Clamp(scrollViewer.Offset.Y + delta, 0, maxY);

        scrollViewer.Offset = new Vector(scrollViewer.Offset.X, y);
    }
}
