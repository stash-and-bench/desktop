using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace ModelKitManager.Desktop.Controls;

public sealed class MarkdownMemoViewer : UserControl
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().Build();
    private static readonly FontFamily MonospaceFont = new("Consolas, Cascadia Mono, monospace");

    private readonly StackPanel _content = new()
    {
        Spacing = 8
    };

    private string _source = string.Empty;
    private readonly List<Run> _codeRuns = [];

    public static readonly StyledProperty<string?> MarkdownProperty = AvaloniaProperty.Register<MarkdownMemoViewer, string?>(
        nameof(Markdown));

    public static readonly StyledProperty<string> EmptyTextProperty = AvaloniaProperty.Register<MarkdownMemoViewer, string>(
        nameof(EmptyText),
        "No memo.");

    public MarkdownMemoViewer()
    {
        Content = _content;
        ActualThemeVariantChanged += (_, _) => Render();
        ResourcesChanged += (_, _) => RefreshInlineCodeBackgrounds();
        Render();
    }

    public string? Markdown
    {
        get => GetValue(MarkdownProperty);
        set => SetValue(MarkdownProperty, value);
    }

    public string EmptyText
    {
        get => GetValue(EmptyTextProperty);
        set => SetValue(EmptyTextProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == MarkdownProperty || change.Property == EmptyTextProperty)
        {
            Render();
        }
    }

    private void Render()
    {
        if (_content is null)
        {
            return;
        }

        _content.Children.Clear();
        _codeRuns.Clear();
        _source = Markdown ?? string.Empty;

        if (string.IsNullOrWhiteSpace(_source))
        {
            _content.Children.Add(new TextBlock
            {
                Text = EmptyText,
                FontStyle = FontStyle.Italic,
                Opacity = 0.7,
                TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        var document = Markdig.Markdown.Parse(_source, Pipeline);
        foreach (var block in document)
        {
            AddBlock(_content, block);
        }
    }

    private void AddBlock(Panel target, Block block)
    {
        switch (block)
        {
            case HeadingBlock heading:
                target.Children.Add(CreateTextBlock(
                    heading.Inline,
                    fontSize: heading.Level switch
                    {
                        1 => 24,
                        2 => 20,
                        _ => 17
                    },
                    fontWeight: FontWeight.SemiBold));
                break;

            case ParagraphBlock paragraph:
                target.Children.Add(CreateTextBlock(paragraph.Inline));
                break;

            case ListBlock list:
                target.Children.Add(CreateList(list));
                break;

            default:
                target.Children.Add(CreatePlainTextBlock(GetSource(block)));
                break;
        }
    }

    private Control CreateList(ListBlock list)
    {
        var listPanel = new StackPanel
        {
            Spacing = 5
        };

        var itemNumber = 1;
        foreach (var item in list.OfType<ListItemBlock>())
        {
            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                ColumnSpacing = 7
            };

            row.Children.Add(new TextBlock
            {
                Text = list.IsOrdered ? $"{itemNumber}." : "•",
                FontWeight = FontWeight.SemiBold,
                VerticalAlignment = VerticalAlignment.Top
            });

            var itemContent = new StackPanel
            {
                Spacing = 4
            };
            Grid.SetColumn(itemContent, 1);
            row.Children.Add(itemContent);

            foreach (var child in item)
            {
                if (child is Block childBlock)
                {
                    AddBlock(itemContent, childBlock);
                }
            }

            listPanel.Children.Add(row);
            itemNumber++;
        }

        return listPanel;
    }

    private TextBlock CreateTextBlock(
        ContainerInline? container,
        double? fontSize = null,
        FontWeight? fontWeight = null)
    {
        var textBlock = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Inlines = new InlineCollection()
        };

        if (fontSize.HasValue)
        {
            textBlock.FontSize = fontSize.Value;
        }

        if (fontWeight.HasValue)
        {
            textBlock.FontWeight = fontWeight.Value;
        }

        if (container is not null)
        {
            AddInlines(textBlock.Inlines, container);
        }

        return textBlock;
    }

    private void AddInlines(
        InlineCollection target,
        ContainerInline container,
        InlineStyle style = default)
    {
        var inline = container.FirstChild;
        while (inline is not null)
        {
            AddInline(target, inline, style);
            inline = inline.NextSibling;
        }
    }

    private void AddInline(
        InlineCollection target,
        Markdig.Syntax.Inlines.Inline inline,
        InlineStyle style)
    {
        switch (inline)
        {
            case LiteralInline literal:
                target.Add(CreateStyledRun(literal.Content.ToString(), style));
                break;

            case LineBreakInline:
                target.Add(new LineBreak());
                break;

            case CodeInline code:
                var codeRun = CreateStyledRun(code.Content, style);
                codeRun.FontFamily = MonospaceFont;
                codeRun.Background = FindBrush("InlineCodeBackgroundBrush");
                _codeRuns.Add(codeRun);
                target.Add(codeRun);
                break;

            case EmphasisInline emphasis when emphasis.DelimiterCount >= 2:
                AddInlines(target, emphasis, style with
                {
                    FontWeight = FontWeight.Bold
                });
                break;

            case EmphasisInline emphasis:
                AddInlines(target, emphasis, style with
                {
                    FontStyle = FontStyle.Italic
                });
                break;

            case LinkInline link when !link.IsImage:
                AddLink(target, link, style);
                break;

            default:
                target.Add(CreateStyledRun(GetSource(inline), style));
                break;
        }
    }

    private void AddLink(InlineCollection target, LinkInline link, InlineStyle style)
    {
        var label = GetInlineText(link);
        if (string.IsNullOrWhiteSpace(label))
        {
            label = link.Url ?? string.Empty;
        }

        if (Uri.TryCreate(link.Url, UriKind.Absolute, out var uri)
            && uri.Scheme is "http" or "https")
        {
            var hyperlink = new HyperlinkButton
            {
                Content = label,
                NavigateUri = uri,
                Padding = new Thickness(0),
                MinWidth = 0,
                MinHeight = 0,
                VerticalAlignment = VerticalAlignment.Center
            };

            if (style.FontWeight.HasValue)
            {
                hyperlink.FontWeight = style.FontWeight.Value;
            }

            if (style.FontStyle.HasValue)
            {
                hyperlink.FontStyle = style.FontStyle.Value;
            }

            target.Add(hyperlink);
            return;
        }

        target.Add(CreateStyledRun(label, style));
    }

    private static Run CreateStyledRun(string text, InlineStyle style)
    {
        var run = new Run(text);

        if (style.FontWeight.HasValue)
        {
            run.FontWeight = style.FontWeight.Value;
        }

        if (style.FontStyle.HasValue)
        {
            run.FontStyle = style.FontStyle.Value;
        }

        return run;
    }

    private static string GetInlineText(ContainerInline container)
    {
        var parts = new List<string>();
        var child = container.FirstChild;

        while (child is not null)
        {
            switch (child)
            {
                case LiteralInline literal:
                    parts.Add(literal.Content.ToString());
                    break;
                case CodeInline code:
                    parts.Add(code.Content);
                    break;
                case LineBreakInline:
                    parts.Add(Environment.NewLine);
                    break;
                case ContainerInline nested:
                    parts.Add(GetInlineText(nested));
                    break;
            }

            child = child.NextSibling;
        }

        return string.Concat(parts);
    }

    private TextBlock CreatePlainTextBlock(string text)
    {
        return new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap
        };
    }

    private void RefreshInlineCodeBackgrounds()
    {
        // Light/Windows/Bootstrap share a variant but replace their semantic brushes.
        var background = FindBrush("InlineCodeBackgroundBrush");
        foreach (var run in _codeRuns) run.Background = background;
    }

    private IBrush? FindBrush(string resourceKey)
    {
        return this.TryFindResource(resourceKey, ActualThemeVariant, out var resource)
            && resource is IBrush brush
                ? brush
                : null;
    }

    private string GetSource(MarkdownObject markdownObject)
    {
        var span = markdownObject.Span;
        if (span.Start < 0 || span.End < span.Start || span.Start >= _source.Length)
        {
            return string.Empty;
        }

        return _source.Substring(span.Start, Math.Min(span.End - span.Start + 1, _source.Length - span.Start));
    }

    private readonly record struct InlineStyle(
        FontWeight? FontWeight = null,
        FontStyle? FontStyle = null);
}
