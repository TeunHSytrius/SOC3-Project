using Microsoft.EntityFrameworkCore;
using Soc.Data.Entities;

namespace Soc.Data.Context;

public sealed partial class TenantDbFactory
{
    private const string WorkflowMigration = "001_TenantWorkflow";

    public async Task UpgradeSchemaAsync(Tenant tenant)
    {
        await using var db = Open(tenant);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var resource = $"SocTenantMigration:{db.Schema}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource = {resource},
                @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000;
            IF @result < 0 THROW 50000, 'Could not lock tenant schema for upgrade.', 1;
            """);

        // Schema names are constrained by TenantDbContext before they reach any DDL.
        var schema = $"[{db.Schema}]";
        var history = $"{schema}.[__SocTenantMigrations]";
        await db.Database.ExecuteSqlRawAsync($"""
            IF OBJECT_ID(N'{history}', N'U') IS NULL
                CREATE TABLE {history} (
                    [MigrationId] nvarchar(150) NOT NULL PRIMARY KEY,
                    [AppliedAt] datetimeoffset NOT NULL DEFAULT SYSDATETIMEOFFSET()
                );
            """);

        var applied = await db.Database.SqlQueryRaw<string>($"SELECT [MigrationId] AS [Value] FROM {history}").ToListAsync();
        if (!applied.Contains(WorkflowMigration, StringComparer.Ordinal))
        {
            await ApplyLegacySchemaUpgradesAsync(db);
            await ApplyWorkflowSchemaAsync(db, schema);
            await db.Database.ExecuteSqlRawAsync($"INSERT INTO {history} ([MigrationId]) VALUES ({{0}});", WorkflowMigration);
        }

        await transaction.CommitAsync();
    }

    private static async Task ApplyWorkflowSchemaAsync(TenantDbContext db, string schema)
    {
        var alerts = $"{schema}.[Alerts]";
        var cases = $"{schema}.[Cases]";

        await db.Database.ExecuteSqlRawAsync($"""
            IF COLUMNPROPERTY(OBJECT_ID(N'{alerts}'), N'Priority', N'AllowsNull') = 0
                ALTER TABLE {alerts} ALTER COLUMN [Priority] nvarchar(max) NULL;

            IF COLUMNPROPERTY(OBJECT_ID(N'{alerts}'), N'Deadline', N'AllowsNull') = 0
            BEGIN
                ALTER TABLE {alerts} DROP CONSTRAINT [CK_Alert_Deadline];
                ALTER TABLE {alerts} ALTER COLUMN [Deadline] datetimeoffset NULL;
                ALTER TABLE {alerts} WITH CHECK ADD CONSTRAINT [CK_Alert_Deadline] CHECK ([Deadline] >= [CreatedAt]);
            END;

            IF COLUMNPROPERTY(OBJECT_ID(N'{cases}'), N'Priority', N'AllowsNull') = 0
                ALTER TABLE {cases} ALTER COLUMN [Priority] nvarchar(max) NULL;
            IF COLUMNPROPERTY(OBJECT_ID(N'{cases}'), N'OwnerId', N'AllowsNull') = 0
                ALTER TABLE {cases} ALTER COLUMN [OwnerId] uniqueidentifier NULL;
            IF COLUMNPROPERTY(OBJECT_ID(N'{cases}'), N'Owner', N'AllowsNull') = 0
                ALTER TABLE {cases} ALTER COLUMN [Owner] nvarchar(max) NULL;
            IF COL_LENGTH(N'{cases}', N'Deadline') IS NULL
                ALTER TABLE {cases} ADD [Deadline] datetimeoffset NULL;
            IF OBJECT_ID(N'{schema}.[CK_Case_Deadline]', N'C') IS NULL
                EXEC(N'ALTER TABLE {cases} WITH CHECK ADD CONSTRAINT [CK_Case_Deadline] CHECK ([Deadline] >= [CreatedAt]);');
            """);

        await db.Database.ExecuteSqlRawAsync($"""
            IF OBJECT_ID(N'{schema}.[Investigations]', N'U') IS NULL
            BEGIN
                CREATE TABLE {schema}.[Investigations] (
                    [Id] uniqueidentifier NOT NULL,
                    [ScopeId] uniqueidentifier NOT NULL,
                    [CaseId] uniqueidentifier NOT NULL,
                    [OwnerId] uniqueidentifier NULL,
                    [RowVersion] rowversion NOT NULL,
                    [Status] nvarchar(max) NOT NULL,
                    [CreatedAt] datetimeoffset NOT NULL,
                    [CompletedAt] datetimeoffset NULL,
                    [Summary] nvarchar(max) NULL,
                    [Conclusion] nvarchar(max) NULL,
                    CONSTRAINT [PK_Investigations] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_Investigations_Cases_ScopeId_CaseId]
                        FOREIGN KEY ([ScopeId], [CaseId]) REFERENCES {cases} ([ScopeId], [Id])
                );
                CREATE UNIQUE INDEX [IX_Investigations_ScopeId_CaseId]
                    ON {schema}.[Investigations] ([ScopeId], [CaseId]);
            END;
            """);
    }
}
