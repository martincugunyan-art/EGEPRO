using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EgeUltra.Storage.Services;

public sealed class DatabaseInitializer : IDatabaseInitializer
{
    private readonly EgeDbContext _context;
    private readonly StorageOptions _options;
    private readonly SqliteSchemaMigrator _migrator;

    public DatabaseInitializer(EgeDbContext context, StorageOptions options, SqliteSchemaMigrator migrator)
    {
        _context = context;
        _options = options;
        _migrator = migrator;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var fullPath = Path.GetFullPath(_options.DatabasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath) ?? AppContext.BaseDirectory);
        if (!string.Equals(fullPath, ":memory:", StringComparison.Ordinal))
        {
            var connectionString = new SqliteConnectionStringBuilder(_context.Database.GetConnectionString()) { DataSource = fullPath }.ToString();
            _context.Database.SetConnectionString(connectionString);
        }

        var created = await _context.Database.EnsureCreatedAsync(cancellationToken);
        if (created)
        {
            await _context.Database.OpenConnectionAsync(cancellationToken);
            try
            {
                await using var command = _context.Database.GetDbConnection().CreateCommand();
                command.CommandText = "PRAGMA user_version = 1;";
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            finally { await _context.Database.CloseConnectionAsync(cancellationToken); }
        }
        await _migrator.MigrateAsync(cancellationToken);
    }
}
