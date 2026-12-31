using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Soc.Data.Context;
using Soc.Data.Entities;
using DomainCustomer = Soc.Data.Domain.Entities.Customer;
using DomainCustomerOrganization = Soc.Data.Domain.Entities.CustomerOrganization;
using DomainOrganization = Soc.Data.Domain.Entities.Organization;

namespace Soc.Tests;

public class PlatformDomainMigrationTests
{
    private const string BaselineName = "InitialPlatformAndDomain";

    [Fact]
    public void BaselineOnlyCreatesSchemaObjects()
    {
        using var database = OpenDatabase("Server=localhost;Database=SocMigrationModel;Integrated Security=true");
        var migrations = database.GetService<IMigrationsAssembly>();
        var baseline = Assert.Single(migrations.Migrations,
            migration => migration.Key.EndsWith("_" + BaselineName, StringComparison.Ordinal));
        var operations = migrations.CreateMigration(baseline.Value, database.Database.ProviderName!).UpOperations;

        Assert.NotEmpty(operations);
        Assert.All(operations, operation => Assert.True(
            operation is EnsureSchemaOperation or CreateTableOperation or CreateIndexOperation,
            $"Unexpected operation in baseline: {operation.GetType().Name}"));
    }

    [SqlServerFact]
    public async Task MigrationsCreateCurrentModelInEmptyDatabase()
    {
        await using var database = OpenIsolatedDatabase();
        try
        {
            await PlatformDomainBaseline.MigrateForStartupAsync(database);
            await PlatformDomainBaseline.MigrateForStartupAsync(database);

            Assert.Contains(await database.Database.GetAppliedMigrationsAsync(),
                migration => migration.EndsWith("_" + BaselineName, StringComparison.Ordinal));
            Assert.Empty(await database.Database.GetPendingMigrationsAsync());

            var actualTables = await database.Database.SqlQueryRaw<string>(
                """
                SELECT s.name + N'.' + t.name AS [Value]
                FROM sys.tables AS t
                JOIN sys.schemas AS s ON s.schema_id = t.schema_id
                WHERE s.name IN (N'platform', N'domain')
                """).ToListAsync();
            var expectedTables = database.Model.GetRelationalModel().Tables
                .Where(table => table.Schema is "platform" or "domain")
                .Select(table => $"{table.Schema}.{table.Name}");
            Assert.Equal(expectedTables.Order(StringComparer.Ordinal), actualTables.Order(StringComparer.Ordinal));
        }
        finally
        {
            await database.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task AdoptionPreservesRecordsWithHistoricalResponseMinutesDefault()
    {
        await using var database = OpenIsolatedDatabase();
        try
        {
            await CreateUntrackedBaselineAsync(database);
            await database.Database.ExecuteSqlRawAsync(
                "ALTER TABLE [platform].[Tenants] ADD CONSTRAINT [DF_Tenants_ResponseMinutes] DEFAULT (60) FOR [ResponseMinutes];");
            var user = new AppUser { Id = Guid.NewGuid(), UserName = "legacy-analyst" };
            var tenant = new Tenant { Name = "Legacy customer", ResponseMinutes = 45 };
            tenant.SchemaName = $"tenant_{tenant.Id:N}";
            var scope = new Scope { TenantId = tenant.Id, Name = "Legacy scope" };
            var customer = new DomainCustomer
            {
                FirstName = "Legacy",
                LastName = "Contact",
                Email = "legacy@example.test"
            };
            var assignment = new RoleAssignment { UserId = user.Id, TenantId = tenant.Id, ScopeId = scope.Id };
            var source = new ApiSource
            {
                TenantId = tenant.Id, ScopeId = scope.Id, Name = "Legacy SIEM", Hash = "legacy-test-hash", Prefix = "soc_legacy"
            };
            var platformAudit = new PlatformAudit
            {
                Actor = user.UserName, Action = "Legacy platform event", TenantId = tenant.Id, Target = source.Name
            };
            var organization = new DomainOrganization { Name = "Legacy organization" };
            var membership = new DomainCustomerOrganization { Customer = customer, Organization = organization };
            database.AddRange(user, tenant, scope, source, membership);
            await database.SaveChangesAsync();
            await database.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO [platform].[Audit] ([Id], [Actor], [Action], [TenantId], [Target], [CreatedAt]) VALUES ({platformAudit.Id}, {platformAudit.Actor}, {platformAudit.Action}, {platformAudit.TenantId}, {platformAudit.Target}, {platformAudit.CreatedAt})");
            await database.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO [platform].[Assignments] ([Id], [UserId], [TenantId], [ScopeId]) VALUES ({assignment.Id}, {user.Id}, {tenant.Id}, {scope.Id})");

            var tenantFactory = new TenantDbFactory(database.Database.GetConnectionString()!);
            await tenantFactory.ProvisionAsync(tenant);
            var audit = new TenantAudit
            {
                ScopeId = scope.Id, Actor = user.UserName, Action = "Legacy event", Target = "Original tenant audit target"
            };
            await using (var tenantDatabase = tenantFactory.Open(tenant))
            {
                tenantDatabase.Audit.Add(audit);
                await tenantDatabase.SaveChangesAsync();
            }

            var startupError = await Assert.ThrowsAsync<InvalidOperationException>(
                () => PlatformDomainBaseline.MigrateForStartupAsync(database));
            Assert.Contains("adopt-baseline", startupError.Message);
            Assert.Empty(await database.Database.GetAppliedMigrationsAsync());
            await PlatformDomainBaseline.AdoptAsync(database);
            await PlatformDomainBaseline.AdoptAsync(database);
            database.ChangeTracker.Clear();

            Assert.EndsWith("_" + BaselineName, Assert.Single(await database.Database.GetAppliedMigrationsAsync()));
            Assert.Equal(user.UserName, (await database.Users.IgnoreAutoIncludes().SingleAsync()).UserName);
            var storedTenant = await database.Tenants.SingleAsync();
            Assert.Equal((tenant.Id, tenant.Name, tenant.ResponseMinutes),
                (storedTenant.Id, storedTenant.Name, storedTenant.ResponseMinutes));
            Assert.Equal(tenant.Id, (await database.Scopes.SingleAsync()).TenantId);

            var storedAssignment = await database.Database.SqlQueryRaw<RoleAssignment>(
                "SELECT *, CAST(NULL AS nvarchar(30)) AS [Role], CAST(0 AS bit) AS [IsPrimary] FROM [platform].[Assignments]").SingleAsync();
            Assert.Equal((assignment.Id, user.Id, tenant.Id, scope.Id),
                (storedAssignment.Id, storedAssignment.UserId, storedAssignment.TenantId, storedAssignment.ScopeId));
            var storedSource = await database.Sources.SingleAsync();
            Assert.Equal((source.Id, source.Name, source.Hash, source.Prefix, tenant.Id, scope.Id),
                (storedSource.Id, storedSource.Name, storedSource.Hash, storedSource.Prefix, storedSource.TenantId, storedSource.ScopeId));

            var storedMembership = await database.CustomerOrganizations
                .Include(link => link.Customer).Include(link => link.Organization).SingleAsync();
            Assert.Equal((membership.CustomerOrgId, customer.CustomerId, customer.Email, organization.OrgId, organization.Name),
                (storedMembership.CustomerOrgId, storedMembership.CustomerId, storedMembership.Customer.Email,
                    storedMembership.organizationId, storedMembership.Organization.Name));

            await database.Database.MigrateAsync();
            var storedPlatformAudit = await database.Audit.SingleAsync();
            Assert.Null(storedPlatformAudit.Result);
            Assert.Equal((platformAudit.Id, platformAudit.Actor, platformAudit.Action, platformAudit.Target,
                    platformAudit.TenantId, platformAudit.CreatedAt),
                (storedPlatformAudit.Id, storedPlatformAudit.Actor, storedPlatformAudit.Action, storedPlatformAudit.Target,
                    storedPlatformAudit.TenantId, storedPlatformAudit.CreatedAt));
            await using var reopenedTenant = tenantFactory.Open(tenant);
            var storedAudit = await reopenedTenant.Audit.SingleAsync();
            Assert.Equal((audit.Id, audit.Actor, audit.Action, audit.Target, audit.ScopeId, audit.CreatedAt),
                (storedAudit.Id, storedAudit.Actor, storedAudit.Action, storedAudit.Target, storedAudit.ScopeId, storedAudit.CreatedAt));
        }
        finally
        {
            await database.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task AdoptionAddsDomainTablesToPlatformOnlyInstallation()
    {
        await using var database = OpenIsolatedDatabase();
        try
        {
            await CreateUntrackedBaselineAsync(database);
            var migrations = database.GetService<IMigrationsAssembly>();
            var baseline = Assert.Single(migrations.Migrations,
                migration => migration.Key.EndsWith("_" + BaselineName, StringComparison.Ordinal));
            var domainTableDrops = migrations.CreateMigration(baseline.Value, database.Database.ProviderName!)
                .DownOperations.OfType<DropTableOperation>().Where(table => table.Schema == "domain").ToArray();
            Assert.NotEmpty(domainTableDrops);
            foreach (var command in database.GetService<IMigrationsSqlGenerator>().Generate(domainTableDrops))
            {
                await database.Database.ExecuteSqlRawAsync(command.CommandText);
            }

            var user = new AppUser { Id = Guid.NewGuid(), UserName = "platform-only-analyst" };
            var tenant = new Tenant { Name = "Platform-only customer", SchemaName = "tenant_platform_only" };
            database.AddRange(user, tenant);
            await database.SaveChangesAsync();
            await database.Database.ExecuteSqlRawAsync(
                """
                ALTER TABLE [platform].[AspNetUsers] DROP COLUMN [DeletedAt];
                ALTER TABLE [platform].[Tenants] DROP COLUMN [ResponseMinutes];
                """);

            await PlatformDomainBaseline.AdoptAsync(database);
            database.ChangeTracker.Clear();

            Assert.EndsWith("_" + BaselineName, Assert.Single(await database.Database.GetAppliedMigrationsAsync()));
            var storedUser = await database.Users.IgnoreAutoIncludes().SingleAsync();
            Assert.Equal(user.Id, storedUser.Id);
            Assert.Null(storedUser.DeletedAt);
            var storedTenant = await database.Tenants.SingleAsync();
            Assert.Equal((tenant.Id, 60), (storedTenant.Id, storedTenant.ResponseMinutes));
            Assert.Empty(await database.Customers.ToListAsync());
        }
        finally
        {
            await database.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task AdoptionRejectsSchemaDriftBeforeWritingHistory()
    {
        await using var database = OpenIsolatedDatabase();
        try
        {
            await CreateUntrackedBaselineAsync(database);
            await database.Database.ExecuteSqlRawAsync(
                """
                ALTER TABLE [platform].[Tenants] ADD CONSTRAINT [DF_Tenants_ResponseMinutes] DEFAULT (90) FOR [ResponseMinutes];
                """);

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => PlatformDomainBaseline.AdoptAsync(database));

            Assert.Contains("wijkt af", exception.Message);
            Assert.Empty(await database.Database.GetAppliedMigrationsAsync());
        }
        finally
        {
            await database.Database.EnsureDeletedAsync();
        }
    }

    private static SocDbContext OpenIsolatedDatabase() =>
        OpenDatabase(SqlServerTestDatabase.CreateConnectionString());

    private static SocDbContext OpenDatabase(string connectionString) =>
        new(new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connectionString).Options);

    private static async Task CreateUntrackedBaselineAsync(SocDbContext database)
    {
        await database.GetService<IMigrator>().MigrateAsync(BaselineName);
        await database.Database.ExecuteSqlRawAsync("DROP TABLE [dbo].[__EFMigrationsHistory]");
    }
}
