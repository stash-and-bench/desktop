using System.Globalization;
using System.Text;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using ModelKitManager.Application.Lookups;

namespace ModelKitManager.Desktop.Controls;

/// <summary>
/// Adds opt-in type-to-select behavior for lookup items, searching <see cref="LookupItemDto.DisplayName"/>
/// with a current-culture, case-insensitive prefix comparison. A one-second buffer supports multi-character
/// prefixes, while repeated single characters cycle through matches. Use this control in place of
/// <see cref="WheelComboBox"/> to enable the behavior for another <see cref="LookupItemDto"/> selector.
/// </summary>
public sealed class LookupTypeSearchComboBox : WheelComboBox
{
    private static readonly TimeSpan SearchTimeout = TimeSpan.FromSeconds(1);

    private readonly TimeProvider _timeProvider;
    private string _searchBuffer = string.Empty;
    private long _lastInputTimestamp;
    private bool _hasRecentInput;
    private bool _suppressNextTextInput;

    public LookupTypeSearchComboBox()
        : this(TimeProvider.System)
    {
    }

    internal LookupTypeSearchComboBox(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;

        // This control owns text search so Avalonia's built-in handler does not process the input twice.
        IsTextSearchEnabled = false;
        AutoScrollToSelectedItem = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        _suppressNextTextInput = (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0;

        if (!_suppressNextTextInput
            && !IsDropDownOpen
            && IsPrintableText(e.KeySymbol))
        {
            IsDropDownOpen = true;
        }

        base.OnKeyDown(e);
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        if (_suppressNextTextInput || !IsPrintableText(e.Text))
        {
            _suppressNextTextInput = false;
            base.OnTextInput(e);
            return;
        }

        _suppressNextTextInput = false;
        IsDropDownOpen = true;
        SelectByTypedText(e.Text!);
    }

    private void SelectByTypedText(string input)
    {
        var currentTimestamp = _timeProvider.GetTimestamp();
        var isWithinTimeout = _hasRecentInput
            && _timeProvider.GetElapsedTime(_lastInputTimestamp, currentTimestamp) <= SearchTimeout;

        _lastInputTimestamp = currentTimestamp;
        _hasRecentInput = true;

        if (!isWithinTimeout)
        {
            _searchBuffer = string.Empty;
        }

        if (isWithinTimeout
            && IsSingleTextElement(_searchBuffer)
            && IsSingleTextElement(input)
            && string.Equals(_searchBuffer, input, StringComparison.CurrentCultureIgnoreCase))
        {
            TrySelectNextMatch(input);
            return;
        }

        var prefix = isWithinTimeout ? _searchBuffer + input : input;
        if (TrySelectFirstMatch(prefix))
        {
            _searchBuffer = prefix;
            return;
        }

        if (!string.Equals(prefix, input, StringComparison.Ordinal)
            && TrySelectFirstMatch(input))
        {
            _searchBuffer = input;
        }
    }

    private bool TrySelectFirstMatch(string prefix)
    {
        for (var index = 0; index < ItemsView.Count; index++)
        {
            if (IsMatch(ItemsView[index], prefix))
            {
                SelectAndScroll(index);
                return true;
            }
        }

        return false;
    }

    private void TrySelectNextMatch(string prefix)
    {
        var itemCount = ItemsView.Count;
        if (itemCount == 0)
        {
            return;
        }

        var startIndex = SelectedIndex >= 0 ? (SelectedIndex + 1) % itemCount : 0;

        for (var offset = 0; offset < itemCount; offset++)
        {
            var index = (startIndex + offset) % itemCount;
            if (IsMatch(ItemsView[index], prefix))
            {
                SelectAndScroll(index);
                return;
            }
        }
    }

    private void SelectAndScroll(int index)
    {
        // Avalonia exposes the selected item, but not a separate temporary highlighted item.
        // Keep the native selection binding and drop-down open while type search moves through matches.
        SelectedIndex = index;
        var matchedItem = SelectedItem;

        ScrollIntoView(index);
        Dispatcher.UIThread.Post(
            () =>
            {
                if (ReferenceEquals(SelectedItem, matchedItem)
                    && SelectedIndex >= 0
                    && SelectedIndex < ItemsView.Count)
                {
                    ScrollIntoView(SelectedIndex);
                }
            },
            DispatcherPriority.Loaded);
    }

    private static bool IsMatch(object? item, string prefix)
    {
        return item is LookupItemDto lookup
            && !string.IsNullOrEmpty(lookup.DisplayName)
            && lookup.DisplayName.StartsWith(prefix, StringComparison.CurrentCultureIgnoreCase);
    }

    private static bool IsPrintableText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.IsControl(rune))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsSingleTextElement(string text)
    {
        return StringInfo.ParseCombiningCharacters(text).Length == 1;
    }
}
