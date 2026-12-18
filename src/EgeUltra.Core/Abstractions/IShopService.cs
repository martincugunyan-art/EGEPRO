namespace EgeUltra.Core.Abstractions;

public sealed record ShopItemDefinition(string Id, string Title, string Description, int PriceCoins, string Badge);
public sealed record ShopItemView(ShopItemDefinition Item, bool Owned, bool Equipped)
{
    public string ActionText => Equipped ? "Надет" : Owned ? "Надеть" : $"Купить за {Item.PriceCoins}";
    public string OwnershipText => Equipped ? "Экипирован" : Owned ? "В инвентаре" : "Не куплен";
    public bool CanSelect => !Equipped;
}
public sealed record PurchaseResult(bool Success, int Balance, string Message);
public sealed record WalletSnapshot(int Balance, IReadOnlyList<ShopItemView> Items, string EquippedBadge);

public interface IShopService
{
    IReadOnlyList<ShopItemDefinition> Catalog { get; }
    Task<WalletSnapshot> GetWalletAsync(Guid profileId, CancellationToken cancellationToken = default);
    Task<PurchaseResult> PurchaseAsync(Guid profileId, string itemId, CancellationToken cancellationToken = default);
    Task<PurchaseResult> EquipAsync(Guid profileId, string itemId, CancellationToken cancellationToken = default);
}
