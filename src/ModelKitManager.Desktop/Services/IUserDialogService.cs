namespace ModelKitManager.Desktop.Services;

public interface IUserDialogService
{
    Task<bool> ConfirmAsync(
        string title,
        string message,
        string confirmText,
        string cancelText = "Cancel");

    Task ShowErrorAsync(string title, string message);

    Task ShowErrorAsync(
        string title,
        string message,
        Exception exception)
    {
        return ShowErrorAsync(title, message);
    }
}
