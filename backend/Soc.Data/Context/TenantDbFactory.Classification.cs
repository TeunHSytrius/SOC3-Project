using Microsoft.EntityFrameworkCore;

namespace Soc.Data.Context;

// US-07: adds the classification fields to existing customer schemas and to the shared workflow tables.
// Existing Triage values are kept.
public sealed partial class TenantDbFactory
{
    internal const string ClassificationMigration = "004_AlertClassification";
    internal const string SharedClassificationMigration = "003_AlertClassification";

    // Idempotent: a schema created from the current model already has these columns.
    private static Task ApplyClassificationSchemaAsync(TenantDbContext db, string schema) =>
        db.Database.ExecuteSqlRawAsync(ClassificationColumns($"{schema}.[Alerts]"));

    // Shared storage created before US-07 lacks the columns. Runs inside the caller's transaction and lock.
    // The columns are verified before the marker is written, so a wrong existing definition stops the upgrade.
    private static Task ApplySharedClassificationAsync(SocDbContext platformDb) =>
        platformDb.Database.ExecuteSqlRawAsync($$"""
            IF NOT EXISTS (SELECT 1 FROM [workflow].[__SocWorkflowMigrations] WHERE [MigrationId] = N'{{SharedClassificationMigration}}')
            BEGIN
            {{ClassificationColumns("[workflow].[Alerts]")}}
                IF (SELECT COUNT(*) FROM sys.columns c
                    JOIN (VALUES (N'ClassificationCategory', N'nvarchar', 100), (N'ClassificationSeverity', N'nvarchar', 100),
                                 (N'ClassificationImpact', N'nvarchar', 100), (N'ClassificationFindings', N'nvarchar', 8000),
                                 (N'ClassificationReason', N'nvarchar', 4000), (N'ClassifiedAt', N'datetimeoffset', NULL),
                                 (N'ClassifiedById', N'uniqueidentifier', NULL)) expected(name, type_name, max_length)
                        ON c.name = expected.name AND TYPE_NAME(c.user_type_id) = expected.type_name
                        AND (expected.max_length IS NULL OR c.max_length = expected.max_length)
                    WHERE c.object_id = OBJECT_ID(N'workflow.Alerts', N'U') AND c.is_nullable = 1 AND c.is_computed = 0) <> 7
                    THROW 51005, 'Invalid shared classification columns.', 1;

                INSERT INTO [workflow].[__SocWorkflowMigrations] ([MigrationId]) VALUES (N'{{SharedClassificationMigration}}');
            END;
            """);

    private static string ClassificationColumns(string alerts) =>
        $"""
            IF COL_LENGTH(N'{alerts}', N'ClassificationCategory') IS NULL ALTER TABLE {alerts} ADD [ClassificationCategory] nvarchar(50) NULL;
            IF COL_LENGTH(N'{alerts}', N'ClassificationSeverity') IS NULL ALTER TABLE {alerts} ADD [ClassificationSeverity] nvarchar(50) NULL;
            IF COL_LENGTH(N'{alerts}', N'ClassificationImpact') IS NULL ALTER TABLE {alerts} ADD [ClassificationImpact] nvarchar(50) NULL;
            IF COL_LENGTH(N'{alerts}', N'ClassificationFindings') IS NULL ALTER TABLE {alerts} ADD [ClassificationFindings] nvarchar(4000) NULL;
            IF COL_LENGTH(N'{alerts}', N'ClassificationReason') IS NULL ALTER TABLE {alerts} ADD [ClassificationReason] nvarchar(2000) NULL;
            IF COL_LENGTH(N'{alerts}', N'ClassifiedAt') IS NULL ALTER TABLE {alerts} ADD [ClassifiedAt] datetimeoffset NULL;
            IF COL_LENGTH(N'{alerts}', N'ClassifiedById') IS NULL ALTER TABLE {alerts} ADD [ClassifiedById] uniqueidentifier NULL;
            """;
}
