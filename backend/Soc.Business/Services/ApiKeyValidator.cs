using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Soc.Business.DTOs;
using Soc.Business.Security;
using Soc.Data.Context;

namespace Soc.Business.Services;

public sealed class ApiKeyValidator(SocDbContext db) : IApiKeyValidator
{
    public async Task<ApiKeyValidationResult?> ValidateAsync(
        string? apiKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!ApiKeys.IsValidFormat(apiKey))
        {
            return null;
        }

        string hash = ApiKeys.Hash(apiKey);

        var source = await (
            from apiSource in db.Sources.AsNoTracking()
            join tenant in db.Tenants.AsNoTracking()
                on apiSource.TenantId equals tenant.Id
            join scope in db.Scopes.AsNoTracking()
                on apiSource.ScopeId equals scope.Id
            where apiSource.Hash == hash
                && apiSource.IsActive
                && tenant.IsActive
                && scope.TenantId == apiSource.TenantId
            select new
            {
                apiSource.Id,
                apiSource.TenantId,
                apiSource.ScopeId,
                apiSource.Hash
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (source is null)
        {
            return null;
        }

        // SQL Server kan afhankelijk van de collation hoofdletters en
        // kleine letters gelijk behandelen. Vergelijk daarom ook exact.
        bool hashMatches = CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(hash),
            Encoding.ASCII.GetBytes(source.Hash));

        if (!hashMatches)
        {
            return null;
        }

        return new ApiKeyValidationResult(
            source.TenantId,
            source.ScopeId,
            source.Id);
    }
}
