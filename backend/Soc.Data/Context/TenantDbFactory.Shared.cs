using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Soc.Data.Entities;

namespace Soc.Data.Context;

public sealed partial class TenantDbFactory
{
    private const string SharedMigration = "001_SharedTenantWorkflow";
    private const string SharedSlaHistoryMigration = "002_InvestigationSlaHistory";
    private const string SharedAuditMigration = "004_OperationalAudit";
    private static readonly Type[] CopyOrder =
    [
        typeof(ResearchCase), typeof(Alert), typeof(AlertEvent), typeof(Investigation),
        typeof(CaseEvent), typeof(Observable), typeof(TenantAudit)
    ];

    public bool UsesSharedTables => useSharedTables;

    public Task<bool> IsSharedStorageReadyAsync(SocDbContext platformDb) =>
        HasSharedMigrationAsync(platformDb, SharedMigration);

    // Every later shared migration is checked and applied on its own, so a database that already has
    // one of them still receives the others.
    private static async Task<bool> SharedMigrationsCompleteAsync(SocDbContext platformDb) =>
        await HasSharedMigrationAsync(platformDb, SharedSlaHistoryMigration) &&
        await HasSharedMigrationAsync(platformDb, SharedClassificationMigration) &&
        await HasSharedMigrationAsync(platformDb, SharedAuditMigration);

    // Runs inside the caller's transaction and shared storage lock; each step is idempotent.
    private static async Task ApplySharedMigrationsAsync(SocDbContext platformDb)
    {
        await ApplySharedSlaHistoryMigrationAsync(platformDb);
        await ApplySharedClassificationAsync(platformDb);
        await ApplySharedAuditAsync(platformDb);
    }

    private static Task ApplySharedAuditAsync(SocDbContext database) => database.Database.ExecuteSqlInterpolatedAsync(
        $"""
        IF NOT EXISTS (SELECT 1 FROM [workflow].[__SocWorkflowMigrations] WHERE [MigrationId] = {SharedAuditMigration})
        BEGIN
            IF COL_LENGTH(N'workflow.Audit', N'ActorType') IS NULL
                ALTER TABLE [workflow].[Audit] ADD [ActorType] nvarchar(max) NULL;
            IF COL_LENGTH(N'workflow.Audit', N'Result') IS NULL
                ALTER TABLE [workflow].[Audit] ADD [Result] nvarchar(max) NULL;
            IF COL_LENGTH(N'workflow.Audit', N'ObjectType') IS NULL
                ALTER TABLE [workflow].[Audit] ADD [ObjectType] nvarchar(max) NULL;
            IF COL_LENGTH(N'workflow.Audit', N'ObjectId') IS NULL
                ALTER TABLE [workflow].[Audit] ADD [ObjectId] uniqueidentifier NULL;
            INSERT INTO [workflow].[__SocWorkflowMigrations] ([MigrationId]) VALUES ({SharedAuditMigration});
        END;
        """);

    private static async Task<bool> HasSharedMigrationAsync(SocDbContext platformDb, string migration)
    {
        if (!await platformDb.Database.SqlQuery<int>(
                $"SELECT CASE WHEN OBJECT_ID(N'workflow.__SocWorkflowMigrations', N'U') IS NULL THEN 0 ELSE 1 END AS [Value]")
                .AnyAsync(value => value == 1))
        {
            return false;
        }

        return await platformDb.Database.SqlQuery<int>(
                $"SELECT 1 AS [Value] FROM workflow.__SocWorkflowMigrations WHERE MigrationId = {migration}")
                .AnyAsync();
    }

    // Run before starting writers. Sources remain available for validation; the marker and all copies commit together.
    public async Task<int> MigrateSharedStorageAsync(SocDbContext platformDb)
    {
        if (await SharedMigrationsCompleteAsync(platformDb))
        {
            return 0;
        }

        var tenants = await IsSharedStorageReadyAsync(platformDb)
            ? []
            : await platformDb.Tenants.AsNoTracking().OrderBy(tenant => tenant.Id).ToListAsync();
        foreach (var tenant in tenants)
        {
            await UpgradeSchemaAsync(tenant);
        }

        await using var transaction = await platformDb.Database.BeginTransactionAsync();
        await LockSharedStorageAsync(platformDb);
        if (await IsSharedStorageReadyAsync(platformDb))
        {
            await ApplySharedMigrationsAsync(platformDb);
            await transaction.CommitAsync();
            return 0;
        }

        await using var target = Open(tenants.FirstOrDefault() ?? NewModelTenant(), shared: true);
        await CreateSharedTablesAsync(platformDb, target);
        foreach (var tenant in tenants)
        {
            await using var source = Open(tenant, shared: false);
            await CopyTenantAsync(platformDb, source, target, tenant.Id);
        }

        await RegisterSharedStorageAsync(platformDb);
        await ApplySharedMigrationsAsync(platformDb);
        await transaction.CommitAsync();
        return tenants.Count;
    }

    private async Task ProvisionSharedAsync(Tenant tenant, SocDbContext? platformDb)
    {
        if (platformDb is not null)
        {
            if (platformDb.Database.CurrentTransaction is null)
            {
                throw new InvalidOperationException("Tenant provisioning requires an active transaction.");
            }

            await EnsureEmptySharedStorageAsync(platformDb, tenant);
            return;
        }

        var options = new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connectionString).Options;
        await using var database = new SocDbContext(options);
        await using var transaction = await database.Database.BeginTransactionAsync();
        await EnsureEmptySharedStorageAsync(database, tenant);
        await transaction.CommitAsync();
    }

    private async Task EnsureEmptySharedStorageAsync(SocDbContext database, Tenant tenant)
    {
        if (await SharedMigrationsCompleteAsync(database))
        {
            return;
        }

        await LockSharedStorageAsync(database);
        if (await IsSharedStorageReadyAsync(database))
        {
            await ApplySharedMigrationsAsync(database);
            return;
        }

        if (await database.Tenants.AnyAsync())
        {
            throw new InvalidOperationException("Run migrate-shared-tenant-storage before provisioning customers.");
        }

        await using var target = Open(tenant, shared: true);
        await CreateSharedTablesAsync(database, target);
        await RegisterSharedStorageAsync(database);
        await ApplySharedMigrationsAsync(database);
    }

    private static Task ApplySharedSlaHistoryMigrationAsync(SocDbContext database) => database.Database.ExecuteSqlInterpolatedAsync(
        $"""
        IF NOT EXISTS (SELECT 1 FROM [workflow].[__SocWorkflowMigrations] WHERE [MigrationId] = {SharedSlaHistoryMigration})
        BEGIN
            IF COL_LENGTH(N'workflow.Investigations', N'HistoricalSlaResultJson') IS NULL
                ALTER TABLE [workflow].[Investigations] ADD [HistoricalSlaResultJson] nvarchar(max) NULL;

            IF NOT EXISTS (
                SELECT 1 FROM sys.columns
                WHERE object_id = OBJECT_ID(N'workflow.Investigations', N'U') AND name = N'HistoricalSlaResultJson'
                    AND user_type_id = TYPE_ID(N'nvarchar') AND max_length = -1 AND is_nullable = 1 AND is_computed = 0
            ) THROW 51004, 'Invalid shared SLA history column.', 1;

            INSERT INTO [workflow].[__SocWorkflowMigrations] ([MigrationId]) VALUES ({SharedSlaHistoryMigration});
        END;
        """);

    private static Tenant NewModelTenant()
    {
        var tenant = new Tenant();
        tenant.SchemaName = $"tenant_{tenant.Id:N}";
        return tenant;
    }

    private static Task LockSharedStorageAsync(SocDbContext database) => database.Database.ExecuteSqlRawAsync(
        """
        DECLARE @result int;
        EXEC @result = sys.sp_getapplock @Resource = N'Soc.SharedWorkflowMigration',
            @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000;
        IF @result < 0 THROW 51000, 'Could not lock shared workflow storage.', 1;
        """);

    private static async Task CreateSharedTablesAsync(SocDbContext database, TenantDbContext modelContext)
    {
        await database.Database.ExecuteSqlRawAsync(
            """
            IF NOT EXISTS (SELECT 1 FROM sys.indexes
                           WHERE object_id = OBJECT_ID(N'platform.Scopes') AND name = N'UX_Scopes_TenantId_Id')
                CREATE UNIQUE INDEX [UX_Scopes_TenantId_Id] ON [platform].[Scopes] ([TenantId], [Id]);
            """);

        var designModel = modelContext.GetService<IDesignTimeModel>().Model;
        var operations = modelContext.GetService<IMigrationsModelDiffer>().GetDifferences(null, designModel.GetRelationalModel());
        var commands = modelContext.GetService<IMigrationsSqlGenerator>().Generate(operations, designModel);
        if (commands.Any(command => command.TransactionSuppressed))
        {
            throw new InvalidOperationException("Shared workflow setup must run in a single transaction.");
        }

        foreach (var command in commands)
        {
            await database.Database.ExecuteSqlRawAsync(command.CommandText);
        }
    }

    private static async Task CopyTenantAsync(SocDbContext database, TenantDbContext source, TenantDbContext target, Guid tenantId)
    {
        var model = target.GetService<IDesignTimeModel>().Model;
        foreach (var type in CopyOrder)
        {
            var entity = model.FindEntityType(type) ?? throw new InvalidOperationException("Unknown workflow entity.");
            var table = entity.GetTableName()!;
            var targetTable = $"[workflow].[{table}]";
            var sourceTable = $"[{source.Schema}].[{table}]";
            var store = StoreObjectIdentifier.Table(table, TenantDbContext.SharedSchema);
            var sourceEntity = source.Model.FindEntityType(type)!;
            var addedColumns = type == typeof(TenantAudit)
                ? "AND name NOT IN (N'ActorType', N'Result', N'ObjectType', N'ObjectId')" : "";
            var columns = string.Join(", ", entity.GetProperties()
                .Where(property => sourceEntity.FindProperty(property.Name) != null && !property.IsConcurrencyToken)
                .Select(property => $"[{property.GetColumnName(store)}]"));

            // Identifiers come from the validated legacy context and the EF workflow model.
            // A schema with additional columns needs an explicit migration to avoid losing their values.
            await database.Database.ExecuteSqlRawAsync($$"""
                IF OBJECT_ID(N'{{sourceTable}}', N'U') IS NULL
                    THROW 51001, 'A legacy workflow table is missing.', 1;
                IF EXISTS (
                    SELECT name, system_type_id, max_length, precision, scale, is_nullable
                    FROM sys.columns WHERE object_id = OBJECT_ID(N'{{sourceTable}}')
                    EXCEPT
                    SELECT name, system_type_id, max_length, precision, scale, is_nullable
                    FROM sys.columns WHERE object_id = OBJECT_ID(N'{{targetTable}}') AND name <> N'TenantId' {{addedColumns}}
                ) OR EXISTS (
                    SELECT name, system_type_id, max_length, precision, scale, is_nullable
                    FROM sys.columns WHERE object_id = OBJECT_ID(N'{{targetTable}}') AND name <> N'TenantId' {{addedColumns}}
                    EXCEPT
                    SELECT name, system_type_id, max_length, precision, scale, is_nullable
                    FROM sys.columns WHERE object_id = OBJECT_ID(N'{{sourceTable}}')
                ) THROW 51002, 'Legacy workflow columns differ from the shared model.', 1;

                INSERT INTO {{targetTable}} ([TenantId], {{columns}})
                    SELECT {0}, {{columns}} FROM {{sourceTable}} WITH (TABLOCKX, HOLDLOCK);
                IF (SELECT COUNT_BIG(*) FROM {{targetTable}} WHERE [TenantId] = {0}) <>
                   (SELECT COUNT_BIG(*) FROM {{sourceTable}})
                    THROW 51003, 'Shared workflow copy did not preserve the record count.', 1;
                """, tenantId);
        }
    }

    private static Task RegisterSharedStorageAsync(SocDbContext database) => database.Database.ExecuteSqlInterpolatedAsync(
        $"""
        CREATE TABLE [workflow].[__SocWorkflowMigrations] (
            [MigrationId] nvarchar(150) NOT NULL PRIMARY KEY,
            [AppliedAt] datetimeoffset NOT NULL DEFAULT SYSDATETIMEOFFSET()
        );
        INSERT INTO [workflow].[__SocWorkflowMigrations] ([MigrationId]) VALUES ({SharedMigration});
        """);
}
