using Microsoft.EntityFrameworkCore;
using Soc.Data.Context;
using Soc.Data.Entities;

namespace Soc.Tests;

public sealed class SharedTenantWorkflowTests
{
    [Fact]
    public void SharedModelUsesTenantKeysAndTenantParameters()
    {
        const string connection = "Server=localhost;Database=NotOpened;Integrated Security=true";
        var first = NewTenant("First");
        var second = NewTenant("Second");
        var factory = new TenantDbFactory(connection, useSharedTables: true);
        using var firstDb = factory.Open(first);
        using var secondDb = factory.Open(second);
        Assert.Same(firstDb.Model, secondDb.Model);

        var alertMapping = firstDb.Model.FindEntityType(typeof(Alert))!;
        Assert.Equal("workflow", alertMapping.GetSchema());
        Assert.Equal(["TenantId", "Id"], alertMapping.FindPrimaryKey()!.Properties.Select(property => property.Name));
        Assert.Contains(first.Id.ToString(), firstDb.Alerts.ToQueryString(), StringComparison.OrdinalIgnoreCase);
        Assert.Contains(second.Id.ToString(), secondDb.Alerts.ToQueryString(), StringComparison.OrdinalIgnoreCase);
        var alert = new Alert();
        firstDb.Alerts.Add(alert);
        Assert.Equal(first.Id, firstDb.Entry(alert).Property<Guid>("TenantId").CurrentValue);
        Assert.False(firstDb.Entry(alert).Property<Guid>("TenantId").IsTemporary);
        var ticket = new ResearchCase { ScopeId = Guid.NewGuid() };
        firstDb.Cases.Add(ticket);
        Assert.Equal(first.Id, firstDb.Entry(ticket).Property<Guid>("TenantId").CurrentValue);
        Assert.False(firstDb.Entry(ticket).Property<Guid>("TenantId").IsTemporary);

        var ddl = firstDb.Database.GenerateCreateScript();
        Assert.Contains("REFERENCES [platform].[Scopes] ([TenantId], [Id])", ddl);
        Assert.DoesNotContain("CREATE TABLE [platform].[Scopes]", ddl);
    }

    [SqlServerFact]
    public async Task LegacyCopyPreservesBothCustomersAndCanBeRetried()
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        await using var platform = Platform(connection);
        try
        {
            await platform.Database.MigrateAsync();
            var first = NewTenant("First");
            var second = NewTenant("Second");
            var firstScope = new Scope { TenantId = first.Id };
            var secondScope = new Scope { TenantId = second.Id };
            platform.AddRange(first, second, firstScope, secondScope);
            await platform.SaveChangesAsync();

            var ticketId = Guid.NewGuid();
            var alertId = Guid.NewGuid();
            var legacy = new TenantDbFactory(connection);
            foreach (var (tenant, scope) in new[] { (first, firstScope), (second, secondScope) })
            {
                await legacy.ProvisionAsync(tenant);
                await using var db = legacy.Open(tenant);
                var ticket = new ResearchCase
                {
                    Id = ticketId, ScopeId = scope.Id,
                    Entries = [new CaseEvent { ScopeId = scope.Id, Text = $"Event {tenant.Name}" }]
                };
                ticket.Investigation = new Investigation { ScopeId = scope.Id, Summary = "Original" };
                db.Alerts.Add(new Alert
                {
                    Id = alertId, ScopeId = scope.Id, Case = ticket, Number = tenant.Name,
                    History = [new AlertEvent { Text = $"Alert event {tenant.Name}" }]
                });
                db.Audit.Add(new TenantAudit { ScopeId = scope.Id, Action = $"Audit {tenant.Name}" });
                await db.SaveChangesAsync();
            }

            var shared = new TenantDbFactory(connection, useSharedTables: true);
            Assert.Equal(2, await shared.MigrateSharedStorageAsync(platform));
            Assert.Equal(0, await shared.MigrateSharedStorageAsync(platform));
            Assert.True(await shared.IsSharedStorageReadyAsync(platform));

            await using var firstDb = shared.Open(first);
            await using var secondDb = shared.Open(second);
            Assert.Same(firstDb.Model, secondDb.Model);
            Assert.Equal(2, await firstDb.Alerts.IgnoreQueryFilters().CountAsync());
            Assert.Equal(1, await firstDb.Alerts.CountAsync());
            Assert.Equal(1, await secondDb.Alerts.CountAsync());

            var firstAlert = await firstDb.Alerts.Include(row => row.History).Include(row => row.Case)
                .ThenInclude(ticket => ticket!.Entries).SingleAsync();
            Assert.Equal((alertId, "First", ticketId), (firstAlert.Id, firstAlert.Number, firstAlert.CaseId!.Value));
            Assert.Equal("Alert event First", Assert.Single(firstAlert.History).Text);
            Assert.Equal("Event First", Assert.Single(firstAlert.Case!.Entries).Text);
            Assert.Equal("Original", (await firstDb.Investigations.SingleAsync()).Summary);
            Assert.Equal("Audit First", (await firstDb.Audit.SingleAsync()).Action);
            Assert.Equal("Second", (await secondDb.Alerts.SingleAsync()).Number);

            await using var source = legacy.Open(first);
            Assert.Equal("First", (await source.Alerts.SingleAsync()).Number);
        }
        finally
        {
            await platform.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task SharedRelationshipsRequireTheSelectedCustomerAndScope()
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        await using var platform = Platform(connection);
        try
        {
            await platform.Database.MigrateAsync();
            var first = NewTenant("First");
            var second = NewTenant("Second");
            var firstScope = new Scope { TenantId = first.Id };
            var secondScope = new Scope { TenantId = second.Id };
            var factory = new TenantDbFactory(connection, useSharedTables: true);
            await factory.ProvisionAsync(first);
            platform.AddRange(first, second, firstScope, secondScope);
            await platform.SaveChangesAsync();
            await factory.ProvisionAsync(second);

            await using var other = factory.Open(second);
            var foreignTicket = new ResearchCase { ScopeId = secondScope.Id };
            other.Cases.Add(foreignTicket);
            await other.SaveChangesAsync();

            await using var firstDb = factory.Open(first);
            firstDb.Alerts.Add(new Alert { ScopeId = firstScope.Id, CaseId = foreignTicket.Id });
            await Assert.ThrowsAsync<DbUpdateException>(() => firstDb.SaveChangesAsync());
            firstDb.ChangeTracker.Clear();

            firstDb.Alerts.Add(new Alert { ScopeId = secondScope.Id });
            await Assert.ThrowsAsync<DbUpdateException>(() => firstDb.SaveChangesAsync());
            firstDb.ChangeTracker.Clear();

            var forged = new Alert { ScopeId = secondScope.Id };
            firstDb.Entry(forged).Property<Guid>("TenantId").CurrentValue = second.Id;
            firstDb.Alerts.Add(forged);
            await Assert.ThrowsAsync<InvalidOperationException>(() => firstDb.SaveChangesAsync());
            firstDb.ChangeTracker.Clear();

            var own = new Alert { ScopeId = firstScope.Id };
            firstDb.Alerts.Add(own);
            await firstDb.SaveChangesAsync();
            Assert.Equal(first.Id, firstDb.Entry(own).Property<Guid>("TenantId").CurrentValue);
            Assert.Empty(await other.Alerts.ToListAsync());
        }
        finally
        {
            await platform.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task InvalidLegacyScopeLeavesSourceIntactAndRollsBackSharedTables()
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        await using var platform = Platform(connection);
        try
        {
            await platform.Database.MigrateAsync();
            var tenant = NewTenant("Invalid legacy scope");
            platform.Tenants.Add(tenant);
            await platform.SaveChangesAsync();

            var legacy = new TenantDbFactory(connection);
            await legacy.ProvisionAsync(tenant);
            await using var source = legacy.Open(tenant);
            source.Alerts.Add(new Alert { ScopeId = Guid.NewGuid(), Number = "Held" });
            await source.SaveChangesAsync();

            var shared = new TenantDbFactory(connection, useSharedTables: true);
            await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => shared.MigrateSharedStorageAsync(platform));
            Assert.False(await shared.IsSharedStorageReadyAsync(platform));
            Assert.Equal(0, await platform.Database.SqlQuery<int>(
                $"SELECT COUNT(*) AS [Value] FROM sys.tables WHERE object_id = OBJECT_ID(N'workflow.Alerts')").SingleAsync());
            Assert.Equal("Held", (await source.Alerts.AsNoTracking().SingleAsync()).Number);
        }
        finally
        {
            await platform.Database.EnsureDeletedAsync();
        }
    }

    private static SocDbContext Platform(string connection) =>
        new(new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options);

    private static Tenant NewTenant(string name)
    {
        var tenant = new Tenant { Name = name };
        tenant.SchemaName = $"tenant_{tenant.Id:N}";
        return tenant;
    }
}
