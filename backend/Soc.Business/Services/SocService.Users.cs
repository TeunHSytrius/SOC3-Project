using Microsoft.Extensions.Configuration;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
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
        var primary = retained.Where(assignment => assignment.IsPrimary)
            .ToDictionary(assignment => assignment.ScopeId);
        var newTenants = organizationIds.Except(retained.Select(assignment => assignment.TenantId)).ToArray();
        var defaults = await db.Scopes
            .Where(scope => newTenants.Contains(scope.TenantId) && scope.Name == "Algemeen")
            .ToListAsync();
        Require(defaults.Count == newTenants.Length &&
            defaults.Select(scope => scope.TenantId).Distinct().Count() == newTenants.Length,
            "De klant heeft geen eenduidige standaardscope.", 400);
        var contexts = primary.Values.Select(assignment => (assignment.TenantId, ScopeId: assignment.ScopeId))
            .Concat(defaults.Select(scope => (scope.TenantId, ScopeId: scope.Id)));
        foreach (var context in contexts)
        {
            var scopedRole = role == SocRoles.Beheerder ? null : role;
            if (primary.TryGetValue(context.ScopeId, out var current) && current.Role == scopedRole)
            {
                continue;
            }
            if (current is not null)
            {
                db.Assignments.Remove(current);
            }
            var matching = existing.SingleOrDefault(assignment =>
                assignment.ScopeId == context.ScopeId && assignment.Role == scopedRole);
            if (matching is not null)
            {
                matching.IsPrimary = true;
                continue;
            }
            if (scopedRole is not null)
            {
                db.Assignments.Add(new()
                {
                    UserId = user.Id,
                    TenantId = context.TenantId,
                    ScopeId = context.ScopeId,
                    Role = scopedRole,
                    IsPrimary = true
                });
            }
        }
        if (role != SocRoles.Beheerder && user.PlatformRole is not null && user.Role == SocRoles.Beheerder)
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
