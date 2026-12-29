using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Soc.Data.Entities;

namespace Soc.Data.Context;

public sealed partial class TenantDbFactory(string connectionString, bool useSharedTables = false)
{
    public TenantDbContext Open(Tenant tenant) => Open(tenant, useSharedTables);

    private TenantDbContext Open(Tenant tenant, bool shared)
    {
        var options = new DbContextOptionsBuilder<TenantDbContext>()
            .UseSqlServer(connectionString)
            .ReplaceService<IModelCacheKeyFactory, SchemaModelCacheKeyFactory>()
            .Options;

        return new TenantDbContext(options, tenant.SchemaName, shared ? tenant.Id : null);
    }

    private static async Task ApplyLegacySchemaUpgradesAsync(TenantDbContext db)
    {
        var schema = db.Schema;
        var alerts = $"[{schema}].[Alerts]";
        var cases = $"[{schema}].[Cases]";
        var observables = $"[{schema}].[Observables]";
        var events = $"[{schema}].[CaseEvents]";

        var sql = $"""
            IF COL_LENGTH('{alerts}', 'SourceIntegrationId') IS NULL ALTER TABLE {alerts} ADD SourceIntegrationId uniqueidentifier NULL;
            IF COL_LENGTH('{alerts}', 'ExternalEventId') IS NULL ALTER TABLE {alerts} ADD ExternalEventId nvarchar(200) NULL;
            IF COL_LENGTH('{alerts}', 'PayloadHash') IS NULL ALTER TABLE {alerts} ADD PayloadHash nvarchar(64) NULL;
            IF COL_LENGTH('{alerts}', 'OccurredAt') IS NULL ALTER TABLE {alerts} ADD OccurredAt datetimeoffset NULL;
            IF COL_LENGTH('{alerts}', 'NormalizedPayload') IS NULL ALTER TABLE {alerts} ADD NormalizedPayload nvarchar(max) NULL;
            IF COL_LENGTH('{alerts}', 'RowVersion') IS NULL ALTER TABLE {alerts} ADD RowVersion rowversion NOT NULL;
            IF COL_LENGTH('{cases}', 'RowVersion') IS NULL ALTER TABLE {cases} ADD RowVersion rowversion NOT NULL;
            IF COL_LENGTH('{cases}', 'Summary') IS NULL ALTER TABLE {cases} ADD Summary nvarchar(max) NULL;
            IF COL_LENGTH('{observables}', 'Assessment') IS NULL ALTER TABLE {observables} ADD Assessment nvarchar(max) NULL;
            IF COL_LENGTH('{events}', 'ScopeId') IS NULL
            BEGIN
                ALTER TABLE {events} ADD ScopeId uniqueidentifier NULL;
                EXEC(N'UPDATE e SET ScopeId=c.ScopeId FROM {events} e JOIN {cases} c ON e.CaseId=c.Id');
                EXEC(N'ALTER TABLE {events} ALTER COLUMN ScopeId uniqueidentifier NOT NULL');
            END;
            IF COL_LENGTH('{observables}', 'ScopeId') IS NULL
            BEGIN
                ALTER TABLE {observables} ADD ScopeId uniqueidentifier NULL;
                EXEC(N'UPDATE o SET ScopeId=c.ScopeId FROM {observables} o JOIN {cases} c ON o.CaseId=c.Id');
                EXEC(N'ALTER TABLE {observables} ALTER COLUMN ScopeId uniqueidentifier NOT NULL');
            END;
            IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID('{alerts}') AND name='CK_Alert_Deadline')
                ALTER TABLE {alerts} WITH CHECK ADD CONSTRAINT [CK_Alert_Deadline] CHECK ([Deadline] >= [CreatedAt]);
            IF NOT EXISTS (SELECT 1 FROM sys.key_constraints WHERE parent_object_id=OBJECT_ID('{cases}') AND name='AK_Cases_ScopeId_Id')
                ALTER TABLE {cases} ADD CONSTRAINT [AK_Cases_ScopeId_Id] UNIQUE ([ScopeId],[Id]);
            IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE parent_object_id=OBJECT_ID('{alerts}') AND name='FK_Alerts_Cases_ScopeId_CaseId')
                ALTER TABLE {alerts} WITH CHECK ADD CONSTRAINT [FK_Alerts_Cases_ScopeId_CaseId] FOREIGN KEY ([ScopeId],[CaseId]) REFERENCES {cases} ([ScopeId],[Id]);
            IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE parent_object_id=OBJECT_ID('{events}') AND name='FK_CaseEvents_Cases_ScopeId_CaseId')
                EXEC(N'ALTER TABLE {events} WITH CHECK ADD CONSTRAINT [FK_CaseEvents_Cases_ScopeId_CaseId] FOREIGN KEY ([ScopeId],[CaseId]) REFERENCES {cases} ([ScopeId],[Id])');
            IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE parent_object_id=OBJECT_ID('{observables}') AND name='FK_Observables_Cases_ScopeId_CaseId')
                EXEC(N'ALTER TABLE {observables} WITH CHECK ADD CONSTRAINT [FK_Observables_Cases_ScopeId_CaseId] FOREIGN KEY ([ScopeId],[CaseId]) REFERENCES {cases} ([ScopeId],[Id])');
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('{alerts}') AND name='IX_Alerts_SourceIntegrationId_ExternalEventId')
                EXEC(N'CREATE UNIQUE INDEX [IX_Alerts_SourceIntegrationId_ExternalEventId] ON {alerts} ([SourceIntegrationId],[ExternalEventId]) WHERE [SourceIntegrationId] IS NOT NULL AND [ExternalEventId] IS NOT NULL');
            """;

        await db.Database.ExecuteSqlRawAsync(sql);
    }

    // Platform and tenant schemas share one SQL Server database.
    public async Task ProvisionAsync(
        Tenant tenant,
        SocDbContext? platformDb = null)
    {
        if (useSharedTables)
        {
            await ProvisionSharedAsync(tenant, platformDb);
            return;
        }

        await using var tenantDb = Open(tenant);

        if (platformDb is null)
        {
            await tenantDb
                .GetService<IRelationalDatabaseCreator>()
                .CreateTablesAsync();

            return;
        }

        if (platformDb.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Tenant provisioning requires an active transaction.");
        }

        // Generate DDL from the existing tenant model.
        var model = tenantDb.GetService<IDesignTimeModel>().Model;

        var operations = tenantDb
            .GetService<IMigrationsModelDiffer>()
            .GetDifferences(null, model.GetRelationalModel());

        var commands = tenantDb
            .GetService<IMigrationsSqlGenerator>()
            .Generate(operations, model);

        if (commands.Any(command => command.TransactionSuppressed))
        {
            throw new InvalidOperationException(
                "Tenant provisioning cannot execute outside the transaction.");
        }

        // Execute all schema changes within the platform transaction.
        foreach (var command in commands)
        {
            await platformDb.Database.ExecuteSqlRawAsync(
                command.CommandText);
        }
    }
}
