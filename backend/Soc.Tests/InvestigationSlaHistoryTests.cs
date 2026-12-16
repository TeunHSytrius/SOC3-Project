using Microsoft.EntityFrameworkCore;
using Soc.Business.Services;
using Soc.Data.Context;
using Soc.Data.Entities;
using Soc.Data.Entities.Enums;

namespace Soc.Tests;

public sealed class InvestigationSlaHistoryTests
{
    [SqlServerFact]
    public async Task UpgradeAndClosurePreserveTheOriginalPolicyAndResult()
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
            platform.AddRange(tenant, scope);
            await platform.SaveChangesAsync();

            var factory = new TenantDbFactory(connection);
            await factory.ProvisionAsync(tenant);
            var receivedAt = new DateTimeOffset(2026, 12, 16, 8, 0, 0, TimeSpan.Zero);
            var handledAt = receivedAt.AddMinutes(25);
            var closedAt = handledAt.AddHours(2);
            var ticket = new ResearchCase { ScopeId = scope.Id };
            var investigation = new Investigation { ScopeId = scope.Id, Ticket = ticket, Summary = "Saved summary" };

            await using (var beforeUpgrade = factory.Open(tenant))
            {
                beforeUpgrade.Investigations.Add(investigation);
                await beforeUpgrade.SaveChangesAsync();
                await factory.UpgradeSchemaAsync(tenant);

                // Recreate a tenant at migration 002, with an existing investigation.
                var schema = $"[{beforeUpgrade.Schema}]";
                var revertFixture = $"""
                    ALTER TABLE {schema}.[Investigations] DROP COLUMN [HistoricalSlaResultJson];
                    DELETE FROM {schema}.[__SocTenantMigrations] WHERE [MigrationId] = N'003_InvestigationSlaHistory';
                    """;
                await beforeUpgrade.Database.ExecuteSqlRawAsync(revertFixture);
            }

            Assert.Empty(await factory.UpgradeSchemaAsync(tenant));
            Assert.Empty(await factory.UpgradeSchemaAsync(tenant));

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

            await using var reopened = factory.Open(tenant);
            Assert.Equal(original, await InvestigationSlaHistory.ReadAsync(reopened, scope.Id, investigation.Id));
            Assert.Equal(original, await InvestigationSlaHistory.StageAsync(reopened, scope.Id, investigation.Id, later));
            Assert.Equal(0, await reopened.SaveChangesAsync());
            var otherScopeId = Guid.NewGuid();
            Assert.Null(await InvestigationSlaHistory.ReadAsync(reopened, otherScopeId, investigation.Id));
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => InvestigationSlaHistory.StageAsync(reopened, otherScopeId, investigation.Id, original));
        }
        finally
        {
            await platform.Database.EnsureDeletedAsync();
        }
    }
}
