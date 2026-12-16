using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;

namespace WinPersonalization.App.Services;

public sealed class NavigationService : INavigationService
{
    private readonly IReadOnlyDictionary<string, Type> _routes;
    private Frame? _frame;

    public NavigationService(IReadOnlyDictionary<string, Type> routes)
    {
        _routes = routes;
    }

    public string CurrentTag { get; private set; } = "Home";

    public event EventHandler<string>? Navigated;

    public void AttachFrame(Frame frame)
    {
        _frame = frame;
        _frame.CacheSize = 0;
    }

    public bool NavigateTo(string pageTag, object? parameter = null)
    {
        if (_frame is null || !_routes.TryGetValue(pageTag, out var pageType))
        {
            return false;
        }

        if (_frame.CurrentSourcePageType == pageType && parameter is null)
        {
            return true;
        }

        var transition = new SuppressNavigationTransitionInfo();
        var result = _frame.Navigate(pageType, parameter, transition);
        if (result)
        {
            if (_frame.BackStackDepth > 0)
            {
                _frame.BackStack.Clear();
            }

            Helpers.IslandMotionHelper.AnimateTabReveal(_frame, App.Services.DynamicIslandService.GetEffectiveConfig().ExpansionSpeed);
            CurrentTag = pageTag;
            Navigated?.Invoke(this, pageTag);
        }

        return result;
    }
}
