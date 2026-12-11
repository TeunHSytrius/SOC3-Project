using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Soc.Api.Security;
using Soc.Business.DTOs;
using Soc.Business.Services;
using Soc.Data.Context;
using Soc.Data.Entities;

namespace Soc.Tests;

public sealed class PlatformAuditIntegrationTests
{
    private const string SqlServerVariable = "SOC_SQL_TEST_CONNECTION";

    [SqlServerFact]
    public async Task CreateOrganization_RollsBackWhenAuditFails()
    {
        await RunInIsolatedDatabaseAsync(async services =>
        {
            await using var scope = services.CreateAsyncScope();

            var database = scope.ServiceProvider
                .GetRequiredService<SocDbContext>();

            var organizations = scope.ServiceProvider
                .GetRequiredService<OrganizationService>();

            var administrator = await CreateAdministratorAsync(
                scope.ServiceProvider);

            var existingOrganization = await organizations.CreateOrganization(
                administrator,
                new CreateOrganizationRequest
                {
                    Name = "Existing organization"
                });

            var existingAudit = await database.Audit
                .AsNoTracking()
                .SingleAsync();

            var originalSchemas = await GetTenantSchemasAsync(database);

            Assert.Contains(
                existingOrganization.SchemaName,
                originalSchemas);

            Assert.Equal(
                administrator.Id.ToString(),
                existingAudit.Actor);

            // Preserve existing records while rejecting new creation audits.
            await database.Database.ExecuteSqlRawAsync(
                """
                ALTER TABLE [platform].[Audit]
                WITH NOCHECK
                ADD CONSTRAINT [CK_Test_BlockAuditInsert]
                CHECK ([Action] <> N'Klant aangemaakt');
                """);

            var exception = await Assert.ThrowsAsync<DbUpdateException>(
                () => organizations.CreateOrganization(
                    administrator,
                    new CreateOrganizationRequest
                    {
                        Name = "Failed organization"
                    }));

            AssertAuditConstraintFailure(exception);

            await using var verificationScope =
                services.CreateAsyncScope();

            var verificationDatabase = verificationScope.ServiceProvider
                .GetRequiredService<SocDbContext>();

            var storedOrganization = Assert.Single(
                await verificationDatabase.Tenants.ToListAsync());

            Assert.Equal(
                existingOrganization.Id,
                storedOrganization.Id);

            var storedScope = Assert.Single(
                await verificationDatabase.Scopes.ToListAsync());

            Assert.Equal(
                existingOrganization.Id,
                storedScope.TenantId);

            var storedAudit = Assert.Single(
                await verificationDatabase.Audit.ToListAsync());

            AssertAuditUnchanged(existingAudit, storedAudit);

            var currentSchemas = await GetTenantSchemasAsync(
                verificationDatabase);

            Assert.Equal(originalSchemas, currentSchemas);
        });
    }

    [SqlServerFact]
    public async Task CreateUser_RollsBackWhenAuditFails()
    {
        await RunInIsolatedDatabaseAsync(async services =>
        {
            await using var scope = services.CreateAsyncScope();

            var database = scope.ServiceProvider
                .GetRequiredService<SocDbContext>();

            var organizations = scope.ServiceProvider
                .GetRequiredService<OrganizationService>();

            var userManagement = scope.ServiceProvider
                .GetRequiredService<UserManagementService>();

            var administrator = await CreateAdministratorAsync(
                scope.ServiceProvider);

            var organization = await organizations.CreateOrganization(
                administrator,
                new CreateOrganizationRequest
                {
                    Name = "Audit test organization"
                });

            var existingAudit = await database.Audit
                .AsNoTracking()
                .SingleAsync();

            await database.Database.ExecuteSqlRawAsync(
                """
                ALTER TABLE [platform].[Audit]
                ADD CONSTRAINT [CK_Test_BlockAuditInsert]
                CHECK ([Action] <> N'Gebruiker aangemaakt');
                """);

            var input = new CreateUserRequest
            {
                Name = "Failed user",
                Email = "failed-user@example.test",
                Password = "AuditTest2026!",
                Role = "Klant",
                OrganizationIds = [organization.Id]
            };

            var exception = await Assert.ThrowsAsync<DbUpdateException>(
                () => userManagement.CreateUser(
                    administrator,
                    input));

            AssertAuditConstraintFailure(exception);

            await using var verificationScope =
                services.CreateAsyncScope();

            var verificationDatabase = verificationScope.ServiceProvider
                .GetRequiredService<SocDbContext>();

            var storedUser = Assert.Single(
                await verificationDatabase.Users.ToListAsync());

            Assert.Equal(administrator.Id, storedUser.Id);

            Assert.False(
                await verificationDatabase.Users.AnyAsync(user =>
                    user.Email == input.Email));

            Assert.Empty(
                await verificationDatabase.Assignments.ToListAsync());

            var storedAudit = Assert.Single(
                await verificationDatabase.Audit.ToListAsync());

            AssertAuditUnchanged(existingAudit, storedAudit);
        });
    }

    private static async Task<AppUser> CreateAdministratorAsync(
        IServiceProvider services)
    {
        var users = services.GetRequiredService<UserManager<AppUser>>();

        var administrator = new AppUser
        {
            Id = Guid.NewGuid(),
            Name = "Audit administrator",
            UserName = "audit-admin@example.test",
            Email = "audit-admin@example.test",
            EmailConfirmed = true,
            Role = "Beheerder",
            IsActive = true
        };

        administrator.PlatformRole = new PlatformRoleAssignment { UserId = administrator.Id, CanReadAudit = true };
        var result = await users.CreateAsync(administrator);

        Assert.True(
            result.Succeeded,
            string.Join(" ", result.Errors.Select(error =>
                error.Description)));

        return administrator;
    }

    private static void AssertAuditConstraintFailure(
        DbUpdateException exception)
    {
        var sqlException = Assert.IsType<SqlException>(
            exception.InnerException);

        Assert.Equal(547, sqlException.Number);

        Assert.Contains(
            "CK_Test_BlockAuditInsert",
            sqlException.Message);
    }

    private static void AssertAuditUnchanged(
        PlatformAudit expected,
        PlatformAudit actual)
    {
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.Actor, actual.Actor);
        Assert.Equal(expected.Action, actual.Action);
        Assert.Equal(expected.Target, actual.Target);
        Assert.Equal(expected.TenantId, actual.TenantId);
        Assert.Equal(expected.CreatedAt, actual.CreatedAt);
    }

    private static async Task<string[]> GetTenantSchemasAsync(
        SocDbContext database)
    {
        var schemas = await database.Database.SqlQueryRaw<string>(
            """
            SELECT name AS [Value]
            FROM sys.schemas
            WHERE name LIKE N'tenant[_]%'
            """).ToListAsync();

        return schemas
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
    }

    private static async Task RunInIsolatedDatabaseAsync(
        Func<IServiceProvider, Task> test)
    {
        var connection = new SqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable(SqlServerVariable)!)
        {
            InitialCatalog = $"SocAuditTest_{Guid.NewGuid():N}",
            Pooling = false,
            AttachDBFilename = ""
        };

        var connectionString = connection.ConnectionString;

        var registrations = new ServiceCollection();

        registrations.AddLogging();

        registrations.AddSingleton<IConfiguration>(
            new ConfigurationBuilder().Build());

        registrations.AddDataProtection()
            .UseEphemeralDataProtectionProvider();

        registrations.AddDbContext<SocDbContext>(options =>
            options.UseSqlServer(connectionString));

        registrations.AddSingleton(
            new TenantDbFactory(connectionString));

        registrations.AddIdentityCore<AppUser>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Password.RequiredLength = 8;
            options.Password.RequireNonAlphanumeric = true;
        })
        .AddRoles<IdentityRole<Guid>>()
        .AddEntityFrameworkStores<SocDbContext>();

        registrations.AddScoped<
            IUserStore<AppUser>,
            ProtectedUserStore>();

        registrations.AddScoped<SocService>();
        registrations.AddScoped<OrganizationService>();
        registrations.AddScoped<UserManagementService>();

        await using var services =
            registrations.BuildServiceProvider();

        var options = new DbContextOptionsBuilder<SocDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        await using var database = new SocDbContext(options);

        try
        {
            await PlatformDomainBaseline.MigrateForStartupAsync(database);

            await test(services);
        }
        finally
        {
            await database.Database.EnsureDeletedAsync();
        }
    }

    private sealed class SqlServerFactAttribute : FactAttribute
    {
        public SqlServerFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(SqlServerVariable)))
            {
                Skip =
                    $"Set {SqlServerVariable} to run against a SQL Server test instance.";
            }
        }
    }
}
