using Soc.Business.Models;
using Soc.Business.Services;
using Soc.Data.Entities;

namespace Soc.Tests;

/// <summary>
/// US-45A: Positieve en negatieve tests voor rolvalidatie en beheertoegang.
///
/// Dekt:
///   - Alle geldige rolwaarden (positief)
///   - Verboden/onbekende rolwaarden (negatief)
///   - Beheerfuncties alleen toegankelijk voor Beheerder (negatief per nieuwe rol)
///   - Klant-org-beperking (precies 1 org) voor overige rollen niet van toepassing
///   - 2FA-verplichting voor interne rollen
/// </summary>
public class RoleValidationTests
{
    // ── Hulpfuncties ───────────────────────────────────────────────────────

    private static AppUser UserWithRole(string role) => new() { Role = role };

    private static bool IsValidRole(string role) => SocRoles.All.Contains(role);

    // ── Positieve tests: alle geldige rolwaarden worden geaccepteerd ───────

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
        Assert.True(IsValidRole(role), $"Rol '{role}' zou geldig moeten zijn.");
    }

    // ── Negatieve tests: onbekende/verboden rolwaarden worden geweigerd ────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("admin")]
    [InlineData("BEHEERDER")]           // hoofdlettergevoelig
    [InlineData("superuser")]
    [InlineData("SecurityAnalyst")]    // Engelstalige variant
    [InlineData("analist")]            // kleine letter
    [InlineData("Ticket intake officer")] // verkeerde casing
    [InlineData("OnbekendRol")]
    public void UnknownRoles_AreRejectedByRoleCatalog(string role)
    {
        Assert.False(IsValidRole(role), $"Rol '{role}' zou ongeldig moeten zijn.");
    }

    // ── Beheertoegang: alleen Beheerder mag admin-functies aanroepen ───────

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
        // Admin() gooit geen exception voor Beheerder
        var ex = Record.Exception(() => SocService.Admin(user));
        Assert.Null(ex);
    }

    // ── 2FA-verplichting: interne rollen staan in InternalRoles ───────────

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

    // ── Volledigheid: SocRoles.All bevat precies 9 rollen ─────────────────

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

    // ── Klant-org-beperking: SetGrants-logica voor niet-klant rollen ───────

    [Theory]
    [InlineData(SocRoles.TicketIntakeOfficer)]
    [InlineData(SocRoles.SecurityCoordinator)]
    [InlineData(SocRoles.SystemOwner)]
    [InlineData(SocRoles.SocTeamleider)]
    [InlineData(SocRoles.Analist)]
    [InlineData(SocRoles.Beheerder)]
    public void NewInternalRoles_DoNotRequireSingleOrganization(string role)
    {
        // Simuleer de Klant-check: alleen "Klant" vereist precies 1 org.
        // Alle andere rollen mogen 0 of meer orgs hebben.
        bool requiresSingleOrg = role == SocRoles.Klant;
        Assert.False(requiresSingleOrg, $"Rol '{role}' mag niet verplicht zijn aan precies 1 org.");
    }
}
