using Microsoft.EntityFrameworkCore;
using Soc.Business.Services;
using Soc.Data.Context;
using Soc.Data.Entities;
using Soc.Data.Entities.Enums;

namespace Soc.Tests;

public sealed class InvestigationSlaHistoryTests
{
    [SqlServerFact]
    public Task UpgradeAndClosurePreserveTheOriginalPolicyAndResult() =>
        VerifyHistoryAsync(useSharedTables: false);

    [SqlServerFact]
    public Task UpgradesSharedStorageAndIsolatesHistoryByTenantAndScope() =>
        VerifyHistoryAsync(useSharedTables: true);

    private static async Task VerifyHistoryAsync(bool useSharedTables)
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        await using var platform = new SocDbContext(
            new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options);
        try
        {
            await platform.Database.MigrateAsync();
            var tenant = new Tenant { Name = "SLA test customer" };
            tenant.SchemaName = $"tenant_{tenant.Id:N}";
            var scope = new Scope { TenantId = tenant.Id, Name = "SLA test scope" };
            var otherScope = new Scope { TenantId = tenant.Id, Name = "Another scope" };
            var factory = new TenantDbFactory(connection, useSharedTables);
            await factory.ProvisionAsync(tenant);
            platform.AddRange(tenant, scope, otherScope);
            await platform.SaveChangesAsync();
            var receivedAt = new DateTimeOffset(2026, 12, 16, 8, 0, 0, TimeSpan.Zero);
            var handledAt = receivedAt.AddMinutes(25);
            var closedAt = handledAt.AddHours(2);
            var ticket = new ResearchCase { ScopeId = scope.Id };
            var investigation = new Investigation { ScopeId = scope.Id, Ticket = ticket, Summary = "Saved summary" };

            await using (var beforeUpgrade = factory.Open(tenant))
            {
                beforeUpgrade.Investigations.Add(investigation);
                await beforeUpgrade.SaveChangesAsync();
                if (useSharedTables)
                {
                    // Recreate the shared schema from US-46 with its existing investigation.
                    await beforeUpgrade.Database.ExecuteSqlRawAsync("""
                        ALTER TABLE [workflow].[Investigations] DROP COLUMN [HistoricalSlaResultJson];
                        DELETE FROM [workflow].[__SocWorkflowMigrations] WHERE [MigrationId] = N'002_InvestigationSlaHistory';
                        """);
                }
                else
                {
                    await factory.UpgradeSchemaAsync(tenant);
                    var schema = $"[{beforeUpgrade.Schema}]";
                    var revertFixture = $"""
                        ALTER TABLE {schema}.[Investigations] DROP COLUMN [HistoricalSlaResultJson];
                        DELETE FROM {schema}.[__SocTenantMigrations] WHERE [MigrationId] = N'003_InvestigationSlaHistory';
                        """;
                    await beforeUpgrade.Database.ExecuteSqlRawAsync(revertFixture);
                }
            }

            if (useSharedTables)
            {
                Assert.Equal(0, await factory.MigrateSharedStorageAsync(platform));
                Assert.Equal(1, await platform.Database.SqlQueryRaw<int>("""
                    SELECT COUNT(*) AS [Value] FROM [workflow].[__SocWorkflowMigrations]
                    WHERE [MigrationId] = N'002_InvestigationSlaHistory'
                    """).SingleAsync());
            }
            else
            {
                Assert.Empty(await factory.UpgradeSchemaAsync(tenant));
                Assert.Empty(await factory.UpgradeSchemaAsync(tenant));
            }

            var originalPolicy = new SlaPolicyVersion(tenant.Id, "v1",
                new SlaTarget(TimeSpan.FromMinutes(30), TimeSpan.FromMinutes(10)),
                new SlaTarget(TimeSpan.FromHours(3), TimeSpan.FromMinutes(20)));
            var laterPolicy = originalPolicy with
            {
                Version = "v2",
                Resolution = new SlaTarget(TimeSpan.FromHours(1), TimeSpan.FromMinutes(20))
            };
            var boundaries = new SlaBoundaryRules(true, true, true);
            var response = new SlaMilestones(receivedAt, handledAt);
            var resolution = new SlaMilestones(handledAt, closedAt);
            var original = SlaCalculator.Assess(tenant.Id, originalPolicy, boundaries, response, resolution, closedAt);
            var later = SlaCalculator.Assess(tenant.Id, laterPolicy, boundaries, response, resolution, closedAt);
            Assert.Equal(SlaMeasurementStatus.Met, original.Resolution.Status);
            Assert.Equal(SlaMeasurementStatus.Breached, later.Resolution.Status);

            await using (var closing = factory.Open(tenant))
            {
                var existing = await closing.Investigations.SingleAsync(item => item.Id == investigation.Id);
                Assert.Equal("Saved summary", existing.Summary);
                Assert.Null(await InvestigationSlaHistory.ReadAsync(closing, scope.Id, existing.Id));
                await Assert.ThrowsAsync<InvalidOperationException>(
                    () => InvestigationSlaHistory.StageAsync(closing, scope.Id, existing.Id, original));
                await Assert.ThrowsAsync<ArgumentException>(() => InvestigationSlaHistory.StageAsync(closing,
                    scope.Id, existing.Id, original with { Policy = originalPolicy with { TenantId = Guid.NewGuid() } }));

                existing.Status = InvestigationStatus.Completed;
                existing.CompletedAt = closedAt;
                Assert.Equal(original, await InvestigationSlaHistory.StageAsync(closing, scope.Id, existing.Id, original));
                await closing.SaveChangesAsync();
            }

            var shared = new TenantDbFactory(connection, useSharedTables: true);
            Assert.Equal(useSharedTables ? 0 : 1, await shared.MigrateSharedStorageAsync(platform));
            Assert.Equal(0, await shared.MigrateSharedStorageAsync(platform));

            await using var reopened = shared.Open(tenant);
            Assert.Equal(original, await InvestigationSlaHistory.ReadAsync(reopened, scope.Id, investigation.Id));
            Assert.Equal(original, await InvestigationSlaHistory.StageAsync(reopened, scope.Id, investigation.Id, later));
            Assert.Equal(0, await reopened.SaveChangesAsync());
            Assert.Null(await InvestigationSlaHistory.ReadAsync(reopened, otherScope.Id, investigation.Id));
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => InvestigationSlaHistory.StageAsync(reopened, otherScope.Id, investigation.Id, original));

            var foreignTenant = new Tenant { Name = "Another customer" };
            foreignTenant.SchemaName = $"tenant_{foreignTenant.Id:N}";
            var foreignScope = new Scope { TenantId = foreignTenant.Id, Name = "Another customer's scope" };
            platform.AddRange(foreignTenant, foreignScope);
            await platform.SaveChangesAsync();

            await using var foreign = shared.Open(foreignTenant);
            Assert.Null(await InvestigationSlaHistory.ReadAsync(foreign, scope.Id, investigation.Id));
            Assert.Null(await InvestigationSlaHistory.ReadAsync(foreign, foreignScope.Id, investigation.Id));
            await Assert.ThrowsAsync<ArgumentException>(() =>
                InvestigationSlaHistory.StageAsync(foreign, scope.Id, investigation.Id, original));
            var foreignAssessment = original with { Policy = originalPolicy with { TenantId = foreignTenant.Id } };
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                InvestigationSlaHistory.StageAsync(foreign, scope.Id, investigation.Id, foreignAssessment));
        }
        finally
        {
            await platform.Database.EnsureDeletedAsync();
        }
    }
}
