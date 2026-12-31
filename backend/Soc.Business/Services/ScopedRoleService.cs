using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Soc.Business.DTOs;
using Soc.Business.Models;
using Soc.Data.Context;
using Soc.Data.Entities;
using static Soc.Business.Services.SocService;

namespace Soc.Business.Services;

public sealed class ScopedRoleService(
    SocDbContext db, UserManager<AppUser> users, SocService platform)
{
    public async Task<IReadOnlyList<RoleScopeOption>> ScopeOptionsAsync(AppUser actor)
    {
        Admin(actor);
        return await (
            from scope in db.Scopes.AsNoTracking()
            join tenant in db.Tenants on scope.TenantId equals tenant.Id
            where tenant.IsActive
            orderby tenant.Name, scope.Name, scope.Id
            select new RoleScopeOption(tenant.Id, tenant.Name, scope.Id, scope.Name)
        ).ToListAsync();
    }

    public async Task<object> ReplaceAsync(AppUser actor, Guid userId, ChangeScopedRolesRequest input)
    {
        Admin(actor);
        Require(actor.Id != userId, "Eigen rechten wijzigen is niet toegestaan.", 400);
        var grants = input.Grants ?? throw new SocException(400, "Roltoewijzingen ontbreken.");
        Require(grants.All(grant => grant is not null && RolePolicy.IsScopedRole(grant.Role)),
            "Ongeldige roltoewijzing.", 400);
        Require(grants.Distinct().Count() == grants.Length, "Dubbele roltoewijzing.", 400);
        Require(grants.Where(grant => grant.Role == SocRoles.Klant)
            .Select(grant => grant.TenantId).Distinct().Count() <= 1,
            "Een klantrol mag aan maximaal één klant gekoppeld zijn.", 400);

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await PlatformAccessGuard.LockAndCheckAsync(db, actor.Id);
        var account = await users.FindByIdAsync(userId.ToString());
        Require(account is { IsActive: true, DeletedAt: null }, "Gebruiker niet gevonden.", 404);
        var scopeIds = grants.Select(grant => grant.ScopeId).Distinct().ToArray();
        var scopes = await (from scope in db.Scopes
                            join tenant in db.Tenants on scope.TenantId equals tenant.Id
                            where scopeIds.Contains(scope.Id) && tenant.IsActive
                            select scope).ToDictionaryAsync(scope => scope.Id);
        foreach (var grant in grants)
        {
            Require(scopes.TryGetValue(grant.ScopeId, out var scope) && scope.TenantId == grant.TenantId,
                "Ongeldige klant of scope.", 400);
        }

        var existing = await db.Assignments.Where(assignment => assignment.UserId == userId).ToListAsync();
        var desired = grants.ToHashSet();
        var previous = existing.Where(assignment => assignment.Role is not null)
            .Select(assignment => new ScopedRoleGrant(assignment.TenantId, assignment.ScopeId, assignment.Role!))
            .ToHashSet();
        db.Assignments.RemoveRange(existing.Where(assignment => assignment.Role is not null &&
            !desired.Contains(new ScopedRoleGrant(assignment.TenantId, assignment.ScopeId, assignment.Role))));
        db.Assignments.AddRange(desired.Except(previous).Select(grant => new RoleAssignment
        {
            UserId = userId,
            TenantId = grant.TenantId,
            ScopeId = grant.ScopeId,
            Role = grant.Role
        }));
        await db.SaveChangesAsync();
        await platform.LogForTenants(actor, "Gebruikersrechten gewijzigd",
            desired.Except(previous).Concat(previous.Except(desired)).Select(grant => grant.TenantId), userId.ToString());
        await transaction.CommitAsync();
        return await platform.PublicUser(account!, showScopedRoles: true);
    }

    public async Task<object> ChangePlatformAsync(AppUser actor, Guid userId, ChangePlatformRoleRequest input)
    {
        Admin(actor);
        Require(actor.Id != userId, "Eigen rechten wijzigen is niet toegestaan.", 400);
        Require(input.ManagePlatform.HasValue && input.CanReadAudit.HasValue &&
            (input.ManagePlatform.Value || !input.CanReadAudit.Value), "Ongeldige platformrechten.", 400);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var canAudit = await PlatformAccessGuard.LockAndCheckAsync(db, actor.Id);
        var account = await users.FindByIdAsync(userId.ToString());
        Require(account is { IsActive: true, DeletedAt: null }, "Gebruiker niet gevonden.", 404);
        await PlatformAccessGuard.ProtectAsync(db, account!, canAudit,
            input.ManagePlatform == false, input.CanReadAudit == true);
        var current = account!.PlatformRole;
        if (input.ManagePlatform == true)
        {
            if (current is null)
            {
                current = new PlatformRoleAssignment { UserId = account.Id };
                db.PlatformRoleAssignments.Add(current);
                account.PlatformRole = current;
            }
            current.CanReadAudit = input.CanReadAudit == true;
        }
        else if (current is not null)
        {
            db.PlatformRoleAssignments.Remove(current);
            account.PlatformRole = null;
        }
        await platform.Log(actor, "Platformrechten gewijzigd", target: userId.ToString());
        await transaction.CommitAsync();
        return await platform.PublicUser(account, showScopedRoles: true);
    }
}
