using EgeUltra.Core.Abstractions;

namespace EgeUltra.Core.Models;

public sealed class CoinTransaction : IEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProfileId { get; set; }
    public int Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string SourceId { get; set; } = string.Empty;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}
