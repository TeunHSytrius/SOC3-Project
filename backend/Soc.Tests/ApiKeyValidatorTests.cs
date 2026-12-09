using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Soc.Business.DTOs;
using Soc.Business.Models;
using Soc.Business.Security;
using Soc.Business.Services;
using Soc.Data.Context;
using Soc.Data.Entities;

namespace Soc.Tests;

public sealed class ApiKeyValidatorTests
{
    private const string SqlServerVariable = "SOC_SQL_TEST_CONNECTION";

    private const string EncodedKey =
        "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8";

    private const string ValidKey = "soc_" + EncodedKey;

    private static readonly string OtherKey = ValidKey[..^1] + "A";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("soc_")]
    [InlineData("SOC_" + EncodedKey)]
    [InlineData(" " + ValidKey)]
    [InlineData(ValidKey + " ")]
    [InlineData(ValidKey + "=")]
    [InlineData(ValidKey + "\n")]
    [InlineData("soc_AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh+")]
    [InlineData("soc_AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh9")]
    [InlineData("soc_AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHhé")]
    [InlineData("soc_AAECAwQFBgcICQoLDA0OD+AREhMUFRYXGBkaGxwdHh8")]
    [InlineData("soc_AAECAwQFBgcICQoLDA0OD/AREhMUFRYXGBkaGxwdHh8")]
    [InlineData("soc_AAECAwQFBgcICQoLDA0ODéAREhMUFRYXGBkaGxwdHh8")]
    [InlineData("soc_AAECAwQFBgcICQoLDA0OD AREhMUFRYXGBkaGxwdHh8")]
    public async Task ValidateAsync_MalformedKey_ReturnsNullWithoutDatabase(
        string? apiKey)
    {
        await using var db = OpenUnconfiguredDatabase();

        var validator = new ApiKeyValidator(db);

        ApiKeyValidationResult? result = await validator.ValidateAsync(apiKey);

        Assert.Null(result);
    }

    [Fact]
    public async Task ValidateAsync_CancelledRequest_ThrowsCancellationException()
    {
        await using var db = OpenUnconfiguredDatabase();

        var validator = new ApiKeyValidator(db);
        var cancellationToken = new CancellationToken(canceled: true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => validator.ValidateAsync(ValidKey, cancellationToken));
    }

    [Fact]
    public async Task ValidateAsync_MissingDatabaseConfiguration_DoesNotHideFailure()
    {
        await using var db = OpenUnconfiguredDatabase();

        var validator = new ApiKeyValidator(db);

        var exception = await Assert.ThrowsAnyAsync<InvalidOperationException>(
            () => validator.ValidateAsync(ValidKey));

        Assert.DoesNotContain(ValidKey, exception.ToString());
        Assert.DoesNotContain(HashForFixture(ValidKey), exception.ToString());
    }

    [SqlServerFact]
    public async Task ValidateAsync_ValidKeys_ReturnOnlyVerifiedIdentity()
    {
        await WithDatabaseAsync(async db =>
        {
            var first = await SeedSourceAsync(db, ValidKey);
            var second = await SeedSourceAsync(db, OtherKey);

            var validator = new ApiKeyValidator(db);

            ApiKeyValidationResult? firstResult =
                await validator.ValidateAsync(ValidKey);

            ApiKeyValidationResult? secondResult =
                await validator.ValidateAsync(OtherKey);

            Assert.Equal(
                new ApiKeyValidationResult(
                    first.Tenant.Id,
                    first.Scope.Id,
                    first.Source.Id),
                firstResult);

            Assert.Equal(
                new ApiKeyValidationResult(
                    second.Tenant.Id,
                    second.Scope.Id,
                    second.Source.Id),
                secondResult);

            Assert.NotNull(firstResult);
            Assert.NotNull(secondResult);
            Assert.NotEqual(firstResult.TenantId, secondResult.TenantId);
            Assert.NotEqual(firstResult.ScopeId, secondResult.ScopeId);
            Assert.NotEqual(firstResult.SourceId, secondResult.SourceId);

            var json = JsonSerializer.SerializeToElement(
                firstResult,
                JsonSerializerOptions.Web);

            string[] properties = json.EnumerateObject()
                .Select(property => property.Name)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();

            Assert.Equal(
                new[] { "scopeId", "sourceId", "tenantId" },
                properties);

            Assert.DoesNotContain(ValidKey, json.GetRawText());
            Assert.DoesNotContain(HashForFixture(ValidKey), json.GetRawText());
        });
    }

    [SqlServerFact]
    public async Task ValidateAsync_GeneratedKey_ReturnsVerifiedIdentity()
    {
        await WithDatabaseAsync(async db =>
        {
            // Controleer of generatie en validatie hetzelfde sleutelcontract volgen.
            string apiKey = ApiKeys.Generate();

            var seeded = await SeedSourceAsync(db, apiKey);

            var validator = new ApiKeyValidator(db);

            ApiKeyValidationResult? result =
                await validator.ValidateAsync(apiKey);

            Assert.Equal(
                new ApiKeyValidationResult(
                    seeded.Tenant.Id,
                    seeded.Scope.Id,
                    seeded.Source.Id),
                result);
        });
    }

    [SqlServerFact]
    public async Task CreateApiKeyAsync_RegisteredKeyValidatesToTheSameTenantScopeAndSource()
    {
        await WithDatabaseAsync(async db =>
        {
            string connectionString = db.Database.GetConnectionString()!;
            var tenant = new Tenant
            {
                Name = $"Registration tenant {Guid.NewGuid():N}"
            };
            tenant.SchemaName = $"tenant_{tenant.Id:N}";

            var scope = new Scope
            {
                TenantId = tenant.Id,
                Name = "Registration scope"
            };

            db.AddRange(tenant, scope);
            await db.SaveChangesAsync();

            var registrations = new ServiceCollection();
            registrations.AddLogging();
            registrations.AddDbContext<SocDbContext>(options =>
                options.UseSqlServer(connectionString));
            registrations.AddIdentityCore<AppUser>()
                .AddRoles<IdentityRole<Guid>>()
                .AddEntityFrameworkStores<SocDbContext>();

            await using var services = registrations.BuildServiceProvider();
            await using var serviceScope = services.CreateAsyncScope();

            var serviceDatabase = serviceScope.ServiceProvider
                .GetRequiredService<SocDbContext>();
            var platform = new SocService(
                serviceDatabase,
                new TenantDbFactory(connectionString),
                serviceScope.ServiceProvider.GetRequiredService<UserManager<AppUser>>(),
                new ConfigurationBuilder().Build());
            var apiKeys = new ApiKeyService(serviceDatabase, platform);
            var administrator = new AppUser
            {
                Id = Guid.NewGuid(),
                Role = SocRoles.Beheerder,
                IsActive = true
            };

            var registration = await apiKeys.CreateApiKeyAsync(
                administrator,
                new CreateApiKeyRequest
                {
                    TenantId = tenant.Id,
                    ScopeId = scope.Id,
                    Name = "Integration test source"
                });

            var validationOptions = new DbContextOptionsBuilder<SocDbContext>()
                .UseSqlServer(connectionString)
                .Options;
            await using var validationDatabase = new SocDbContext(validationOptions);

            var result = await new ApiKeyValidator(validationDatabase)
                .ValidateAsync(registration.ApiKey);

            Assert.Equal(
                new ApiKeyValidationResult(
                    tenant.Id,
                    scope.Id,
                    registration.Id),
                result);
        });
    }

    [SqlServerFact]
    public async Task ValidateAsync_UnknownKeyWithSamePrefix_ReturnsNull()
    {
        await WithDatabaseAsync(async db =>
        {
            var seeded = await SeedSourceAsync(db, ValidKey);

            var validator = new ApiKeyValidator(db);

            // De prefix is alleen bedoeld voor herkenning, niet voor authenticatie.
            Assert.Equal(seeded.Source.Prefix, OtherKey[..12]);

            ApiKeyValidationResult? result =
                await validator.ValidateAsync(OtherKey);

            Assert.Null(result);
        });
    }

    [SqlServerFact]
    public async Task ValidateAsync_RevokedSource_RejectsNextRequest()
    {
        await WithDatabaseAsync(async db =>
        {
            var seeded = await SeedSourceAsync(db, ValidKey);

            var validator = new ApiKeyValidator(db);

            Assert.NotNull(await validator.ValidateAsync(ValidKey));

            // ExecuteUpdateAsync wijzigt de database zonder de tracked entity bij te werken.
            await db.Sources
                .Where(source => source.Id == seeded.Source.Id)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(source => source.IsActive, false));

            Assert.Null(await validator.ValidateAsync(ValidKey));
        });
    }

    [SqlServerFact]
    public async Task ValidateAsync_DeactivatedTenant_RejectsNextRequest()
    {
        await WithDatabaseAsync(async db =>
        {
            var seeded = await SeedSourceAsync(db, ValidKey);

            var validator = new ApiKeyValidator(db);

            Assert.NotNull(await validator.ValidateAsync(ValidKey));

            await db.Tenants
                .Where(tenant => tenant.Id == seeded.Tenant.Id)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(tenant => tenant.IsActive, false));

            Assert.Null(await validator.ValidateAsync(ValidKey));
        });
    }

    [SqlServerFact]
    public async Task ValidateAsync_ScopeBelongsToDifferentTenant_ReturnsNull()
    {
        await WithDatabaseAsync(async db =>
        {
            var first = await SeedSourceAsync(db, ValidKey);
            var second = await SeedSourceAsync(db, OtherKey);

            var validator = new ApiKeyValidator(db);

            Assert.NotNull(await validator.ValidateAsync(ValidKey));

            await db.Sources
                .Where(source => source.Id == first.Source.Id)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(source => source.ScopeId, second.Scope.Id));

            Assert.Null(await validator.ValidateAsync(ValidKey));
            Assert.NotNull(await validator.ValidateAsync(OtherKey));
        });
    }

    [SqlServerFact]
    public async Task ValidateAsync_MissingTenant_ReturnsNull()
    {
        await WithDatabaseAsync(async db =>
        {
            var seeded = await SeedSourceAsync(db, ValidKey);

            var validator = new ApiKeyValidator(db);

            Assert.NotNull(await validator.ValidateAsync(ValidKey));

            // ApiSource heeft geen directe foreign key naar Tenant.
            await db.Sources
                .Where(source => source.Id == seeded.Source.Id)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(source => source.TenantId, Guid.NewGuid()));

            Assert.Null(await validator.ValidateAsync(ValidKey));
        });
    }

    [SqlServerFact]
    public async Task ValidateAsync_StoredHashMustMatchExactly()
    {
        await WithDatabaseAsync(async db =>
        {
            var seeded = await SeedSourceAsync(db, ValidKey);

            var validator = new ApiKeyValidator(db);

            Assert.NotNull(await validator.ValidateAsync(ValidKey));

            seeded.Source.Hash = HashForFixture(ValidKey).ToLowerInvariant();
            await db.SaveChangesAsync();

            Assert.Null(await validator.ValidateAsync(ValidKey));

            seeded.Source.Hash = HashForFixture(ValidKey) + " ";
            await db.SaveChangesAsync();

            Assert.Null(await validator.ValidateAsync(ValidKey));
        });
    }

    [SqlServerFact]
    public async Task ApiSource_MissingScope_IsRejectedByForeignKey()
    {
        await WithDatabaseAsync(async db =>
        {
            var seeded = await SeedSourceAsync(db, ValidKey);

            // Een ontbrekende scope kan bij een intact schema niet worden opgeslagen.
            seeded.Source.ScopeId = Guid.NewGuid();

            await Assert.ThrowsAsync<DbUpdateException>(
                () => db.SaveChangesAsync());
        });
    }

    private static async Task<(Tenant Tenant, Scope Scope, ApiSource Source)>
        SeedSourceAsync(SocDbContext db, string apiKey)
    {
        var tenant = new Tenant
        {
            Name = $"Validation tenant {Guid.NewGuid():N}",
            SchemaName = $"tenant_{Guid.NewGuid():N}",
            IsActive = true
        };

        var scope = new Scope
        {
            TenantId = tenant.Id,
            Name = "Validation scope"
        };

        var source = new ApiSource
        {
            TenantId = tenant.Id,
            ScopeId = scope.Id,
            Name = "Validation source",
            Hash = HashForFixture(apiKey),
            Prefix = apiKey[..12],
            IsActive = true
        };

        db.AddRange(tenant, scope, source);
        await db.SaveChangesAsync();

        return (tenant, scope, source);
    }

    private static string HashForFixture(string apiKey)
    {
        // Bereken de testhash onafhankelijk van de productiehelper.
        return Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(apiKey)));
    }

    private static SocDbContext OpenUnconfiguredDatabase()
    {
        var options = new DbContextOptionsBuilder<SocDbContext>()
            .UseSqlServer()
            .Options;

        return new SocDbContext(options);
    }

    private static async Task WithDatabaseAsync(
        Func<SocDbContext, Task> test)
    {
        string connectionString =
            Environment.GetEnvironmentVariable(SqlServerVariable)
            ?? throw new InvalidOperationException(
                $"Set {SqlServerVariable} before running SQL tests.");

        var connection = new SqlConnectionStringBuilder(connectionString)
        {
            InitialCatalog = $"SocApiKeyTest_{Guid.NewGuid():N}",
            Pooling = false,
            AttachDBFilename = ""
        };

        var options = new DbContextOptionsBuilder<SocDbContext>()
            .UseSqlServer(connection.ConnectionString)
            .Options;

        await using var db = new SocDbContext(options);

        try
        {
            await PlatformDomainBaseline.MigrateForStartupAsync(db);
            await test(db);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    private sealed class SqlServerFactAttribute : FactAttribute
    {
        public SqlServerFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(SqlServerVariable)))
            {
                Skip = $"Set {SqlServerVariable} to run SQL integration tests.";
            }
        }
    }
}
