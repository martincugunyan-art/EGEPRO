using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Models;

namespace EgeUltra.Adaptive.Planning;

public sealed class StudyCalendarService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public StudyCalendarService(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<IReadOnlyList<CalendarEntry>> GetEntriesAsync(Guid profileId, DateTime from, DateTime to, CancellationToken cancellationToken = default)
    {
        var entries = await _unitOfWork.Repository<CalendarEntry>().GetAllAsync(cancellationToken);
        return entries.Where(entry => entry.ProfileId == profileId && entry.ScheduledDate.Date >= from.Date && entry.ScheduledDate.Date <= to.Date)
            .OrderBy(entry => entry.ScheduledDate).ThenBy(entry => entry.Title).ToArray();
    }

    public async Task<CalendarEntry> AddCustomAsync(Guid profileId, DateTime date, string title, int minutes, SubjectId? subjectId, string notes = "", CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Title is required.", nameof(title));
        if (minutes is < 5 or > 480) throw new ArgumentOutOfRangeException(nameof(minutes));
        var entry = new CalendarEntry
        {
            ProfileId = profileId,
            ScheduledDate = date.Date,
            Title = title.Trim(),
            PlannedMinutes = minutes,
            SubjectId = subjectId,
            Notes = notes,
            IsCustom = true
        };
        await _unitOfWork.Repository<CalendarEntry>().AddAsync(entry, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return entry;
    }

    public async Task MoveAsync(Guid entryId, DateTime newDate, CancellationToken cancellationToken = default)
    {
        var repository = _unitOfWork.Repository<CalendarEntry>();
        var entry = await repository.GetByIdAsync(entryId, cancellationToken) ?? throw new KeyNotFoundException("Calendar entry was not found.");
        entry.ScheduledDate = newDate.Date;
        await repository.UpdateAsync(entry, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task SetCompletedAsync(Guid entryId, bool completed, CancellationToken cancellationToken = default)
    {
        var repository = _unitOfWork.Repository<CalendarEntry>();
        var entry = await repository.GetByIdAsync(entryId, cancellationToken) ?? throw new KeyNotFoundException("Calendar entry was not found.");
        entry.IsCompleted = completed;
        await repository.UpdateAsync(entry, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task RedistributeAsync(Guid profileId, DateTime fromDate, int dailyCapacity, CancellationToken cancellationToken = default)
    {
        if (dailyCapacity is < 15 or > 480) throw new ArgumentOutOfRangeException(nameof(dailyCapacity));
        var repository = _unitOfWork.Repository<CalendarEntry>();
        var entries = (await repository.GetAllAsync(cancellationToken))
            .Where(entry => entry.ProfileId == profileId && !entry.IsCompleted && entry.ScheduledDate.Date >= fromDate.Date && !entry.IsCustom)
            .OrderBy(entry => entry.ScheduledDate).ToArray();
        var cursor = fromDate.Date;
        var used = 0;
        foreach (var entry in entries)
        {
            if (used + entry.PlannedMinutes > dailyCapacity)
            {
                cursor = cursor.AddDays(1);
                used = 0;
                while (cursor.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                    cursor = cursor.AddDays(1);
            }
            entry.ScheduledDate = cursor;
            used += entry.PlannedMinutes;
            await repository.UpdateAsync(entry, cancellationToken);
        }
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
