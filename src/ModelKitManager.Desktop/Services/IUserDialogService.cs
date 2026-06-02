namespace ModelKitManager.Desktop.Services;

public interface IUserDialogService
{
    Task<bool> ConfirmAsync(
        string title,
        string message,
        string confirmText,
        string cancelText = "Cancel");

    Task ShowErrorAsync(string title, string message);
}
