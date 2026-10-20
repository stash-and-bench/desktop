using Avalonia.Media;

namespace ModelKitManager.Desktop.ViewModels;

public sealed class NavigationItemViewModel
{
    private readonly string _iconData;
    private Geometry? _icon;
    public NavigationItemViewModel(
        string label,
        string iconData,
        NavigationPageKey pageKey,
        PageViewModelBase page)
    {
        Label = label;
        _iconData = iconData;
        PageKey = pageKey;
        Page = page;
    }

    public string Label { get; }

    public Geometry Icon => _icon ??= Geometry.Parse(_iconData);

    public NavigationPageKey PageKey { get; }

    public PageViewModelBase Page { get; }
}
