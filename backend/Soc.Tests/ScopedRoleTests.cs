using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Soc.Business.Models;
using Soc.Business.Services;
using Soc.Data.Context;
using Soc.Data.Entities;

namespace Soc.Tests;

public sealed class ScopedRoleTests
{
    [SqlServerFact]
    public async Task UpgradePreservesIdentityAndAuthorizesRolesOnlyInTheirScope()
    {
        var options = new DbContextOptionsBuilder<SocDbContext>()
            .UseSqlServer(SqlServerTestDatabase.CreateConnectionString()).Options;
        await using var db = new SocDbContext(options);
        try
        {
            await db.GetService<IMigrator>().MigrateAsync("InitialPlatformAndDomain");
            const string password = "FictitiousTest2026!";
            var user = new AppUser
            {
                Id = Guid.NewGuid(),
                UserName = "legacy@example.test",
                Role = SocRoles.Accountmanager,
                SecurityStamp = "legacy-stamp",
                TwoFactorEnabled = true
            };
            await using var application = new IdentityApplication(db.Database.GetConnectionString()!);
            string recoveryCode = await CreateLegacyAccountAsync(application, user, password);
            var first = new Tenant { Name = "First", SchemaName = "tenant_first" };
            var second = new Tenant { Name = "Second", SchemaName = "tenant_second" };
            var firstScope = new Scope { TenantId = first.Id, Name = "First scope" };
            var otherFirstScope = new Scope { TenantId = first.Id, Name = "Second scope in first tenant" };
            var secondScope = new Scope { TenantId = second.Id, Name = "Second scope" };
            var firstAssignment = new RoleAssignment { UserId = user.Id, TenantId = first.Id, ScopeId = firstScope.Id };
            var secondAssignment = new RoleAssignment { UserId = user.Id, TenantId = second.Id, ScopeId = secondScope.Id };
            var oldAdmin = new AppUser { Id = Guid.NewGuid(), Role = SocRoles.Beheerder, UserName = "legacy-admin" };
            var unknown = new AppUser { Id = Guid.NewGuid(), Role = "Security Analyst", UserName = "legacy-unknown" };
            var source = new ApiSource { TenantId = first.Id, ScopeId = firstScope.Id, Name = "Legacy source", Hash = "fake-hash", Prefix = "soc_legacy" };
            db.AddRange(oldAdmin, unknown, first, second, firstScope, otherFirstScope, secondScope, source);
            await db.SaveChangesAsync();
            await AddLegacyAssignmentAsync(db, firstAssignment);
            await AddLegacyAssignmentAsync(db, secondAssignment);
            await AddLegacyAssignmentAsync(db, new RoleAssignment { UserId = unknown.Id, TenantId = first.Id, ScopeId = firstScope.Id });
            await db.GetService<IMigrator>().MigrateAsync("AddScopedRoles");
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO [platform].[ScopedRoles] ([AssignmentId], [Role]) VALUES ({firstAssignment.Id}, {SocRoles.Analist})");

            await PlatformDomainBaseline.MigrateForStartupAsync(db);
            await PlatformDomainBaseline.MigrateForStartupAsync(db);
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
            db.ChangeTracker.Clear();
            var account = await db.Users.SingleAsync(candidate => candidate.Id == user.Id);
            var migratedAdmin = await db.Users.SingleAsync(candidate => candidate.Id == oldAdmin.Id);
            Assert.True(RolePolicy.IsAdministrator(migratedAdmin));
            Assert.False(RolePolicy.CanReadAudit(migratedAdmin));
            Assert.Equal(user.Id, account.Id);
            Assert.Equal(user.SecurityStamp, account.SecurityStamp);
            Assert.Equal(user.Role, account.Role);
            Assert.Equal((user.Email, user.UserName), (account.Email, account.UserName));
            Assert.True(account.TwoFactorEnabled);
            Assert.Equal(user.PasswordHash, account.PasswordHash);
            await VerifyLoginAsync(application, user, password, recoveryCode);
            Assert.Equal(4, await db.Assignments.CountAsync());
            Assert.Equal(source.Id, (await db.Sources.SingleAsync()).Id);
            Assert.True(await db.Assignments.AnyAsync(assignment =>
                assignment.Id == secondAssignment.Id && assignment.TenantId == second.Id &&
                assignment.ScopeId == secondScope.Id));
            var policy = new RolePolicy(db);
            Assert.Empty(await policy.EffectiveRolesAsync(unknown, first.Id, firstScope.Id));
            Assert.False(await policy.AllowsAsync(migratedAdmin, first.Id, firstScope.Id, ScopePermission.ReadInvestigation));
            db.Assignments.Add(new RoleAssignment
            {
                UserId = account.Id,
                TenantId = second.Id,
                ScopeId = secondScope.Id,
                Role = SocRoles.SecurityCoordinator
            });
            await db.SaveChangesAsync();

            await Assert.ThrowsAsync<SqlException>(() => InsertGrantAsync(db, account.Id, first.Id, firstScope.Id, SocRoles.Analist));
            await Assert.ThrowsAsync<SqlException>(() => InsertGrantAsync(db, account.Id, second.Id, firstScope.Id, SocRoles.SystemOwner));
            await Assert.ThrowsAsync<SqlException>(() => InsertGrantAsync(db, account.Id, first.Id, firstScope.Id, "analist"));
            Assert.Equal(5, await db.Assignments.CountAsync());

            Assert.True(await policy.IsAnalystAsync(account, first.Id, firstScope.Id));
            Assert.Equal(new[] { SocRoles.Accountmanager, SocRoles.Analist },
                (await policy.EffectiveRolesAsync(account, first.Id, firstScope.Id)).Order());
            Assert.Equal(new[] { SocRoles.Accountmanager, SocRoles.SecurityCoordinator },
                (await policy.EffectiveRolesAsync(account, second.Id, secondScope.Id)).Order());
            Assert.False(await policy.IsAnalystAsync(account, second.Id, secondScope.Id));
            Assert.False(await policy.IsAnalystAsync(account, second.Id, firstScope.Id));
            Assert.False(await policy.IsAnalystAsync(account, first.Id, otherFirstScope.Id));
            Assert.False(await policy.IsAnalystAsync(account, Guid.Empty, firstScope.Id));
            Assert.True(await policy.AllowsAsync(account, second.Id, secondScope.Id, ScopePermission.PrioritizeTicket));
            Assert.False(await policy.AllowsAsync(account, first.Id, firstScope.Id, ScopePermission.PrioritizeTicket));
            Assert.False(RolePolicy.IsAdministrator(account));
            Assert.True(RolePolicy.RequiresTwoFactor(account, await policy.ScopedRolesAsync(account)));
            await InsertGrantAsync(db, migratedAdmin.Id, first.Id, firstScope.Id, SocRoles.Analist);
            Assert.True(await policy.AllowsAsync(migratedAdmin, first.Id, firstScope.Id, ScopePermission.ReadInvestigation));
            Assert.False(await policy.AllowsAsync(migratedAdmin, first.Id, otherFirstScope.Id, ScopePermission.ReadInvestigation));
            await db.Tenants.Where(tenant => tenant.Id == first.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(tenant => tenant.IsActive, false));
            Assert.Empty(await policy.EffectiveRolesAsync(account, first.Id, firstScope.Id));
            await db.Tenants.Where(tenant => tenant.Id == first.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(tenant => tenant.IsActive, true));
            account.IsActive = false;
            Assert.Empty(await policy.EffectiveRolesAsync(account, first.Id, firstScope.Id));
            account.IsActive = true;
            await db.Assignments.Where(assignment => assignment.UserId == account.Id &&
                assignment.ScopeId == firstScope.Id && assignment.Role == SocRoles.Analist).ExecuteDeleteAsync();
            Assert.False(await policy.IsAnalystAsync(account, first.Id, firstScope.Id));
            Assert.Contains(await policy.ScopedRolesAsync(account), grant => grant.Role == SocRoles.SecurityCoordinator);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    internal static async Task<string> CreateLegacyAccountAsync(
        IdentityApplication application, AppUser user, string password)
    {
        await using var scope = application.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<IUserStore<AppUser>>();
        user.Email = user.UserName;
        user.NormalizedUserName = user.UserName!.ToUpperInvariant();
        user.NormalizedEmail = user.NormalizedUserName;
        user.EmailConfirmed = true;
        user.SecurityStamp ??= Guid.NewGuid().ToString();
        user.PasswordHash = new PasswordHasher<AppUser>().HashPassword(user, password);
        Assert.True((await users.CreateAsync(user, CancellationToken.None)).Succeeded);
        await ((IUserAuthenticatorKeyStore<AppUser>)users)
            .SetAuthenticatorKeyAsync(user, "JBSWY3DPEHPK3PXP", CancellationToken.None);
        const string recoveryCode = "abcde-fghij";
        await ((IUserTwoFactorRecoveryCodeStore<AppUser>)users)
            .ReplaceCodesAsync(user, [recoveryCode], CancellationToken.None);
        Assert.True((await users.UpdateAsync(user, CancellationToken.None)).Succeeded);
        return recoveryCode;
    }

    private static Task AddLegacyAssignmentAsync(SocDbContext db, RoleAssignment assignment) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO [platform].[Assignments] ([Id], [UserId], [TenantId], [ScopeId]) VALUES ({assignment.Id}, {assignment.UserId}, {assignment.TenantId}, {assignment.ScopeId})");

    private static Task InsertGrantAsync(SocDbContext db, Guid userId, Guid tenantId, Guid scopeId, string role) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO [platform].[Assignments] ([Id], [UserId], [TenantId], [ScopeId], [Role], [IsPrimary]) VALUES ({Guid.NewGuid()}, {userId}, {tenantId}, {scopeId}, {role}, 0)");

    private static async Task VerifyLoginAsync(
        IdentityApplication application, AppUser user, string password, string recoveryCode)
    {
        using var client = application.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://soc.test")
        });
        var csrf = await client.GetFromJsonAsync<JsonElement>("/api/v1/auth/csrf");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf.GetProperty("token").GetString());
        using var passwordOnly = await client.PostAsJsonAsync("/api/v1/auth/login",
            new
            {
                username = user.UserName,
                password
            });
        Assert.Equal(HttpStatusCode.Unauthorized, passwordOnly.StatusCode);
        Assert.True((await passwordOnly.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("requiresTwoFactor").GetBoolean());
        using var verified = await client.PostAsJsonAsync("/api/v1/auth/2fa", new
        {
            code = recoveryCode
        });
        Assert.Equal(HttpStatusCode.OK, verified.StatusCode);
        var current = await client.GetFromJsonAsync<JsonElement>("/api/v1/auth/me");
        Assert.Equal(user.Id, current.GetProperty("id").GetGuid());
    }

    internal sealed class IdentityApplication : WebApplicationFactory<Program>
    {
        private const string CertificatePassword = "synthetic-role-test-password";
        private readonly DirectoryInfo testDirectory = Directory.CreateTempSubdirectory("soc-role-test");
        private readonly string connectionString;
        private readonly string certificatePath;

        public IdentityApplication(string connectionString)
        {
            this.connectionString = connectionString;
            certificatePath = Path.Combine(testDirectory.FullName, "key-encryption.pfx");
            using var rsa = RSA.Create(2048);
            var request = new CertificateRequest(
                "CN=soc-role-test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var certificate = request.CreateSelfSigned(
                DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddHours(1));
            File.WriteAllBytes(certificatePath, certificate.Export(X509ContentType.Pfx, CertificatePassword));
        }

        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["environment"] = "Production",
                    ["ConnectionStrings:Soc"] = connectionString,
                    ["AllowedHosts"] = "soc.test",
                    ["Demo:Enabled"] = "false",
                    ["ForwardedHeaders_Enabled"] = "false",
                    ["DataProtection:KeyPath"] = Path.Combine(testDirectory.FullName, "keys"),
                    ["DataProtection:KeyEncryptionCertificatePath"] = certificatePath,
                    ["DataProtection:KeyEncryptionCertificatePassword"] = CertificatePassword
                }));
            return base.CreateHost(builder);
        }

        protected override void Dispose(bool disposing)
        {
            try
            {
                base.Dispose(disposing);
            }
            finally
            {
                if (disposing)
                {
                    testDirectory.Delete(recursive: true);
                }
            }
        }
    }
}
