using CommunityToolkit.Mvvm.ComponentModel;

namespace ModelKitManager.Desktop.ViewModels;

public abstract partial class PageViewModelBase : ViewModelBase
{
    protected PageViewModelBase(string title, string subtitle)
    {
        this.title = title;
        this.subtitle = subtitle;
    }

    [ObservableProperty]
    private string title;

    [ObservableProperty]
    private string subtitle;
}
