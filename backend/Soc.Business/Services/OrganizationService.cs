using Microsoft.EntityFrameworkCore;
using Soc.Business.Models;
using Soc.Data.Context;
using Soc.Data.Entities;
using static Soc.Business.Services.SocService;

namespace Soc.Business.Services;

public sealed class OrganizationService(
    SocDbContext db,
    SocService platform)
{
    public async Task<List<Tenant>> Organizations(AppUser user)
    {
        if (RolePolicy.IsAdministrator(user))
        {
            return await db.Tenants
                .OrderBy(organization => organization.Name)
                .ToListAsync();
        }

        var workspaces = await platform.Workspaces(user);

        return workspaces
            .Select(workspace => workspace.Tenant)
            .OrderBy(organization => organization.Name)
            .ToList();
    }

    public async Task<Tenant> Organization(AppUser user, Guid id)
    {
        var tenant = await platform.Tenant(id);

        Require(
            RolePolicy.IsAdministrator(user) ||
            tenant.IsActive &&
            (await platform.Scopes(user, id)).Count > 0,
            "Klant niet gevonden.",
            404);

        return tenant;
    }

    public async Task<Tenant> CreateOrganization(
        AppUser user,
        CreateOrganizationRequest input)
    {
        Admin(user);

        await using var transaction =
            await db.Database.BeginTransactionAsync();

        var organization = await platform.CreateTenant(
            Required(input.Name, 120));

        await platform.Log(
            user,
            "Klant aangemaakt",
            organization.Id,
            organization.Id.ToString());

        await transaction.CommitAsync();

        return organization;
    }

    public async Task<Tenant> RenameOrganization(
        AppUser user,
        Guid id,
        string? name)
    {
        Admin(user);

        var value = Required(name, 120);
        var organization = await platform.Tenant(id);

        Require(
            !await db.Tenants.AnyAsync(existingOrganization =>
                existingOrganization.Id != id &&
                existingOrganization.Name == value),
            "Naam bestaat al.",
            409);

        organization.Name = value;

        await platform.Log(
            user,
            "Klantinstellingen gewijzigd",
            organization.Id,
            organization.Id.ToString());

        return organization;
    }

    public async Task<Tenant> SetOrganization(
        AppUser user,
        Guid id,
        bool active)
    {
        Admin(user);

        var organization = await platform.Tenant(id);

        if (organization.IsActive == active)
        {
            return organization;
        }

        organization.IsActive = active;

        organization.DeactivatedAt = active
            ? null
            : DateTimeOffset.UtcNow;

        var action = active
            ? "Klant geactiveerd"
            : "Klant gedeactiveerd";

        await platform.Log(
            user,
            action,
            organization.Id,
            organization.Id.ToString());

        return organization;
    }
}
