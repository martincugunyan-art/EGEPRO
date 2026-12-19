using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EgeUltra.Storage.Services;

public sealed partial class SqliteSchemaMigrator
{
    private readonly EgeDbContext _context;

    public SqliteSchemaMigrator(EgeDbContext context) => _context = context;

    public async Task<int> MigrateAsync(CancellationToken cancellationToken = default)
    {
        var connection = _context.Database.GetDbConnection();
        var wasClosed = connection.State != System.Data.ConnectionState.Open;
        if (wasClosed)
            await connection.OpenAsync(cancellationToken);
        try
        {
            var currentVersion = await GetUserVersionAsync(connection, cancellationToken);
            var migrations = DiscoverMigrations();
            foreach (var migration in migrations.Where(item => item.Version > currentVersion).OrderBy(item => item.Version))
            {
                await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
                await using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandText = migration.Sql;
                    await command.ExecuteNonQueryAsync(cancellationToken);
                }
                await using (var versionCommand = connection.CreateCommand())
                {
                    versionCommand.Transaction = transaction;
                    versionCommand.CommandText = $"PRAGMA user_version = {migration.Version.ToString(CultureInfo.InvariantCulture)};";
                    await versionCommand.ExecuteNonQueryAsync(cancellationToken);
                }
                await transaction.CommitAsync(cancellationToken);
                currentVersion = migration.Version;
            }
            return currentVersion;
        }
        finally
        {
            if (wasClosed)
                await connection.CloseAsync();
        }
    }

    public async Task<int> GetCurrentVersionAsync(CancellationToken cancellationToken = default)
    {
        var connection = _context.Database.GetDbConnection();
        var wasClosed = connection.State != System.Data.ConnectionState.Open;
        if (wasClosed)
            await connection.OpenAsync(cancellationToken);
        try { return await GetUserVersionAsync(connection, cancellationToken); }
        finally { if (wasClosed) await connection.CloseAsync(); }
    }

    private static async Task<int> GetUserVersionAsync(System.Data.Common.DbConnection connection, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version;";
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null ? 0 : Convert.ToInt32(result, CultureInfo.InvariantCulture);
    }

    private static IReadOnlyList<SqlMigration> DiscoverMigrations()
    {
        var assembly = Assembly.GetExecutingAssembly();
        return assembly.GetManifestResourceNames()
            .Where(name => name.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
            .Select(name =>
            {
                var match = VersionRegex().Match(name);
                if (!match.Success || !int.TryParse(match.Groups[1].Value, out var version))
                    throw new InvalidOperationException($"Migration resource has no numeric version: {name}");
                using var stream = assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException($"Cannot read {name}");
                using var reader = new StreamReader(stream);
                return new SqlMigration(version, reader.ReadToEnd());
            })
            .ToArray();
    }

    [GeneratedRegex(@"Migration_(\d{4})_", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex VersionRegex();

    private sealed record SqlMigration(int Version, string Sql);
}
