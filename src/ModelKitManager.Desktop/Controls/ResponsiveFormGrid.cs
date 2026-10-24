using Avalonia;
using Avalonia.Controls;

namespace ModelKitManager.Desktop.Controls;

/// <summary>Reflows declared grid cells in reading order when fields need more room.</summary>
public sealed class ResponsiveFormGrid : Grid
{
    private Cell[]? _cells;
    private ColumnDefinition[]? _columns;
    private RowDefinition[]? _rows;
    private bool _stacked;

    public static readonly StyledProperty<double> BreakpointProperty =
        AvaloniaProperty.Register<ResponsiveFormGrid, double>(nameof(Breakpoint), 640);

    static ResponsiveFormGrid() => AffectsMeasure<ResponsiveFormGrid>(BreakpointProperty);

    public double Breakpoint
    {
        get => GetValue(BreakpointProperty);
        set => SetValue(BreakpointProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        _cells ??= Children.Select(child => new Cell(child, GetRow(child), GetColumn(child),
            GetRowSpan(child), GetColumnSpan(child))).OrderBy(cell => cell.Row).ThenBy(cell => cell.Column).ToArray();
        _columns ??= ColumnDefinitions.ToArray();
        _rows ??= RowDefinitions.ToArray();
        var stacked = availableSize.Width < Breakpoint;
        if (stacked != _stacked)
        {
            _stacked = stacked;
            ColumnDefinitions.Clear();
            RowDefinitions.Clear();
            if (stacked)
            {
                ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
                for (var index = 0; index < _cells.Length; index++)
                {
                    RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                    Place(_cells[index].Control, index, 0, 1, 1);
                }
            }
            else
            {
                foreach (var column in _columns) ColumnDefinitions.Add(column);
                foreach (var row in _rows) RowDefinitions.Add(row);
                foreach (var cell in _cells) Place(cell.Control, cell.Row, cell.Column, cell.RowSpan, cell.ColumnSpan);
            }
        }
        return base.MeasureOverride(availableSize);
    }

    private static void Place(Control control, int row, int column, int rowSpan, int columnSpan)
    {
        SetRow(control, row);
        SetColumn(control, column);
        SetRowSpan(control, rowSpan);
        SetColumnSpan(control, columnSpan);
    }

    private sealed record Cell(Control Control, int Row, int Column, int RowSpan, int ColumnSpan);
}
