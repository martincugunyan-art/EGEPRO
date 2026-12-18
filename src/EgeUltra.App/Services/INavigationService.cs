namespace EgeUltra.App.Services;

public interface INavigationService
{
    Task NavigateAsync(string key, object? parameter = null, CancellationToken cancellationToken = default);
}

public interface INavigationAware
{
    Task OnNavigatedAsync(object? parameter, CancellationToken cancellationToken = default);
}
