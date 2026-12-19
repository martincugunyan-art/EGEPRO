namespace EgeUltra.App.ViewModels;

public abstract class ViewModelBase : ObservableObject
{
    private bool _isBusy;
    private string _errorMessage = string.Empty;
    private string _statusMessage = string.Empty;

    public bool IsBusy { get => _isBusy; protected set => SetProperty(ref _isBusy, value); }
    public string ErrorMessage { get => _errorMessage; protected set => SetProperty(ref _errorMessage, value); }
    public string StatusMessage { get => _statusMessage; protected set => SetProperty(ref _statusMessage, value); }
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public virtual Task OnNavigatedAsync(object? parameter, CancellationToken cancellationToken = default) => Task.CompletedTask;

    protected async Task RunSafeAsync(Func<Task> action, string? successMessage = null)
    {
        if (IsBusy) return;
        IsBusy = true;
        ErrorMessage = string.Empty;
        try
        {
            await action();
            if (successMessage is not null) StatusMessage = successMessage;
        }
        catch (OperationCanceledException) { StatusMessage = "Действие отменено."; }
        catch (Exception exception)
        {
            ErrorMessage = exception.Message;
            StatusMessage = string.Empty;
        }
        finally { IsBusy = false; OnPropertyChanged(nameof(HasError)); }
    }

    protected AsyncRelayCommand SafeCommand(Func<Task> action, Func<bool>? canExecute = null) =>
        new(async () => await RunSafeAsync(action), canExecute);
}
