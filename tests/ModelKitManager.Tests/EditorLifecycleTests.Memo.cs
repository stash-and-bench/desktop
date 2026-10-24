using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ModelKitManager.Desktop.Controls;

namespace ModelKitManager.Tests;

public sealed partial class EditorLifecycleTests
{
    // Share the existing STA test's Avalonia platform; never start the application or open a catalog.
    private static void VerifyMemoEditorControls()
    {
        using var driver = new MemoEditorDriver();
        VerifyMemoInlineFormatting(driver);
        VerifyMemoLineFormatting(driver);
        VerifyMemoLengthAndUndo(driver);
        VerifyMemoPreviewAndLayout(driver);

        var form = new ModelKitManager.Desktop.Views.KitEditForm();
        var layout = Assert.IsType<Grid>(form.Content);
        var sections = Assert.IsType<StackPanel>(Assert.IsType<ScrollViewer>(layout.Children[0]).Content).Children;
        Assert.Contains("form-actions", Assert.IsType<Border>(layout.Children[1]).Classes);
        Assert.Single(sections[^1].GetLogicalDescendants().OfType<MarkdownMemoEditor>());
    }

    private static void VerifyMemoInlineFormatting(MemoEditorDriver driver)
    {
        (Key Key, string Button, string Formatted, string Placeholder, string Selection)[] cases =
        [
            (Key.B, "Bold", "**paint**", "**bold text**", "bold text"),
            (Key.I, "Italic", "*paint*", "*italic text*", "italic text"),
            (Key.Oem3, "Inline code", "`paint`", "`code`", "code"),
            (Key.K, "Insert link", "[paint](https://)", "[link text](https://)", "link text")
        ];
        foreach (var item in cases)
        {
            foreach (var toolbar in new[] { false, true })
            {
                driver.SetText("paint finish", 5, 0); // Reversed selection must wrap the exact text.
                if (toolbar) driver.Click(item.Button, collapseAfterPress: true);
                else driver.Key(item.Key);
                Assert.Equal(item.Formatted + " finish", driver.TextBox.Text);
                Assert.Equal(item.Key == Key.K ? "https://" : "paint", driver.TextBox.SelectedText);
                Assert.Equal(driver.TextBox.Text, driver.Editor.Text);

                driver.SetText("before  after", 7, 7);
                if (toolbar) driver.Click(item.Button);
                else driver.Key(item.Key);
                Assert.Equal("before " + item.Placeholder + " after", driver.TextBox.Text);
                Assert.Equal(item.Selection, driver.TextBox.SelectedText);
            }
        }

        driver.SetText("first\r\nsecond", 0, 13);
        driver.Key(Key.B);
        Assert.Equal("**first\r\nsecond**", driver.TextBox.Text);
        Assert.Equal("first\r\nsecond", driver.TextBox.SelectedText);

        // A canceled press must not cause the next keyboard command to use its old selection.
        driver.SetText("paint finish", 0, 5);
        driver.CaptureToolbarPress(driver.Button("Bold"));
        driver.Select(6, 12);
        driver.Key(Key.I);
        Assert.Equal("paint *finish*", driver.TextBox.Text);

        driver.SetText("paint", 0, 5);
        driver.TextBox.IsReadOnly = true;
        Assert.False(driver.Key(Key.B).Handled);
        Assert.Equal("paint", driver.TextBox.Text);
        driver.TextBox.IsReadOnly = false;
        Assert.False(driver.Key(Key.B, KeyModifiers.Control | KeyModifiers.Shift).Handled);
        Assert.Equal("paint", driver.TextBox.Text);
    }

    private static void VerifyMemoLineFormatting(MemoEditorDriver driver)
    {
        (Key Key, KeyModifiers Modifiers, string Button, string First, string Second)[] cases =
        [
            (Key.D2, KeyModifiers.Control | KeyModifiers.Alt, "Heading", "## first", "##   second"),
            (Key.D8, KeyModifiers.Control | KeyModifiers.Shift, "Bulleted list", "- first", "  - second"),
            (Key.D7, KeyModifiers.Control | KeyModifiers.Shift, "Numbered list", "1. first", "  2. second")
        ];
        foreach (var newline in new[] { "\n", "\r\n", "\r" })
        foreach (var item in cases)
        foreach (var toolbar in new[] { false, true })
        {
            var selected = "first" + newline + newline + "  second";
            var source = selected + newline + "untouched";
            driver.SetText(source, 0, selected.Length + newline.Length);
            if (toolbar) driver.Click(item.Button, collapseAfterPress: true);
            else driver.Key(item.Key, item.Modifiers);
            var formatted = item.First + newline + newline + item.Second;
            Assert.Equal(formatted + newline + "untouched", driver.TextBox.Text);
            Assert.Equal(formatted, driver.TextBox.SelectedText);
            if (toolbar) driver.Click(item.Button);
            else driver.Key(item.Key, item.Modifiers);
            Assert.Equal(source, driver.TextBox.Text);

            // With a caret or partial selection, transform only the enclosing line.
            driver.SetText(source, source.Length, source.Length);
            driver.Key(item.Key, item.Modifiers);
            Assert.StartsWith(selected + newline, driver.TextBox.Text);
            Assert.Equal(3, driver.TextBox.Text!.Split(new[] { newline }, StringSplitOptions.None)
                .Count(line => !string.IsNullOrWhiteSpace(line)));
        }

        driver.SetText("- first\n- second", 0, 16);
        driver.Key(Key.D7, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.Equal("1. first\n2. second", driver.TextBox.Text);
        driver.Key(Key.D8, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.Equal("- first\n- second", driver.TextBox.Text);
    }

    private static void VerifyMemoLengthAndUndo(MemoEditorDriver driver)
    {
        (Key Key, KeyModifiers Modifiers, int Overhead)[] cases =
        [
            (Key.B, KeyModifiers.Control, 4),
            (Key.I, KeyModifiers.Control, 2),
            (Key.Oem3, KeyModifiers.Control, 2),
            (Key.K, KeyModifiers.Control, 12),
            (Key.D2, KeyModifiers.Control | KeyModifiers.Alt, 3),
            (Key.D8, KeyModifiers.Control | KeyModifiers.Shift, 2),
            (Key.D7, KeyModifiers.Control | KeyModifiers.Shift, 3)
        ];
        var feedback = driver.Editor.FindControl<TextBlock>("FormattingFeedback")!;
        var counter = driver.Editor.FindControl<TextBlock>("MemoCharacterCount")!;
        foreach (var item in cases)
        {
            var source = new string('a', 4000 - item.Overhead);
            driver.SetText(source, 0, source.Length);
            driver.Key(item.Key, item.Modifiers);
            var formatted = driver.TextBox.Text;
            Assert.Equal(4000, formatted!.Length);
            Assert.False(feedback.IsVisible);
            Assert.Contains("Limit reached", counter.Text);
            driver.Key(Key.Z);
            Assert.Equal(source, driver.TextBox.Text);
            driver.Key(Key.Y);
            Assert.Equal(formatted, driver.TextBox.Text);

            source += "a";
            driver.SetText(source, 1, source.Length);
            driver.Key(item.Key, item.Modifiers);
            Assert.Equal(source, driver.TextBox.Text);
            Assert.Equal(source[1..], driver.TextBox.SelectedText);
            Assert.True(feedback.IsVisible);
            Assert.Contains("by 1 character", feedback.Text);
            Assert.False(driver.TextBox.CanUndo); // Rejection does not create an edit.
        }

        foreach (var (key, placeholder) in new[]
        {
            (Key.B, "**bold text**"), (Key.I, "*italic text*"),
            (Key.Oem3, "`code`"), (Key.K, "[link text](https://)")
        })
        {
            var source = new string('a', 4000 - placeholder.Length);
            driver.SetText(source, source.Length, source.Length);
            driver.Key(key);
            Assert.Equal(source + placeholder, driver.TextBox.Text);
            driver.SetText(source + "a", source.Length + 1, source.Length + 1);
            driver.Key(key);
            Assert.Equal(source + "a", driver.TextBox.Text);
            Assert.True(feedback.IsVisible);
        }

        driver.SetText(new string('a', 4000), 0, 1);
        driver.Click("Bold", collapseAfterPress: true);
        Assert.Equal(4000, driver.TextBox.Text!.Length);
        Assert.Equal("a", driver.TextBox.SelectedText);
        Assert.Contains("by 4 characters", feedback.Text);
        driver.Type("b"); // Replacing a selection remains allowed at the limit.
        Assert.Equal(4000, driver.TextBox.Text.Length);
        Assert.False(feedback.IsVisible);
        driver.Select(4000, 4000);
        driver.Type("overflow");
        Assert.Equal(4000, driver.TextBox.Text.Length);

        driver.SetText(new string('a', 3999), 3999, 3999);
        driver.Type("bc"); // Pasted/multi-character user input is capped by the native TextBox.
        Assert.Equal(new string('a', 3999) + "b", driver.TextBox.Text);
        driver.Key(Key.Z);
        Assert.Equal(3999, driver.TextBox.Text!.Length);
        driver.Key(Key.Y);
        Assert.Equal(4000, driver.TextBox.Text.Length);

        driver.SetText("paint finish", 0, 5);
        driver.Key(Key.B);
        driver.Key(Key.I);
        Assert.Equal("***paint*** finish", driver.TextBox.Text);
        driver.Key(Key.Z);
        Assert.Equal("**paint** finish", driver.TextBox.Text);
        driver.Key(Key.Z);
        Assert.Equal("paint finish", driver.TextBox.Text);
        driver.Key(Key.Y);
        driver.Key(Key.Z, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.Equal("***paint*** finish", driver.TextBox.Text);
        Assert.StartsWith($"{driver.TextBox.Text!.Length:N0} / {4000:N0}", counter.Text);

        driver.SetText(string.Empty, 0, 0);
        Assert.StartsWith($"0 / {4000:N0}", counter.Text);
    }

    private static void VerifyMemoPreviewAndLayout(MemoEditorDriver driver)
    {
        var tabs = driver.Editor.FindControl<TabControl>("MemoTabs")!;
        var preview = driver.Editor.FindControl<MarkdownMemoViewer>("MemoPreview")!;
        driver.SetText("**bold** *italic* ***bold italic*** `code`\n\n[Web](https://example.com) [unsafe](javascript:alert)\n\n![image](https://example.com/image.png)\n\n<script>alert('x')</script>\n\n| table |\n| --- |\n\n- [ ] task", 0, 8);
        driver.Key(Key.B);
        var edited = driver.TextBox.Text;
        var selection = (driver.TextBox.SelectionStart, driver.TextBox.SelectionEnd);
        tabs.SelectedIndex = 1;
        driver.Layout(380);
        Assert.Equal(edited, preview.Markdown);
        tabs.SelectedIndex = 0;
        driver.Layout(380);
        Assert.Equal(selection, (driver.TextBox.SelectionStart, driver.TextBox.SelectionEnd));
        driver.Key(Key.Z); // Switching tabs keeps the same input and native undo history.
        Assert.StartsWith("**bold** *italic* ***bold italic***", driver.TextBox.Text);
        tabs.SelectedIndex = 1;
        driver.Layout(380);
        var runs = preview.GetLogicalDescendants().OfType<Run>().ToArray();
        Assert.Equal(FontWeight.Bold, Assert.Single(runs, run => run.Text == "bold").FontWeight);
        Assert.Equal(FontStyle.Italic, Assert.Single(runs, run => run.Text == "italic").FontStyle);
        var both = Assert.Single(runs, run => run.Text == "bold italic");
        Assert.Equal(FontWeight.Bold, both.FontWeight);
        Assert.Equal(FontStyle.Italic, both.FontStyle);
        var links = preview.GetVisualDescendants().OfType<HyperlinkButton>().ToArray();
        Assert.Equal(new Uri("https://example.com"), Assert.Single(links).NavigateUri);
        Assert.Empty(preview.GetVisualDescendants().OfType<Image>());
        Assert.Empty(preview.GetVisualDescendants().OfType<CheckBox>());
        Assert.Empty(preview.GetVisualDescendants().OfType<DataGrid>());
        Assert.Contains(runs, run => run.Text == "unsafe");
        var plainContent = string.Join("\n", preview.GetVisualDescendants().OfType<TextBlock>()
            .Select(block => block.Text ?? block.Inlines?.Text));
        Assert.Contains("table", plainContent);
        Assert.Contains("[ ] task", plainContent);
        Assert.Contains(preview.GetVisualDescendants().OfType<TextBlock>(), block => block.Text?.Contains("<script>", StringComparison.Ordinal) == true);

        driver.Window.Resources.ThemeDictionaries[ThemeVariant.Light] = new ResourceDictionary
        {
            ["InlineCodeBackgroundBrush"] = new SolidColorBrush(Colors.LightGray)
        };
        driver.Window.Resources.ThemeDictionaries[ThemeVariant.Dark] = new ResourceDictionary
        {
            ["InlineCodeBackgroundBrush"] = new SolidColorBrush(Colors.DarkSlateGray)
        };
        foreach (var theme in new[] { ThemeVariant.Dark, ThemeVariant.Light, ThemeVariant.Dark, ThemeVariant.Light })
        {
            driver.Window.RequestedThemeVariant = theme;
            driver.Layout(380);
            var code = Assert.Single(preview.GetLogicalDescendants().OfType<Run>(), run => run.Text == "code");
            Assert.True(preview.TryFindResource("InlineCodeBackgroundBrush", theme, out var brush));
            Assert.Same(brush, code.Background);
        }

        foreach (var width in new[] { 380, 900 })
        foreach (var tab in new[] { 0, 1 })
        {
            tabs.SelectedIndex = tab;
            driver.Layout(width);
            Assert.InRange(driver.Editor.DesiredSize.Height, 0, 300);
            using var bitmap = new RenderTargetBitmap(new PixelSize(width, 300), new Vector(96, 96));
            bitmap.Render(driver.Editor);
            bitmap.Save(Path.Combine(AppContext.BaseDirectory, $"memo-{width}-{tab}.png"), PngBitmapEncoderOptions.Default);
        }

        tabs.SelectedIndex = 0;
        driver.Layout(380);
        driver.SetText(new string('a', 4000), 0, 1);
        driver.Key(Key.B);
        driver.Layout(380);
        Assert.True(driver.Editor.FindControl<TextBlock>("FormattingFeedback")!.Bounds.Bottom <= driver.Editor.Bounds.Bottom);
        using var feedbackBitmap = new RenderTargetBitmap(new PixelSize(380, 340), new Vector(96, 96));
        feedbackBitmap.Render(driver.Editor);
        feedbackBitmap.Save(Path.Combine(AppContext.BaseDirectory, "memo-limit.png"), PngBitmapEncoderOptions.Default);
    }

    private sealed class MemoEditorDriver : IDisposable
    {
        public MarkdownMemoEditor Editor { get; } = new();
        public TextBox TextBox { get; }
        public Window Window { get; }

        public MemoEditorDriver()
        {
            TextBox = Editor.FindControl<TextBox>("MemoTextBox")!;
            Window = new Window { Content = Editor, Width = 900, Height = 400, Opacity = 0,
                ShowInTaskbar = false, ShowActivated = false };
            Window.Show();
            Editor.Background = Editor.FindResource("SurfaceBrush") as IBrush;
            Layout(900);
        }

        public void SetText(string text, int start, int end)
        {
            Editor.Text = text;
            Dispatcher.UIThread.RunJobs();
            Select(start, end);
        }

        public void Select(int start, int end)
        {
            TextBox.Focus();
            TextBox.SelectionStart = start;
            TextBox.SelectionEnd = end;
        }

        public KeyEventArgs Key(Key key, KeyModifiers modifiers = KeyModifiers.Control)
        {
            var args = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers };
            TextBox.RaiseEvent(args);
            Dispatcher.UIThread.RunJobs();
            return args;
        }

        public void Type(string text)
        {
            TextBox.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = text });
            Dispatcher.UIThread.RunJobs();
        }

        public Button Button(string name) => Editor.FindControl<WrapPanel>("MemoToolbar")!.Children
            .OfType<Button>().Single(button => AutomationProperties.GetName(button) == name);

        public void CaptureToolbarPress(Button button)
        {
            Assert.False(button.Focusable);
            var press = new PointerPressedEventArgs(button, new Pointer(1, PointerType.Mouse, true), Window,
                new Point(), 0, new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
                KeyModifiers.None);
            button.RaiseEvent(press);
        }

        public void Click(string name, bool collapseAfterPress = false)
        {
            var button = Button(name);
            CaptureToolbarPress(button);
            if (collapseAfterPress) TextBox.SelectionEnd = TextBox.SelectionStart;
            button.RaiseEvent(new RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
        }

        public void Layout(int width)
        {
            Window.Width = width;
            Dispatcher.UIThread.RunJobs();
            Editor.Measure(new Size(width, double.PositiveInfinity));
            Editor.Arrange(new Rect(0, 0, width, Editor.DesiredSize.Height));
        }

        public void Dispose() => Window.Close();
    }
}
