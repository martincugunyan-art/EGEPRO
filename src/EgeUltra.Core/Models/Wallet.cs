using EgeUltra.Core.Abstractions;

namespace EgeUltra.Core.Models;

public sealed class Wallet : IEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProfileId { get; set; }
    public int Coins { get; set; }
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
}
