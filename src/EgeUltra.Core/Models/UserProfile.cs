using EgeUltra.Core.Abstractions;

namespace EgeUltra.Core.Models;

public sealed class UserProfile : IEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string DisplayName { get; set; } = "Ученик";
    public int TargetScore { get; set; } = 80;
    public DateTime ExamDate { get; set; } = DateTime.UtcNow.Date.AddDays(180);
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public int Xp { get; set; }
    public int Level { get; set; } = 1;
    public int StreakDays { get; set; }
    public DateTime? LastStudyDate { get; set; }
    public int DailyMinutes { get; set; } = 60;
    public ThemeKind Theme { get; set; } = ThemeKind.Light;
    public double FontScale { get; set; } = 1.0;
    public bool AnimationsEnabled { get; set; } = true;
    public bool HighContrast { get; set; }
    public bool ReduceMotion { get; set; }
    public string PythonExecutablePath { get; set; } = string.Empty;
    public string AiEndpoint { get; set; } = string.Empty;
    public string AiModel { get; set; } = string.Empty;
    public bool AiEnabled { get; set; }
    public int MaterialYear { get; set; } = DateTime.UtcNow.Year;
}
