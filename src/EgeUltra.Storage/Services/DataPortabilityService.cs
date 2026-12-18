using System.Text.Json;
using System.Text.Json.Serialization;
using EgeUltra.Core.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EgeUltra.Storage.Services;

public sealed class DataPortabilityService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly EgeDbContext _context;
    private readonly StorageOptions _options;

    public DataPortabilityService(EgeDbContext context, StorageOptions options)
    {
        _context = context;
        _options = options;
    }

    public async Task<string> BackupAsync(string? destinationPath = null, CancellationToken cancellationToken = default)
    {
        var directory = Path.GetDirectoryName(_options.DatabasePath) ?? AppContext.BaseDirectory;
        Directory.CreateDirectory(directory);
        Directory.CreateDirectory(_options.BackupDirectory);
        var destination = destinationPath ?? Path.Combine(_options.BackupDirectory, $"EGE80Plus-{DateTime.UtcNow:yyyyMMdd-HHmmss}.db");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination)) ?? _options.BackupDirectory);

        await _context.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var command = _context.Database.GetDbConnection().CreateCommand();
            command.CommandText = "PRAGMA wal_checkpoint(FULL);";
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        finally { await _context.Database.CloseConnectionAsync(cancellationToken); }

        File.Copy(_options.DatabasePath, destination, overwrite: true);
        return destination;
    }

    public async Task RestoreAsync(string sourcePath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("Backup file was not found.", sourcePath);
        if (!IsSqliteFile(sourcePath))
            throw new InvalidDataException("The selected file is not a SQLite database.");
        await _context.Database.CloseConnectionAsync(cancellationToken);
        var temporary = _options.DatabasePath + ".restore-" + Guid.NewGuid().ToString("N");
        File.Copy(sourcePath, temporary, overwrite: true);
        File.Move(temporary, _options.DatabasePath, overwrite: true);
    }

    public async Task<string> ExportJsonAsync(string destinationPath, CancellationToken cancellationToken = default)
    {
        var package = new BackupPackage
        {
            ExportedUtc = DateTime.UtcNow,
            SchemaVersion = 2,
            Profiles = await _context.Profiles.ToListAsync(cancellationToken),
            Progress = await _context.TopicProgress.ToListAsync(cancellationToken),
            Attempts = await _context.TaskAttempts.ToListAsync(cancellationToken),
            Errors = await _context.ErrorEntries.ToListAsync(cancellationToken),
            Missions = await _context.StudyMissions.ToListAsync(cancellationToken),
            Sessions = await _context.StudySessions.ToListAsync(cancellationToken),
            SkillHistory = await _context.SkillHistories.ToListAsync(cancellationToken),
            BossBattles = await _context.BossBattles.ToListAsync(cancellationToken),
            Achievements = await _context.Achievements.ToListAsync(cancellationToken),
            ExamAttempts = await _context.ExamAttempts.ToListAsync(cancellationToken),
            CalendarEntries = await _context.CalendarEntries.ToListAsync(cancellationToken),
            EssayDrafts = await _context.EssayDrafts.ToListAsync(cancellationToken)
        };
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destinationPath)) ?? AppContext.BaseDirectory);
        await File.WriteAllTextAsync(destinationPath, JsonSerializer.Serialize(package, JsonOptions), cancellationToken);
        return destinationPath;
    }

    public async Task<ImportReport> ImportJsonAsync(string sourcePath, CancellationToken cancellationToken = default)
    {
        var json = await File.ReadAllTextAsync(sourcePath, cancellationToken);
        var package = JsonSerializer.Deserialize<BackupPackage>(json, JsonOptions)
            ?? throw new InvalidDataException("The export file is empty or invalid.");
        if (package.SchemaVersion > 2)
            throw new InvalidDataException("This export was created by a newer version of EGE 80+ ULTRA.");

        var report = new ImportReport();
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        report.Profiles = await MergeAsync(_context.Profiles, package.Profiles, cancellationToken);
        report.Progress = await MergeAsync(_context.TopicProgress, package.Progress, cancellationToken);
        report.Attempts = await MergeAsync(_context.TaskAttempts, package.Attempts, cancellationToken);
        report.Errors = await MergeAsync(_context.ErrorEntries, package.Errors, cancellationToken);
        report.Missions = await MergeAsync(_context.StudyMissions, package.Missions, cancellationToken);
        report.Sessions = await MergeAsync(_context.StudySessions, package.Sessions, cancellationToken);
        report.SkillHistory = await MergeAsync(_context.SkillHistories, package.SkillHistory, cancellationToken);
        report.BossBattles = await MergeAsync(_context.BossBattles, package.BossBattles, cancellationToken);
        report.Achievements = await MergeAsync(_context.Achievements, package.Achievements, cancellationToken);
        report.ExamAttempts = await MergeAsync(_context.ExamAttempts, package.ExamAttempts, cancellationToken);
        report.CalendarEntries = await MergeAsync(_context.CalendarEntries, package.CalendarEntries, cancellationToken);
        report.EssayDrafts = await MergeAsync(_context.EssayDrafts, package.EssayDrafts, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return report;
    }

    private static async Task<int> MergeAsync<T>(DbSet<T> set, IEnumerable<T> items, CancellationToken cancellationToken) where T : class, EgeUltra.Core.Abstractions.IEntity
    {
        var added = 0;
        foreach (var item in items)
        {
            var exists = await set.FindAsync(new object[] { item.Id }, cancellationToken);
            if (exists is null)
            {
                await set.AddAsync(item, cancellationToken);
                added++;
            }
        }
        return added;
    }

    private static bool IsSqliteFile(string path)
    {
        using var stream = File.OpenRead(path);
        Span<byte> header = stackalloc byte[16];
        return stream.Read(header) == header.Length && header.SequenceEqual("SQLite format 3\0"u8);
    }

    public sealed class BackupPackage
    {
        public DateTime ExportedUtc { get; set; }
        public int SchemaVersion { get; set; }
        public List<UserProfile> Profiles { get; set; } = new();
        public List<TopicProgress> Progress { get; set; } = new();
        public List<TaskAttempt> Attempts { get; set; } = new();
        public List<ErrorEntry> Errors { get; set; } = new();
        public List<StudyMission> Missions { get; set; } = new();
        public List<StudySession> Sessions { get; set; } = new();
        public List<SkillHistory> SkillHistory { get; set; } = new();
        public List<BossBattle> BossBattles { get; set; } = new();
        public List<Achievement> Achievements { get; set; } = new();
        public List<ExamAttempt> ExamAttempts { get; set; } = new();
        public List<CalendarEntry> CalendarEntries { get; set; } = new();
        public List<EssayDraft> EssayDrafts { get; set; } = new();
    }

    public sealed record ImportReport
    {
        public int Profiles { get; set; }
        public int Progress { get; set; }
        public int Attempts { get; set; }
        public int Errors { get; set; }
        public int Missions { get; set; }
        public int Sessions { get; set; }
        public int SkillHistory { get; set; }
        public int BossBattles { get; set; }
        public int Achievements { get; set; }
        public int ExamAttempts { get; set; }
        public int CalendarEntries { get; set; }
        public int EssayDrafts { get; set; }
        public int Total => Profiles + Progress + Attempts + Errors + Missions + Sessions + SkillHistory + BossBattles + Achievements + ExamAttempts + CalendarEntries + EssayDrafts;
    }
}
