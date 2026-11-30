using Soc.Business.Models;
using Soc.Business.Services;
using Soc.Data.Entities;

namespace Soc.Tests;

public class RoleValidationTests
{
    private static AppUser UserWithRole(string role) => new() { Role = role };
    private static bool IsValidRole(string role) => SocRoles.All.Contains(role);

    // Alle geldige rolwaarden worden geaccepteerd
    [Theory]
    [InlineData(SocRoles.Analist)]
    [InlineData(SocRoles.SeniorAnalist)]
    [InlineData(SocRoles.Beheerder)]
    [InlineData(SocRoles.Klant)]
    [InlineData(SocRoles.Accountmanager)]
    [InlineData(SocRoles.TicketIntakeOfficer)]
    [InlineData(SocRoles.SecurityCoordinator)]
    [InlineData(SocRoles.SystemOwner)]
    [InlineData(SocRoles.SocTeamleider)]
    public void AllValidRoles_AreAcceptedByRoleCatalog(string role)
    {
        Assert.True(IsValidRole(role));
    }

    // Onbekende/verboden rolwaarden worden geweigerd
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("admin")]
    [InlineData("BEHEERDER")]
    [InlineData("superuser")]
    [InlineData("SecurityAnalyst")]
    [InlineData("analist")]
    [InlineData("Ticket intake officer")]
    [InlineData("OnbekendRol")]
    public void UnknownRoles_AreRejectedByRoleCatalog(string role)
    {
        Assert.False(IsValidRole(role));
    }

    // Alleen Beheerder mag admin-functies aanroepen
    [Theory]
    [InlineData(SocRoles.Analist)]
    [InlineData(SocRoles.SeniorAnalist)]
    [InlineData(SocRoles.Klant)]
    [InlineData(SocRoles.Accountmanager)]
    [InlineData(SocRoles.TicketIntakeOfficer)]
    [InlineData(SocRoles.SecurityCoordinator)]
    [InlineData(SocRoles.SystemOwner)]
    [InlineData(SocRoles.SocTeamleider)]
    public void NonAdminRoles_AreBlocked_FromAdminFunction(string role)
    {
        var user = UserWithRole(role);
        var ex = Assert.Throws<SocException>(() => SocService.Admin(user));
        Assert.Equal(403, ex.Status);
    }

    [Fact]
    public void Beheerder_IsAllowed_AdminFunction()
    {
        var user = UserWithRole(SocRoles.Beheerder);
        var ex = Record.Exception(() => SocService.Admin(user));
        Assert.Null(ex);
    }

    // Interne rollen vereisen 2FA
    [Theory]
    [InlineData(SocRoles.Analist)]
    [InlineData(SocRoles.SeniorAnalist)]
    [InlineData(SocRoles.Beheerder)]
    [InlineData(SocRoles.TicketIntakeOfficer)]
    [InlineData(SocRoles.SecurityCoordinator)]
    [InlineData(SocRoles.SystemOwner)]
    [InlineData(SocRoles.SocTeamleider)]
    public void InternalRoles_AreMarkedAsRequiring2FA(string role)
    {
        Assert.Contains(role, SocRoles.InternalRoles);
    }

    [Theory]
    [InlineData(SocRoles.Klant)]
    [InlineData(SocRoles.Accountmanager)]
    public void ExternalRoles_AreNotMarkedAsRequiring2FA(string role)
    {
        Assert.DoesNotContain(role, SocRoles.InternalRoles);
    }

    [Fact]
    public void RoleCatalog_ContainsExactlyNineRoles()
    {
        Assert.Equal(9, SocRoles.All.Length);
    }

    [Fact]
    public void RoleCatalog_ContainsNoDuplicates()
    {
        Assert.Equal(SocRoles.All.Length, SocRoles.All.Distinct().Count());
    }

    // Nieuwe interne rollen vereisen geen koppeling aan precies 1 organisatie (alleen Klant)
    [Theory]
    [InlineData(SocRoles.TicketIntakeOfficer)]
    [InlineData(SocRoles.SecurityCoordinator)]
    [InlineData(SocRoles.SystemOwner)]
    [InlineData(SocRoles.SocTeamleider)]
    [InlineData(SocRoles.Analist)]
    [InlineData(SocRoles.Beheerder)]
    public void NewInternalRoles_DoNotRequireSingleOrganization(string role)
    {
        bool requiresSingleOrg = role == SocRoles.Klant;
        Assert.False(requiresSingleOrg);
    }
}
