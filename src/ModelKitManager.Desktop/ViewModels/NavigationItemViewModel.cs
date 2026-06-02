namespace ModelKitManager.Desktop.ViewModels;

public sealed class NavigationItemViewModel
{
    public NavigationItemViewModel(
        string label,
        NavigationPageKey pageKey,
        PageViewModelBase page)
    {
        Label = label;
        PageKey = pageKey;
        Page = page;
    }

    public string Label { get; }

    public NavigationPageKey PageKey { get; }

    public PageViewModelBase Page { get; }
}
