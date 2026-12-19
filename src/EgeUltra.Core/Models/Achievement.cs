using EgeUltra.Core.Abstractions;

namespace EgeUltra.Core.Models;

public sealed class Achievement : IEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProfileId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime UnlockedUtc { get; set; } = DateTime.UtcNow;
    public int XpAwarded { get; set; }
}
