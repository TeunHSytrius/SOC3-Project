using Microsoft.EntityFrameworkCore;
using Soc.Business.DTOs;
using Soc.Business.Models;
using Soc.Data.Context;
using Soc.Data.Entities;

namespace Soc.Business.Services;

public sealed class RolePolicy(SocDbContext db)
{
    public static bool IsAdministrator(AppUser user) =>
        user.IsActive && user.PlatformRole?.UserId == user.Id;

    public static bool CanReadAudit(AppUser user) =>
        IsAdministrator(user) && user.PlatformRole!.CanReadAudit;

    public static bool IsAnalystRole(string role) =>
        role is SocRoles.Analist or SocRoles.SeniorAnalist;

    public static WorkQueueView WorkQueueViewFor(string role) => role switch
    {
        SocRoles.Analist => WorkQueueView.Own,
        SocRoles.SeniorAnalist or SocRoles.SecurityCoordinator or SocRoles.SocTeamleider => WorkQueueView.Scope,
        SocRoles.SystemOwner => WorkQueueView.AssignedTickets,
        _ => WorkQueueView.None
    };

    internal static bool IsScopedRole(string role) =>
        SocRoles.All.Contains(role) && role != SocRoles.Beheerder;

    internal IQueryable<RoleAssignment> ActiveAssignments(Guid userId) =>
        from assignment in db.Assignments.AsNoTracking()
        join scope in db.Scopes on assignment.ScopeId equals scope.Id
        join tenant in db.Tenants on scope.TenantId equals tenant.Id
        where assignment.UserId == userId && assignment.TenantId == tenant.Id && tenant.IsActive
            && assignment.Role != null && assignment.Role != SocRoles.Beheerder
        select assignment;

    public async Task<ScopedRoleGrant[]> ScopedRolesAsync(AppUser user)
    {
        if (!user.IsActive)
        {
            return [];
        }

        var grants = await ActiveAssignments(user.Id).Where(assignment => assignment.Role != null)
            .Select(assignment => new ScopedRoleGrant(assignment.TenantId, assignment.ScopeId, assignment.Role!))
            .ToArrayAsync();
        return grants.Where(grant => IsScopedRole(grant.Role)).ToArray();
    }

    public async Task<string[]> EffectiveRolesAsync(AppUser user, Guid tenantId, Guid scopeId)
    {
        if (!user.IsActive)
        {
            return [];
        }

        var roles = await ActiveAssignments(user.Id)
            .Where(candidate => candidate.TenantId == tenantId && candidate.ScopeId == scopeId &&
                candidate.Role != null)
            .Select(candidate => candidate.Role!).ToArrayAsync();
        return roles.Where(IsScopedRole).ToArray();
    }

    public async Task<bool> IsAnalystAsync(AppUser user, Guid tenantId, Guid scopeId) =>
        (await EffectiveRolesAsync(user, tenantId, scopeId)).Any(IsAnalystRole);

    public async Task<bool> AllowsAsync(AppUser user, Guid tenantId, Guid scopeId, ScopePermission permission) =>
        (await EffectiveRolesAsync(user, tenantId, scopeId)).Any(role => Allows(role, permission));

    public static bool Allows(string role, ScopePermission permission) => permission switch
    {
        ScopePermission.RegisterAlert or ScopePermission.SendToAnalysis => role == SocRoles.TicketIntakeOfficer,
        ScopePermission.ReadInvestigation or ScopePermission.ClassifyAlert or ScopePermission.RecordFindings
            or ScopePermission.ValidateResolution => IsAnalystRole(role),
        ScopePermission.ViewWorkQueue => WorkQueueViewFor(role) != WorkQueueView.None,
        ScopePermission.PrioritizeTicket or ScopePermission.AssignSystemOwner => role == SocRoles.SecurityCoordinator,
        ScopePermission.ExecuteAssignedAction or ScopePermission.RecordExecution => role == SocRoles.SystemOwner,
        ScopePermission.ReadReleasedInformation => IsAnalystRole(role) ||
            role is SocRoles.Klant or SocRoles.Accountmanager,
        _ => false
    };

    public static bool RequiresTwoFactor(AppUser user, IEnumerable<ScopedRoleGrant> grants) =>
        IsAdministrator(user) ||
        grants.Any(grant => SocRoles.InternalRoles.Contains(grant.Role));
}
