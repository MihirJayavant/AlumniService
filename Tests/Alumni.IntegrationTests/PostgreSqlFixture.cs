using Infrastructure;
using Testcontainers.PostgreSql;

namespace Alumni.IntegrationTests;

[CollectionDefinition("PostgreSQL", DisableParallelization = true)]
public sealed class PostgreSqlTestGroup : ICollectionFixture<PostgreSqlFixture>;

public sealed class PostgreSqlFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer database = new PostgreSqlBuilder("postgres:17.6-alpine")
        .WithDatabase("alumni_integration_tests")
        .Build();

    public ApplicationContext CreateContext() => new(new DbContextOptionsBuilder<ApplicationContext>()
        .UseNpgsql(database.GetConnectionString())
        .Options);

    public async ValueTask InitializeAsync()
    {
        await database.StartAsync();
        await using var context = CreateContext();
        // The checked-in migrations predate the current model. This suite validates
        // current-model persistence; migration upgrade coverage remains separate.
        await context.Database.EnsureCreatedAsync();
    }

    public async Task ResetAsync()
    {
        await using var connection = new NpgsqlConnection(database.GetConnectionString());
        await connection.OpenAsync();
        // Truncate related tables together so PostgreSQL can enforce foreign keys without CASCADE.
        await using var command = new NpgsqlCommand("""
            DO $reset$
            DECLARE
                tables text;
            BEGIN
                SELECT string_agg(format('%I.%I', schemaname, tablename), ', ')
                INTO tables
                FROM pg_catalog.pg_tables
                WHERE schemaname IN ('Staff', 'Network', 'Auth', 'public')
                  AND NOT (schemaname = 'public' AND tablename = '__EFMigrationsHistory');

                IF tables IS NULL THEN
                    RAISE EXCEPTION 'No application tables found in the integration test database.';
                END IF;

                EXECUTE 'TRUNCATE TABLE ' || tables || ' CONTINUE IDENTITY RESTRICT';
            END;
            $reset$;
            """, connection);
        await command.ExecuteNonQueryAsync();
    }

    public ValueTask DisposeAsync() => database.DisposeAsync();
}
