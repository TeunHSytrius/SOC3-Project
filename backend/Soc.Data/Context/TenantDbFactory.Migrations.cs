using Microsoft.EntityFrameworkCore;
using Soc.Data.Entities;

namespace Soc.Data.Context;

public sealed partial class TenantDbFactory
{
    private const string WorkflowMigration = "001_TenantWorkflow";

    public async Task<IReadOnlyList<Guid>> UpgradeSchemaAsync(Tenant tenant)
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
        }

        await ValidateInvestigationSchemaAsync(db);
        if (!applied.Contains(WorkflowMigration, StringComparer.Ordinal))
        {
            await db.Database.ExecuteSqlRawAsync($"INSERT INTO {history} ([MigrationId]) VALUES ({{0}});", WorkflowMigration);
        }

        const string investigationMigration = "002_RetainCaseInvestigationDetails";
        if (!applied.Contains(investigationMigration, StringComparer.Ordinal))
        {
            await BackfillInvestigationDetailsAsync(db, schema, tenant.Id);
            await db.Database.ExecuteSqlRawAsync(
                $"INSERT INTO {history} ([MigrationId]) VALUES ({{0}});", investigationMigration);
        }

        var unresolvedSql = $$"""
            SELECT c.[Id] AS [Value] FROM {{schema}}.[Cases] AS c
            WHERE (NULLIF(TRIM(c.[Summary]), N'') IS NOT NULL OR NULLIF(TRIM(c.[Conclusion]), N'') IS NOT NULL)
                AND NOT EXISTS (
                    SELECT 1 FROM [platform].[Scopes] s WHERE s.[Id] = c.[ScopeId] AND s.[TenantId] = {0}
                )
            """;
        var unresolved = await db.Database.SqlQueryRaw<Guid>(unresolvedSql, tenant.Id).ToListAsync();
        await transaction.CommitAsync();
        return unresolved;
    }

    private static Task ValidateInvestigationSchemaAsync(TenantDbContext db) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            DECLARE @table int = OBJECT_ID(QUOTENAME({db.Schema}) + N'.[Investigations]', N'U');
            DECLARE @cases int = OBJECT_ID(QUOTENAME({db.Schema}) + N'.[Cases]', N'U');
            IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE object_id = @table)
                THROW 50001, 'Investigations table is missing.', 1;

            IF EXISTS (
                SELECT expected.column_name, expected.type_name, expected.nullable
                FROM (VALUES
                    (N'Id', N'uniqueidentifier', 0), (N'ScopeId', N'uniqueidentifier', 0),
                    (N'CaseId', N'uniqueidentifier', 0), (N'OwnerId', N'uniqueidentifier', 1),
                    (N'RowVersion', N'timestamp', 0), (N'Status', N'nvarchar', 0),
                    (N'CreatedAt', N'datetimeoffset', 0), (N'CompletedAt', N'datetimeoffset', 1),
                    (N'Summary', N'nvarchar', 1), (N'Conclusion', N'nvarchar', 1)
                ) expected(column_name, type_name, nullable)
                EXCEPT
                SELECT c.name, TYPE_NAME(c.user_type_id), CONVERT(int, c.is_nullable)
                FROM sys.columns c WHERE c.object_id = @table
                    AND (TYPE_NAME(c.user_type_id) <> N'nvarchar' OR c.max_length = -1)
            ) OR (SELECT COUNT(*) FROM sys.columns WHERE object_id = @table) <> 10
                THROW 50002, 'Investigations has unexpected columns or types.', 1;

            IF NOT EXISTS (
                SELECT 1 FROM sys.indexes i JOIN sys.index_columns ic
                    ON ic.object_id = i.object_id AND ic.index_id = i.index_id
                WHERE i.object_id = @table AND i.is_primary_key = 1 AND i.is_disabled = 0
                GROUP BY i.index_id
                HAVING COUNT(*) = 1
                    AND MAX(CASE WHEN COL_NAME(ic.object_id, ic.column_id) = N'Id' AND ic.key_ordinal = 1 THEN 1 ELSE 0 END) = 1
            ) OR NOT EXISTS (
                SELECT 1 FROM sys.indexes i JOIN sys.index_columns ic
                    ON ic.object_id = i.object_id AND ic.index_id = i.index_id
                WHERE i.object_id = @table AND i.is_unique = 1 AND i.is_disabled = 0 AND i.has_filter = 0
                    AND ic.key_ordinal > 0
                GROUP BY i.index_id
                HAVING COUNT(*) = 2 AND SUM(CASE
                    WHEN COL_NAME(ic.object_id, ic.column_id) = N'ScopeId' AND ic.key_ordinal = 1 THEN 1
                    WHEN COL_NAME(ic.object_id, ic.column_id) = N'CaseId' AND ic.key_ordinal = 2 THEN 1 ELSE 0 END) = 2
            ) OR NOT EXISTS (
                SELECT 1 FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id
                WHERE fk.parent_object_id = @table AND fk.referenced_object_id = @cases
                    AND fk.is_disabled = 0 AND fk.is_not_trusted = 0
                    AND fk.delete_referential_action = 0 AND fk.update_referential_action = 0
                GROUP BY fk.object_id
                HAVING COUNT(*) = 2 AND SUM(CASE
                    WHEN COL_NAME(@table, fkc.parent_column_id) = N'ScopeId'
                        AND COL_NAME(@cases, fkc.referenced_column_id) = N'ScopeId' THEN 1
                    WHEN COL_NAME(@table, fkc.parent_column_id) = N'CaseId'
                        AND COL_NAME(@cases, fkc.referenced_column_id) = N'Id' THEN 1 ELSE 0 END) = 2
            )
                THROW 50003, 'Investigations has unexpected keys or constraints.', 1;
            """);

    private static Task BackfillInvestigationDetailsAsync(TenantDbContext db, string schema, Guid tenantId)
    {
        var sql = $$"""
            INSERT INTO {{schema}}.[Investigations]
                ([Id], [ScopeId], [CaseId], [Status], [CreatedAt], [CompletedAt], [Summary], [Conclusion])
            SELECT NEWID(), c.[ScopeId], c.[Id],
                CASE WHEN c.[ClosedAt] IS NOT NULL AND NULLIF(TRIM(c.[Conclusion]), N'') IS NOT NULL
                     THEN N'Completed' ELSE N'Open' END,
                c.[CreatedAt],
                CASE WHEN NULLIF(TRIM(c.[Conclusion]), N'') IS NOT NULL THEN c.[ClosedAt] END,
                c.[Summary], NULLIF(c.[Conclusion], N'')
            FROM {{schema}}.[Cases] AS c
            INNER JOIN [platform].[Scopes] AS s ON s.[Id] = c.[ScopeId] AND s.[TenantId] = {0}
            WHERE (NULLIF(TRIM(c.[Summary]), N'') IS NOT NULL OR NULLIF(TRIM(c.[Conclusion]), N'') IS NOT NULL)
                AND NOT EXISTS (
                    SELECT 1 FROM {{schema}}.[Investigations] AS i
                    WHERE i.[ScopeId] = c.[ScopeId] AND i.[CaseId] = c.[Id]
                );
            """;

        return db.Database.ExecuteSqlRawAsync(sql, tenantId);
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
