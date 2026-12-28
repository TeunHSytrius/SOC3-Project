using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Soc.Data.Context;

public sealed class SchemaModelCacheKeyFactory : IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime)
    {
        // Shared storage varies the query parameter, legacy storage varies the EF model.
        if (context is TenantDbContext tenantContext)
        {
            return (context.GetType(), tenantContext.StorageSchema, designTime);
        }

        return (context.GetType(), designTime);
    }
}
