using Soc.Business.Models;
using Soc.Business.Services;
using Soc.Data.Entities;

namespace Soc.Tests;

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
    public void ExplicitPlatformAssignment_IsAllowed_AdminFunction()
    {
        var user = UserWithRole(SocRoles.Beheerder);
        Assert.False(RolePolicy.IsAdministrator(user));
        user.PlatformRole = new PlatformRoleAssignment { UserId = user.Id };
        var ex = Record.Exception(() => SocService.Admin(user));
        Assert.Null(ex);
    }

    [Theory]
    [InlineData(SocRoles.Analist)]
    [InlineData(SocRoles.SeniorAnalist)]
    public void AnalystRoles_PassAnalystCheck(string role)
    {
        Assert.True(RolePolicy.Allows(role, ScopePermission.ReadInvestigation));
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
        Assert.False(RolePolicy.Allows(role, ScopePermission.ReadInvestigation));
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

    [Theory]
    [InlineData(SocRoles.TicketIntakeOfficer, ScopePermission.RegisterAlert, true)]
    [InlineData(SocRoles.TicketIntakeOfficer, ScopePermission.RecordFindings, false)]
    [InlineData(SocRoles.Analist, ScopePermission.ValidateResolution, true)]
    [InlineData(SocRoles.SecurityCoordinator, ScopePermission.ViewWorkQueue, false)]
    [InlineData(SocRoles.SocTeamleider, ScopePermission.ViewWorkQueue, false)]
    [InlineData(SocRoles.Analist, ScopePermission.AssignSystemOwner, false)]
    [InlineData(SocRoles.SecurityCoordinator, ScopePermission.PrioritizeTicket, true)]
    [InlineData(SocRoles.SystemOwner, ScopePermission.RecordExecution, true)]
    [InlineData(SocRoles.SystemOwner, ScopePermission.PrioritizeTicket, false)]
    [InlineData(SocRoles.SocTeamleider, ScopePermission.ReadInvestigation, false)]
    [InlineData(SocRoles.Klant, ScopePermission.ReadReleasedInformation, true)]
    [InlineData(SocRoles.Accountmanager, ScopePermission.ReadInvestigation, false)]
    [InlineData(SocRoles.Beheerder, ScopePermission.ReadInvestigation, false)]
    [InlineData("Security Analyst", ScopePermission.ReadInvestigation, false)]
    [InlineData(SocRoles.SeniorAnalist, (ScopePermission)999, false)]
    public void ProcessPermissions_GrantOnlyDefinedActions(string role, ScopePermission permission, bool allowed)
    {
        Assert.Equal(allowed, RolePolicy.Allows(role, permission));
    }

    [Theory]
    [InlineData(SocRoles.Analist, true)]
    [InlineData(SocRoles.SeniorAnalist, true)]
    [InlineData(SocRoles.TicketIntakeOfficer, false)]
    [InlineData(SocRoles.SecurityCoordinator, false)]
    [InlineData(SocRoles.SystemOwner, false)]
    [InlineData(SocRoles.SocTeamleider, false)]
    [InlineData(SocRoles.Beheerder, false)]
    [InlineData(SocRoles.Klant, false)]
    [InlineData(SocRoles.Accountmanager, false)]
    [InlineData("unknown", false)]
    public void WorkQueuePermission_FollowsTheRoleMatrix(string role, bool allowed) =>
        Assert.Equal(allowed, RolePolicy.Allows(role, ScopePermission.ViewWorkQueue));
}
