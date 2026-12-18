using EgeUltra.Core.Abstractions;

namespace EgeUltra.Core.Models;

public sealed class ShopPurchase : IEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProfileId { get; set; }
    public string ItemId { get; set; } = string.Empty;
    public string ItemTitle { get; set; } = string.Empty;
    public int PriceCoins { get; set; }
    public DateTime PurchasedUtc { get; set; } = DateTime.UtcNow;
}
