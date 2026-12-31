using Microsoft.EntityFrameworkCore;
using Soc.Business.Models;
using Soc.Data.Context;
using Soc.Data.Entities;
namespace Soc.Business.Services;

public sealed partial class SocService
{
    internal async Task SetGrants(AppUser user, string role, Guid[] organizationIds, bool newAccount = false)
    {
        Require(SocRoles.All.Contains(role), "Ongeldige rol.", 400);
        organizationIds = organizationIds.Distinct().ToArray();
        Require(role != SocRoles.Klant || organizationIds.Length == 1, "Een klantaccount moet precies één klant hebben.", 400);
        Require(await db.Tenants.CountAsync(organization => organizationIds.Contains(organization.Id)) == organizationIds.Length, "Ongeldige klant.", 400);
        var existing = await db.Assignments.Where(assignment => assignment.UserId == user.Id).ToListAsync();
        var retained = existing.Where(assignment => organizationIds.Contains(assignment.TenantId)).ToList();
        db.Assignments.RemoveRange(existing.Except(retained));
        var roleChanged = user.Role != role;
        var newTenants = organizationIds.Except(retained.Select(assignment => assignment.TenantId)).ToArray();
        var defaults = await db.Scopes
            .Where(scope => newTenants.Contains(scope.TenantId) && scope.Name == "Algemeen")
            .ToListAsync();
        Require(defaults.Count == newTenants.Length &&
            defaults.Select(scope => scope.TenantId).Distinct().Count() == newTenants.Length,
            "De klant heeft geen eenduidige standaardscope.", 400);
        // Ordinary profile edits must not recreate or overwrite explicitly managed grants.
        if (roleChanged)
        {
            foreach (var tenant in retained.GroupBy(grant => grant.TenantId))
            {
                var primary = tenant.Where(grant => grant.IsPrimary).ToArray();
                var bindings = primary.Length > 0
                    ? primary
                    : tenant.DistinctBy(grant => grant.ScopeId).ToArray();
                db.Assignments.RemoveRange(tenant.Except(bindings));
                foreach (var binding in bindings)
                {
                    binding.IsPrimary = true;
                    binding.Role = role == SocRoles.Beheerder ? null : role;
                }
            }
        }
        foreach (var scope in defaults)
        {
            db.Assignments.Add(new RoleAssignment
            {
                UserId = user.Id,
                TenantId = scope.TenantId,
                ScopeId = scope.Id,
                Role = role == SocRoles.Beheerder ? null : role,
                IsPrimary = true
            });
        }
        if (roleChanged && role != SocRoles.Beheerder && user.PlatformRole is not null)
        {
            db.PlatformRoleAssignments.Remove(user.PlatformRole);
            user.PlatformRole = null;
        }
        if (role == SocRoles.Beheerder && user.PlatformRole is null && (newAccount || user.Role != role))
        {
            user.PlatformRole = new PlatformRoleAssignment { UserId = user.Id };
            db.PlatformRoleAssignments.Add(user.PlatformRole);
        }
        user.Role = role;
        await db.SaveChangesAsync();
    }
}
