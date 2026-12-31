using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Soc.Business.Models;
using Soc.Business.Services;
using Soc.Data.Context;
using Soc.Data.Entities;
using Soc.Data.Entities.Enums;

namespace Soc.Tests;

public sealed class TicketAssignmentServiceTests
{
    [SqlServerFact]
    public async Task UsesTheExplicitClassifiedAlertAndPreservesAssignmentAuditAndVersion()
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        await using var platform = new SocDbContext(
            new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options);
        try
        {
            await platform.Database.MigrateAsync();
            var tenant = new Tenant { Name = "Assignment customer" };
            tenant.SchemaName = $"tenant_{tenant.Id:N}";
            var scope = new Scope { TenantId = tenant.Id, Name = "Assignment scope" };
            var coordinator = new AppUser { Id = Guid.NewGuid(), Role = SocRoles.SecurityCoordinator, UserName = "coordinator" };
            var owner = new AppUser { Id = Guid.NewGuid(), Role = SocRoles.SystemOwner, UserName = "owner" };
            var replacement = new AppUser { Id = Guid.NewGuid(), Role = SocRoles.SystemOwner, UserName = "replacement" };
            platform.AddRange(tenant, scope, coordinator, owner, replacement);
            platform.Assignments.AddRange(new[] { coordinator, owner, replacement }.Select(user => new RoleAssignment
            {
                UserId = user.Id, Role = user.Role, TenantId = tenant.Id, ScopeId = scope.Id
            }));
            await platform.SaveChangesAsync();

            var factory = new TenantDbFactory(connection);
            await factory.ProvisionAsync(tenant);
            var receivedAt = new DateTimeOffset(2026, 12, 16, 8, 0, 0, TimeSpan.Zero);
            var ticket = new ResearchCase { ScopeId = scope.Id, CreatedAt = receivedAt };
            var alert = new Alert { ScopeId = scope.Id, Case = ticket, CreatedAt = receivedAt };
            await using var fixture = factory.Open(tenant);
            var secondAlert = new Alert
            {
                ScopeId = scope.Id, Case = ticket, CreatedAt = receivedAt.AddMinutes(1), Triage = "ConfirmedIncident", FirstHandledAt = receivedAt.AddMinutes(2),
                ClassifiedAt = receivedAt.AddMinutes(2), ClassificationReason = "Bevestigd op het werkstation."
            };
            var unrelated = new Alert
            {
                ScopeId = scope.Id, CreatedAt = receivedAt, Triage = "Investigate"
            };
            fixture.Alerts.AddRange(alert, secondAlert, unrelated);
            await fixture.SaveChangesAsync();

            var policy = new TicketPolicyDeadline(tenant.Id, "v1", receivedAt.AddHours(2));
            var request = new TicketAssignmentRequest(owner.Id, "High", Convert.ToBase64String(ticket.RowVersion), null, null);
            var service = new TicketAssignmentService(platform, factory);
            var missingTriage = await Assert.ThrowsAsync<SocException>(
                () => service.AssignAsync(coordinator, tenant, scope.Id, ticket.Id, alert.Id, request, policy));
            Assert.Equal(409, missingTriage.Status);

            var unrelatedAlert = await Assert.ThrowsAsync<SocException>(
                () => service.AssignAsync(coordinator, tenant, scope.Id, ticket.Id, unrelated.Id, request, policy));
            Assert.Equal(409, unrelatedAlert.Status);

            alert.Triage = "Investigate";
            await fixture.SaveChangesAsync();
            var notHandled = await Assert.ThrowsAsync<SocException>(
                () => service.AssignAsync(coordinator, tenant, scope.Id, ticket.Id, alert.Id, request, policy));
            Assert.Equal(409, notHandled.Status);
            alert.FirstHandledAt = receivedAt.AddMinutes(1);
            await fixture.SaveChangesAsync();
            // An outcome without a completed US-07 classification (time and reason) is not enough.
            var incomplete = await Assert.ThrowsAsync<SocException>(
                () => service.AssignAsync(coordinator, tenant, scope.Id, ticket.Id, alert.Id, request, policy));
            Assert.Equal(409, incomplete.Status);
            alert.ClassifiedAt = receivedAt.AddMinutes(1);
            alert.ClassificationReason = "   ";
            await fixture.SaveChangesAsync();
            var withoutReason = await Assert.ThrowsAsync<SocException>(
                () => service.AssignAsync(coordinator, tenant, scope.Id, ticket.Id, alert.Id, request, policy));
            Assert.Equal(409, withoutReason.Status);
            alert.ClassificationReason = "Verder onderzoek nodig.";
            await fixture.SaveChangesAsync();
            var overrideDeadline = policy.Deadline.AddMinutes(30);
            var invalidOverride = await Assert.ThrowsAsync<SocException>(() => service.AssignAsync(
                coordinator, tenant, scope.Id, ticket.Id, alert.Id, request with { OverrideDeadline = overrideDeadline }, policy));
            Assert.Equal(400, invalidOverride.Status);
            Assert.Empty(await fixture.Audit.ToListAsync());
            Assert.Null((await fixture.Cases.AsNoTracking().SingleAsync()).OwnerId);

            var assigned = await service.AssignAsync(coordinator, tenant, scope.Id, ticket.Id, alert.Id, request, policy);
            Assert.Equal(TicketStatus.UnderInvestigation, assigned.Status);
            Assert.Equal(policy.Deadline, assigned.Deadline);
            Assert.NotEqual(request.RowVersion, assigned.RowVersion);
            var firstSave = await fixture.Cases.AsNoTracking().SingleAsync();
            Assert.Equal(owner.Id, firstSave.OwnerId);
            Assert.Equal(PriorityLevel.High, firstSave.Priority);

            var reassignment = request with
            {
                OwnerId = replacement.Id, Priority = "Low",
                OverrideDeadline = overrideDeadline, OverrideReason = "  Extra afstemming nodig  "
            };
            var staleVersion = await Assert.ThrowsAsync<SocException>(
                () => service.AssignAsync(coordinator, tenant, scope.Id, ticket.Id, alert.Id, reassignment, policy));
            Assert.Equal(409, staleVersion.Status);
            Assert.Single(await fixture.Audit.ToListAsync());

            await service.AssignAsync(coordinator, tenant, scope.Id, ticket.Id, secondAlert.Id,
                reassignment with { RowVersion = assigned.RowVersion }, policy);
            var saved = await fixture.Cases.AsNoTracking().SingleAsync();
            Assert.Equal(replacement.Id, saved.OwnerId);
            Assert.Equal(PriorityLevel.Low, saved.Priority);
            Assert.Equal(overrideDeadline, saved.Deadline);

            var audits = await fixture.Audit.AsNoTracking().ToListAsync();
            Assert.Equal(2, audits.Count);
            var details = audits.Select(item => JsonSerializer.Deserialize<JsonElement>(item.Target!));
            var changed = Assert.Single(details, item => item.GetProperty("OwnerId").GetGuid() == replacement.Id);
            Assert.Equal(secondAlert.Id, changed.GetProperty("ClassifiedAlertId").GetGuid());
            Assert.Equal(policy.Deadline, changed.GetProperty("PolicyDeadline").GetDateTimeOffset());
            Assert.Equal("v1", changed.GetProperty("PolicyVersion").GetString());
            Assert.True(changed.GetProperty("HasOverrideReason").GetBoolean());
            Assert.False(changed.TryGetProperty("OverrideReason", out _));
        }
        finally
        {
            await platform.Database.EnsureDeletedAsync();
        }
    }
}
