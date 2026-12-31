using Microsoft.EntityFrameworkCore;
using Soc.Business.Models;
using Soc.Business.Services;
using Soc.Data.Context;
using Soc.Data.Entities;
using Soc.Data.Entities.Enums;

namespace Soc.Tests;

public sealed class TicketAssignmentValidationTests
{
    [Theory]
    [InlineData(SocRoles.SecurityCoordinator, false, false)]
    [InlineData(SocRoles.SecurityCoordinator, true, true)]
    public async Task OnlyAnActiveCoordinatorCanAssign(string role, bool active, bool deleted)
    {
        var coordinator = new AppUser
        {
            Role = role,
            IsActive = active,
            DeletedAt = deleted ? DateTimeOffset.UtcNow : null
        };
        var validation = new TicketAssignmentValidation(null!);

        var error = await Assert.ThrowsAsync<SocException>(() => validation.ValidateAsync(
            coordinator, Guid.NewGuid(), new ResearchCase(), Guid.NewGuid(), "High", null));

        Assert.Equal(403, error.Status);
    }

    [Fact]
    public async Task CoordinatorCannotAssignToSelf()
    {
        var coordinator = NewUser(SocRoles.SecurityCoordinator);
        var validation = new TicketAssignmentValidation(null!);

        var error = await Assert.ThrowsAsync<SocException>(() => validation.ValidateAsync(
            coordinator, Guid.NewGuid(), new ResearchCase(), coordinator.Id, "High", null));

        Assert.Equal(403, error.Status);
        Assert.Contains("jezelf", error.Message);
    }

    [SqlServerFact]
    public async Task ValidatesTheOwnerAndVersionWithinTheTicketsTenantAndScope()
    {
        var options = new DbContextOptionsBuilder<SocDbContext>()
            .UseSqlServer(SqlServerTestDatabase.CreateConnectionString()).Options;
        await using var platform = new SocDbContext(options);
        try
        {
            await platform.Database.MigrateAsync();
            var tenant = new Tenant { Name = "Local client", SchemaName = "local_assignment" };
            var otherTenant = new Tenant { Name = "Other client", SchemaName = "other_assignment" };
            var scope = new Scope { TenantId = tenant.Id, Name = "Target scope" };
            var otherScope = new Scope { TenantId = tenant.Id, Name = "Sibling scope" };
            var foreignScope = new Scope { TenantId = otherTenant.Id, Name = "Foreign scope" };
            var coordinator = NewUser(SocRoles.SecurityCoordinator);
            var unassignedCoordinator = NewUser(SocRoles.SecurityCoordinator);
            var owner = NewUser(SocRoles.SystemOwner);
            var wrongRole = NewUser(SocRoles.Analist);
            var siblingOwner = NewUser(SocRoles.SystemOwner);
            var foreignOwner = NewUser(SocRoles.SystemOwner);
            var inactiveOwner = NewUser(SocRoles.SystemOwner);
            inactiveOwner.IsActive = false;
            platform.AddRange(tenant, otherTenant, scope, otherScope, foreignScope, coordinator,
                unassignedCoordinator, owner, wrongRole, siblingOwner, foreignOwner, inactiveOwner);
            platform.Assignments.AddRange(
                Assignment(coordinator, scope), Assignment(owner, scope), Assignment(wrongRole, scope),
                Assignment(siblingOwner, otherScope), Assignment(foreignOwner, foreignScope),
                Assignment(inactiveOwner, scope));
            await platform.SaveChangesAsync();

            var ticket = new ResearchCase { ScopeId = scope.Id, RowVersion = [1, 2, 3, 4, 5, 6, 7, 8] };
            var version = Convert.ToBase64String(ticket.RowVersion);
            var validation = new TicketAssignmentValidation(platform);
            foreach (var role in new[] { SocRoles.Beheerder, SocRoles.SystemOwner })
            {
                var denied = await Assert.ThrowsAsync<SocException>(() => validation.ValidateAsync(
                    NewUser(role), tenant.Id, ticket, owner.Id, "High", version));
                Assert.Equal(403, denied.Status);
            }

            var selected = await validation.ValidateAsync(coordinator, tenant.Id, ticket, owner.Id, "High", version);

            Assert.Equal(owner.Id, selected.Owner.Id);
            Assert.Equal(PriorityLevel.High, selected.Priority);
            foreach (var invalid in new[] { wrongRole, siblingOwner, foreignOwner, inactiveOwner })
            {
                var error = await Assert.ThrowsAsync<SocException>(() =>
                    validation.ValidateAsync(coordinator, tenant.Id, ticket, invalid.Id, "High", version));
                Assert.Equal(403, error.Status);
            }

            var missingScope = await Assert.ThrowsAsync<SocException>(() =>
                validation.ValidateAsync(unassignedCoordinator, tenant.Id, ticket, owner.Id, "High", version));
            Assert.Equal(403, missingScope.Status);

            var wrongTenant = await Assert.ThrowsAsync<SocException>(() =>
                validation.ValidateAsync(coordinator, otherTenant.Id, ticket, owner.Id, "High", version));
            Assert.Equal(403, wrongTenant.Status);

            var staleVersion = await Assert.ThrowsAsync<SocException>(() =>
                validation.ValidateAsync(coordinator, tenant.Id, ticket, owner.Id, "High", Convert.ToBase64String(new byte[8])));
            Assert.Equal(409, staleVersion.Status);
            Assert.Null(ticket.OwnerId);
            Assert.Null(ticket.Priority);
        }
        finally
        {
            await platform.Database.EnsureDeletedAsync();
        }
    }

    private static AppUser NewUser(string role) => new() { Id = Guid.NewGuid(), Role = role, IsActive = true };

    private static RoleAssignment Assignment(AppUser user, Scope scope) =>
        new() { UserId = user.Id, Role = user.Role, TenantId = scope.TenantId, ScopeId = scope.Id };
}
