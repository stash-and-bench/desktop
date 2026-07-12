using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ModelKitManager.Desktop.Controls;

public sealed partial class MarkdownMemoEditor : UserControl
{
    private const int MaxMemoLength = 4000;

    private bool _hasSavedToolbarSelection;
    private TextRange _savedToolbarSelection;

    private static readonly Regex NumberedListPrefix = new(
        @"^(?<indent>\s*)\d+\.\s+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static readonly StyledProperty<string?> TextProperty = AvaloniaProperty.Register<MarkdownMemoEditor, string?>(
        nameof(Text),
        defaultBindingMode: BindingMode.TwoWay);

    public MarkdownMemoEditor()
    {
        InitializeComponent();
        MemoToolbar.AddHandler(
            InputElement.PointerPressedEvent,
            Toolbar_OnPointerPressed,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
    }

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    private void Bold_OnClick(object? sender, RoutedEventArgs e)
    {
        WrapSelection("**", "**", "bold text");
    }

    private void Toolbar_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        _savedToolbarSelection = GetLiveOrderedSelection();
        _hasSavedToolbarSelection = true;
    }

    private void Italic_OnClick(object? sender, RoutedEventArgs e)
    {
        WrapSelection("*", "*", "italic text");
    }

    private void Code_OnClick(object? sender, RoutedEventArgs e)
    {
        WrapSelection("`", "`", "code");
    }

    private void Heading_OnClick(object? sender, RoutedEventArgs e)
    {
        TransformSelectedLines(
            line => line.TrimStart().StartsWith("## ", StringComparison.Ordinal),
            (line, _) => RemoveHeadingPrefix(line),
            (line, _) => $"## {RemoveHeadingPrefix(line)}");
    }

    private void Bullets_OnClick(object? sender, RoutedEventArgs e)
    {
        TransformSelectedLines(
            line => GetContentAfterIndent(line).StartsWith("- ", StringComparison.Ordinal),
            (line, _) => RemoveBulletPrefix(line),
            (line, _) => AddPrefixAfterIndent(RemoveListPrefix(line), "- "));
    }

    private void Numbering_OnClick(object? sender, RoutedEventArgs e)
    {
        TransformSelectedLines(
            line => NumberedListPrefix.IsMatch(line),
            (line, _) => NumberedListPrefix.Replace(line, "${indent}", 1),
            (line, index) => AddPrefixAfterIndent(RemoveListPrefix(line), $"{index + 1}. "));
    }

    private void Link_OnClick(object? sender, RoutedEventArgs e)
    {
        var selection = GetOrderedSelection();
        var selectedText = GetSelectedText(selection);
        var hasSelection = selectedText.Length > 0;
        var label = hasSelection ? selectedText : "link text";
        var replacement = $"[{label}](https://)";

        if (!ReplaceSelection(selection, replacement))
        {
            return;
        }

        if (hasSelection)
        {
            SelectAndFocus(selection.Start + label.Length + 3, "https://".Length);
        }
        else
        {
            SelectAndFocus(selection.Start + 1, label.Length);
        }
    }

    private void WrapSelection(string prefix, string suffix, string placeholder)
    {
        var selection = GetOrderedSelection();
        var selectedText = GetSelectedText(selection);
        var content = selectedText.Length == 0 ? placeholder : selectedText;
        var replacement = $"{prefix}{content}{suffix}";

        if (!ReplaceSelection(selection, replacement))
        {
            return;
        }

        SelectAndFocus(selection.Start + prefix.Length, content.Length);
    }

    private void TransformSelectedLines(
        Func<string, bool> isFormatted,
        Func<string, int, string> removeFormatting,
        Func<string, int, string> applyFormatting)
    {
        var text = MemoTextBox.Text ?? string.Empty;
        var selection = GetOrderedSelection();
        var lineRange = GetLineRange(text, selection);
        var block = text.Substring(lineRange.Start, lineRange.Length);
        var segments = Regex.Split(block, "(\r\n|\n|\r)");
        var lineIndexes = Enumerable.Range(0, segments.Length)
            .Where(index => index % 2 == 0 && !string.IsNullOrWhiteSpace(segments[index]))
            .ToArray();

        if (lineIndexes.Length == 0)
        {
            lineIndexes = [0];
        }

        var remove = lineIndexes.All(index => isFormatted(segments[index]));
        for (var lineNumber = 0; lineNumber < lineIndexes.Length; lineNumber++)
        {
            var segmentIndex = lineIndexes[lineNumber];
            segments[segmentIndex] = remove
                ? removeFormatting(segments[segmentIndex], lineNumber)
                : applyFormatting(segments[segmentIndex], lineNumber);
        }

        var replacement = string.Concat(segments);
        if (!ReplaceRange(lineRange, replacement))
        {
            return;
        }

        SelectAndFocus(lineRange.Start, replacement.Length);
    }

    private bool ReplaceSelection(TextRange selection, string replacement)
    {
        return ReplaceRange(selection, replacement);
    }

    private bool ReplaceRange(TextRange range, string replacement)
    {
        var textLength = MemoTextBox.Text?.Length ?? 0;
        if (textLength - range.Length + replacement.Length > MaxMemoLength)
        {
            return false;
        }

        MemoTextBox.SelectionStart = range.Start;
        MemoTextBox.SelectionEnd = range.End;
        MemoTextBox.SelectedText = replacement;
        return true;
    }

    private TextRange GetOrderedSelection()
    {
        if (_hasSavedToolbarSelection)
        {
            _hasSavedToolbarSelection = false;

            var textLength = MemoTextBox.Text?.Length ?? 0;
            var start = Math.Clamp(_savedToolbarSelection.Start, 0, textLength);
            var end = Math.Clamp(_savedToolbarSelection.End, start, textLength);
            return new TextRange(start, end);
        }

        return GetLiveOrderedSelection();
    }

    private TextRange GetLiveOrderedSelection()
    {
        var start = Math.Min(MemoTextBox.SelectionStart, MemoTextBox.SelectionEnd);
        var end = Math.Max(MemoTextBox.SelectionStart, MemoTextBox.SelectionEnd);
        return new TextRange(start, end);
    }

    private string GetSelectedText(TextRange selection)
    {
        var text = MemoTextBox.Text ?? string.Empty;
        return selection.Start >= text.Length
            ? string.Empty
            : text.Substring(selection.Start, Math.Min(selection.Length, text.Length - selection.Start));
    }

    private static TextRange GetLineRange(string text, TextRange selection)
    {
        var lineStart = selection.Start <= 0
            ? 0
            : text.LastIndexOf('\n', Math.Min(selection.Start - 1, text.Length - 1)) + 1;

        var endSearchIndex = selection.End > selection.Start
            && selection.End > 0
            && selection.End <= text.Length
            && text[selection.End - 1] == '\n'
                ? selection.End - 1
                : Math.Min(selection.End, text.Length);

        var nextLineBreak = endSearchIndex >= text.Length ? -1 : text.IndexOf('\n', endSearchIndex);
        var lineEnd = nextLineBreak < 0 ? text.Length : nextLineBreak;
        if (lineEnd > lineStart && text[lineEnd - 1] == '\r')
        {
            lineEnd--;
        }

        return new TextRange(lineStart, lineEnd);
    }

    private void SelectAndFocus(int start, int length)
    {
        Dispatcher.UIThread.Post(() =>
        {
            MemoTextBox.SelectionStart = start;
            MemoTextBox.SelectionEnd = start + length;
            MemoTextBox.Focus();
        });
    }

    private static string RemoveHeadingPrefix(string line)
    {
        var trimmed = line.TrimStart();
        var indentLength = line.Length - trimmed.Length;
        var prefixLength = 0;

        while (prefixLength < trimmed.Length && trimmed[prefixLength] == '#')
        {
            prefixLength++;
        }

        if (prefixLength > 0 && prefixLength < trimmed.Length && trimmed[prefixLength] == ' ')
        {
            return line[..indentLength] + trimmed[(prefixLength + 1)..];
        }

        return line;
    }

    private static string RemoveBulletPrefix(string line)
    {
        var indentLength = GetIndentLength(line);
        var content = line[indentLength..];
        return content.StartsWith("- ", StringComparison.Ordinal)
            ? line[..indentLength] + content[2..]
            : line;
    }

    private static string RemoveListPrefix(string line)
    {
        var withoutBullet = RemoveBulletPrefix(line);
        return NumberedListPrefix.Replace(withoutBullet, "${indent}", 1);
    }

    private static string AddPrefixAfterIndent(string line, string prefix)
    {
        var indentLength = GetIndentLength(line);
        return line[..indentLength] + prefix + line[indentLength..];
    }

    private static string GetContentAfterIndent(string line)
    {
        return line[GetIndentLength(line)..];
    }

    private static int GetIndentLength(string line)
    {
        var index = 0;
        while (index < line.Length && char.IsWhiteSpace(line[index]))
        {
            index++;
        }

        return index;
    }

    private readonly record struct TextRange(int Start, int End)
    {
        public int Length => End - Start;
    }
}
