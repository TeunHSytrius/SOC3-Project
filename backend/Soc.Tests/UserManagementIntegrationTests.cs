using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Text.Encodings.Web;
using Soc.Business.Security;
using Soc.Business.Services;
using Soc.Data.Context;
using Soc.Data.Entities;

namespace Soc.Tests;

public sealed class UserManagementIntegrationTests
{
    [SqlServerFact]
    public async Task UserManagement_UpdatesAndDeactivatesAccountWithoutLosingSessionOrHistory()
    {
        var connection = await CreateDatabaseAsync();
        try
        {
            await using var application = new ManagementApiApplication(connection);
            await using var scope = application.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<SocDbContext>();
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var administrator = await CreateUserAsync(
                manager,
                "Management administrator",
                "management-admin@example.test",
                "Beheerder",
                twoFactorEnabled: true);
            var (tenant, scopeRecord) = await SeedTenantAsync(database, "User lifecycle tenant");
            var originalAudit = new PlatformAudit
            {
                Actor = "fixture",
                Action = "Historische gebruikersaudit",
                TenantId = tenant.Id,
                Target = "retained"
            };
            database.Audit.Add(originalAudit);
            await database.SaveChangesAsync();

            using var administratorClient = CreateTestClient(application, administrator.Id);
            await AddCsrfTokenAsync(administratorClient);

            Assert.Equal(
                HttpStatusCode.OK,
                (await administratorClient.GetAsync("/api/v1/users")).StatusCode);

            var createTarget = await administratorClient.PostAsJsonAsync(
                "/api/v1/users",
                new
                {
                    name = "Customer account",
                    email = "customer@example.test",
                    password = "CustomerPass2026!",
                    role = "Klant",
                    organizationIds = new[] { tenant.Id }
                });
            Assert.Equal(HttpStatusCode.Created, createTarget.StatusCode);
            var targetResponse = await createTarget.Content.ReadAsStringAsync();
            using var targetJson = JsonDocument.Parse(targetResponse);
            var targetId = targetJson.RootElement.GetProperty("id").GetGuid();
            Assert.DoesNotContain("CustomerPass2026!", targetResponse);
            Assert.DoesNotContain("passwordHash", targetResponse, StringComparison.OrdinalIgnoreCase);

            var createOther = await administratorClient.PostAsJsonAsync(
                "/api/v1/users",
                new
                {
                    name = "Other customer",
                    email = "other-customer@example.test",
                    password = "OtherPass2026!",
                    role = "Klant",
                    organizationIds = new[] { tenant.Id }
                });
            Assert.Equal(HttpStatusCode.Created, createOther.StatusCode);
            using var otherJson = JsonDocument.Parse(await createOther.Content.ReadAsStringAsync());
            var otherId = otherJson.RootElement.GetProperty("id").GetGuid();

            using (var validationResponse = await administratorClient.PostAsJsonAsync(
                "/api/v1/users",
                new
                {
                    name = "Invalid email",
                    email = "not-an-email",
                    password = "CustomerPass2026!",
                    role = "Klant",
                    organizationIds = new[] { tenant.Id }
                }))
            {
                Assert.Equal(HttpStatusCode.BadRequest, validationResponse.StatusCode);
            }

            using (var roleResponse = await administratorClient.PostAsJsonAsync(
                "/api/v1/users",
                new
                {
                    name = "Unknown role",
                    email = "unknown-role@example.test",
                    password = "CustomerPass2026!",
                    role = "Security Analyst",
                    organizationIds = new[] { tenant.Id }
                }))
            {
                Assert.Equal(HttpStatusCode.BadRequest, roleResponse.StatusCode);
            }

            using (var duplicateResponse = await administratorClient.PostAsJsonAsync(
                "/api/v1/users",
                new
                {
                    name = "Duplicate account",
                    email = "customer@example.test",
                    password = "CustomerPass2026!",
                    role = "Klant",
                    organizationIds = new[] { tenant.Id }
                }))
            {
                Assert.Equal(HttpStatusCode.BadRequest, duplicateResponse.StatusCode);
            }

            using (var duplicateUpdateResponse = await administratorClient.PatchAsJsonAsync(
                $"/api/v1/users/{targetId}",
                new
                {
                    name = "Duplicate email",
                    email = "other-customer@example.test",
                    role = "Klant",
                    organizationIds = new[] { tenant.Id },
                    isActive = true
                }))
            {
                Assert.Equal(HttpStatusCode.Conflict, duplicateUpdateResponse.StatusCode);
            }

            var target = await manager.FindByIdAsync(targetId.ToString())
                ?? throw new InvalidOperationException("Created user was not persisted.");
            var other = await manager.FindByIdAsync(otherId.ToString())
                ?? throw new InvalidOperationException("Second user was not persisted.");
            var originalPasswordHash = target.PasswordHash;
            var originalSecurityStamp = await manager.GetSecurityStampAsync(target);
            var originalAssignment = await database.Assignments
                .SingleAsync(assignment => assignment.UserId == targetId);

            using var targetClient = application.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });
            await LoginAsync(targetClient, "customer@example.test", "CustomerPass2026!");
            Assert.Equal(
                HttpStatusCode.OK,
                (await targetClient.GetAsync("/api/v1/auth/me")).StatusCode);

            using var otherClient = application.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });
            await LoginAsync(otherClient, "other-customer@example.test", "OtherPass2026!");
            Assert.Equal(
                HttpStatusCode.OK,
                (await otherClient.GetAsync("/api/v1/auth/me")).StatusCode);

            var resetAuthenticatorKey = await manager.ResetAuthenticatorKeyAsync(target);
            Assert.True(resetAuthenticatorKey.Succeeded);
            var authenticatorKey = await manager.GetAuthenticatorKeyAsync(target);
            Assert.False(string.IsNullOrWhiteSpace(authenticatorKey));
            var enableTwoFactor = await manager.SetTwoFactorEnabledAsync(target, true);
            Assert.True(enableTwoFactor.Succeeded);
            var recoveryCodes = await manager.GenerateNewTwoFactorRecoveryCodesAsync(target, 5);
            Assert.NotNull(recoveryCodes);
            var recoveryCodeList = recoveryCodes!.ToArray();
            Assert.Equal(5, recoveryCodeList.Length);

            using var updateResponse = await administratorClient.PatchAsJsonAsync(
                $"/api/v1/users/{targetId}",
                new
                {
                    name = "Updated customer",
                    email = "customer@example.test",
                    role = "Klant",
                    organizationIds = new[] { tenant.Id },
                    isActive = false,
                    password = (string?)null
                });
            var updateBody = await updateResponse.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
            Assert.DoesNotContain("CustomerPass2026!", updateBody);
            Assert.DoesNotContain(originalPasswordHash!, updateBody);
            Assert.DoesNotContain("passwordHash", updateBody, StringComparison.OrdinalIgnoreCase);

            using var expiredSessionResponse = await targetClient.GetAsync("/api/v1/auth/me");
            Assert.Equal(HttpStatusCode.Unauthorized, expiredSessionResponse.StatusCode);
            using var retainedAssignmentAccess = await targetClient.GetAsync(
                $"/api/v1/organizations/{tenant.Id}");
            Assert.Equal(HttpStatusCode.Unauthorized, retainedAssignmentAccess.StatusCode);

            using var loginAgainClient = application.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });
            await AddCsrfTokenAsync(loginAgainClient);
            using var loginAgain = await loginAgainClient.PostAsJsonAsync(
                "/api/v1/auth/login",
                new
                {
                    username = "customer@example.test",
                    password = "CustomerPass2026!"
                });
            Assert.Equal(HttpStatusCode.Unauthorized, loginAgain.StatusCode);

            using var removeResponse = await administratorClient.PostAsync(
                $"/api/v1/users/{targetId}/remove",
                content: null);
            Assert.Equal(HttpStatusCode.OK, removeResponse.StatusCode);
            var removeBody = await removeResponse.Content.ReadAsStringAsync();
            Assert.DoesNotContain("CustomerPass2026!", removeBody);

            Assert.Equal(
                HttpStatusCode.OK,
                (await otherClient.GetAsync("/api/v1/auth/me")).StatusCode);

            await using var verificationScope = application.Services.CreateAsyncScope();
            var verificationDb = verificationScope.ServiceProvider.GetRequiredService<SocDbContext>();
            var verificationManager =
                verificationScope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var storedUser = await verificationDb.Users.SingleAsync(user => user.Id == targetId);
            var storedAssignment = await verificationDb.Assignments
                .SingleAsync(assignment => assignment.UserId == targetId);
            var audit = await verificationDb.Audit
                .AsNoTracking()
                .Where(entry => entry.TenantId == tenant.Id)
                .ToListAsync();

            Assert.Equal("Updated customer", storedUser.Name);
            Assert.False(storedUser.IsActive);
            Assert.NotNull(storedUser.DeletedAt);
            Assert.Equal(originalPasswordHash, storedUser.PasswordHash);
            Assert.True(storedUser.TwoFactorEnabled);
            Assert.Equal(authenticatorKey, await verificationManager.GetAuthenticatorKeyAsync(storedUser));
            Assert.Equal(recoveryCodeList.Length, await verificationManager.CountRecoveryCodesAsync(storedUser));
            Assert.Equal(originalAssignment.Id, storedAssignment.Id);
            Assert.Equal(scopeRecord.Id, storedAssignment.ScopeId);
            Assert.Equal(tenant.Id, storedAssignment.TenantId);
            Assert.NotEqual(originalSecurityStamp, storedUser.SecurityStamp);
            Assert.Contains(audit, entry => entry.Id == originalAudit.Id);
            Assert.Contains(audit, entry =>
                entry.Actor == administrator.Id.ToString() &&
                entry.Action == "Gebruiker gedeactiveerd" &&
                entry.Target == targetId.ToString());
            Assert.Contains(audit, entry =>
                entry.Actor == administrator.Id.ToString() &&
                entry.Action == "Gebruiker verwijderd" &&
                entry.Target == targetId.ToString());
            Assert.DoesNotContain(
                "CustomerPass2026!",
                JsonSerializer.Serialize(audit));
            Assert.DoesNotContain(
                originalPasswordHash!,
                JsonSerializer.Serialize(audit));
            Assert.DoesNotContain(authenticatorKey!, JsonSerializer.Serialize(audit));
            foreach (var recoveryCode in recoveryCodeList)
            {
                Assert.DoesNotContain(recoveryCode, JsonSerializer.Serialize(audit));
                Assert.DoesNotContain(recoveryCode, updateBody);
            }
            Assert.True((await verificationDb.Users.SingleAsync(user => user.Id == otherId)).IsActive);
        }
        finally
        {
            await DeleteDatabaseAsync(connection);
        }
    }

    [SqlServerFact]
    public async Task OrganizationManagement_CreatesReadsRenamesAndDeactivatesWithDefaultScope()
    {
        var connection = await CreateDatabaseAsync();
        try
        {
            await using var application = new ManagementApiApplication(connection);
            await using var scope = application.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<SocDbContext>();
            var administrator = await CreateUserAsync(
                scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>(),
                "Organization administrator",
                "organization-admin@example.test",
                "Beheerder",
                twoFactorEnabled: true);
            var (otherTenant, otherScope) = await SeedTenantAsync(database, "Unaffected tenant");

            using var administratorClient = CreateTestClient(application, administrator.Id);
            await AddCsrfTokenAsync(administratorClient);

            var createdName = new string('C', 120);
            using var createResponse = await administratorClient.PostAsJsonAsync(
                "/api/v1/organizations",
                new
                {
                    name = createdName
                });
            Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
            using var createdJson = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
            var tenantId = createdJson.RootElement.GetProperty("id").GetGuid();

            var tenant = await database.Tenants.SingleAsync(item => item.Id == tenantId);
            var firstScope = await database.Scopes.SingleAsync(item => item.TenantId == tenantId);
            Assert.Equal(createdName, tenant.Name);
            Assert.Equal(60, tenant.ResponseMinutes);
            Assert.True(tenant.IsActive);
            Assert.Equal("Algemeen", firstScope.Name);
            Assert.Equal(tenant.Id, firstScope.TenantId);

            var firstKey = ApiKeys.Generate();
            var otherKey = ApiKeys.Generate();
            var firstSource = Source(tenant.Id, firstScope.Id, firstKey);
            var otherSource = Source(otherTenant.Id, otherScope.Id, otherKey);
            var historicalAudit = new PlatformAudit
            {
                Actor = "fixture",
                Action = "Historische klantaudit",
                TenantId = tenant.Id,
                Target = "retained"
            };
            database.AddRange(firstSource, otherSource, historicalAudit);
            await database.SaveChangesAsync();

            var validator = scope.ServiceProvider.GetRequiredService<IApiKeyValidator>();
            Assert.NotNull(await validator.ValidateAsync(firstKey));
            Assert.NotNull(await validator.ValidateAsync(otherKey));

            using var duplicateNameResponse = await administratorClient.PatchAsJsonAsync(
                $"/api/v1/organizations/{tenant.Id}",
                new
                {
                    name = otherTenant.Name
                });
            Assert.Equal(HttpStatusCode.Conflict, duplicateNameResponse.StatusCode);

            using var renameResponse = await administratorClient.PatchAsJsonAsync(
                $"/api/v1/organizations/{tenant.Id}",
                new
                {
                    name = "Renamed tenant"
                });
            Assert.Equal(HttpStatusCode.OK, renameResponse.StatusCode);

            using var deactivateResponse = await administratorClient.PostAsync(
                $"/api/v1/organizations/{tenant.Id}/deactivate",
                content: null);
            var responseBody = await deactivateResponse.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK, deactivateResponse.StatusCode);
            Assert.DoesNotContain(firstKey, responseBody);
            Assert.DoesNotContain(ApiKeys.Hash(firstKey), responseBody);

            Assert.Null(await validator.ValidateAsync(firstKey));
            Assert.NotNull(await validator.ValidateAsync(otherKey));

            using var getResponse = await administratorClient.GetAsync(
                $"/api/v1/organizations/{tenant.Id}");
            Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
            using var organizationJson = JsonDocument.Parse(await getResponse.Content.ReadAsStringAsync());
            Assert.Equal(
                "Renamed tenant",
                organizationJson.RootElement.GetProperty("name").GetString());
            Assert.False(organizationJson.RootElement.GetProperty("isActive").GetBoolean());
            Assert.NotEqual(
                DateTimeOffset.MinValue,
                organizationJson.RootElement.GetProperty("deactivatedAt").GetDateTimeOffset());

            await using var verificationScope = application.Services.CreateAsyncScope();
            var verificationDb = verificationScope.ServiceProvider.GetRequiredService<SocDbContext>();
            var storedTenant = await verificationDb.Tenants.SingleAsync(item => item.Id == tenant.Id);
            var storedScope = await verificationDb.Scopes.SingleAsync(item => item.Id == firstScope.Id);
            var storedSource = await verificationDb.Sources.SingleAsync(item => item.Id == firstSource.Id);
            var audit = await verificationDb.Audit
                .AsNoTracking()
                .Where(entry => entry.TenantId == tenant.Id)
                .ToListAsync();

            Assert.Equal("Renamed tenant", storedTenant.Name);
            Assert.False(storedTenant.IsActive);
            Assert.NotNull(storedTenant.DeactivatedAt);
            Assert.Equal(firstScope.Id, storedScope.Id);
            Assert.Equal(tenant.Id, storedScope.TenantId);
            Assert.Equal(firstSource.Id, storedSource.Id);
            Assert.True(storedSource.IsActive);
            Assert.Equal(ApiKeys.Hash(firstKey), storedSource.Hash);
            Assert.Contains(audit, entry => entry.Id == historicalAudit.Id);
            Assert.Contains(audit, entry =>
                entry.Actor == administrator.Id.ToString() &&
                entry.Action == "Klant aangemaakt" &&
                entry.Target == tenant.Id.ToString());
            Assert.Contains(audit, entry =>
                entry.Actor == administrator.Id.ToString() &&
                entry.Action == "Klantinstellingen gewijzigd" &&
                entry.Target == tenant.Id.ToString());
            Assert.Contains(audit, entry =>
                entry.Actor == administrator.Id.ToString() &&
                entry.Action == "Klant gedeactiveerd" &&
                entry.Target == tenant.Id.ToString());
            Assert.DoesNotContain(firstKey, JsonSerializer.Serialize(audit));
            Assert.DoesNotContain(ApiKeys.Hash(firstKey), JsonSerializer.Serialize(audit));
            Assert.True((await verificationDb.Tenants.SingleAsync(item => item.Id == otherTenant.Id)).IsActive);
        }
        finally
        {
            await DeleteDatabaseAsync(connection);
        }
    }

    [SqlServerFact]
    public async Task UserAccessChange_ImmediatelyRevokesAnOldTenantFromAnExistingSession()
    {
        var connection = await CreateDatabaseAsync();
        try
        {
            await using var application = new ManagementApiApplication(connection);
            await using var scope = application.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<SocDbContext>();
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var administrator = await CreateUserAsync(
                manager,
                "Access administrator",
                "access-admin@example.test",
                "Beheerder",
                twoFactorEnabled: true);
            var target = await CreateUserAsync(
                manager,
                "Access customer",
                "access-customer@example.test",
                "Klant",
                password: "AccessCustomer2026!");
            var (tenant, scopeRecord) = await SeedTenantAsync(database, "Access revocation tenant");
            var (newTenant, newScope) = await SeedTenantAsync(database, "New access tenant");
            database.Assignments.Add(new RoleAssignment
            {
                UserId = target.Id,
                TenantId = tenant.Id,
                ScopeId = scopeRecord.Id
            });
            await database.SaveChangesAsync();
            var originalStamp = await manager.GetSecurityStampAsync(target);

            using var administratorClient = CreateTestClient(application, administrator.Id);
            await AddCsrfTokenAsync(administratorClient);
            using var targetClient = application.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });
            await LoginAsync(targetClient, target.Email!, "AccessCustomer2026!");

            using var initialMeResponse = await targetClient.GetAsync("/api/v1/auth/me");
            Assert.Equal(HttpStatusCode.OK, initialMeResponse.StatusCode);
            using var initialOrganizationResponse = await targetClient.GetAsync(
                $"/api/v1/organizations/{tenant.Id}");
            Assert.Equal(HttpStatusCode.OK, initialOrganizationResponse.StatusCode);

            using var accessResponse = await administratorClient.PostAsJsonAsync(
                $"/api/v1/users/{target.Id}/access",
                new
                {
                    role = "Klant",
                    organizationIds = new[] { newTenant.Id }
                });
            Assert.Equal(HttpStatusCode.OK, accessResponse.StatusCode);

            using var updatedMeResponse = await targetClient.GetAsync("/api/v1/auth/me");
            Assert.Equal(HttpStatusCode.OK, updatedMeResponse.StatusCode);
            using var updatedMe = JsonDocument.Parse(await updatedMeResponse.Content.ReadAsStringAsync());
            Assert.Equal("Klant", updatedMe.RootElement.GetProperty("role").GetString());
            Assert.Equal(
                HttpStatusCode.NotFound,
                (await targetClient.GetAsync($"/api/v1/organizations/{tenant.Id}")).StatusCode);
            Assert.Equal(
                HttpStatusCode.OK,
                (await targetClient.GetAsync($"/api/v1/organizations/{newTenant.Id}")).StatusCode);

            await using var verificationScope = application.Services.CreateAsyncScope();
            var verificationDb = verificationScope.ServiceProvider.GetRequiredService<SocDbContext>();
            var verificationManager =
                verificationScope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var storedUser = await verificationDb.Users.SingleAsync(user => user.Id == target.Id);
            Assert.Equal("Klant", storedUser.Role);
            Assert.Equal(originalStamp, await verificationManager.GetSecurityStampAsync(storedUser));
            var assignment = Assert.Single(await verificationDb.Assignments
                .Where(assignment => assignment.UserId == target.Id)
                .ToListAsync());
            Assert.Equal(newTenant.Id, assignment.TenantId);
            Assert.Equal(newScope.Id, assignment.ScopeId);
        }
        finally
        {
            await DeleteDatabaseAsync(connection);
        }
    }

    [SqlServerFact]
    public async Task ManagementEndpoints_RejectAnonymousAndNonAdminRequestsWithoutChanges()
    {
        var connection = await CreateDatabaseAsync();
        try
        {
            await using var application = new ManagementApiApplication(connection);
            await using var scope = application.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<SocDbContext>();
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var administrator = await CreateUserAsync(
                manager,
                "Authorization administrator",
                "authorization-admin@example.test",
                "Beheerder",
                twoFactorEnabled: true);
            var roles = new[]
            {
                "Analist",
                "Klant",
                "Accountmanager",
                "Security Coordinator"
            };
            var unprivileged = new List<AppUser>();
            foreach (var role in roles)
            {
                unprivileged.Add(await CreateUserAsync(
                    manager,
                    $"Non-admin {role}",
                    $"non-admin-{Guid.NewGuid():N}@example.test",
                    role,
                    twoFactorEnabled: true));
            }

            var (tenant, _) = await SeedTenantAsync(database, "Authorization tenant");
            var beforeUserCount = await database.Users.CountAsync();
            var beforeTenantCount = await database.Tenants.CountAsync();
            var beforeAuditCount = await database.Audit.CountAsync();
            var beforeAssignmentCount = await database.Assignments.CountAsync();

            using var anonymous = application.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });
            await AddCsrfTokenAsync(anonymous);
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (await anonymous.GetAsync("/api/v1/users")).StatusCode);
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (await anonymous.PostAsJsonAsync(
                    "/api/v1/organizations",
                    new
                    {
                        name = "Anonymous organization"
                    })).StatusCode);
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (await anonymous.PatchAsJsonAsync(
                    $"/api/v1/organizations/{tenant.Id}",
                    new
                    {
                        name = "Anonymous update"
                    })).StatusCode);
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (await anonymous.PostAsync(
                    $"/api/v1/organizations/{tenant.Id}/deactivate",
                    content: null)).StatusCode);
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (await anonymous.PostAsJsonAsync(
                    "/api/v1/users",
                    new
                    {
                        name = "Anonymous user",
                        email = "anonymous@example.test",
                        password = "AnonymousPass2026!",
                        role = "Analist",
                        organizationIds = Array.Empty<Guid>()
                    })).StatusCode);
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (await anonymous.PatchAsJsonAsync(
                    $"/api/v1/users/{administrator.Id}",
                    new
                    {
                        name = administrator.Name,
                        email = administrator.Email,
                        role = administrator.Role,
                        organizationIds = Array.Empty<Guid>(),
                        isActive = false
                    })).StatusCode);
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (await anonymous.PostAsync(
                    $"/api/v1/users/{administrator.Id}/remove",
                    content: null)).StatusCode);

            using var administratorClient = CreateTestClient(application, administrator.Id);
            await AddCsrfTokenAsync(administratorClient);
            Assert.Equal(
                HttpStatusCode.OK,
                (await administratorClient.GetAsync("/api/v1/users")).StatusCode);

            foreach (var user in unprivileged)
            {
                using var client = CreateTestClient(application, user.Id);
                await AddCsrfTokenAsync(client);

                Assert.Equal(
                    HttpStatusCode.Forbidden,
                    (await client.GetAsync("/api/v1/users")).StatusCode);

                using var createUser = await client.PostAsJsonAsync(
                    "/api/v1/users",
                    new
                    {
                        name = "Forbidden user",
                        email = $"forbidden-{Guid.NewGuid():N}@example.test",
                        password = "ForbiddenPass2026!",
                        role = "Analist",
                        organizationIds = Array.Empty<Guid>()
                    });
                Assert.Equal(HttpStatusCode.Forbidden, createUser.StatusCode);

                using var createOrganization = await client.PostAsJsonAsync(
                    "/api/v1/organizations",
                    new
                    {
                        name = $"forbidden-{Guid.NewGuid():N}"
                    });
                Assert.Equal(HttpStatusCode.Forbidden, createOrganization.StatusCode);

                using var updateOrganization = await client.PatchAsJsonAsync(
                    $"/api/v1/organizations/{tenant.Id}",
                    new
                    {
                        name = $"forbidden-rename-{Guid.NewGuid():N}"
                    });
                Assert.Equal(HttpStatusCode.Forbidden, updateOrganization.StatusCode);

                using var deactivateOrganization = await client.PostAsync(
                    $"/api/v1/organizations/{tenant.Id}/deactivate",
                    content: null);
                Assert.Equal(HttpStatusCode.Forbidden, deactivateOrganization.StatusCode);

                using var updateUser = await client.PatchAsJsonAsync(
                    $"/api/v1/users/{administrator.Id}",
                    new
                    {
                        name = administrator.Name,
                        email = administrator.Email,
                        role = administrator.Role,
                        organizationIds = Array.Empty<Guid>(),
                        isActive = false
                    });
                Assert.Equal(HttpStatusCode.Forbidden, updateUser.StatusCode);

                using var removeUser = await client.PostAsync(
                    $"/api/v1/users/{administrator.Id}/remove",
                    content: null);
                Assert.Equal(HttpStatusCode.Forbidden, removeUser.StatusCode);
            }

            using var invalidEmail = await administratorClient.PostAsJsonAsync(
                "/api/v1/users",
                new
                {
                    name = "Invalid email",
                    email = "not-an-email",
                    password = "ValidPass2026!",
                    role = "Klant",
                    organizationIds = new[] { tenant.Id }
                });
            Assert.Equal(HttpStatusCode.BadRequest, invalidEmail.StatusCode);

            using var invalidRole = await administratorClient.PostAsJsonAsync(
                "/api/v1/users",
                new
                {
                    name = "Unconfirmed external role",
                    email = "unconfirmed-role@example.test",
                    password = "ValidPass2026!",
                    role = "Security Analyst",
                    organizationIds = new[] { tenant.Id }
                });
            Assert.Equal(HttpStatusCode.BadRequest, invalidRole.StatusCode);

            using var missingName = await administratorClient.PostAsJsonAsync(
                "/api/v1/users",
                new
                {
                    name = " ",
                    email = "missing-name@example.test",
                    password = "ValidPass2026!",
                    role = "Analist",
                    organizationIds = Array.Empty<Guid>()
                });
            Assert.Equal(HttpStatusCode.BadRequest, missingName.StatusCode);

            using var overlongUserName = await administratorClient.PostAsJsonAsync(
                "/api/v1/users",
                new
                {
                    name = new string('N', 121),
                    email = "overlong-name@example.test",
                    password = "ValidPass2026!",
                    role = "Analist",
                    organizationIds = Array.Empty<Guid>()
                });
            Assert.Equal(HttpStatusCode.BadRequest, overlongUserName.StatusCode);

            using var overlongEmail = await administratorClient.PostAsJsonAsync(
                "/api/v1/users",
                new
                {
                    name = "Overlong email",
                    email = new string('a', 64) + "@" + new string('d', 51) + ".test",
                    password = "ValidPass2026!",
                    role = "Analist",
                    organizationIds = Array.Empty<Guid>()
                });
            Assert.Equal(HttpStatusCode.BadRequest, overlongEmail.StatusCode);

            using var missingOrganizationName = await administratorClient.PostAsJsonAsync(
                "/api/v1/organizations",
                new
                {
                    name = " "
                });
            Assert.Equal(HttpStatusCode.BadRequest, missingOrganizationName.StatusCode);

            using var overlongOrganizationName = await administratorClient.PostAsJsonAsync(
                "/api/v1/organizations",
                new
                {
                    name = new string('O', 121)
                });
            Assert.Equal(HttpStatusCode.BadRequest, overlongOrganizationName.StatusCode);

            using var missingUser = await administratorClient.PatchAsJsonAsync(
                $"/api/v1/users/{Guid.NewGuid()}",
                new
                {
                    name = "Missing user",
                    email = "missing@example.test",
                    role = "Klant",
                    organizationIds = new[] { tenant.Id },
                    isActive = true
                });
            Assert.Equal(HttpStatusCode.NotFound, missingUser.StatusCode);

            Assert.Equal(beforeUserCount, await database.Users.CountAsync());
            Assert.Equal(beforeTenantCount, await database.Tenants.CountAsync());
            Assert.Equal(beforeAuditCount, await database.Audit.CountAsync());
            Assert.Equal(beforeAssignmentCount, await database.Assignments.CountAsync());
            Assert.True((await database.Tenants.SingleAsync(item => item.Id == tenant.Id)).IsActive);
            Assert.True((await manager.FindByIdAsync(administrator.Id.ToString()))!.IsActive);
        }
        finally
        {
            await DeleteDatabaseAsync(connection);
        }
    }

    [SqlServerFact]
    public async Task OrganizationChanges_RollBackWhenAuditRegistrationFails()
    {
        var connection = await CreateDatabaseAsync();
        try
        {
            await using var application = new ManagementApiApplication(connection);
            await using var scope = application.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<SocDbContext>();
            var administrator = await CreateUserAsync(
                scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>(),
                "Organization audit administrator",
                "organization-audit-admin@example.test",
                "Beheerder",
                twoFactorEnabled: true);
            var (tenant, _) = await SeedTenantAsync(database, "Organization audit rollback tenant");
            var originalAudit = new PlatformAudit
            {
                Actor = "fixture",
                Action = "Existing audit",
                TenantId = tenant.Id,
                Target = "retained"
            };
            database.Audit.Add(originalAudit);
            await database.SaveChangesAsync();

            await database.Database.ExecuteSqlRawAsync(
                """
                ALTER TABLE [platform].[Audit]
                WITH NOCHECK
                ADD CONSTRAINT [CK_Test_BlockOrganizationAudit]
                CHECK ([Action] NOT IN (N'Klantinstellingen gewijzigd', N'Klant gedeactiveerd'));
                """);

            using var administratorClient = CreateTestClient(application, administrator.Id);
            await AddCsrfTokenAsync(administratorClient);
            using var renameResponse = await administratorClient.PatchAsJsonAsync(
                $"/api/v1/organizations/{tenant.Id}",
                new
                {
                    name = "Must roll back"
                });
            Assert.Equal(HttpStatusCode.InternalServerError, renameResponse.StatusCode);

            using var deactivateResponse = await administratorClient.PostAsync(
                $"/api/v1/organizations/{tenant.Id}/deactivate",
                content: null);
            Assert.Equal(HttpStatusCode.InternalServerError, deactivateResponse.StatusCode);

            await using var verificationScope = application.Services.CreateAsyncScope();
            var verificationDb = verificationScope.ServiceProvider.GetRequiredService<SocDbContext>();
            var storedTenant = await verificationDb.Tenants.SingleAsync(item => item.Id == tenant.Id);
            var audit = await verificationDb.Audit
                .Where(entry => entry.TenantId == tenant.Id)
                .ToListAsync();

            Assert.Equal(tenant.Name, storedTenant.Name);
            Assert.True(storedTenant.IsActive);
            Assert.Null(storedTenant.DeactivatedAt);
            Assert.Single(audit);
            Assert.Equal(originalAudit.Id, audit[0].Id);
        }
        finally
        {
            await DeleteDatabaseAsync(connection);
        }
    }

    [SqlServerFact]
    public async Task UserUpdate_RollsBackWhenRequiredAuditRegistrationFails()
    {
        var connection = await CreateDatabaseAsync();
        try
        {
            await using var application = new ManagementApiApplication(connection);
            await using var scope = application.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<SocDbContext>();
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var administrator = await CreateUserAsync(
                manager,
                "Audit administrator",
                "audit-administrator@example.test",
                "Beheerder",
                twoFactorEnabled: true);
            var target = await CreateUserAsync(
                manager,
                "Protected customer",
                "protected-customer@example.test",
                "Klant",
                password: "ProtectedPass2026!");
            var (tenant, scopeRecord) = await SeedTenantAsync(database, "Audit rollback tenant");
            var assignment = new RoleAssignment
            {
                UserId = target.Id,
                TenantId = tenant.Id,
                ScopeId = scopeRecord.Id
            };
            var historicalAudit = new PlatformAudit
            {
                Actor = "fixture",
                Action = "Existing audit",
                TenantId = tenant.Id,
                Target = "retained"
            };
            database.AddRange(assignment, historicalAudit);
            await database.SaveChangesAsync();
            var originalStamp = target.SecurityStamp;
            var originalPasswordHash = target.PasswordHash;

            await database.Database.ExecuteSqlRawAsync(
                """
                ALTER TABLE [platform].[Audit]
                ADD CONSTRAINT [CK_Test_BlockUserDeactivationAudit]
                CHECK ([Action] <> N'Gebruiker gedeactiveerd');
                """);

            using var administratorClient = CreateTestClient(application, administrator.Id);
            await AddCsrfTokenAsync(administratorClient);
            using var response = await administratorClient.PatchAsJsonAsync(
                $"/api/v1/users/{target.Id}",
                new
                {
                    name = "Must roll back",
                    email = target.Email,
                    role = target.Role,
                    organizationIds = new[] { tenant.Id },
                    isActive = false,
                    password = (string?)null
                });
            var body = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.DoesNotContain("ProtectedPass2026!", body);
            Assert.DoesNotContain(originalPasswordHash!, body);

            await using var verificationScope = application.Services.CreateAsyncScope();
            var verificationDb = verificationScope.ServiceProvider.GetRequiredService<SocDbContext>();
            var storedUser = await verificationDb.Users.SingleAsync(user => user.Id == target.Id);
            var storedAssignment = await verificationDb.Assignments
                .SingleAsync(item => item.UserId == target.Id);
            var audit = await verificationDb.Audit
                .Where(entry => entry.TenantId == tenant.Id)
                .ToListAsync();

            Assert.Equal("Protected customer", storedUser.Name);
            Assert.True(storedUser.IsActive);
            Assert.Equal(originalStamp, storedUser.SecurityStamp);
            Assert.Equal(originalPasswordHash, storedUser.PasswordHash);
            Assert.Equal(assignment.Id, storedAssignment.Id);
            Assert.Single(audit);
            Assert.Equal(historicalAudit.Id, audit[0].Id);
        }
        finally
        {
            await DeleteDatabaseAsync(connection);
        }
    }

    private static async Task<string> CreateDatabaseAsync()
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        await using var database = new SocDbContext(
            new DbContextOptionsBuilder<SocDbContext>()
                .UseSqlServer(connection)
                .Options);
        await PlatformDomainBaseline.MigrateForStartupAsync(database);
        return connection;
    }

    private static async Task DeleteDatabaseAsync(string connection)
    {
        await using var database = new SocDbContext(
            new DbContextOptionsBuilder<SocDbContext>()
                .UseSqlServer(connection)
                .Options);
        await database.Database.EnsureDeletedAsync();
    }

    private static async Task<(Tenant Tenant, Scope Scope)> SeedTenantAsync(
        SocDbContext database,
        string name)
    {
        var tenant = new Tenant
        {
            Name = $"{name} {Guid.NewGuid():N}",
            SchemaName = $"tenant_{Guid.NewGuid():N}",
            IsActive = true
        };
        var scope = new Scope
        {
            TenantId = tenant.Id,
            Name = "Algemeen"
        };
        database.AddRange(tenant, scope);
        await database.SaveChangesAsync();
        return (tenant, scope);
    }

    private static ApiSource Source(Guid tenantId, Guid scopeId, string apiKey) =>
        new()
        {
            TenantId = tenantId,
            ScopeId = scopeId,
            Name = "Test source",
            Hash = ApiKeys.Hash(apiKey),
            Prefix = apiKey[..12],
            IsActive = true
        };

    private static async Task<AppUser> CreateUserAsync(
        UserManager<AppUser> manager,
        string name,
        string email,
        string role,
        bool twoFactorEnabled = false,
        string? password = null)
    {
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            Name = name,
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            Role = role,
            IsActive = true,
            TwoFactorEnabled = twoFactorEnabled,
            LockoutEnabled = true
        };
        var result = password is null
            ? await manager.CreateAsync(user)
            : await manager.CreateAsync(user, password);
        Assert.True(result.Succeeded, string.Join(" ", result.Errors.Select(error => error.Description)));
        return user;
    }

    private static HttpClient CreateTestClient(
        WebApplicationFactory<Program> application,
        Guid userId)
    {
        var client = application.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        client.DefaultRequestHeaders.Add("X-Test-User", userId.ToString());
        client.DefaultRequestHeaders.Add("X-SOC-User", userId.ToString());
        return client;
    }

    private static async Task AddCsrfTokenAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/v1/auth/csrf");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Add(
            "X-CSRF-TOKEN",
            json.RootElement.GetProperty("token").GetString());
    }

    private static async Task LoginAsync(HttpClient client, string email, string password)
    {
        await AddCsrfTokenAsync(client);
        using var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new
            {
                username = email,
                password
            });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private sealed class ManagementApiApplication(string connection) : WebApplicationFactory<Program>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(configuration =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["environment"] = "Production",
                    ["ConnectionStrings:Soc"] = connection,
                    ["AllowedHosts"] = "localhost",
                    ["Demo:Enabled"] = "false",
                    ["ForwardedHeaders_Enabled"] = "false"
                }));

            builder.ConfigureServices(services =>
            {
                services.AddAuthentication(options =>
                    {
                        options.DefaultAuthenticateScheme = "ManagementTestOrCookie";
                        options.DefaultChallengeScheme = "ManagementTestOrCookie";
                        options.DefaultScheme = "ManagementTestOrCookie";
                    })
                    .AddPolicyScheme(
                        "ManagementTestOrCookie",
                        "Management test user or Identity cookie",
                        options => options.ForwardDefaultSelector = context =>
                            context.Request.Headers.ContainsKey("X-Test-User")
                                ? "ManagementTest"
                                : IdentityConstants.ApplicationScheme)
                    .AddScheme<AuthenticationSchemeOptions, ManagementTestAuthenticationHandler>(
                        "ManagementTest",
                        _ => { });
            });

            return base.CreateHost(builder);
        }
    }

    private sealed class ManagementTestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-User", out var value) ||
                !Guid.TryParse(value, out var userId))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim(ClaimTypes.Name, userId.ToString())
                ],
                Scheme.Name);
            var principal = new ClaimsPrincipal(identity);
            return Task.FromResult(
                AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }
}
