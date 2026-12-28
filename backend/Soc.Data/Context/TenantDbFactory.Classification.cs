using Microsoft.EntityFrameworkCore;

namespace Soc.Data.Context;

// US-07: adds the classification fields to existing customer schemas. Existing Triage values are kept.
public sealed partial class TenantDbFactory
{
    internal const string ClassificationMigration = "004_AlertClassification";

    // Idempotent: a schema created from the current model already has these columns.
    private static Task ApplyClassificationSchemaAsync(TenantDbContext db, string schema)
    {
        var alerts = $"{schema}.[Alerts]";

        return db.Database.ExecuteSqlRawAsync($"""
            IF COL_LENGTH(N'{alerts}', N'ClassificationCategory') IS NULL ALTER TABLE {alerts} ADD [ClassificationCategory] nvarchar(50) NULL;
            IF COL_LENGTH(N'{alerts}', N'ClassificationSeverity') IS NULL ALTER TABLE {alerts} ADD [ClassificationSeverity] nvarchar(50) NULL;
            IF COL_LENGTH(N'{alerts}', N'ClassificationImpact') IS NULL ALTER TABLE {alerts} ADD [ClassificationImpact] nvarchar(50) NULL;
            IF COL_LENGTH(N'{alerts}', N'ClassificationFindings') IS NULL ALTER TABLE {alerts} ADD [ClassificationFindings] nvarchar(4000) NULL;
            IF COL_LENGTH(N'{alerts}', N'ClassificationReason') IS NULL ALTER TABLE {alerts} ADD [ClassificationReason] nvarchar(2000) NULL;
            IF COL_LENGTH(N'{alerts}', N'ClassifiedAt') IS NULL ALTER TABLE {alerts} ADD [ClassifiedAt] datetimeoffset NULL;
            IF COL_LENGTH(N'{alerts}', N'ClassifiedById') IS NULL ALTER TABLE {alerts} ADD [ClassifiedById] uniqueidentifier NULL;
            """);
    }
}
