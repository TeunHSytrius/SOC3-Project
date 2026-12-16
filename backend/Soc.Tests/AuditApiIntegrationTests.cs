using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Soc.Data.Context;
using Soc.Data.Entities;

namespace Soc.Tests;

public sealed class AuditApiIntegrationTests
{
    [SqlServerFact]
    public async Task AuditEndpoint_UsesExistingAuthorizationFiltersPagesAndLogsReadsOnce()
    {
        var (connection, database) = await CreateDatabaseAsync();
        var adminId = Guid.NewGuid();
        var analystId = Guid.NewGuid();
        var fixtureIds = new[]
        {
            Guid.Parse("10000000-0000-0000-0000-000000000001"),
            Guid.Parse("10000000-0000-0000-0000-000000000002"),
            Guid.Parse("10000000-0000-0000-0000-000000000003")
        };
        try
        {
            database.Users.AddRange(
                User(adminId, "Beheerder"),
                User(analystId, "Analist"));
            database.Audit.AddRange(
                Entry(fixtureIds[0], DateTimeOffset.Parse("2026-06-01T10:00:00Z"), "fixture-actor", "Fixture", "first"),
                Entry(fixtureIds[1], DateTimeOffset.Parse("2026-06-01T10:00:00Z"), "fixture-actor", "Fixture", "second"),
                Entry(fixtureIds[2], DateTimeOffset.Parse("2026-06-02T10:00:00Z"), "fixture-actor", "Fixture", "third"));
            await database.SaveChangesAsync();

            await using var application = new AuditApiApplication(connection);
            using var client = application.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

            Assert.Equal(HttpStatusCode.Unauthorized,
                (await client.GetAsync("/api/v1/audit")).StatusCode);

            using var analyst = AsUser(application.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            }), analystId);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await analyst.GetAsync("/api/v1/audit")).StatusCode);

            using var admin = AsUser(application.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            }), adminId);
            using var firstResponse = await admin.GetAsync(
                "/api/v1/audit?action=Fixture&sort=oldest&page=1&pageSize=2");
            Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);

            using var firstJson = JsonDocument.Parse(await firstResponse.Content.ReadAsStringAsync());
            var firstRoot = firstJson.RootElement;
            Assert.Equal(3, firstRoot.GetProperty("total").GetInt32());
            Assert.Equal(2, firstRoot.GetProperty("pageCount").GetInt32());
            Assert.Equal(fixtureIds[0], firstRoot.GetProperty("items")[0].GetProperty("id").GetGuid());
            Assert.Equal(fixtureIds[1], firstRoot.GetProperty("items")[1].GetProperty("id").GetGuid());
            Assert.Equal(
                new[] { "id", "createdAt", "actor", "actorType", "action", "organizationId", "target", "scopeId", "result" },
                firstRoot.GetProperty("items")[0].EnumerateObject().Select(property => property.Name));
            Assert.Equal("fixture-actor", firstRoot.GetProperty("items")[0].GetProperty("actor").GetString());
            Assert.Equal("unknown", firstRoot.GetProperty("items")[0].GetProperty("result").GetString());
            Assert.DoesNotContain("password", firstRoot.GetRawText(), StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("apiKey", firstRoot.GetRawText(), StringComparison.OrdinalIgnoreCase);

            using var secondResponse = await admin.GetAsync(
                "/api/v1/audit?action=Fixture&sort=oldest&page=2&pageSize=2");
            using var secondJson = JsonDocument.Parse(await secondResponse.Content.ReadAsStringAsync());
            Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
            Assert.Equal(3, secondJson.RootElement.GetProperty("total").GetInt32());
            Assert.Single(secondJson.RootElement.GetProperty("items").EnumerateArray());
            Assert.Equal(fixtureIds[2],
                secondJson.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid());

            using var invalidDate = await admin.GetAsync(
                "/api/v1/audit?startDate=not-a-date");
            Assert.Equal(HttpStatusCode.BadRequest, invalidDate.StatusCode);
            using var invalidResult = await admin.GetAsync(
                "/api/v1/audit?result=successful");
            Assert.Equal(HttpStatusCode.BadRequest, invalidResult.StatusCode);

            var readLogs = await database.Audit.AsNoTracking()
                .Where(row => row.Action == "Auditlog geraadpleegd")
                .ToListAsync();
            Assert.Equal(2, readLogs.Count);
            Assert.All(readLogs, row =>
            {
                Assert.Equal(adminId.ToString(), row.Actor);
                Assert.Equal(TimeSpan.Zero, row.CreatedAt.Offset);
                Assert.Null(row.Target);
                Assert.Null(row.TenantId);
            });
            Assert.All(readLogs, row =>
                Assert.True(row.CreatedAt <= DateTimeOffset.UtcNow));

            var token = await GetCsrfAsync(admin);
            foreach (var method in new[] { HttpMethod.Post, HttpMethod.Put, HttpMethod.Patch, HttpMethod.Delete })
            {
                using var request = new HttpRequestMessage(method, "/api/v1/audit")
                {
                    Content = new StringContent("{}", Encoding.UTF8, "application/json")
                };
                request.Headers.Add("X-Test-User", adminId.ToString());
                if (method == HttpMethod.Post || method == HttpMethod.Patch)
                {
                    request.Headers.Add("X-CSRF-TOKEN", token.Token);
                    request.Headers.Add("Cookie", token.Cookie);
                }

                using var response = await client.SendAsync(request);
                Assert.True(
                    new[] { 404, 405 }.Contains((int)response.StatusCode),
                    $"{method} returned {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
            }

            var afterMutations = await database.Audit.AsNoTracking()
                .Where(row => row.Action != "Auditlog geraadpleegd")
                .OrderBy(row => row.Id)
                .Select(row => row.Id)
                .ToArrayAsync();
            Assert.Equal(fixtureIds.OrderBy(id => id), afterMutations);
        }
        finally
        {
            await database.Database.EnsureDeletedAsync();
            await database.DisposeAsync();
        }
    }

    [SqlServerFact]
    public async Task AuditEndpoint_DoesNotReturnProtectedRowsWhenReadLoggingFails()
    {
        var (connection, database) = await CreateDatabaseAsync();
        var adminId = Guid.NewGuid();
        var protectedId = Guid.NewGuid();
        try
        {
            database.Users.Add(User(adminId, "Beheerder"));
            database.Audit.Add(Entry(protectedId, DateTimeOffset.UtcNow, "actor", "Fixture", "protected-target"));
            await database.SaveChangesAsync();
            await database.Database.ExecuteSqlRawAsync(
                """
                ALTER TABLE [platform].[Audit]
                ADD CONSTRAINT [CK_Test_BlockAuditReadLog]
                CHECK ([Action] <> N'Auditlog geraadpleegd');
                """);

            await using var application = new AuditApiApplication(connection);
            using var client = AsUser(application.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            }), adminId);

            using var response = await client.GetAsync("/api/v1/audit?action=Fixture");
            var body = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.DoesNotContain("protected-target", body);
            Assert.False(await database.Audit.AnyAsync(row => row.Action == "Auditlog geraadpleegd"));
        }
        finally
        {
            await database.Database.EnsureDeletedAsync();
            await database.DisposeAsync();
        }
    }

    private static async Task<(string Connection, SocDbContext Database)> CreateDatabaseAsync()
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        var options = new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options;
        var database = new SocDbContext(options);
        await database.Database.EnsureCreatedAsync();
        return (connection, database);
    }

    private static AppUser User(Guid id, string role) =>
        new()
        {
            Id = id,
            UserName = $"{id}@example.test",
            NormalizedUserName = $"{id}@EXAMPLE.TEST",
            Email = $"{id}@example.test",
            NormalizedEmail = $"{id}@EXAMPLE.TEST",
            EmailConfirmed = true,
            Name = "Audit API test user",
            Role = role,
            IsActive = true,
            TwoFactorEnabled = true
        };

    private static PlatformAudit Entry(Guid id, DateTimeOffset time, string actor, string action, string? target) =>
        new() { Id = id, CreatedAt = time, Actor = actor, Action = action, Target = target };

    private static HttpClient AsUser(HttpClient client, Guid userId)
    {
        client.DefaultRequestHeaders.Add("X-Test-User", userId.ToString());
        return client;
    }

    private static async Task<(string Token, string Cookie)> GetCsrfAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/v1/auth/csrf");
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var token = json.RootElement.GetProperty("token").GetString()!;
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie")).Split(';')[0];
        return (token, cookie);
    }

    private sealed class AuditApiApplication(string connection) : WebApplicationFactory<Program>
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
                        options.DefaultAuthenticateScheme = "AuditTest";
                        options.DefaultChallengeScheme = "AuditTest";
                        options.DefaultScheme = "AuditTest";
                    })
                    .AddScheme<AuthenticationSchemeOptions, AuditTestAuthenticationHandler>(
                        "AuditTest", _ => { });
            });

            return base.CreateHost(builder);
        }
    }

    private sealed class AuditTestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        System.Text.Encodings.Web.UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-User", out var userId) ||
                !Guid.TryParse(userId, out var parsed))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, parsed.ToString())],
                Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
