using EgeUltra.Adaptive.Planning;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Models;

namespace EgeUltra.App.ViewModels;

public sealed record CalendarDayItem(DateTime Date, int DayNumber, bool IsCurrentMonth, int EntryCount);

public sealed class CalendarViewModel : ViewModelBase
{
    private readonly StudyCalendarService _calendar;
    private readonly IUnitOfWork _unitOfWork;
    private readonly MainViewModel _main;
    private DateTime _month = DateTime.UtcNow.Date;
    private DateTime _selectedDate = DateTime.UtcNow.Date;
    private IReadOnlyList<CalendarDayItem> _days = Array.Empty<CalendarDayItem>();
    private IReadOnlyList<CalendarEntry> _entries = Array.Empty<CalendarEntry>();
    private string _newTitle = "Самостоятельное занятие";
    private int _newMinutes = 30;
    private SubjectId _selectedSubject = SubjectId.Mathematics;
    private bool _hasSubject = true;
    private string _notes = string.Empty;

    public CalendarViewModel(StudyCalendarService calendar, IUnitOfWork unitOfWork, MainViewModel main)
    {
        _calendar = calendar; _unitOfWork = unitOfWork; _main = main;
        PreviousMonthCommand = new RelayCommand(() => ChangeMonth(-1));
        NextMonthCommand = new RelayCommand(() => ChangeMonth(1));
        SelectDayCommand = new RelayCommand<CalendarDayItem>(day => _ = RunSafeAsync(() => SelectDayAsync(day)));
        AddCommand = SafeCommand(AddAsync);
        CompleteCommand = new RelayCommand<CalendarEntry>(entry => _ = RunSafeAsync(() => CompleteAsync(entry)));
        MoveCommand = new RelayCommand<CalendarEntry>(entry => _ = RunSafeAsync(() => MoveAsync(entry)));
        RedistributeCommand = SafeCommand(RedistributeAsync);
    }

    public string MonthTitle => _month.ToString("MMMM yyyy");
    public DateTime SelectedDate { get => _selectedDate; private set => SetProperty(ref _selectedDate, value); }
    public IReadOnlyList<CalendarDayItem> Days { get => _days; private set => SetProperty(ref _days, value); }
    public IReadOnlyList<CalendarEntry> Entries { get => _entries; private set => SetProperty(ref _entries, value); }
    public string NewTitle { get => _newTitle; set => SetProperty(ref _newTitle, value); }
    public int NewMinutes { get => _newMinutes; set => SetProperty(ref _newMinutes, Math.Clamp(value, 5, 480)); }
    public SubjectId SelectedSubject { get => _selectedSubject; set => SetProperty(ref _selectedSubject, value); }
    public bool HasSubject { get => _hasSubject; set => SetProperty(ref _hasSubject, value); }
    public string Notes { get => _notes; set => SetProperty(ref _notes, value); }
    public IReadOnlyList<SubjectId> Subjects => Enum.GetValues<SubjectId>();
    public RelayCommand PreviousMonthCommand { get; }
    public RelayCommand NextMonthCommand { get; }
    public RelayCommand<CalendarDayItem> SelectDayCommand { get; }
    public AsyncRelayCommand AddCommand { get; }
    public RelayCommand<CalendarEntry> CompleteCommand { get; }
    public RelayCommand<CalendarEntry> MoveCommand { get; }
    public AsyncRelayCommand RedistributeCommand { get; }

    public override async Task OnNavigatedAsync(object? parameter, CancellationToken cancellationToken = default) => await RunSafeAsync(() => LoadMonthAsync(cancellationToken));
    private async Task LoadMonthAsync(CancellationToken cancellationToken = default)
    {
        _month = new DateTime(_month.Year, _month.Month, 1);
        var from = _month;
        var to = _month.AddMonths(1).AddDays(-1);
        var all = await _calendar.GetEntriesAsync(_main.ProfileId, from, to, cancellationToken);
        var firstOffset = ((int)_month.DayOfWeek + 6) % 7;
        var start = _month.AddDays(-firstOffset);
        Days = Enumerable.Range(0, 42).Select(index =>
        {
            var date = start.AddDays(index);
            return new CalendarDayItem(date, date.Day, date.Month == _month.Month, all.Count(entry => entry.ScheduledDate.Date == date.Date));
        }).ToArray();
        OnPropertyChanged(nameof(MonthTitle));
        await SelectDayAsync(new CalendarDayItem(SelectedDate, SelectedDate.Day, true, 0), cancellationToken);
    }
    private async Task SelectDayAsync(CalendarDayItem? day, CancellationToken cancellationToken = default)
    {
        if (day is null) return;
        SelectedDate = day.Date.Date;
        Entries = (await _calendar.GetEntriesAsync(_main.ProfileId, SelectedDate, SelectedDate, cancellationToken)).ToArray();
    }
    private async void ChangeMonth(int delta) { _month = _month.AddMonths(delta); SelectedDate = _month; await RunSafeAsync(() => LoadMonthAsync()); }
    private async Task AddAsync()
    {
        await _calendar.AddCustomAsync(_main.ProfileId, SelectedDate, NewTitle, NewMinutes, HasSubject ? SelectedSubject : null, Notes);
        Notes = string.Empty;
        await LoadMonthAsync();
        StatusMessage = "Собственное занятие добавлено в календарь.";
    }
    private async Task CompleteAsync(CalendarEntry? entry) { if (entry is null) return; await _calendar.SetCompletedAsync(entry.Id, !entry.IsCompleted); await LoadMonthAsync(); }
    private async Task MoveAsync(CalendarEntry? entry) { if (entry is null) return; await _calendar.MoveAsync(entry.Id, entry.ScheduledDate.AddDays(1)); await LoadMonthAsync(); StatusMessage = "Занятие перенесено на следующий день без штрафа."; }
    private async Task RedistributeAsync() { await _calendar.RedistributeAsync(_main.ProfileId, SelectedDate, Math.Max(15, NewMinutes)); await LoadMonthAsync(); StatusMessage = "Нагрузка перераспределена с учётом выходных и вместимости дня."; }
}
