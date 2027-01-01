using Microsoft.EntityFrameworkCore;
using Soc.Business.Models;
using Soc.Data.Context;
using Soc.Data.Entities;
using static Soc.Business.Services.SocService;

namespace Soc.Business.Services;

internal sealed class OperationalAccess(SocDbContext db)
{
    internal static async Task<Dictionary<Guid, Dictionary<Guid, WorkQueueView>>> AllowedScopes(
        SocDbContext db, AppUser user, bool includeAssignedTickets = true)
    {
        var grants = await new RolePolicy(db).ScopedRolesAsync(user);
        var allowed = grants.Select(grant => (grant.TenantId, grant.ScopeId, View: RolePolicy.WorkQueueViewFor(grant.Role)))
            .Where(grant => grant.View != WorkQueueView.None &&
                (includeAssignedTickets || grant.View != WorkQueueView.AssignedTickets))
            .GroupBy(grant => grant.TenantId)
            .ToDictionary(tenant => tenant.Key, tenant => tenant.GroupBy(grant => grant.ScopeId)
                .ToDictionary(scope => scope.Key, scope => scope.Aggregate(WorkQueueView.None, (view, grant) => view | grant.View)));
        Require(allowed.Count > 0);
        return allowed;
    }

    internal static IQueryable<Alert> Visible(
        IQueryable<Alert> alerts,
        Guid userId,
        IEnumerable<Guid> scopes,
        Dictionary<Guid, WorkQueueView> views)
    {
        var fullScopes = scopes.Where(scope => views[scope].HasFlag(WorkQueueView.Scope)).ToArray();
        var ownScopes = scopes.Where(scope => views[scope].HasFlag(WorkQueueView.Own)).ToArray();

        var ticketScopes = scopes.Where(scope => views[scope].HasFlag(WorkQueueView.AssignedTickets)).ToArray();

        // Same rule as Responsible(): only the current leading responsible sees the work.
        return alerts.Where(alert => fullScopes.Contains(alert.ScopeId) ||
            ticketScopes.Contains(alert.ScopeId) && alert.Case != null && alert.Case.OwnerId == userId ||
            ownScopes.Contains(alert.ScopeId) && (
                (alert.CaseId == null && alert.OwnerId == userId) ||
                (alert.Case != null && alert.Case.Investigation != null && alert.Case.Investigation.OwnerId != null &&
                    alert.Case.Investigation.OwnerId == userId) ||
                (alert.Case != null && (alert.Case.Investigation == null || alert.Case.Investigation.OwnerId == null) &&
                    alert.Case.OwnerId == userId)));
    }

    internal async Task<Guid[]> ScopesAsync(AppUser user, Guid tenantId, ScopePermission permission)
    {
        var grants = (await new RolePolicy(db).ScopedRolesAsync(user))
            .Where(grant => RolePolicy.Allows(grant.Role, permission)).ToArray();
        Require(grants.Length > 0);
        return grants.Where(grant => grant.TenantId == tenantId)
            .Select(grant => grant.ScopeId).Distinct().ToArray();
    }

    internal async Task RequireAsync(AppUser user, Guid tenantId, Guid scopeId, ScopePermission permission)
    {
        Require(await new RolePolicy(db).AllowsAsync(user, tenantId, scopeId, permission));
    }

    internal IQueryable<AppUser> Assignees(Guid tenantId, Guid scopeId, string role) =>
        db.Users.AsNoTracking().Where(user => user.IsActive && user.DeletedAt == null &&
            db.Tenants.Any(tenant => tenant.Id == tenantId && tenant.IsActive) &&
            db.Assignments.Any(link => link.UserId == user.Id && link.TenantId == tenantId &&
                link.ScopeId == scopeId && link.Role == role));
}
