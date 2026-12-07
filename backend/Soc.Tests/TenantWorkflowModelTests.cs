using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Soc.Data.Context;
using Soc.Data.Entities;
using Soc.Data.Entities.Enums;

namespace Soc.Tests;

public class TenantWorkflowModelTests
{
    [Fact]
    public void WorkflowModelAllowsAnUnclassifiedAlertAndUsesScopeInBothRelationships()
    {
        const string modelOnlyConnection = "Server=localhost;Database=SocWorkflowModel;Integrated Security=true";
        var tenant = CreateTenant();
        using var database = new TenantDbFactory(modelOnlyConnection).Open(tenant);
        var alert = database.Model.FindEntityType(typeof(Alert))!;
        var investigation = database.Model.FindEntityType(typeof(Investigation))!;
        var ticket = database.Model.FindEntityType(typeof(ResearchCase))!;
        foreach (var property in new[] { nameof(ResearchCase.OwnerId), nameof(ResearchCase.Owner),
                     nameof(ResearchCase.Priority), nameof(ResearchCase.Deadline) })
        {
            Assert.True(ticket.FindProperty(property)!.IsNullable);
        }
        Assert.True(investigation.FindProperty(nameof(Investigation.OwnerId))!.IsNullable);
        var investigationVersion = investigation.FindProperty(nameof(Investigation.RowVersion))!;
        Assert.True(investigationVersion.IsConcurrencyToken);
        Assert.Equal(Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.OnAddOrUpdate, investigationVersion.ValueGenerated);

        foreach (var property in new[] { nameof(Alert.OwnerId), nameof(Alert.Priority), nameof(Alert.Deadline), nameof(Alert.Triage) })
        {
            Assert.True(alert.FindProperty(property)!.IsNullable);
        }

        Assert.False(alert.FindProperty(nameof(Alert.ScopeId))!.IsNullable);
        Assert.Equal(tenant.SchemaName, alert.GetSchema());
        Assert.Equal(tenant.SchemaName, investigation.GetSchema());

        var alertTicket = Assert.Single(alert.GetForeignKeys(), key => key.PrincipalEntityType.ClrType == typeof(ResearchCase));
        Assert.False(alertTicket.IsRequired);
        Assert.False(alertTicket.IsUnique);
        Assert.Equal(new[] { nameof(Alert.ScopeId), nameof(Alert.CaseId) }, alertTicket.Properties.Select(property => property.Name));

        var investigationTicket = Assert.Single(investigation.GetForeignKeys());
        Assert.True(investigationTicket.IsRequired);
        Assert.True(investigationTicket.IsUnique);
        Assert.Equal(new[] { nameof(Investigation.ScopeId), nameof(Investigation.CaseId) },
            investigationTicket.Properties.Select(property => property.Name));
        Assert.Equal(new[] { nameof(ResearchCase.ScopeId), nameof(ResearchCase.Id) },
            investigationTicket.PrincipalKey.Properties.Select(property => property.Name));
    }

    [SqlServerFact]
    public async Task FreshTenantSchemaEnforcesWorkflowRelationshipsAndOptionalFields()
    {
        var connectionString = SqlServerTestDatabase.CreateConnectionString();
        await using var platform = new SocDbContext(
            new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connectionString).Options);
        try
        {
            await platform.Database.MigrateAsync();
            var factory = new TenantDbFactory(connectionString);
            var firstTenant = CreateTenant();
            var secondTenant = CreateTenant();
            await factory.ProvisionAsync(firstTenant);
            await factory.ProvisionAsync(secondTenant);

            var scope = new Scope { TenantId = firstTenant.Id };
            var otherScope = new Scope { TenantId = firstTenant.Id };
            var foreignScope = new Scope { TenantId = secondTenant.Id };
            var sourceTicket = new ResearchCase { ScopeId = scope.Id };
            var foreignTicket = new ResearchCase { ScopeId = foreignScope.Id };
            platform.AddRange(firstTenant, secondTenant, scope, otherScope, foreignScope);
            await platform.SaveChangesAsync();

            var unclassified = new Alert { ScopeId = scope.Id };
            await using (var tenantDatabase = factory.Open(firstTenant))
            {
                tenantDatabase.AddRange(unclassified, sourceTicket);
                await tenantDatabase.SaveChangesAsync();
            }

            await using (var tenantDatabase = factory.Open(secondTenant))
            {
                tenantDatabase.Cases.Add(foreignTicket);
                await tenantDatabase.SaveChangesAsync();
            }

            await using (var tenantDatabase = factory.Open(firstTenant))
            {
                var intakeTicket = await tenantDatabase.Cases.Include(item => item.Alerts)
                    .Include(item => item.Investigation).SingleAsync();
                Assert.Equal(TicketStatus.Open, intakeTicket.Status);
                Assert.Null(intakeTicket.OwnerId);
                Assert.Null(intakeTicket.Owner);
                Assert.Null(intakeTicket.Priority);
                Assert.Null(intakeTicket.Deadline);
                Assert.Empty(intakeTicket.Alerts);
                Assert.Null(intakeTicket.Investigation);

                var alert = await tenantDatabase.Alerts.SingleAsync();
                Assert.Equal(AlertStatus.New, alert.Status);
                Assert.Null(alert.OwnerId);
                Assert.Null(alert.Triage);
                Assert.Null(alert.Priority);
                Assert.Null(alert.Deadline);
                Assert.Null(alert.CaseId);

                alert.CaseId = sourceTicket.Id;
                tenantDatabase.Alerts.Add(new Alert { ScopeId = scope.Id, CaseId = sourceTicket.Id });
                tenantDatabase.Investigations.Add(new Investigation { ScopeId = scope.Id, CaseId = sourceTicket.Id });
                await tenantDatabase.SaveChangesAsync();
            }

            await using (var tenantDatabase = factory.Open(firstTenant))
            {
                var ticket = await tenantDatabase.Cases
                    .Include(item => item.Alerts).Include(item => item.Investigation).SingleAsync();
                Assert.Equal(2, ticket.Alerts.Count);
                Assert.Equal(InvestigationStatus.Open, ticket.Investigation!.Status);
            }

            await AssertConcurrentInvestigationUpdateRejectedAsync(factory, firstTenant);
            await AssertRejectedAsync(factory, firstTenant,
                new ResearchCase { ScopeId = scope.Id, CreatedAt = DateTimeOffset.UtcNow, Deadline = DateTimeOffset.UnixEpoch }, 547);

            await AssertRejectedAsync(factory, firstTenant,
                new Alert { ScopeId = otherScope.Id, CaseId = sourceTicket.Id }, 547);
            await AssertRejectedAsync(factory, firstTenant,
                new Investigation { ScopeId = otherScope.Id, CaseId = sourceTicket.Id }, 547);
            await AssertRejectedAsync(factory, firstTenant,
                new Alert { ScopeId = foreignScope.Id, CaseId = foreignTicket.Id }, 547);
            await AssertRejectedAsync(factory, firstTenant,
                new Investigation { ScopeId = foreignScope.Id, CaseId = foreignTicket.Id }, 547);
            await AssertRejectedAsync(factory, firstTenant,
                new Investigation { ScopeId = scope.Id, CaseId = sourceTicket.Id }, 2601, 2627);
            await AssertRejectedAsync(factory, firstTenant,
                new Alert { ScopeId = scope.Id, CreatedAt = DateTimeOffset.UtcNow, Deadline = DateTimeOffset.UnixEpoch }, 547);
        }
        finally
        {
            await platform.Database.EnsureDeletedAsync();
        }
    }

    private static async Task AssertConcurrentInvestigationUpdateRejectedAsync(TenantDbFactory factory, Tenant tenant)
    {
        await using var first = factory.Open(tenant);
        await using var second = factory.Open(tenant);
        var current = await first.Investigations.SingleAsync();
        var stale = await second.Investigations.SingleAsync();

        Assert.NotEmpty(current.RowVersion);
        Assert.Equal(current.RowVersion, stale.RowVersion);
        current.Summary = "First update";
        await first.SaveChangesAsync();
        Assert.False(current.RowVersion.SequenceEqual(stale.RowVersion));

        stale.Summary = "Stale update";
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        Assert.Equal("First update", (await second.Investigations.AsNoTracking().SingleAsync()).Summary);
    }

    private static Tenant CreateTenant()
    {
        var tenant = new Tenant();
        tenant.SchemaName = $"tenant_{tenant.Id:N}";
        tenant.Name = tenant.SchemaName;
        return tenant;
    }

    private static async Task AssertRejectedAsync(
        TenantDbFactory factory, Tenant tenant, object entity, params int[] sqlErrors)
    {
        await using var database = factory.Open(tenant);
        database.Add(entity);
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync());
        Assert.Contains(Assert.IsType<SqlException>(exception.InnerException).Number, sqlErrors);
    }
}
