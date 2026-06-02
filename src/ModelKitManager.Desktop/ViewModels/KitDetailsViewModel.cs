using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Application.ModelKits;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class KitDetailsViewModel : PageViewModelBase
{
    private readonly IModelKitService _modelKitService;

    [ObservableProperty]
    private ModelKitDetailsDto? kit;

    [ObservableProperty]
    private string statusText = "No kit selected";

    public KitDetailsViewModel(IModelKitService modelKitService)
        : base("Kit Details", "Selected kit")
    {
        _modelKitService = modelKitService;
    }

    [RelayCommand]
    private async Task LoadAsync(int kitId, CancellationToken cancellationToken)
    {
        Kit = await _modelKitService.GetDetailsAsync(kitId, cancellationToken);
        StatusText = Kit is null ? "Kit was not found" : "Ready";
    }
}
