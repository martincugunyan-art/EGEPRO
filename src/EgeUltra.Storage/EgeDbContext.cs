using EgeUltra.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace EgeUltra.Storage;

public sealed class EgeDbContext : DbContext
{
    public EgeDbContext(DbContextOptions<EgeDbContext> options) : base(options) { }

    public DbSet<UserProfile> Profiles => Set<UserProfile>();
    public DbSet<TopicProgress> TopicProgress => Set<TopicProgress>();
    public DbSet<TaskAttempt> TaskAttempts => Set<TaskAttempt>();
    public DbSet<ErrorEntry> ErrorEntries => Set<ErrorEntry>();
    public DbSet<StudyMission> StudyMissions => Set<StudyMission>();
    public DbSet<StudySession> StudySessions => Set<StudySession>();
    public DbSet<SkillHistory> SkillHistories => Set<SkillHistory>();
    public DbSet<BossBattle> BossBattles => Set<BossBattle>();
    public DbSet<Achievement> Achievements => Set<Achievement>();
    public DbSet<ExamAttempt> ExamAttempts => Set<ExamAttempt>();
    public DbSet<ImportedExamVariant> ImportedExamVariants => Set<ImportedExamVariant>();
    public DbSet<CalendarEntry> CalendarEntries => Set<CalendarEntry>();
    public DbSet<EssayDraft> EssayDrafts => Set<EssayDraft>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<Wallet> Wallets => Set<Wallet>();
    public DbSet<CoinTransaction> CoinTransactions => Set<CoinTransaction>();
    public DbSet<ShopPurchase> ShopPurchases => Set<ShopPurchase>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<UserProfile>(entity =>
        {
            entity.HasKey(value => value.Id);
            entity.Property(value => value.DisplayName).HasMaxLength(80).IsRequired();
            entity.Property(value => value.AiEndpoint).HasMaxLength(500);
            entity.Property(value => value.AiModel).HasMaxLength(150);
            entity.Property(value => value.PythonExecutablePath).HasMaxLength(500);
        });
        modelBuilder.Entity<TopicProgress>(entity =>
        {
            entity.HasKey(value => value.Id);
            entity.HasIndex(value => new { value.ProfileId, value.TopicId }).IsUnique();
            entity.HasIndex(value => new { value.ProfileId, value.SubjectId });
            entity.Property(value => value.TopicId).HasMaxLength(100).IsRequired();
        });
        modelBuilder.Entity<TaskAttempt>(entity =>
        {
            entity.HasKey(value => value.Id);
            entity.HasIndex(value => new { value.ProfileId, value.CreatedUtc });
            entity.HasIndex(value => new { value.ProfileId, value.TaskId });
            entity.Property(value => value.TaskId).HasMaxLength(100).IsRequired();
            entity.Property(value => value.TopicId).HasMaxLength(100).IsRequired();
        });
        modelBuilder.Entity<ErrorEntry>(entity =>
        {
            entity.HasKey(value => value.Id);
            entity.HasIndex(value => new { value.ProfileId, value.Status, value.NextReviewUtc });
            entity.HasIndex(value => new { value.ProfileId, value.TaskId });
        });
        modelBuilder.Entity<StudyMission>(entity =>
        {
            entity.HasKey(value => value.Id);
            entity.HasIndex(value => new { value.ProfileId, value.PlanDate, value.SortOrder }).IsUnique();
            entity.Property(value => value.TopicId).HasMaxLength(100);
        });
        modelBuilder.Entity<StudySession>(entity =>
        {
            entity.HasKey(value => value.Id);
            entity.HasIndex(value => new { value.ProfileId, value.StartedUtc });
        });
        modelBuilder.Entity<SkillHistory>(entity =>
        {
            entity.HasKey(value => value.Id);
            entity.HasIndex(value => new { value.ProfileId, value.ChangedUtc });
        });
        modelBuilder.Entity<BossBattle>(entity =>
        {
            entity.HasKey(value => value.Id);
            entity.HasIndex(value => new { value.ProfileId, value.BossId, value.CompletedUtc });
        });
        modelBuilder.Entity<Achievement>(entity =>
        {
            entity.HasKey(value => value.Id);
            entity.HasIndex(value => new { value.ProfileId, value.Code }).IsUnique();
            entity.Property(value => value.Code).HasMaxLength(80).IsRequired();
        });
        modelBuilder.Entity<ExamAttempt>(entity =>
        {
            entity.HasKey(value => value.Id);
            entity.HasIndex(value => new { value.ProfileId, value.SubjectId, value.CompletedUtc });
            entity.Property(value => value.VariantId).HasMaxLength(100).IsRequired();
        });
        modelBuilder.Entity<ImportedExamVariant>(entity =>
        {
            entity.HasKey(value => value.Id);
            entity.HasIndex(value => new { value.ProfileId, value.VariantKey }).IsUnique();
            entity.Property(value => value.VariantKey).HasMaxLength(100).IsRequired();
        });
        modelBuilder.Entity<CalendarEntry>(entity =>
        {
            entity.HasKey(value => value.Id);
            entity.HasIndex(value => new { value.ProfileId, value.ScheduledDate });
        });
        modelBuilder.Entity<EssayDraft>(entity =>
        {
            entity.HasKey(value => value.Id);
            entity.HasIndex(value => new { value.ProfileId, value.UpdatedUtc });
        });
        modelBuilder.Entity<AppSetting>(entity =>
        {
            entity.HasKey(value => value.Id);
            entity.HasIndex(value => new { value.ProfileId, value.Key }).IsUnique();
            entity.Property(value => value.Key).HasMaxLength(100).IsRequired();
        });
        modelBuilder.Entity<Wallet>(entity =>
        {
            entity.HasKey(value => value.Id);
            entity.HasIndex(value => value.ProfileId).IsUnique();
        });
        modelBuilder.Entity<CoinTransaction>(entity =>
        {
            entity.HasKey(value => value.Id);
            entity.HasIndex(value => new { value.ProfileId, value.Reason, value.SourceId }).IsUnique().HasDatabaseName("IX_CoinTransactions_Profile_Reason_Source");
            entity.HasIndex(value => new { value.ProfileId, value.CreatedUtc }).HasDatabaseName("IX_CoinTransactions_Profile_Created");
            entity.Property(value => value.Reason).HasMaxLength(40).IsRequired();
            entity.Property(value => value.SourceId).HasMaxLength(120).IsRequired();
        });
        modelBuilder.Entity<ShopPurchase>(entity =>
        {
            entity.HasKey(value => value.Id);
            entity.HasIndex(value => new { value.ProfileId, value.ItemId }).IsUnique().HasDatabaseName("IX_ShopPurchases_Profile_Item");
            entity.HasIndex(value => new { value.ProfileId, value.PurchasedUtc }).HasDatabaseName("IX_ShopPurchases_Profile_Purchased");
            entity.Property(value => value.ItemId).HasMaxLength(60).IsRequired();
            entity.Property(value => value.ItemTitle).HasMaxLength(120).IsRequired();
        });
    }
}
