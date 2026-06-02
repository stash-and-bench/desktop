namespace ModelKitManager.Desktop.ViewModels;

public sealed class NavigationItemViewModel
{
    public NavigationItemViewModel(string label, PageViewModelBase page)
    {
        Label = label;
        Page = page;
    }

    public string Label { get; }

    public PageViewModelBase Page { get; }
}
