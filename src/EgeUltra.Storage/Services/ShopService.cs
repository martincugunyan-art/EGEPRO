using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EgeUltra.Storage.Services;

public sealed class ShopService : IShopService
{
    public const string EquippedBadgeKey = "shop.equipped-badge";
    private readonly EgeDbContext _context;
    private readonly IClock _clock;

    public ShopService(EgeDbContext context, IClock clock)
    {
        _context = context;
        _clock = clock;
    }

    public IReadOnlyList<ShopItemDefinition> Catalog { get; } = new[]
    {
        new ShopItemDefinition("badge-bronze", "Бронзовый бейдж", "Косметический значок для профиля.", 40, "BRONZE"),
        new ShopItemDefinition("badge-silver", "Серебряный бейдж", "Косметический значок для профиля.", 80, "SILVER"),
        new ShopItemDefinition("badge-gold", "Золотой бейдж", "Косметический значок для профиля.", 120, "GOLD")
    };

    public async Task<WalletSnapshot> GetWalletAsync(Guid profileId, CancellationToken cancellationToken = default)
    {
        var wallet = await _context.Wallets.AsNoTracking().SingleOrDefaultAsync(value => value.ProfileId == profileId, cancellationToken);
        var purchases = await _context.ShopPurchases.AsNoTracking().Where(value => value.ProfileId == profileId).ToListAsync(cancellationToken);
        var equipped = await _context.AppSettings.AsNoTracking().SingleOrDefaultAsync(value => value.ProfileId == profileId && value.Key == EquippedBadgeKey, cancellationToken);
        var badge = equipped?.Value ?? string.Empty;
        return new WalletSnapshot(wallet?.Coins ?? 0, Catalog.Select(item => new ShopItemView(item,
            purchases.Any(purchase => purchase.ItemId == item.Id), badge == item.Badge)).ToArray(), badge);
    }

    public async Task<PurchaseResult> PurchaseAsync(Guid profileId, string itemId, CancellationToken cancellationToken = default)
    {
        var item = Catalog.SingleOrDefault(value => value.Id == itemId);
        if (item is null) return new PurchaseResult(false, await BalanceAsync(profileId, cancellationToken), "Товар не найден.");
        return await PurchaseCoreAsync(profileId, item, cancellationToken);
    }

    private async Task<PurchaseResult> PurchaseCoreAsync(Guid profileId, ShopItemDefinition item, CancellationToken cancellationToken)
    {
        if (!await _context.Profiles.AnyAsync(value => value.Id == profileId, cancellationToken))
            throw new KeyNotFoundException($"Profile {profileId} was not found.");
        await _context.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var connection = (SqliteConnection)_context.Database.GetDbConnection();
            await using var transaction = connection.BeginTransaction(deferred: false);
            var owned = Convert.ToInt32(await CoinService.ScalarAsync(connection, transaction,
                "SELECT COUNT(*) FROM ShopPurchases WHERE ProfileId = @profile AND ItemId = @item", cancellationToken,
                new SqliteParameter("@profile", profileId), new SqliteParameter("@item", item.Id))) > 0;
            if (owned)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new PurchaseResult(false, await BalanceAsync(profileId, cancellationToken), "Этот предмет уже куплен.");
            }

            var now = _clock.UtcNow;
            await CoinService.ExecuteAsync(connection, transaction,
                "INSERT OR IGNORE INTO Wallets (Id, ProfileId, Coins, UpdatedUtc) VALUES (@id, @profile, 0, @now)",
                cancellationToken, new SqliteParameter("@id", Guid.NewGuid()),
                new SqliteParameter("@profile", profileId), new SqliteParameter("@now", now));
            var updated = await CoinService.ExecuteAsync(connection, transaction,
                "UPDATE Wallets SET Coins = Coins - @price, UpdatedUtc = @now WHERE ProfileId = @profile AND Coins >= @price",
                cancellationToken, new SqliteParameter("@price", item.PriceCoins),
                new SqliteParameter("@now", now), new SqliteParameter("@profile", profileId));
            if (updated != 1)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new PurchaseResult(false, await BalanceAsync(profileId, cancellationToken), "Недостаточно монет.");
            }

            await CoinService.ExecuteAsync(connection, transaction,
                "INSERT INTO ShopPurchases (Id, ProfileId, ItemId, ItemTitle, PriceCoins, PurchasedUtc) VALUES (@id, @profile, @item, @title, @price, @now)",
                cancellationToken, new SqliteParameter("@id", Guid.NewGuid()), new SqliteParameter("@profile", profileId),
                new SqliteParameter("@item", item.Id), new SqliteParameter("@title", item.Title),
                new SqliteParameter("@price", item.PriceCoins), new SqliteParameter("@now", now));
            await CoinService.ExecuteAsync(connection, transaction,
                "INSERT INTO CoinTransactions (Id, ProfileId, Amount, Reason, SourceId, CreatedUtc) VALUES (@id, @profile, @amount, 'shop', @source, @now)",
                cancellationToken, new SqliteParameter("@id", Guid.NewGuid()), new SqliteParameter("@profile", profileId),
                new SqliteParameter("@amount", -item.PriceCoins), new SqliteParameter("@source", item.Id),
                new SqliteParameter("@now", now));
            await transaction.CommitAsync(cancellationToken);
            return new PurchaseResult(true, await BalanceAsync(profileId, cancellationToken), $"Куплено: {item.Title}.");
        }
        finally { await _context.Database.CloseConnectionAsync(); }
    }

    public async Task<PurchaseResult> EquipAsync(Guid profileId, string itemId, CancellationToken cancellationToken = default)
    {
        var item = Catalog.SingleOrDefault(value => value.Id == itemId);
        if (item is null) return new PurchaseResult(false, await BalanceAsync(profileId, cancellationToken), "Товар не найден.");
        var owned = await _context.ShopPurchases.AnyAsync(value => value.ProfileId == profileId && value.ItemId == item.Id, cancellationToken);
        if (!owned) return new PurchaseResult(false, await BalanceAsync(profileId, cancellationToken), "Сначала купите предмет.");
        var setting = await _context.AppSettings.SingleOrDefaultAsync(value => value.ProfileId == profileId && value.Key == EquippedBadgeKey, cancellationToken);
        if (setting is null) _context.AppSettings.Add(new AppSetting { ProfileId = profileId, Key = EquippedBadgeKey, Value = item.Badge, UpdatedUtc = _clock.UtcNow });
        else { setting.Value = item.Badge; setting.UpdatedUtc = _clock.UtcNow; }
        await _context.SaveChangesAsync(cancellationToken);
        return new PurchaseResult(true, await BalanceAsync(profileId, cancellationToken), $"Надет: {item.Title}.");
    }

    private async Task<int> BalanceAsync(Guid profileId, CancellationToken cancellationToken) =>
        (await _context.Wallets.AsNoTracking().SingleOrDefaultAsync(value => value.ProfileId == profileId, cancellationToken))?.Coins ?? 0;
}
