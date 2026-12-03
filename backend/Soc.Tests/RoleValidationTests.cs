using Soc.Business.Models;
using Soc.Business.Services;
using Soc.Data.Entities;

namespace Soc.Tests;

// US-45A: rolvalidatie tegen de daadwerkelijke productiecode
// (SocService.Roles/Admin/Analyst en SocRoles.InternalRoles).
public class RoleValidationTests
{
    private static AppUser UserWithRole(string role) => new() { Role = role };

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
    public void AllValidRoles_AreAcceptedByRoleValidation(string role)
    {
        Assert.Contains(role, (IReadOnlySet<string>)SocRoles.All);
    }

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
    public void UnknownRoles_AreRejectedByRoleValidation(string role)
    {
        Assert.DoesNotContain(role, (IReadOnlySet<string>)SocRoles.All);
    }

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

    [Theory]
    [InlineData(SocRoles.Analist)]
    [InlineData(SocRoles.SeniorAnalist)]
    public void AnalystRoles_PassAnalystCheck(string role)
    {
        Assert.True(SocService.Analyst(UserWithRole(role)));
    }

    [Theory]
    [InlineData(SocRoles.Beheerder)]
    [InlineData(SocRoles.Klant)]
    [InlineData(SocRoles.Accountmanager)]
    [InlineData(SocRoles.TicketIntakeOfficer)]
    [InlineData(SocRoles.SecurityCoordinator)]
    [InlineData(SocRoles.SystemOwner)]
    [InlineData(SocRoles.SocTeamleider)]
    public void NonAnalystRoles_FailAnalystCheck(string role)
    {
        Assert.False(SocService.Analyst(UserWithRole(role)));
    }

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
        Assert.Contains(role, (IReadOnlySet<string>)SocRoles.InternalRoles);
    }

    [Theory]
    [InlineData(SocRoles.Klant)]
    [InlineData(SocRoles.Accountmanager)]
    public void ExternalRoles_AreNotMarkedAsRequiring2FA(string role)
    {
        Assert.DoesNotContain(role, (IReadOnlySet<string>)SocRoles.InternalRoles);
    }

    [Fact]
    public void RoleCatalog_ContainsExactlyNineRoles()
    {
        Assert.Equal(9, SocRoles.All.Count);
    }
}
