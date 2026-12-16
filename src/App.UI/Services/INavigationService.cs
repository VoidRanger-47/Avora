namespace WinPersonalization.App.Services;

public interface INavigationService
{
    string CurrentTag { get; }
    event EventHandler<string>? Navigated;
    bool NavigateTo(string pageTag, object? parameter = null);
}
