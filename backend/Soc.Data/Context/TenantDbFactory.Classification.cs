using Microsoft.EntityFrameworkCore;

namespace Soc.Data.Context;

// US-07: adds the classification fields to existing customer schemas and to the shared workflow tables.
// Existing Triage values are kept.
public sealed partial class TenantDbFactory
{
    internal const string ClassificationMigration = "004_AlertClassification";
    internal const string SharedClassificationMigration = "002_AlertClassification";

    // Idempotent: a schema created from the current model already has these columns.
    private static Task ApplyClassificationSchemaAsync(TenantDbContext db, string schema) =>
        db.Database.ExecuteSqlRawAsync(ClassificationColumns($"{schema}.[Alerts]"));

    private static async Task UpgradeSharedStorageAsync(SocDbContext platformDb)
    {
        await using var transaction = await platformDb.Database.BeginTransactionAsync();
        await LockSharedStorageAsync(platformDb);
        await ApplySharedClassificationAsync(platformDb);
        await transaction.CommitAsync();
    }

    // Shared storage created before US-07 lacks the columns. Runs inside the caller's transaction.
    private static async Task ApplySharedClassificationAsync(SocDbContext platformDb)
    {
        await platformDb.Database.ExecuteSqlRawAsync(ClassificationColumns("[workflow].[Alerts]"));
        await platformDb.Database.ExecuteSqlInterpolatedAsync(
            $"""
            IF NOT EXISTS (SELECT 1 FROM [workflow].[__SocWorkflowMigrations] WHERE [MigrationId] = {SharedClassificationMigration})
                INSERT INTO [workflow].[__SocWorkflowMigrations] ([MigrationId]) VALUES ({SharedClassificationMigration});
            """);
    }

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
