using EgeUltra.Core.Abstractions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EgeUltra.Storage.Services;

public sealed class CoinService : ICoinService
{
    private readonly EgeDbContext _context;
    private readonly IClock _clock;

    public CoinService(EgeDbContext context, IClock clock)
    {
        _context = context;
        _clock = clock;
    }

    public async Task<int> AwardAsync(Guid profileId, string reason, string sourceId, int amount, int dailyCap, CancellationToken cancellationToken = default)
    {
        if (amount <= 0 || dailyCap <= 0 || string.IsNullOrWhiteSpace(reason) || string.IsNullOrWhiteSpace(sourceId))
            return 0;
        if (!await _context.Profiles.AnyAsync(value => value.Id == profileId, cancellationToken))
            throw new KeyNotFoundException($"Profile {profileId} was not found.");
        var now = _clock.UtcNow;
        var dayStart = now.Date;
        var dayEnd = dayStart.AddDays(1);
        await _context.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var connection = (SqliteConnection)_context.Database.GetDbConnection();
            await using var transaction = connection.BeginTransaction(deferred: false);
            const string insert = """
                INSERT INTO CoinTransactions (Id, ProfileId, Amount, Reason, SourceId, CreatedUtc)
                SELECT @id, @profile, Awarded, @reason, @source, @now
                FROM (
                    SELECT MAX(0, MIN(@amount, @cap - COALESCE((
                        SELECT SUM(Amount) FROM CoinTransactions
                        WHERE ProfileId = @profile AND Reason IN ('task', 'boss')
                          AND CreatedUtc >= @dayStart AND CreatedUtc < @dayEnd), 0))) AS Awarded
                ) AS Award
                WHERE Awarded > 0
                  AND NOT EXISTS (SELECT 1 FROM CoinTransactions
                      WHERE ProfileId = @profile AND Reason = @reason AND SourceId = @source);
                """;
            var inserted = await ExecuteAsync(connection, transaction, insert, cancellationToken,
                new SqliteParameter("@id", Guid.NewGuid()), new SqliteParameter("@profile", profileId),
                new SqliteParameter("@reason", reason), new SqliteParameter("@source", sourceId),
                new SqliteParameter("@now", now), new SqliteParameter("@amount", amount),
                new SqliteParameter("@cap", dailyCap), new SqliteParameter("@dayStart", dayStart),
                new SqliteParameter("@dayEnd", dayEnd));
            if (inserted == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return 0;
            }

            var awarded = Convert.ToInt32(await ScalarAsync(connection, transaction,
                "SELECT Amount FROM CoinTransactions WHERE ProfileId = @profile AND Reason = @reason AND SourceId = @source",
                cancellationToken, new SqliteParameter("@profile", profileId),
                new SqliteParameter("@reason", reason), new SqliteParameter("@source", sourceId)));
            await ExecuteAsync(connection, transaction, """
                INSERT INTO Wallets (Id, ProfileId, Coins, UpdatedUtc) VALUES (@id, @profile, @awarded, @now)
                ON CONFLICT(ProfileId) DO UPDATE SET Coins = Coins + @awarded, UpdatedUtc = @now;
                """, cancellationToken, new SqliteParameter("@id", Guid.NewGuid()),
                new SqliteParameter("@profile", profileId), new SqliteParameter("@awarded", awarded),
                new SqliteParameter("@now", now));
            await transaction.CommitAsync(cancellationToken);
            return awarded;
        }
        finally { await _context.Database.CloseConnectionAsync(); }
    }

    internal static async Task<int> ExecuteAsync(SqliteConnection connection, SqliteTransaction transaction, string sql,
        CancellationToken cancellationToken, params SqliteParameter[] parameters)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var parameter in parameters) command.Parameters.Add(parameter);
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    internal static async Task<object?> ScalarAsync(SqliteConnection connection, SqliteTransaction? transaction, string sql,
        CancellationToken cancellationToken, params SqliteParameter[] parameters)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var parameter in parameters) command.Parameters.Add(parameter);
        return await command.ExecuteScalarAsync(cancellationToken);
    }
}
