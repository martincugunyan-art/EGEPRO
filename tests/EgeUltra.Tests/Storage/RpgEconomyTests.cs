using EgeUltra.Adaptive.Services;
using EgeUltra.Core.Models;
using EgeUltra.Core.Services;
using EgeUltra.Progression.Rewards;
using EgeUltra.Storage;
using EgeUltra.Storage.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EgeUltra.Tests.Storage;

public sealed class RpgEconomyTests
{
    [Fact]
    public async Task MigrationUpgradesVersionTwoWithoutLosingLearningData()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        await fixture.UnitOfWork.Repository<TaskAttempt>().AddAsync(new TaskAttempt
        {
            ProfileId = fixture.Profile.Id, TaskId = "math-arithmetic-1", TopicId = "math-arithmetic",
            SubjectId = SubjectId.Mathematics, IsCorrect = true
        });
        await fixture.UnitOfWork.SaveChangesAsync();
        await fixture.Context.Database.ExecuteSqlRawAsync("""
            DROP TABLE CoinTransactions;
            DROP TABLE ShopPurchases;
            DROP TABLE Wallets;
            PRAGMA user_version = 2;
            """);
        var migrator = new SqliteSchemaMigrator(fixture.Context);
        Assert.Equal(2, await migrator.GetCurrentVersionAsync());

        Assert.Equal(3, await migrator.MigrateAsync());

        Assert.Equal(1, await fixture.Context.TaskAttempts.CountAsync());
        Assert.Equal(0, await fixture.Context.Wallets.CountAsync());
        Assert.Equal(0, await fixture.Context.ShopPurchases.CountAsync());
    }

    [Fact]
    public async Task CorrectAnswerAwardsCoinsOnlyOnceAndPersistsAcrossContexts()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        var orchestrator = fixture.CreateOrchestrator();

        var first = await orchestrator.SubmitAnswerAsync(fixture.Profile.Id, "math-arithmetic-1", "18", 20, 0);
        var second = await orchestrator.SubmitAnswerAsync(fixture.Profile.Id, "math-arithmetic-1", "18", 20, 0);

        Assert.True(first.AwardedCoins > 0);
        Assert.Equal(0, second.AwardedCoins);
        Assert.Equal(first.AwardedCoins, await fixture.Context.Wallets.Where(value => value.ProfileId == fixture.Profile.Id).Select(value => value.Coins).SingleAsync());
        Assert.Equal(1, await fixture.Context.CoinTransactions.CountAsync(value => value.ProfileId == fixture.Profile.Id && value.Reason == "task"));
        await using var verification = CreateContext(fixture.Options.DatabasePath);
        Assert.Equal(first.AwardedCoins, await verification.Wallets.Where(value => value.ProfileId == fixture.Profile.Id).Select(value => value.Coins).SingleAsync());
    }

    [Fact]
    public async Task CoinLedgerEnforcesDailyCapAndIdempotentSource()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        var coins = new CoinService(fixture.Context, fixture.Clock);

        Assert.Equal(30, await coins.AwardAsync(fixture.Profile.Id, "task", "one", 30, 40));
        Assert.Equal(0, await coins.AwardAsync(fixture.Profile.Id, "task", "one", 30, 40));
        Assert.Equal(10, await coins.AwardAsync(fixture.Profile.Id, "boss", "two", 30, 40));
        Assert.Equal(0, await coins.AwardAsync(fixture.Profile.Id, "task", "three", 1, 40));
        Assert.Equal(40, await fixture.Context.Wallets.Where(value => value.ProfileId == fixture.Profile.Id).Select(value => value.Coins).SingleAsync());

        fixture.Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(2, await coins.AwardAsync(fixture.Profile.Id, "task", "four", 2, 40));
        Assert.Equal(42, await fixture.Context.Wallets.Where(value => value.ProfileId == fixture.Profile.Id).Select(value => value.Coins).SingleAsync());
    }

    [Fact]
    public async Task ShopRejectsInsufficientFundsDuplicatesAndUnownedEquip()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        var coins = new CoinService(fixture.Context, fixture.Clock);
        var shop = new ShopService(fixture.Context, fixture.Clock);
        Assert.Equal(100, await coins.AwardAsync(fixture.Profile.Id, "task", "seed", 100, 100));

        var insufficient = await shop.PurchaseAsync(fixture.Profile.Id, "badge-gold");
        Assert.False(insufficient.Success);
        Assert.Equal(100, insufficient.Balance);
        var purchased = await shop.PurchaseAsync(fixture.Profile.Id, "badge-silver");
        Assert.True(purchased.Success);
        Assert.Equal(20, purchased.Balance);
        var duplicate = await shop.PurchaseAsync(fixture.Profile.Id, "badge-silver");
        Assert.False(duplicate.Success);
        Assert.Equal(20, duplicate.Balance);
        Assert.Equal(1, await fixture.Context.ShopPurchases.CountAsync());
        Assert.Equal(1, await fixture.Context.CoinTransactions.CountAsync(value => value.Reason == "shop"));

        Assert.False((await shop.EquipAsync(fixture.Profile.Id, "badge-bronze")).Success);
        Assert.True((await shop.EquipAsync(fixture.Profile.Id, "badge-silver")).Success);
        var wallet = await shop.GetWalletAsync(fixture.Profile.Id);
        Assert.Equal("SILVER", wallet.EquippedBadge);
        Assert.True(wallet.Items.Single(value => value.Item.Id == "badge-silver").Owned);
        Assert.True(wallet.Items.Single(value => value.Item.Id == "badge-silver").Equipped);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => shop.PurchaseAsync(Guid.NewGuid(), "badge-bronze"));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => coins.AwardAsync(Guid.NewGuid(), "task", "orphan", 1, 40));
        Assert.Equal(1, await fixture.Context.Wallets.CountAsync());
    }

    [Fact]
    public async Task ConcurrentPurchasesCannotSpendTheSameBalanceTwice()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        await new CoinService(fixture.Context, fixture.Clock).AwardAsync(fixture.Profile.Id, "task", "seed", 100, 100);
        await using var firstContext = CreateContext(fixture.Options.DatabasePath);
        await using var secondContext = CreateContext(fixture.Options.DatabasePath);
        var firstShop = new ShopService(firstContext, fixture.Clock);
        var secondShop = new ShopService(secondContext, fixture.Clock);

        var results = await Task.WhenAll(
            firstShop.PurchaseAsync(fixture.Profile.Id, "badge-silver"),
            secondShop.PurchaseAsync(fixture.Profile.Id, "badge-bronze"));

        Assert.Equal(1, results.Count(result => result.Success));
        var successful = results.Single(result => result.Success);
        var expectedPrice = successful.Message.Contains("Серебряный", StringComparison.Ordinal) ? 80 : 40;
        Assert.Equal(100 - expectedPrice, await fixture.Context.Wallets.Where(value => value.ProfileId == fixture.Profile.Id).Select(value => value.Coins).SingleAsync());
        Assert.Equal(1, await fixture.Context.ShopPurchases.CountAsync());
        Assert.Equal(100 - expectedPrice, await fixture.Context.CoinTransactions.Where(value => value.ProfileId == fixture.Profile.Id).SumAsync(value => value.Amount));
    }

    [Fact]
    public async Task AchievementXpIsPersistentAndCannotBeUnlockedTwice()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        var orchestrator = fixture.CreateOrchestrator();

        var first = await orchestrator.SubmitAnswerAsync(fixture.Profile.Id, "math-arithmetic-1", "18", 20, 0);

        Assert.Contains("Первые шаги", first.UnlockedAchievements);
        var achievement = Assert.Single(await fixture.UnitOfWork.Repository<Achievement>().GetAllAsync());
        Assert.Equal("first-steps", achievement.Code);
        Assert.Equal(20, achievement.XpAwarded);
        var profile = await fixture.UnitOfWork.Repository<UserProfile>().GetByIdAsync(fixture.Profile.Id);
        Assert.Equal(first.TotalXp, profile!.Xp);
        Assert.Equal(first.AwardedXp + achievement.XpAwarded, profile.Xp);

        var progression = new ProgressionService(fixture.UnitOfWork, new CoinService(fixture.Context, fixture.Clock), fixture.Clock);
        Assert.Empty(await progression.CheckAchievementsAsync(fixture.Profile.Id));
        Assert.Equal(profile.Xp, (await fixture.UnitOfWork.Repository<UserProfile>().GetByIdAsync(fixture.Profile.Id))!.Xp);

        await using var verification = CreateContext(fixture.Options.DatabasePath);
        Assert.Equal(profile.Xp, await verification.Profiles.Where(value => value.Id == fixture.Profile.Id).Select(value => value.Xp).SingleAsync());
        Assert.Equal(20, await verification.Achievements.Where(value => value.ProfileId == fixture.Profile.Id).Select(value => value.XpAwarded).SingleAsync());
        Assert.Equal(1, await verification.Achievements.CountAsync(value => value.ProfileId == fixture.Profile.Id));
    }

    [Fact]
    public async Task BossRewardsAndEquippedPurchaseSurviveANewConnection()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        await new CoinService(fixture.Context, fixture.Clock).AwardAsync(fixture.Profile.Id, "seed", "shop-test-seed", 100, 100);
        var progression = new ProgressionService(fixture.UnitOfWork, new CoinService(fixture.Context, fixture.Clock), fixture.Clock);
        var engine = new BossEngine(fixture.Catalog, new AnswerGrader(), fixture.UnitOfWork, fixture.CreateOrchestrator(), progression, fixture.Clock);
        var session = engine.Start(fixture.Profile.Id, "math-boss-foundation");
        BossSubmissionResult? result = null;
        while (session.CurrentTask is { } task)
            result = await engine.SubmitAsync(session, task.CorrectAnswer, 20);

        Assert.NotNull(result);
        Assert.True(result!.Passed);
        var battle = Assert.Single(await fixture.UnitOfWork.Repository<BossBattle>().GetAllAsync());
        Assert.True(battle.XpAwarded > 0);
        var coins = await fixture.Context.Wallets.Where(value => value.ProfileId == fixture.Profile.Id).Select(value => value.Coins).SingleAsync();
        Assert.True(coins > 0);
        Assert.True(await fixture.Context.CoinTransactions.AnyAsync(value => value.ProfileId == fixture.Profile.Id && value.Reason == "boss" && value.Amount > 0));
        var shop = new ShopService(fixture.Context, fixture.Clock);
        Assert.True((await shop.PurchaseAsync(fixture.Profile.Id, "badge-bronze")).Success);
        Assert.True((await shop.EquipAsync(fixture.Profile.Id, "badge-bronze")).Success);
        var expectedBalance = coins - 40;

        await using var verification = CreateContext(fixture.Options.DatabasePath);
        Assert.Equal(battle.XpAwarded, await verification.BossBattles.Where(value => value.Id == battle.Id).Select(value => value.XpAwarded).SingleAsync());
        Assert.Equal(expectedBalance, await verification.Wallets.Where(value => value.ProfileId == fixture.Profile.Id).Select(value => value.Coins).SingleAsync());
        Assert.Equal(expectedBalance, await verification.CoinTransactions.Where(value => value.ProfileId == fixture.Profile.Id).SumAsync(value => value.Amount));
        Assert.Equal("BRONZE", await verification.AppSettings.Where(value => value.ProfileId == fixture.Profile.Id && value.Key == ShopService.EquippedBadgeKey).Select(value => value.Value).SingleAsync());
        Assert.Equal(1, await verification.ShopPurchases.CountAsync(value => value.ProfileId == fixture.Profile.Id));
    }

    private static EgeDbContext CreateContext(string databasePath) =>
        new(new DbContextOptionsBuilder<EgeDbContext>().UseSqlite($"Data Source={databasePath};Default Timeout=30").Options);
}
