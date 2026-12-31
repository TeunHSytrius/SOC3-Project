using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Soc.Business.DTOs;
using Soc.Business.Models;
using Soc.Data.Context;
using Soc.Data.Entities;

namespace Soc.Tests;

public sealed class RoleAuthorizationIntegrationTests
{
    private const string Password = "ScopedRoleTest2026!";

    [SqlServerFact]
    public async Task WorkQueueAccess_FollowsEachRoleAfterIdentityLogin()
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        await using var db = new SocDbContext(new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options);
        try
        {
            await PlatformDomainBaseline.MigrateForStartupAsync(db);
            var factory = new TenantDbFactory(connection, useSharedTables: true);
            await factory.MigrateSharedStorageAsync(db);
            var tenant = new Tenant { Name = "Queue customer" };
            tenant.SchemaName = $"tenant_{tenant.Id:N}";
            var workspace = new Scope { TenantId = tenant.Id, Name = "Queue scope" };
            db.AddRange(tenant, workspace);
            await db.SaveChangesAsync();
            var cases = new (string Role, bool RequiresTwoFactor, HttpStatusCode Expected)[]
            {
                (SocRoles.Analist, true, HttpStatusCode.NoContent),
                (SocRoles.SeniorAnalist, true, HttpStatusCode.NoContent),
                (SocRoles.TicketIntakeOfficer, true, HttpStatusCode.Forbidden),
                (SocRoles.SecurityCoordinator, true, HttpStatusCode.NoContent),
                (SocRoles.SystemOwner, true, HttpStatusCode.NoContent),
                (SocRoles.SocTeamleider, true, HttpStatusCode.NoContent),
                (SocRoles.Beheerder, true, HttpStatusCode.NotFound),
                (SocRoles.Klant, false, HttpStatusCode.Forbidden),
                (SocRoles.Accountmanager, false, HttpStatusCode.Forbidden)
            };
            string path = $"/api/v1/me/access/{tenant.Id}/{workspace.Id}/work-queue";
            // Separate hosts keep each batch under the real authentication rate limit.
            foreach (var group in cases.Chunk(5))
            {
                await using var application = new ScopedRoleTests.IdentityApplication(connection);
                foreach (var scenario in group)
                {
                    var account = Account(Guid.NewGuid().ToString("N"), scenario.Role);
                    account.TwoFactorEnabled = scenario.RequiresTwoFactor;
                    if (scenario.Role == SocRoles.Beheerder)
                    {
                        account.PlatformRole = new PlatformRoleAssignment { UserId = account.Id };
                    }
                    string code = await ScopedRoleTests.CreateLegacyAccountAsync(application, account, Password);
                    if (account.PlatformRole is null)
                    {
                        db.Assignments.Add(new RoleAssignment
                        {
                            UserId = account.Id,
                            TenantId = tenant.Id,
                            ScopeId = workspace.Id,
                            Role = scenario.Role
                        });
                        await db.SaveChangesAsync();
                    }
                    using var client = Client(application);
                    Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
                    using var login = await Post(client, "auth/login", new
                    {
                        username = account.UserName,
                        password = Password
                    });
                    if (scenario.RequiresTwoFactor)
                    {
                        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
                        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
                        Assert.Equal(HttpStatusCode.OK, (await Post(client, "auth/2fa", new
                        {
                            code
                        })).StatusCode);
                    }
                    else
                    {
                        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
                    }
                    Assert.Equal(scenario.Expected, (await client.GetAsync(path)).StatusCode);
                    var current = await client.GetFromJsonAsync<JsonElement>("/api/v1/auth/me");
                    var scopes = current.GetProperty("permissions").GetProperty("workQueueScopes");
                    if (scenario.Expected == HttpStatusCode.NoContent)
                    {
                        var granted = Assert.Single(scopes.EnumerateArray());
                        Assert.Equal(tenant.Id, granted.GetProperty("tenantId").GetGuid());
                        Assert.Equal(workspace.Id, granted.GetProperty("scopeId").GetGuid());
                    }
                    else
                    {
                        Assert.Empty(scopes.EnumerateArray());
                    }
                }
            }
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task PlatformAccountWithoutTwoFactorCannotAccessProtectedEndpoints()
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        await using var db = new SocDbContext(new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options);
        try
        {
            await PlatformDomainBaseline.MigrateForStartupAsync(db);
            await using var application = new ScopedRoleTests.IdentityApplication(connection);
            var account = Account("platform-without-two-factor", SocRoles.Accountmanager);
            account.PlatformRole = new PlatformRoleAssignment { UserId = account.Id };
            await ScopedRoleTests.CreateLegacyAccountAsync(application, account, Password);

            using var client = Client(application);
            Assert.Equal(HttpStatusCode.OK, (await Post(client, "auth/login", new
            {
                username = account.UserName,
                password = Password
            })).StatusCode);
            var current = await client.GetFromJsonAsync<JsonElement>("/api/v1/auth/me");
            Assert.True(current.GetProperty("requiresTwoFactorSetup").GetBoolean());

            foreach (var endpoint in new[] { "users", "keys/scopes", "audit", "workqueue" })
            {
                Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/v1/{endpoint}")).StatusCode);
            }
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task CurrentAssignmentsProtectScopeManagementAndAuditEndpoints()
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        await using var db = new SocDbContext(new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options);
        try
        {
            await PlatformDomainBaseline.MigrateForStartupAsync(db);
            var factory = new TenantDbFactory(connection, useSharedTables: true);
            await factory.MigrateSharedStorageAsync(db);
            await using var application = new ScopedRoleTests.IdentityApplication(connection);
            var admin = Account("admin", SocRoles.Beheerder);
            admin.PlatformRole = new PlatformRoleAssignment { UserId = admin.Id };
            admin.TwoFactorEnabled = true;
            var adminCode = await ScopedRoleTests.CreateLegacyAccountAsync(application, admin, Password);
            var auditor = Account("auditor", SocRoles.Beheerder);
            auditor.PlatformRole = new PlatformRoleAssignment { UserId = auditor.Id };
            auditor.TwoFactorEnabled = true;
            var auditorCode = await ScopedRoleTests.CreateLegacyAccountAsync(application, auditor, Password);
            var viewer = Account("viewer", SocRoles.Accountmanager);
            await using (var scope = application.Services.CreateAsyncScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
                Assert.True((await users.CreateAsync(viewer, Password)).Succeeded);
            }

            var first = new Tenant { Name = "A" };
            first.SchemaName = $"tenant_{first.Id:N}";
            var second = new Tenant { Name = "B" };
            second.SchemaName = $"tenant_{second.Id:N}";
            var a1 = new Scope { TenantId = first.Id, Name = "A1" };
            var a2 = new Scope { TenantId = first.Id, Name = "A2" };
            var b1 = new Scope { TenantId = second.Id, Name = "B1" };
            db.AddRange(first, second, a1, a2, b1);
            db.Assignments.Add(new RoleAssignment
            {
                UserId = viewer.Id,
                TenantId = first.Id,
                ScopeId = a1.Id,
                Role = SocRoles.Accountmanager
            });
            await db.SaveChangesAsync();

            await factory.ProvisionAsync(first);
            await factory.ProvisionAsync(second);
            var visible = new Alert { ScopeId = a1.Id, Number = "OWN", OwnerId = admin.Id };
            var otherScope = new Alert { ScopeId = a2.Id, Number = "OTHER-SCOPE", OwnerId = admin.Id };
            var otherTenant = new Alert { ScopeId = b1.Id, Number = "OTHER-TENANT", OwnerId = admin.Id };
            await using (var tenantDb = factory.Open(first))
            {
                tenantDb.Alerts.AddRange(visible, otherScope);
                await tenantDb.SaveChangesAsync();
            }
            await using (var tenantDb = factory.Open(second))
            {
                tenantDb.Alerts.Add(otherTenant);
                await tenantDb.SaveChangesAsync();
            }

            using var adminClient = Client(application);
            using var auditorClient = Client(application);
            using var viewerClient = Client(application);
            Assert.Equal(HttpStatusCode.Unauthorized, (await viewerClient.GetAsync("/api/v1/users")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Post(adminClient, "auth/login", new
            {
                username = admin.UserName,
                password = Password
            })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await adminClient.GetAsync("/api/v1/users")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await adminClient.GetAsync("/api/v1/workqueue")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await adminClient.GetAsync("/api/v1/keys/scopes")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Post(adminClient, "auth/2fa", new
            {
                code = adminCode
            })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync("/api/v1/keys/scopes")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.GetAsync("/api/v1/workqueue")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync("/api/v1/users")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.GetAsync("/api/v1/audit")).StatusCode);
            Assert.Equal(3, (await adminClient.GetFromJsonAsync<JsonElement>("/api/v1/users/role-scopes")).GetArrayLength());

            Assert.Equal(HttpStatusCode.OK, (await Post(viewerClient, "auth/login", new
            {
                username = viewer.UserName,
                password = Password
            })).StatusCode);
            foreach (var endpoint in new[] { "users", "keys", "keys/scopes", "audit", "workqueue" })
            {
                Assert.Equal(HttpStatusCode.Forbidden, (await viewerClient.GetAsync($"/api/v1/{endpoint}")).StatusCode);
            }
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(viewerClient, "organizations", new
            {
                name = "Forbidden"
            })).StatusCode);
            var target = $"users/{viewer.Id}/scoped-roles";
            var initial = new ScopedRoleGrant(first.Id, a1.Id, SocRoles.Accountmanager);
            var analyst = initial with
            {
                Role = SocRoles.Analist
            };
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(viewerClient, target, new
            {
                grants = new[] { analyst }
            })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(viewerClient, $"users/{viewer.Id}/access",
                new
                {
                    role = SocRoles.Beheerder
                })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Post(adminClient, $"users/{admin.Id}/platform-role",
                new
                {
                    managePlatform = true,
                    canReadAudit = true
                })).StatusCode);
            foreach (var grants in new[]
            {
                new[] { initial, initial },
                new[] { initial with { Role = "analist" } },
                new[] { initial with { TenantId = second.Id } },
                new[] { initial with { ScopeId = Guid.Empty } }
            })
            {
                Assert.Equal(HttpStatusCode.BadRequest, (await Post(adminClient, target, new
                {
                    grants
                })).StatusCode);
            }
            Assert.Equal(SocRoles.Accountmanager, (await db.Assignments.AsNoTracking().SingleAsync()).Role);
            Assert.Equal(2, await db.PlatformRoleAssignments.CountAsync());
            Assert.Equal(2, await db.Tenants.CountAsync());

            string path = $"/api/v1/me/access/{first.Id}/{a1.Id}";
            string queue = $"{path}/work-queue";
            var access = await viewerClient.GetFromJsonAsync<JsonElement>(path);
            Assert.Contains("ReadReleasedInformation", access.GetProperty("permissions").EnumerateArray().Select(value => value.GetString()));
            Assert.Equal(HttpStatusCode.Forbidden, (await viewerClient.GetAsync("/api/v1/users/role-scopes")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await viewerClient.GetAsync(queue)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await viewerClient.GetAsync("/api/v1/workqueue")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await viewerClient.GetAsync($"/api/v1/me/access/{second.Id}/{b1.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await viewerClient.GetAsync($"/api/v1/me/access/{first.Id}/{a2.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await viewerClient.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Post(adminClient, target, new
            {
                grants = new[] { initial, analyst }
            })).StatusCode);
            Assert.Equal(2, await db.Assignments.CountAsync());
            var current = await viewerClient.GetFromJsonAsync<JsonElement>("/api/v1/auth/me");
            Assert.True(current.GetProperty("requiresTwoFactorSetup").GetBoolean());
            Assert.Empty(current.GetProperty("organizationIds").EnumerateArray());
            Assert.Empty(current.GetProperty("scopedRoles").EnumerateArray());
            Assert.Empty(current.GetProperty("permissions").GetProperty("workQueueScopes").EnumerateArray());
            Assert.Equal(HttpStatusCode.Forbidden, (await viewerClient.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await viewerClient.GetAsync(queue)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await viewerClient.GetAsync("/api/v1/workqueue")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Post(adminClient, target, new
            {
                grants = Array.Empty<ScopedRoleGrant>()
            })).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await viewerClient.GetAsync(path)).StatusCode);
            Assert.Empty(await db.Assignments.AsNoTracking().ToListAsync());

            Assert.Equal(HttpStatusCode.Unauthorized, (await Post(auditorClient, "auth/login", new
            {
                username = auditor.UserName,
                password = Password
            })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Post(auditorClient, "auth/2fa", new
            {
                code = auditorCode
            })).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await adminClient.GetAsync(queue)).StatusCode);
            string adminGrants = $"users/{admin.Id}/scoped-roles";
            var otherCustomer = new ScopedRoleGrant(second.Id, b1.Id, SocRoles.Accountmanager);
            Assert.Equal(HttpStatusCode.OK, (await Post(auditorClient, adminGrants,
                new
                {
                    grants = new[] { analyst, otherCustomer }
                })).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await adminClient.GetAsync(queue)).StatusCode);
            var workQueue = await adminClient.GetFromJsonAsync<JsonElement>("/api/v1/workqueue");
            Assert.Equal(visible.Id, Assert.Single(workQueue.GetProperty("items").EnumerateArray())
                .GetProperty("id").GetGuid());
            Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync($"/api/v1/workqueue/{first.Id}/{visible.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await adminClient.GetAsync($"/api/v1/workqueue/{first.Id}/{otherScope.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await adminClient.GetAsync($"/api/v1/workqueue/{second.Id}/{otherTenant.Id}")).StatusCode);
            var scopeAccess = await adminClient.GetFromJsonAsync<JsonElement>(path);
            Assert.Contains("ViewWorkQueue", scopeAccess.GetProperty("permissions").EnumerateArray().Select(value => value.GetString()));
            var adminAccess = await adminClient.GetFromJsonAsync<JsonElement>("/api/v1/auth/me");
            var queueScopes = adminAccess.GetProperty("permissions").GetProperty("workQueueScopes");
            Assert.Equal(a1.Id, Assert.Single(queueScopes.EnumerateArray()).GetProperty("scopeId").GetGuid());
            Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.GetAsync($"/api/v1/me/access/{second.Id}/{b1.Id}/work-queue")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await adminClient.GetAsync($"/api/v1/me/access/{first.Id}/{a2.Id}/work-queue")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Post(auditorClient, adminGrants,
                new
                {
                    grants = new[] { initial, otherCustomer }
                })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.GetAsync(queue)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.GetAsync("/api/v1/workqueue")).StatusCode);
            string auditGrant = $"users/{auditor.Id}/platform-role";
            Assert.Equal(HttpStatusCode.Forbidden, (await auditorClient.GetAsync("/api/v1/audit")).StatusCode);
            var enableAudit = new
            {
                managePlatform = true,
                canReadAudit = true
            };
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(adminClient, auditGrant, enableAudit)).StatusCode);
            Assert.False(await db.PlatformRoleAssignments.AnyAsync(role => role.CanReadAudit));
            var bootstrap = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "BootstrapAudit.sql"));
            async Task Provision(Guid id)
            {
                await db.Database.OpenConnectionAsync();
                try
                {
                    await db.Database.ExecuteSqlInterpolatedAsync(
                        $"EXEC sys.sp_set_session_context @key=N'SOC.AuditUserId', @value={id};");
                    await db.Database.ExecuteSqlRawAsync(bootstrap);
                }
                finally
                {
                    await db.Database.CloseConnectionAsync();
                }
            }
            var invalid = await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => Provision(viewer.Id));
            Assert.Equal(51004, invalid.Number);
            await Provision(admin.Id);
            var duplicate = await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => Provision(auditor.Id));
            Assert.Equal(51003, duplicate.Number);
            Assert.Equal(1, await db.Audit.CountAsync(entry => entry.Action == "Eerste auditbevoegdheid ingericht"));
            Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync("/api/v1/audit")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Post(adminClient, auditGrant, new
            {
                managePlatform = true,
                canReadAudit = true
            })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await auditorClient.GetAsync("/api/v1/audit")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Post(adminClient, auditGrant, new
            {
                managePlatform = true,
                canReadAudit = false
            })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await auditorClient.GetAsync("/api/v1/audit")).StatusCode);
            Assert.Equal(2, await db.Audit.CountAsync(entry => entry.Action == "Platformrechten gewijzigd"));
            var adminPath = $"users/{admin.Id}";
            var revoke = new
            {
                managePlatform = false,
                canReadAudit = false
            };
            var change = new
            {
                name = "Changed",
                email = admin.Email,
                role = SocRoles.Accountmanager,
                organizationIds = new[] { first.Id },
                isActive = true
            };
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(auditorClient, $"{adminPath}/platform-role", revoke)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(auditorClient, $"{adminPath}/platform-role",
                new
                {
                    managePlatform = true,
                    canReadAudit = false
                })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(auditorClient, $"{adminPath}/access", change)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(auditorClient, adminPath, change, HttpMethod.Patch)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(auditorClient, adminPath,
                new
                {
                    name = "Admin",
                    email = admin.Email,
                    role = admin.Role,
                    organizationIds = Array.Empty<Guid>(),
                    isActive = false
                }, HttpMethod.Patch)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(auditorClient, $"{adminPath}/remove", new
            {
            })).StatusCode);
            Assert.True(await db.Users.AnyAsync(user => user.Id == admin.Id && user.IsActive && user.PlatformRole!.CanReadAudit));
            Assert.Equal(2, await db.Audit.CountAsync(entry => entry.Action == "Platformrechten gewijzigd"));
            Assert.Equal(HttpStatusCode.OK, (await Post(adminClient, auditGrant, enableAudit)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Post(auditorClient, $"users/{admin.Id}/platform-role",
                new
                {
                    managePlatform = false,
                    canReadAudit = false
                })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.GetAsync("/api/v1/keys/scopes")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(adminClient, "keys",
                new
                {
                    tenantId = first.Id,
                    scopeId = a1.Id,
                    name = "Forbidden"
                })).StatusCode);
            Assert.Empty(await db.Sources.ToListAsync());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task ProfileKeepsExplicitRolesAndBothRoleChangeRoutesRevokeLiveAccess()
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        await using var db = new SocDbContext(new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options);
        try
        {
            await PlatformDomainBaseline.MigrateForStartupAsync(db);
            var factory = new TenantDbFactory(connection, useSharedTables: true);
            await factory.MigrateSharedStorageAsync(db);
            await using var app = new ScopedRoleTests.IdentityApplication(connection);
            var tenant = new Tenant { Name = "Customer" };
            tenant.SchemaName = $"tenant_{tenant.Id:N}";
            var scope = new Scope { TenantId = tenant.Id, Name = "Algemeen" };
            db.AddRange(tenant, scope);
            await db.SaveChangesAsync();
            await factory.ProvisionAsync(tenant);
            var admin = Account("manager", SocRoles.Beheerder);
            admin.PlatformRole = new PlatformRoleAssignment { UserId = admin.Id };
            using var manager = await LoginAsync(app, admin);
            foreach (var method in new[] { HttpMethod.Patch, HttpMethod.Post })
            {
                var analyst = Account($"analyst-{method.Method}", SocRoles.Analist);
                using var client = await LoginAsync(app, analyst);
                var path = $"users/{analyst.Id}";
                if (method == HttpMethod.Patch)
                {
                    Assert.Equal(HttpStatusCode.OK, (await Post(manager, $"{path}/access", new
                    {
                        role = SocRoles.Analist,
                        organizationIds = new[] { tenant.Id }
                    })).StatusCode);
                }
                var grant = new ScopedRoleGrant(tenant.Id, scope.Id, SocRoles.Analist);
                var grants = new[] { grant, grant with { Role = SocRoles.SeniorAnalist } };
                Assert.Equal(HttpStatusCode.OK, (await Post(manager, $"{path}/scoped-roles", new
                {
                    grants
                })).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await Post(manager, $"{path}/platform-role", new
                {
                    managePlatform = true,
                    canReadAudit = false
                })).StatusCode);
                var profile = new
                {
                    name = "Renamed",
                    email = analyst.Email,
                    role = analyst.Role,
                    organizationIds = new[] { tenant.Id },
                    isActive = true
                };
                Assert.Equal(HttpStatusCode.OK, (await Post(manager, path, profile, HttpMethod.Patch)).StatusCode);
                Assert.Equal(2, await db.Assignments.CountAsync(item => item.UserId == analyst.Id));
                Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/users")).StatusCode);
                var access = $"/api/v1/me/access/{tenant.Id}/{scope.Id}/work-queue";
                Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync(access)).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/workqueue")).StatusCode);
                var customer = new
                {
                    profile.name,
                    profile.email,
                    role = SocRoles.Klant,
                    profile.organizationIds,
                    profile.isActive
                };
                var route = method == HttpMethod.Post ? $"{path}/access" : path;
                Assert.Equal(HttpStatusCode.OK, (await Post(manager, route, customer, method)).StatusCode);
                var remaining = await db.Assignments.AsNoTracking().SingleAsync(item => item.UserId == analyst.Id);
                Assert.Equal((scope.Id, SocRoles.Klant), (remaining.ScopeId, remaining.Role));
                Assert.False(await db.PlatformRoleAssignments.AnyAsync(item => item.UserId == analyst.Id));
                Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/users")).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(access)).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/workqueue")).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/v1/workqueue/{tenant.Id}/{Guid.NewGuid()}")).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await Post(client, $"{path}/scoped-roles", new
                {
                    grants
                })).StatusCode);
            }
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task ConcurrentRevocationsLeaveOneActiveAdministrator()
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        await using var db = new SocDbContext(new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options);
        try
        {
            await PlatformDomainBaseline.MigrateForStartupAsync(db);
            await using var app = new ScopedRoleTests.IdentityApplication(connection);
            var first = Account("first", SocRoles.Beheerder);
            var second = Account("second", SocRoles.Beheerder);
            first.PlatformRole = new PlatformRoleAssignment { UserId = first.Id };
            second.PlatformRole = new PlatformRoleAssignment { UserId = second.Id };
            using var a = await LoginAsync(app, first);
            using var b = await LoginAsync(app, second);
            var revoke = new
            {
                managePlatform = false,
                canReadAudit = false
            };
            var results = await Task.WhenAll(Post(a, $"users/{second.Id}/platform-role", revoke),
                Post(b, $"users/{first.Id}/platform-role", revoke));
            Assert.Single(results, response => response.StatusCode == HttpStatusCode.OK);
            Assert.Single(results, response => response.StatusCode == HttpStatusCode.Forbidden);
            Assert.Equal(1, await db.Users.CountAsync(user => user.IsActive && user.PlatformRole != null));
            Assert.Equal(1, await db.Audit.CountAsync(entry => entry.Action == "Platformrechten gewijzigd"));
            var remaining = await db.PlatformRoleAssignments.SingleAsync();
            var actor = remaining.UserId == first.Id ? a : b;
            var path = $"users/{remaining.UserId}";
            Assert.Equal(HttpStatusCode.BadRequest, (await Post(actor, $"{path}/platform-role", revoke)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Post(actor, $"{path}/remove", new
            {
            })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Post(actor, $"{path}/access", new
            {
                role = SocRoles.Analist
            })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Post(actor, path, new
            {
                isActive = false
            }, HttpMethod.Patch)).StatusCode);
            Assert.Equal(1, await db.PlatformRoleAssignments.CountAsync());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    private static async Task<HttpClient> LoginAsync(ScopedRoleTests.IdentityApplication app, AppUser user)
    {
        user.TwoFactorEnabled = true;
        var code = await ScopedRoleTests.CreateLegacyAccountAsync(app, user, Password);
        var client = Client(app);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post(client, "auth/login", new
        {
            username = user.UserName,
            password = Password
        })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post(client, "auth/2fa", new
        {
            code
        })).StatusCode);
        return client;
    }

    private static AppUser Account(string name, string role) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Role = role,
        UserName = $"{name}@example.test",
        Email = $"{name}@example.test",
        EmailConfirmed = true
    };

    private static HttpClient Client(WebApplicationFactory<Program> application) =>
        application.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://soc.test") });

    private static async Task<HttpResponseMessage> Post(HttpClient client, string path, object payload, HttpMethod? method = null)
    {
        var csrf = await client.GetFromJsonAsync<JsonElement>("/api/v1/auth/csrf");
        using var request = new HttpRequestMessage(method ?? HttpMethod.Post, $"/api/v1/{path}");
        request.Headers.Add("X-CSRF-TOKEN", csrf.GetProperty("token").GetString());
        request.Content = JsonContent.Create(payload);
        return await client.SendAsync(request);
    }
}
