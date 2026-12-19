-- Versioned SQL migration: RPG wallet, idempotent coin ledger and one-time purchases.
CREATE TABLE IF NOT EXISTS Wallets (
    Id TEXT NOT NULL CONSTRAINT PK_Wallets PRIMARY KEY,
    ProfileId TEXT NOT NULL,
    Coins INTEGER NOT NULL,
    UpdatedUtc TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_Wallets_ProfileId ON Wallets (ProfileId);
CREATE TABLE IF NOT EXISTS CoinTransactions (
    Id TEXT NOT NULL CONSTRAINT PK_CoinTransactions PRIMARY KEY,
    ProfileId TEXT NOT NULL,
    Amount INTEGER NOT NULL,
    Reason TEXT NOT NULL,
    SourceId TEXT NOT NULL,
    CreatedUtc TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_CoinTransactions_Profile_Reason_Source
    ON CoinTransactions (ProfileId, Reason, SourceId);
CREATE INDEX IF NOT EXISTS IX_CoinTransactions_Profile_Created
    ON CoinTransactions (ProfileId, CreatedUtc);
CREATE TABLE IF NOT EXISTS ShopPurchases (
    Id TEXT NOT NULL CONSTRAINT PK_ShopPurchases PRIMARY KEY,
    ProfileId TEXT NOT NULL,
    ItemId TEXT NOT NULL,
    ItemTitle TEXT NOT NULL,
    PriceCoins INTEGER NOT NULL,
    PurchasedUtc TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_ShopPurchases_Profile_Item
    ON ShopPurchases (ProfileId, ItemId);
CREATE INDEX IF NOT EXISTS IX_ShopPurchases_Profile_Purchased
    ON ShopPurchases (ProfileId, PurchasedUtc);
