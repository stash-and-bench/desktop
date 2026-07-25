using Avalonia.Media;

namespace ModelKitManager.Desktop.ViewModels;

public sealed class NavigationItemViewModel
{
    public NavigationItemViewModel(
        string label,
        string iconData,
        NavigationPageKey pageKey,
        PageViewModelBase page)
    {
        Label = label;
        Icon = Geometry.Parse(iconData);
        PageKey = pageKey;
        Page = page;
    }

    public string Label { get; }

    public Geometry Icon { get; }

    public NavigationPageKey PageKey { get; }

    public PageViewModelBase Page { get; }
}
