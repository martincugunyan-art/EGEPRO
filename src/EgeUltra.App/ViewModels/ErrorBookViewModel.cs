using EgeUltra.App.Services;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Models;

namespace EgeUltra.App.ViewModels;

public sealed class ErrorBookViewModel : ViewModelBase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly MainViewModel _main;
    private readonly INavigationService _navigation;
    private IReadOnlyList<ErrorEntry> _errors = Array.Empty<ErrorEntry>();
    private string _filter = string.Empty;

    public ErrorBookViewModel(IUnitOfWork unitOfWork, MainViewModel main, INavigationService navigation)
    {
        _unitOfWork = unitOfWork; _main = main; _navigation = navigation;
        RefreshCommand = SafeCommand(() => LoadAsync());
        ReviewCommand = new RelayCommand<ErrorEntry>(error => _ = RunSafeAsync(() => ReviewAsync(error)));
        OpenPlanCommand = SafeCommand(() => _navigation.NavigateAsync("Plan"));
    }

    public IReadOnlyList<ErrorEntry> Errors { get => _errors; private set => SetProperty(ref _errors, value); }
    public string Filter { get => _filter; set { if (SetProperty(ref _filter, value)) ApplyFilter(); } }
    public int DueCount => Errors.Count(error => error.NextReviewUtc.HasValue && error.NextReviewUtc.Value <= DateTime.UtcNow);
    public AsyncRelayCommand RefreshCommand { get; }
    public RelayCommand<ErrorEntry> ReviewCommand { get; }
    public AsyncRelayCommand OpenPlanCommand { get; }

    public override async Task OnNavigatedAsync(object? parameter, CancellationToken cancellationToken = default) => await RunSafeAsync(() => LoadAsync(cancellationToken));

    private async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        var all = (await _unitOfWork.Repository<ErrorEntry>().GetAllAsync(cancellationToken)).Where(error => error.ProfileId == _main.ProfileId).ToArray();
        _allErrors = all.OrderByDescending(error => error.CreatedUtc).ToArray();
        ApplyFilter();
        OnPropertyChanged(nameof(DueCount));
    }

    private IReadOnlyList<ErrorEntry> _allErrors = Array.Empty<ErrorEntry>();
    private void ApplyFilter()
    {
        Errors = _allErrors.Where(error => string.IsNullOrWhiteSpace(Filter) || error.Prompt.Contains(Filter, StringComparison.OrdinalIgnoreCase) || error.TopicId.Contains(Filter, StringComparison.OrdinalIgnoreCase) || error.Category.ToString().Contains(Filter, StringComparison.OrdinalIgnoreCase)).ToArray();
    }

    private async Task ReviewAsync(ErrorEntry? error)
    {
        if (error is null) return;
        await _navigation.NavigateAsync("Lesson", error);
    }
}
