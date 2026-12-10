using System.Data;
using Microsoft.EntityFrameworkCore;
using Soc.Business.DTOs;
using Soc.Business.Security;
using Soc.Data.Context;
using Soc.Data.Entities;
using static Soc.Business.Services.SocService;

namespace Soc.Business.Services;

public sealed class ApiKeyService(
    SocDbContext db,
    SocService platform)
{
    private const int MaxNameLength = 120;

    public async Task<CreateApiKeyResponse> CreateApiKeyAsync(
        AppUser user,
        CreateApiKeyRequest input)
    {
        EnsureAdministrator(user);

        Require(
            input.TenantId != Guid.Empty &&
            input.ScopeId != Guid.Empty,
            "Ongeldige klant of scope.",
            400);

        string name = Required(input.Name, MaxNameLength);

        await using var transaction =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);

        var tenant = await platform.Tenant(input.TenantId);

        Require(
            tenant.IsActive,
            "De klant is niet actief.",
            409);

        var scope = await db.Scopes
            .AsNoTracking()
            .SingleOrDefaultAsync(scope => scope.Id == input.ScopeId)
            ?? throw new SocException(404, "Scope niet gevonden.");

        Require(
            scope.TenantId == tenant.Id,
            "De scope behoort niet bij deze klant.",
            400);

        string apiKey = ApiKeys.Generate();

        var source = new ApiSource
        {
            TenantId = tenant.Id,
            ScopeId = scope.Id,
            Name = name,
            Hash = ApiKeys.Hash(apiKey),
            Prefix = ApiKeys.GetPrefix(apiKey),
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };

        db.Sources.Add(source);

        await db.SaveChangesAsync();

        await platform.Log(
            user,
            "API-sleutel aangemaakt",
            source.TenantId,
            source.Id.ToString());

        await transaction.CommitAsync();

        return new CreateApiKeyResponse
        {
            Id = source.Id,
            TenantId = source.TenantId,
            TenantName = tenant.Name,
            ScopeId = source.ScopeId,
            Name = source.Name,
            Prefix = source.Prefix,
            IsActive = source.IsActive,
            CreatedAt = source.CreatedAt,
            ApiKey = apiKey
        };
    }

    public async Task<List<ApiKeyMetadataResponse>> GetApiKeysAsync(
        AppUser user)
    {
        EnsureAdministrator(user);

        return await QueryMetadata()
            .OrderByDescending(key => key.CreatedAt)
            .ThenBy(key => key.Id)
            .ToListAsync();
    }

    public async Task<ApiKeyMetadataResponse> GetApiKeyAsync(
        AppUser user,
        Guid id)
    {
        EnsureAdministrator(user);

        return await QueryMetadata()
            .SingleOrDefaultAsync(key => key.Id == id)
            ?? throw new SocException(
                404,
                "API-sleutel niet gevonden.");
    }

    public async Task<List<ApiKeyScopeResponse>> GetApiKeyScopesAsync(
        AppUser user)
    {
        EnsureAdministrator(user);

        return await db.Scopes
            .AsNoTracking()
            .OrderBy(scope => scope.Name)
            .ThenBy(scope => scope.Id)
            .Select(scope => new ApiKeyScopeResponse
            {
                Id = scope.Id,
                TenantId = scope.TenantId,
                Name = scope.Name
            })
            .ToListAsync();
    }

    public async Task RevokeApiKeyAsync(
        AppUser user,
        Guid id)
    {
        EnsureAdministrator(user);

        await using var transaction =
            await db.Database.BeginTransactionAsync();

        var source = await db.Sources
            .AsNoTracking()
            .Where(source => source.Id == id)
            .Select(source => new
            {
                source.Id,
                source.TenantId
            })
            .SingleOrDefaultAsync()
            ?? throw new SocException(
                404,
                "API-sleutel niet gevonden.");

        int affectedRows = await db.Sources
            .Where(source =>
                source.Id == id &&
                source.IsActive)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(source => source.IsActive, false));

        if (affectedRows == 1)
        {
            await platform.Log(
                user,
                "API-sleutel ingetrokken",
                source.TenantId,
                source.Id.ToString());
        }

        await transaction.CommitAsync();
    }

    private IQueryable<ApiKeyMetadataResponse> QueryMetadata()
    {
        return
            from source in db.Sources.AsNoTracking()
            join tenant in db.Tenants.AsNoTracking()
                on source.TenantId equals tenant.Id
                into sourceTenants
            from tenant in sourceTenants.DefaultIfEmpty()
            select new ApiKeyMetadataResponse
            {
                Id = source.Id,
                TenantId = source.TenantId,
                TenantName = tenant != null
                    ? tenant.Name
                    : string.Empty,
                ScopeId = source.ScopeId,
                Name = source.Name,
                Prefix = source.Prefix,
                IsActive = source.IsActive,
                CreatedAt = source.CreatedAt
            };
    }

    private static void EnsureAdministrator(AppUser user)
    {
        Require(
            user.IsActive,
            "Log opnieuw in.",
            401);

        Admin(user);
    }
}
