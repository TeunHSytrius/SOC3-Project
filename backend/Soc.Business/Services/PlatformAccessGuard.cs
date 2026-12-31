using Microsoft.EntityFrameworkCore;
using Soc.Data.Context;
using Soc.Data.Entities;
using static Soc.Business.Services.SocService;

namespace Soc.Business.Services;

internal static class PlatformAccessGuard
{
    // Hold the SQL lock until the caller commits both the change and its audit record.
    internal static async Task<bool> LockAndCheckAsync(SocDbContext db, Guid actorId)
    {
        await db.Database.ExecuteSqlRawAsync("""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource = 'SOC.PlatformAccess',
                @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
            IF @result < 0 THROW 51000, 'Platform access lock unavailable.', 1;
            """);

        var actor = await db.Users.AsNoTracking()
            .Where(user => user.Id == actorId && user.IsActive && user.DeletedAt == null)
            .Select(user => user.PlatformRole)
            .SingleOrDefaultAsync();
        Require(actor is not null);
        return actor!.CanReadAudit;
    }

    internal static async Task ProtectAsync(
        SocDbContext db, AppUser target, bool actorCanAudit, bool removingAccess, bool grantingAudit = false)
    {
        // Also protect the auditor's password, email, activation and deletion routes.
        Require(actorCanAudit || (!grantingAudit && target.PlatformRole?.CanReadAudit != true));
        if (removingAccess && target.IsActive && target.PlatformRole is not null)
        {
            Require(await db.Users.AnyAsync(user => user.Id != target.Id && user.IsActive &&
                user.DeletedAt == null && user.PlatformRole != null),
                "De laatste actieve platformbeheerder moet behouden blijven.", 409);
        }
    }
}
