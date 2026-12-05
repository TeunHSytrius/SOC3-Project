using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Storage;

namespace Soc.Data.Context;

public static class PlatformDomainBaseline
{
    private const string MigrationId = "20261205201845_InitialPlatformAndDomain";

    public static async Task MigrateForStartupAsync(
        SocDbContext database, CancellationToken cancellationToken = default)
    {
        if (await database.GetService<IRelationalDatabaseCreator>().ExistsAsync(cancellationToken))
        {
            var history = await database.Database.GetAppliedMigrationsAsync(cancellationToken);
            if (!history.Contains(MigrationId))
            {
                var hasSocTables = await database.Database.SqlQueryRaw<int>(
                    "SELECT COUNT(*) AS [Value] FROM sys.tables WHERE SCHEMA_NAME(schema_id) IN (N'platform', N'domain')")
                    .SingleAsync(cancellationToken);
                if (hasSocTables != 0)
                {
                    throw new InvalidOperationException(
                        "De bestaande SOC-database heeft geen baseline. Maak een back-up en voer adopt-baseline uit volgens docs/INSTALLATIE.md.");
                }
            }
        }

        await database.Database.MigrateAsync(cancellationToken);
    }

    public static async Task AdoptAsync(SocDbContext database, CancellationToken cancellationToken = default)
    {
        var referenceConnection = new SqlConnectionStringBuilder(database.Database.GetConnectionString())
        {
            InitialCatalog = $"SocBaselineReference_{Guid.NewGuid():N}",
            AttachDBFilename = "",
            Pooling = false
        };

        if (!await database.GetService<IRelationalDatabaseCreator>()
                .ExistsAsync(cancellationToken))
        {
            throw new InvalidOperationException("De doeldatabase bestaat niet. Gebruik EF-migraties voor een lege installatie.");
        }

        await using var transaction = await database.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await database.Database.ExecuteSqlRawAsync(
            """
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource = N'Soc.PlatformDomainBaseline',
                @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000;
            IF @result < 0 THROW 50000, 'Kon de baselinevergrendeling niet verkrijgen.', 1;
            """, cancellationToken);

        var history = database.GetService<IHistoryRepository>();
        if (await history.ExistsAsync(cancellationToken))
        {
            if ((await history.GetAppliedMigrationsAsync(cancellationToken)).Any(row => row.MigrationId == MigrationId))
            {
                return;
            }

            throw new InvalidOperationException("Er bestaat al migratiegeschiedenis zonder de verwachte SOC-baseline.");
        }

        var migrationAssembly = database.GetService<IMigrationsAssembly>();
        var baseline = migrationAssembly.CreateMigration(
            migrationAssembly.Migrations[MigrationId], database.Database.ProviderName!);
        await NormalizeLegacyPlatformAsync(database, cancellationToken);
        await AddMissingDomainSchemaAsync(database, baseline, cancellationToken);

        await using var reference = new SocDbContext(
            new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(referenceConnection.ConnectionString).Options);
        try
        {
            await reference.GetService<IMigrator>().MigrateAsync(MigrationId, cancellationToken);
            var expected = await ReadSchemaAsync(reference, cancellationToken);
            var actual = await ReadSchemaAsync(database, cancellationToken);
            if (!StringComparer.Ordinal.Equals(expected, actual))
            {
                throw new InvalidOperationException(
                    "Het bestaande platform- of domeinschema wijkt af van de SOC-baseline. Er is geen migratiegeschiedenis geregistreerd.");
            }
        }
        finally
        {
            await reference.Database.EnsureDeletedAsync(CancellationToken.None);
        }

        var version = baseline.TargetModel.GetProductVersion()
            ?? throw new InvalidOperationException("De EF-versie van de SOC-baseline ontbreekt.");

        await database.Database.ExecuteSqlRawAsync(history.GetCreateScript(), cancellationToken);
        await database.Database.ExecuteSqlRawAsync(
            history.GetInsertScript(new HistoryRow(MigrationId, version)), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static Task NormalizeLegacyPlatformAsync(SocDbContext database, CancellationToken cancellationToken) =>
        database.Database.ExecuteSqlRawAsync(
            """
            IF OBJECT_ID(N'platform.AspNetUsers', N'U') IS NOT NULL
                AND COL_LENGTH(N'platform.AspNetUsers', N'DeletedAt') IS NULL
                ALTER TABLE [platform].[AspNetUsers] ADD [DeletedAt] datetimeoffset NULL;

            IF OBJECT_ID(N'platform.Tenants', N'U') IS NOT NULL
            BEGIN
                IF COL_LENGTH(N'platform.Tenants', N'ResponseMinutes') IS NULL
                    ALTER TABLE [platform].[Tenants] ADD [ResponseMinutes] int NOT NULL
                        CONSTRAINT [DF_Tenants_ResponseMinutes] DEFAULT (60);

                IF EXISTS (
                    SELECT 1 FROM sys.default_constraints dc
                    JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
                    WHERE dc.parent_object_id = OBJECT_ID(N'platform.Tenants', N'U')
                        AND c.name = N'ResponseMinutes' AND dc.name = N'DF_Tenants_ResponseMinutes'
                        AND REPLACE(REPLACE(REPLACE(dc.definition, N'(', N''), N')', N''), N' ', N'') = N'60'
                )
                    ALTER TABLE [platform].[Tenants] DROP CONSTRAINT [DF_Tenants_ResponseMinutes];
            END;
            """, cancellationToken);

    private static async Task AddMissingDomainSchemaAsync(
        SocDbContext database, Migration baseline, CancellationToken cancellationToken)
    {
        var domainTableCount = await database.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM sys.tables WHERE SCHEMA_NAME(schema_id) = N'domain'")
            .SingleAsync(cancellationToken);
        if (domainTableCount != 0)
        {
            return;
        }

        // Older installations can have a complete platform schema and no domain tables.
        // Generate only the domain part of the baseline. The caller rolls back on any mismatch.
        var operations = baseline.UpOperations.Where(operation => operation switch
        {
            EnsureSchemaOperation schema => schema.Name == "domain",
            CreateTableOperation table => table.Schema == "domain",
            CreateIndexOperation index => index.Schema == "domain",
            _ => false
        }).ToArray();

        var targetModel = database.GetService<IModelRuntimeInitializer>()
            .Initialize(baseline.TargetModel, designTime: true);
        var commands = database.GetService<IMigrationsSqlGenerator>().Generate(operations, targetModel);
        foreach (var command in commands)
        {
            if (command.TransactionSuppressed)
            {
                throw new InvalidOperationException("Domeintabellen moeten binnen de baselinetransactie worden aangemaakt.");
            }

            await database.Database.ExecuteSqlRawAsync(command.CommandText, cancellationToken);
        }
    }

    private static async Task<string> ReadSchemaAsync(SocDbContext database, CancellationToken cancellationToken)
    {
        // Compare names and definitions, independent of object IDs and physical column order.
        var rows = await database.Database.SqlQueryRaw<string>(
            """
            SELECT CONVERT(nvarchar(max), (
                SELECT s.name AS [schema], t.name AS [table], t.temporal_type, t.is_memory_optimized,
                    JSON_QUERY((
                        SELECT c.name, SCHEMA_NAME(ty.schema_id) AS [type_schema], ty.name AS [type],
                            c.max_length, c.precision, c.scale, c.is_nullable, c.collation_name,
                            c.is_identity, CONVERT(nvarchar(128), idc.seed_value) AS seed_value,
                            CONVERT(nvarchar(128), idc.increment_value) AS increment_value, c.is_sparse,
                            c.generated_always_type, dc.definition AS [default],
                            cc.definition AS computed, cc.is_persisted
                        FROM sys.columns c
                        JOIN sys.types ty ON ty.user_type_id = c.user_type_id
                        LEFT JOIN sys.identity_columns idc ON idc.object_id = c.object_id AND idc.column_id = c.column_id
                        LEFT JOIN sys.default_constraints dc ON dc.object_id = c.default_object_id
                        LEFT JOIN sys.computed_columns cc ON cc.object_id = c.object_id AND cc.column_id = c.column_id
                        WHERE c.object_id = t.object_id
                        ORDER BY c.name COLLATE Latin1_General_100_BIN2
                        FOR JSON PATH, INCLUDE_NULL_VALUES
                    )) AS [columns],
                    JSON_QUERY((
                        SELECT i.name, i.type, i.is_unique, i.is_primary_key, i.is_unique_constraint,
                            i.filter_definition, i.is_disabled,
                            JSON_QUERY((
                                SELECT c.name, ic.key_ordinal, ic.is_descending_key, ic.is_included_column
                                FROM sys.index_columns ic
                                JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
                                WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
                                ORDER BY ic.key_ordinal, c.name COLLATE Latin1_General_100_BIN2
                                FOR JSON PATH, INCLUDE_NULL_VALUES
                            )) AS [columns]
                        FROM sys.indexes i
                        WHERE i.object_id = t.object_id AND i.index_id > 0
                        ORDER BY i.name COLLATE Latin1_General_100_BIN2
                        FOR JSON PATH, INCLUDE_NULL_VALUES
                    )) AS indexes,
                    JSON_QUERY((
                        SELECT fk.name, OBJECT_SCHEMA_NAME(fk.referenced_object_id) AS target_schema,
                            OBJECT_NAME(fk.referenced_object_id) AS target_table, fk.delete_referential_action,
                            fk.update_referential_action, fk.is_disabled, fk.is_not_trusted,
                            JSON_QUERY((
                                SELECT pc.name AS parent_column, rc.name AS target_column
                                FROM sys.foreign_key_columns fkc
                                JOIN sys.columns pc ON pc.object_id = fkc.parent_object_id AND pc.column_id = fkc.parent_column_id
                                JOIN sys.columns rc ON rc.object_id = fkc.referenced_object_id AND rc.column_id = fkc.referenced_column_id
                                WHERE fkc.constraint_object_id = fk.object_id
                                ORDER BY fkc.constraint_column_id
                                FOR JSON PATH, INCLUDE_NULL_VALUES
                            )) AS [columns]
                        FROM sys.foreign_keys fk
                        WHERE fk.parent_object_id = t.object_id
                        ORDER BY fk.name COLLATE Latin1_General_100_BIN2
                        FOR JSON PATH, INCLUDE_NULL_VALUES
                    )) AS foreign_keys,
                    JSON_QUERY((
                        SELECT ck.name, ck.definition, ck.is_disabled, ck.is_not_trusted
                        FROM sys.check_constraints ck
                        WHERE ck.parent_object_id = t.object_id
                        ORDER BY ck.name COLLATE Latin1_General_100_BIN2
                        FOR JSON PATH, INCLUDE_NULL_VALUES
                    )) AS checks,
                    JSON_QUERY((
                        SELECT tr.name, tr.is_disabled, tr.is_instead_of_trigger
                        FROM sys.triggers tr
                        WHERE tr.parent_id = t.object_id
                        ORDER BY tr.name COLLATE Latin1_General_100_BIN2
                        FOR JSON PATH, INCLUDE_NULL_VALUES
                    )) AS triggers
                FROM sys.tables t
                JOIN sys.schemas s ON s.schema_id = t.schema_id
                WHERE s.name IN (N'platform', N'domain')
                ORDER BY s.name COLLATE Latin1_General_100_BIN2, t.name COLLATE Latin1_General_100_BIN2
                FOR JSON PATH, INCLUDE_NULL_VALUES
            )) AS [Value]
            """).ToListAsync(cancellationToken);
        return rows.Single();
    }
}
