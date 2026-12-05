using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Soc.Data.Context;
using Soc.Data.Domain.Context;
using Soc.Data.Entities;
using DomainCustomer = Soc.Data.Domain.Entities.Customer;

namespace Soc.Tests;

public class PlatformDomainMigrationTests
{
    private const string SqlServerVariable = "SOC_SQL_TEST_CONNECTION";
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
            await database.Database.MigrateAsync();
            await database.Database.MigrateAsync();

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
    public async Task AdoptingLegacyDatabasePreservesRecordsInAllThreeSchemaTypes()
    {
        await using var database = OpenIsolatedDatabase();
        try
        {
            await database.Database.EnsureCreatedAsync();
            var user = new AppUser { Id = Guid.NewGuid(), UserName = "legacy-analyst" };
            var tenant = new Tenant { Name = "Legacy customer" };
            tenant.SchemaName = $"tenant_{tenant.Id:N}";
            var scope = new Scope { TenantId = tenant.Id, Name = "Legacy scope" };
            var customer = new DomainCustomer
            {
                FirstName = "Legacy",
                LastName = "Contact",
                Email = "legacy@example.test"
            };
            database.AddRange(user, tenant, scope, customer);
            await database.SaveChangesAsync();

            var tenantFactory = new TenantDbFactory(database.Database.GetConnectionString()!);
            await tenantFactory.ProvisionAsync(tenant);
            var audit = new TenantAudit { ScopeId = scope.Id, Actor = user.UserName, Action = "Legacy event" };
            await using (var tenantDatabase = tenantFactory.Open(tenant))
            {
                tenantDatabase.Audit.Add(audit);
                await tenantDatabase.SaveChangesAsync();
            }

            // This is the existing startup path for an EnsureCreated installation.
            await new DomainSchemaInitializer(database).InitializeAsync();
            Assert.Empty(await database.Database.GetAppliedMigrationsAsync());
            await PlatformDomainBaseline.AdoptAsync(database);
            await PlatformDomainBaseline.AdoptAsync(database);
            database.ChangeTracker.Clear();

            Assert.EndsWith("_" + BaselineName, Assert.Single(await database.Database.GetAppliedMigrationsAsync()));
            Assert.Equal(user.UserName, (await database.Users.SingleAsync()).UserName);
            Assert.Equal(tenant.Name, (await database.Tenants.SingleAsync()).Name);
            Assert.Equal(tenant.Id, (await database.Scopes.SingleAsync()).TenantId);
            Assert.Equal(customer.Email, (await database.Customers.SingleAsync()).Email);
            await using var reopenedTenant = tenantFactory.Open(tenant);
            Assert.Equal(audit.Id, (await reopenedTenant.Audit.SingleAsync()).Id);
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
            await database.Database.EnsureCreatedAsync();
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
            database.Users.Add(user);
            await database.SaveChangesAsync();

            await PlatformDomainBaseline.AdoptAsync(database);
            database.ChangeTracker.Clear();

            Assert.EndsWith("_" + BaselineName, Assert.Single(await database.Database.GetAppliedMigrationsAsync()));
            Assert.Equal(user.Id, (await database.Users.SingleAsync()).Id);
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
            await database.Database.EnsureCreatedAsync();
            await database.Database.ExecuteSqlRawAsync(
                "ALTER TABLE [domain].[Customers] ADD [UnexpectedColumn] int NULL;");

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

    private static SocDbContext OpenIsolatedDatabase()
    {
        var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable(SqlServerVariable)!)
        {
            InitialCatalog = $"SocMigrationTest_{Guid.NewGuid():N}",
            Pooling = false,
            AttachDBFilename = ""
        };

        return OpenDatabase(connection.ConnectionString);
    }

    private static SocDbContext OpenDatabase(string connectionString) =>
        new(new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connectionString).Options);

    private sealed class SqlServerFactAttribute : FactAttribute
    {
        public SqlServerFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(SqlServerVariable)))
                Skip = $"Set {SqlServerVariable} to run against a SQL Server test instance.";
        }
    }
}
